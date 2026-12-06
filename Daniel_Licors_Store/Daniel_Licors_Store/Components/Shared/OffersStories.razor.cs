using System.Security.Claims;
using Daniel_Licors_Store.Data.Services;
using Daniel_Licors_Store.Models.Offers;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;

namespace Daniel_Licors_Store.Components.Shared;

public partial class OffersStories : IAsyncDisposable
{
    [Inject] private IOffersStoryService OffersService { get; set; } = default!;
    [Inject] private ICartService CartService { get; set; } = default!;
    [Inject] private AuthenticationStateProvider AuthStateProvider { get; set; } = default!;
    [Inject] private NavigationManager Nav { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;

    private List<StoryOfferDto> _offers = new();
    private DotNetObjectReference<OffersStories>? _ref;
    private bool _jsReady;

    /// <summary>Respuesta que el visor muestra como aviso: ok | info | error | login.</summary>
    public sealed record OfferActionResult(string Status, string Message);

    protected override async Task OnInitializedAsync()
    {
        try { _offers = await OffersService.GetOffersAsync(); }
        catch { _offers = new List<StoryOfferDto>(); } // sin ofertas el index sigue igual
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Se conecta con el JS cuando ya hay ofertas pintadas (puede ser después del primer render).
        if (_jsReady || _offers.Count == 0) return;

        try
        {
            _ref ??= DotNetObjectReference.Create(this);
            await JS.InvokeVoidAsync("offersStories.init", _ref, _offers);
            _jsReady = true;
        }
        catch (JSDisconnectedException) { }
        catch (JSException) { }
        catch (InvalidOperationException) { }
    }

    /// <summary>Botón "Agregar al carrito" del visor. Misma lógica que ComboDetail y PromotionDetail.</summary>
    [JSInvokable]
    public async Task<OfferActionResult> AddToCart(int index)
    {
        if (index < 0 || index >= _offers.Count)
            return new OfferActionResult("error", "Esta oferta ya no está disponible");

        var offer = _offers[index];

        try
        {
            var auth = await AuthStateProvider.GetAuthenticationStateAsync();
            var userId = auth.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userId))
            {
                await InvokeAsync(() => Nav.NavigateTo("/login"));
                return new OfferActionResult("login", "Inicia sesión para comprar");
            }

            var cart = await CartService.GetCartAsync(userId, AppStore.StoreId);

            if (offer.Kind == "combo")
            {
                if (cart.Combos.Any(c => c.ComboId == offer.Id))
                    return new OfferActionResult("info", $"Ya tienes «{offer.Title}» en tu carrito");

                await CartService.AddComboToCartAsync(userId, offer.Id, 1, AppStore.StoreId);
            }
            else
            {
                if (cart.Promotions.Any(p => p.PromotionId == offer.Id))
                    return new OfferActionResult("info", $"Ya tienes «{offer.Title}» en tu carrito");

                await CartService.AddPromotionToCartAsync(userId, offer.Id, offer.AddQuantity, AppStore.StoreId);
            }

            return new OfferActionResult("ok", $"«{offer.Title}» agregado al carrito");
        }
        catch (Exception ex)
        {
            return new OfferActionResult("error", ex.Message);
        }
    }

    /// <summary>"Ver detalle" y el deslizar hacia arriba: abre /combo/{id} o /promocion/{id}.</summary>
    [JSInvokable]
    public Task OpenDetail(int index)
    {
        if (index < 0 || index >= _offers.Count) return Task.CompletedTask;
        var url = _offers[index].DetailUrl;
        return InvokeAsync(() => Nav.NavigateTo(url));
    }

    public async ValueTask DisposeAsync()
    {
        try { await JS.InvokeVoidAsync("offersStories.dispose"); }
        catch { /* circuito ya cerrado */ }

        _ref?.Dispose();
    }
}
