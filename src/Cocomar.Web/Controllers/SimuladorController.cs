using Cocomar.Web.WhatsApp;
using Microsoft.AspNetCore.Mvc;

namespace Cocomar.Web.Controllers;

/// <summary>
/// Simulador de WhatsApp: permite conversar con el mismo bot de reservas desde el navegador,
/// sin pasar por Meta. Sirve para demostraciones y pruebas mientras la app de Meta no esté publicada.
/// </summary>
public class SimuladorController(BotReservas bot, ILogger<SimuladorController> log) : Controller
{
    [HttpGet("/Simulador")]
    public IActionResult Index() => View();

    public record MensajeEntrada(string? Telefono, string? Nombre, string? Texto);

    [HttpPost("/Simulador/Enviar")]
    public async Task<IActionResult> Enviar([FromBody] MensajeEntrada m, CancellationToken ct)
    {
        var telefono = new string((m.Telefono ?? "").Where(char.IsDigit).ToArray());
        if (telefono.Length < 8) telefono = "50600000000";
        var texto = (m.Texto ?? "").Trim();
        if (texto.Length == 0) return BadRequest(new { error = "Escriba un mensaje." });
        if (texto.Length > 1000) texto = texto[..1000];

        try
        {
            var respuestas = await bot.ResponderAsync(telefono, string.IsNullOrWhiteSpace(m.Nombre) ? null : m.Nombre.Trim(), texto, ct);
            return Json(new { respuestas });
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Error en el simulador.");
            return StatusCode(500, new { error = "El bot tuvo un error al responder. Revise el registro del servidor." });
        }
    }
}
