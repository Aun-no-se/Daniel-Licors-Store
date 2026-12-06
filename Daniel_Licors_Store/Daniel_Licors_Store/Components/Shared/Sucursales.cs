namespace Daniel_Licors_Store.Components.Shared;

/// <summary>
/// Datos de contacto y ubicación que muestra el pie de página (SiteFooter).
/// Para agregar otra sucursal, solo agrega otro "new Sucursal(...)" a la lista.
/// </summary>
public record Sucursal(
    string Nombre,            // Ej: "Haina"
    string Direccion,         // Texto que ve el cliente
    string ConsultaMapa,      // Lo que buscan Google Maps / Waze / Apple Maps: dirección completa o "18.4150,-70.0300" (latitud,longitud)
    string Telefono,          // Para llamar, con código de país: "+18094126155"
    string TelefonoVisible,   // Como se muestra: "809 412-6155"
    string? WhatsAppUrl,      // Enlace de WhatsApp (https://wa.me/...) o null para ocultarlo
    string? Horario);         // Ej: "Lunes a domingo · 8:00 a. m. a 10:00 p. m." o null para ocultarlo

public static class Sucursales
{
    public const string Lema = "Tienda de vinos, cervezas y licores";
    public const string Instagram = "daniellicorstore";

    public static readonly IReadOnlyList<Sucursal> Lista = new[]
    {
        new Sucursal(
            Nombre: "Haina",
            // PENDIENTE: escribe aquí la dirección exacta de la sucursal de Haina.
            Direccion: "Haina, San Cristóbal, República Dominicana",
            // Si tienes la ubicación exacta, cambia esto por las coordenadas ("lat,lng")
            // o por la dirección completa para que el pin caiga justo en la tienda.
            ConsultaMapa: "Daniel Liquor Haina, San Cristóbal, República Dominicana",
            Telefono: "+18094126155",
            TelefonoVisible: "809 412-6155",
            WhatsAppUrl: "https://wa.me/qr/ZUB57ZBCAZ6KH1",
            Horario: null)
    };
}
