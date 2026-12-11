using Cocomar.Web.WhatsApp;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Cocomar.Web.Controllers;

/// <summary>
/// Webhook de WhatsApp Cloud API.
/// URL para Meta ("URL de devolución de llamada"):  https://SU-DOMINIO/webhooks/whatsapp
/// </summary>
public class WhatsAppController(WhatsAppServicio servicio, WhatsAppEnviador enviador, IOptions<WhatsAppOptions> opciones,
    ILogger<WhatsAppController> log) : Controller
{
    /// <summary>Verificación: Meta envía hub.mode=subscribe, hub.verify_token y hub.challenge; se devuelve el challenge.</summary>
    [AllowAnonymous]
    [HttpGet("/webhooks/whatsapp")]
    public IActionResult Verificar(
        [FromQuery(Name = "hub.mode")] string? modo,
        [FromQuery(Name = "hub.verify_token")] string? token,
        [FromQuery(Name = "hub.challenge")] string? challenge)
    {
        var esperado = opciones.Value.VerifyToken;
        if (modo == "subscribe" && !string.IsNullOrWhiteSpace(esperado) && token == esperado)
        {
            log.LogInformation("Webhook de WhatsApp verificado por Meta.");
            return Content(challenge ?? "", "text/plain");
        }

        log.LogWarning("Verificación de webhook rechazada (modo={Modo}).", modo);
        return StatusCode(StatusCodes.Status403Forbidden);
    }

    /// <summary>Notificaciones: mensajes entrantes y estados. Siempre se responde 200 rápido.</summary>
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [HttpPost("/webhooks/whatsapp")]
    public async Task<IActionResult> Recibir()
    {
        using var lector = new StreamReader(Request.Body);
        var cuerpo = await lector.ReadToEndAsync();

        if (!servicio.FirmaValida(cuerpo, Request.Headers["X-Hub-Signature-256"]))
        {
            Interlocked.Increment(ref servicio.FirmasInvalidas);
            log.LogWarning("Webhook de WhatsApp con firma inválida; se ignora. Revise WhatsApp:AppSecret.");
            return Unauthorized();
        }

        try
        {
            servicio.Procesar(cuerpo);
        }
        catch (Exception ex)
        {
            // Se registra pero se responde 200 para que Meta no reintente indefinidamente un mensaje mal formado.
            log.LogError(ex, "Error procesando webhook de WhatsApp: {Cuerpo}", cuerpo.Length > 500 ? cuerpo[..500] : cuerpo);
        }
        return Ok();
    }

    /// <summary>Página interna con los últimos mensajes recibidos y enviados (para revisar que todo funcione).</summary>
    [HttpGet("/WhatsApp")]
    public IActionResult Index()
    {
        ViewBag.PuedeEnviar = servicio.PuedeEnviar;
        ViewBag.TieneToken = !string.IsNullOrWhiteSpace(opciones.Value.VerifyToken);
        ViewBag.TieneSecreto = !string.IsNullOrWhiteSpace(opciones.Value.AppSecret);
        ViewBag.Url = $"{Request.Scheme}://{Request.Host}/webhooks/whatsapp";
        ViewBag.FirmasInvalidas = servicio.FirmasInvalidas;
        ViewBag.Webhooks = servicio.WebhooksRecibidos;
        ViewBag.UltimoWebhook = servicio.UltimoWebhook;
        ViewBag.UltimoResumen = servicio.UltimoWebhookResumen;
        ViewBag.Conversaciones = BotReservas.Activas.OrderByDescending(c => c.UltimoMensaje).Take(30).ToList();
        return View(servicio.Registro);
    }

    /// <summary>Respuesta manual del personal del hotel (por ejemplo, cuando el cliente pidió hablar con una persona).</summary>
    [HttpPost("/WhatsApp/Responder")]
    public async Task<IActionResult> Responder(string telefono, string texto, CancellationToken ct)
    {
        telefono = new string((telefono ?? "").Where(char.IsDigit).ToArray());
        if (telefono.Length < 8 || string.IsNullOrWhiteSpace(texto))
        {
            TempData["Error"] = "Indique el teléfono y el mensaje.";
        }
        else if (await enviador.EnviarTextoAsync(telefono, texto.Trim(), ct))
        {
            TempData["Exito"] = $"Mensaje enviado a {telefono}.";
        }
        else
        {
            TempData["Error"] = "Meta no aceptó el mensaje. Si pasaron más de 24 h desde el último mensaje del cliente, solo se le puede escribir con una plantilla aprobada.";
        }
        return Redirect("/WhatsApp");
    }

    /// <summary>Devuelve la conversación al bot automático.</summary>
    [HttpPost("/WhatsApp/ReactivarBot")]
    public IActionResult ReactivarBot(string telefono)
    {
        BotReservas.ReactivarBot(telefono);
        TempData["Exito"] = $"El asistente automático vuelve a atender a {telefono}.";
        return Redirect("/WhatsApp");
    }
}
