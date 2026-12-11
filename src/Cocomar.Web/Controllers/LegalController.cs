using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cocomar.Web.Controllers;

/// <summary>
/// Páginas públicas que Meta exige para publicar la app de WhatsApp:
/// política de privacidad (/privacidad) e instrucciones para eliminar datos (/eliminar-datos).
/// Los datos de contacto salen de la sección "Hotel" de appsettings.
/// </summary>
[AllowAnonymous]
public class LegalController(IConfiguration config) : Controller
{
    [HttpGet("/privacidad")]
    public IActionResult Privacidad() => View(Datos());

    [HttpGet("/eliminar-datos")]
    public IActionResult EliminarDatos() => View(Datos());

    private DatosHotel Datos() => new(
        config["Hotel:Nombre"] ?? "Hotel Cocomar",
        config["Hotel:Correo"] ?? "",
        config["Hotel:Telefono"] ?? "",
        config["Hotel:Direccion"] ?? "Costa Rica",
        config["Hotel:FechaPolitica"] ?? "11 de diciembre de 2026");
}

public record DatosHotel(string Nombre, string Correo, string Telefono, string Direccion, string Fecha);
