namespace Daniel_Licors_Store.Models.Offers;

/// <summary>
/// Una oferta (combo o promoción) lista para mostrarse como "estado" en el index.
/// Se manda tal cual al JavaScript (camelCase), por eso no lleva lógica.
/// </summary>
public class StoryOfferDto
{
    /// <summary>"combo-5" / "promo-3": identifica la oferta para recordar cuáles ya se vieron.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>"combo" o "promo".</summary>
    public string Kind { get; set; } = "combo";

    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;

    /// <summary>Texto corto debajo del círculo.</summary>
    public string Label { get; set; } = string.Empty;

    public string ImageUrl { get; set; } = string.Empty;

    /// <summary>Titular de la promo: "Lleva 3 · Paga 2", "15% OFF"… (null en combos).</summary>
    public string? Big { get; set; }

    public decimal? Price { get; set; }
    public decimal? OldPrice { get; set; }
    public decimal Save { get; set; }

    public List<string> Items { get; set; } = new();

    /// <summary>Cuándo termina (milisegundos Unix). Null si no tiene fecha fin.</summary>
    public long? EndsAtMs { get; set; }

    /// <summary>Unidades que quedan, solo cuando son pocas (escasez real, nunca inventada).</summary>
    public int? Left { get; set; }

    public string DetailUrl { get; set; } = string.Empty;

    /// <summary>Cantidad que se agrega al carrito (en "Lleva X Paga Y" es X).</summary>
    public int AddQuantity { get; set; } = 1;
}
