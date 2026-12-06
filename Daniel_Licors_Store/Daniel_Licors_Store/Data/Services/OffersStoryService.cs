using Daniel_Licors_Store.Components.Shared;
using Daniel_Licors_Store.Data.Entities;
using Daniel_Licors_Store.Models.Offers;
using Daniel_Licors_Store.Models.Product;
using Daniel_Licors_Store.Models.Promotion;
using Microsoft.EntityFrameworkCore;

namespace Daniel_Licors_Store.Data.Services;

public interface IOffersStoryService
{
    /// <summary>Combos y promociones que HOY se pueden comprar, listos para los "estados" del index.</summary>
    Task<List<StoryOfferDto>> GetOffersAsync();
}

/// <summary>
/// Arma la lista de ofertas del index. Solo entra lo que de verdad se puede comprar ahora:
/// activo, dentro de sus fechas y con stock en la tienda. Resultado en caché 30 s,
/// compartido entre clientes, para que abrir el index no pegue a la base cada vez.
/// </summary>
public class OffersStoryService : IOffersStoryService
{
    private const int MaxOffers = 8;
    private const int LowStock = 10;

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(30);
    private static List<StoryOfferDto>? _cache;
    private static DateTime _cacheAt = DateTime.MinValue;

    private readonly IDbContextFactory<ApplicationDbContext> _factory;

    public OffersStoryService(IDbContextFactory<ApplicationDbContext> factory)
    {
        _factory = factory;
    }

    public async Task<List<StoryOfferDto>> GetOffersAsync()
    {
        var cached = _cache;
        if (cached != null && DateTime.UtcNow - _cacheAt < Ttl) return cached;

        await Gate.WaitAsync();
        try
        {
            if (_cache != null && DateTime.UtcNow - _cacheAt < Ttl) return _cache;

            await using var ctx = await _factory.CreateDbContextAsync();
            var now = DateTime.Now;
            var today = now.Date;
            var list = new List<StoryOfferDto>();

            // ── Combos (primero: son lo que más se vende) ───────────────
            var combos = await ctx.Combos.AsNoTracking()
                .Include(c => c.ComboProducts).ThenInclude(cp => cp.Product).ThenInclude(p => p.ProductStores)
                .Where(c => c.IsActive
                         && (c.StartDate == null || c.StartDate <= now)
                         && (c.EndDate == null || c.EndDate >= today))
                .OrderByDescending(c => c.ComboId)
                .ToListAsync();

            foreach (var c in combos)
            {
                var lines = c.ComboProducts.Where(cp => cp.Product != null).ToList();
                if (lines.Count == 0) continue;

                var data = lines.Select(cp => new { cp, st = StoreOf(cp.Product.ProductStores) }).ToList();

                // Si algo del combo está oculto o sin stock, no se ofrece.
                if (data.Any(d => !d.cp.Product.IsActive || d.st == null || d.st.Stock < Math.Max(d.cp.Quantity, 1)))
                    continue;

                var old = data.Sum(d => d.st!.Price * d.cp.Quantity);
                var left = data.Min(d => d.st!.Stock / Math.Max(d.cp.Quantity, 1));
                var hasSaving = old > c.ComboPrice;

                list.Add(new StoryOfferDto
                {
                    Key = $"combo-{c.ComboId}",
                    Kind = "combo",
                    Id = c.ComboId,
                    Title = c.Name,
                    Label = c.Name,
                    ImageUrl = Img(c.ImageUrl, lines[0].Product.ImageUrl),
                    Price = c.ComboPrice,
                    OldPrice = hasSaving ? old : null,
                    Save = hasSaving ? old - c.ComboPrice : 0,
                    Items = lines.Select(cp => $"{cp.Quantity}× {ProductNaming.Compose(cp.Product.Name, cp.Product.Size)}").ToList(),
                    EndsAtMs = c.EndDate.HasValue ? EndOfDayMs(c.EndDate.Value) : null,
                    Left = left <= LowStock ? left : null,
                    DetailUrl = $"/combo/{c.ComboId}",
                    AddQuantity = 1
                });
            }

            // ── Promociones (las que terminan antes, primero) ───────────
            var promos = await ctx.Promotions.AsNoTracking()
                .Include(p => p.PromotionProducts).ThenInclude(pp => pp.Product).ThenInclude(pr => pr.ProductStores)
                .Where(p => p.IsActive && p.StartDate <= now && p.EndDate >= today)
                .OrderBy(p => p.EndDate)
                .ToListAsync();

            foreach (var p in promos)
            {
                var lines = p.PromotionProducts.Where(pp => pp.Product != null).Select(pp =>
                {
                    var st = StoreOf(pp.Product.ProductStores);
                    return new PromotionDetailLine
                    {
                        ProductId = pp.ProductId,
                        Name = pp.Product.Name,
                        Size = pp.Product.Size,
                        ImageUrl = pp.Product.ImageUrl,
                        OriginalPrice = st?.Price ?? 0,
                        Stock = st?.Stock ?? 0,
                        IsProductActive = pp.Product.IsActive,
                        DiscountPercentage = pp.DiscountPercentage,
                        SpecialPrice = pp.SpecialPrice,
                        RequiredQuantity = pp.RequiredQuantity,
                        PayQuantity = pp.PayQuantity
                    };
                }).ToList();

                if (lines.Count == 0 || lines.Any(l => !l.IsProductActive || l.Stock <= 0)) continue;

                // Reutiliza el modelo de la vista de detalle para el titular y los ahorros.
                var dto = new PromotionDetailDto { Title = p.Title, PromotionType = p.PromotionType, Lines = lines };
                var isPay = p.PromotionType == "PayXGetY";
                var save = isPay ? lines.Where(l => l.IsPayXGetY).Sum(l => l.PackSaving) : lines.Sum(l => l.SavingPerUnit);

                decimal? price = null, oldPrice = null;
                if (!isPay)
                {
                    var promoSum = lines.Sum(l => l.PromoUnitPrice);
                    var normalSum = lines.Sum(l => l.OriginalPrice);
                    price = promoSum;
                    oldPrice = normalSum > promoSum ? normalSum : null;
                }

                var left = lines.Min(l => l.Stock / Math.Max(l.IsPayXGetY ? l.RequiredQuantity ?? 1 : 1, 1));

                list.Add(new StoryOfferDto
                {
                    Key = $"promo-{p.PromotionId}",
                    Kind = "promo",
                    Id = p.PromotionId,
                    Title = p.Title,
                    Label = p.Title,
                    ImageUrl = Img(p.ImageUrl, lines[0].ImageUrl),
                    Big = dto.OfferHeadline,
                    Price = price,
                    OldPrice = oldPrice,
                    Save = Math.Max(save, 0),
                    Items = lines.Select(l => l.IsPayXGetY ? $"{l.RequiredQuantity}× {l.DisplayName}" : l.DisplayName).ToList(),
                    EndsAtMs = EndOfDayMs(p.EndDate),
                    Left = left <= LowStock ? left : null,
                    DetailUrl = $"/promocion/{p.PromotionId}",
                    AddQuantity = lines.FirstOrDefault(l => l.IsPayXGetY)?.RequiredQuantity ?? 1
                });
            }

            _cache = list.Take(MaxOffers).ToList();
            _cacheAt = DateTime.UtcNow;
            return _cache;
        }
        finally
        {
            Gate.Release();
        }
    }

    private static ProductStore? StoreOf(IEnumerable<ProductStore>? stores) =>
        stores?.FirstOrDefault(s => s.StoreId == AppStore.StoreId) ?? stores?.FirstOrDefault();

    private static string Img(string? url, string? fallback) =>
        !string.IsNullOrWhiteSpace(url) ? url! :
        !string.IsNullOrWhiteSpace(fallback) ? fallback! :
        "/images/placeholder.png";

    // La fecha fin se guarda a las 00:00; el catálogo la cuenta completa (hasta el final de ese día).
    private static long EndOfDayMs(DateTime end) =>
        new DateTimeOffset(DateTime.SpecifyKind(end.Date.AddDays(1), DateTimeKind.Local)).ToUnixTimeMilliseconds();
}
