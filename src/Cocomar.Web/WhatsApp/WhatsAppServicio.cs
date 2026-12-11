using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Options;

namespace Cocomar.Web.WhatsApp;

/// <summary>Mensaje recibido o enviado, para el registro que se ve en la página "WhatsApp".</summary>
public record MensajeWhatsApp(DateTime Fecha, string Direccion, string Telefono, string? Nombre, string Tipo, string Texto);

/// <summary>
/// Procesa los webhooks de WhatsApp Cloud API: valida la firma, guarda los últimos mensajes en memoria
/// y pone en cola las respuestas para enviarlas en segundo plano (Meta exige responder 200 rápido).
/// </summary>
public class WhatsAppServicio(IOptions<WhatsAppOptions> opciones, ILogger<WhatsAppServicio> log)
{
    private readonly WhatsAppOptions _o = opciones.Value;
    private readonly ConcurrentQueue<MensajeWhatsApp> _registro = new();
    private readonly ConcurrentDictionary<string, byte> _procesados = new();

    /// <summary>Mensajes recibidos pendientes de atender por el bot (los consume WhatsAppEnvioWorker).</summary>
    /// <summary>NumeroId: el número del negocio que recibió el mensaje; la respuesta sale desde ese mismo número.</summary>
    public Channel<(string Telefono, string? Nombre, string Tipo, string Texto, string? NumeroId)> Entrada { get; } =
        Channel.CreateUnbounded<(string, string?, string, string, string?)>();

    /// <summary>Firmas de webhook rechazadas desde que arrancó la app (si sube, el AppSecret está mal).</summary>
    public int FirmasInvalidas;

    /// <summary>Cantidad de webhooks recibidos (de cualquier tipo) y el último, para diagnóstico.</summary>
    public int WebhooksRecibidos;
    public DateTime? UltimoWebhook;
    public string? UltimoWebhookResumen;

    public IReadOnlyList<MensajeWhatsApp> Registro => _registro.Reverse().ToList();

    public bool PuedeEnviar => !string.IsNullOrWhiteSpace(_o.AccessToken) && !string.IsNullOrWhiteSpace(_o.PhoneNumberId);

    /// <summary>Verifica la cabecera X-Hub-Signature-256 = "sha256=" + HMAC-SHA256(cuerpo, AppSecret).</summary>
    public bool FirmaValida(string cuerpo, string? firma)
    {
        if (string.IsNullOrWhiteSpace(_o.AppSecret))
        {
            log.LogWarning("WhatsApp:AppSecret no está configurado; no se valida la firma del webhook.");
            return true;
        }
        if (firma is null || !firma.StartsWith("sha256=")) return false;

        var esperado = HMACSHA256.HashData(Encoding.UTF8.GetBytes(_o.AppSecret), Encoding.UTF8.GetBytes(cuerpo));
        byte[] recibido;
        try { recibido = Convert.FromHexString(firma["sha256=".Length..]); }
        catch (FormatException) { return false; }
        return CryptographicOperations.FixedTimeEquals(esperado, recibido);
    }

    /// <summary>Lee el JSON del webhook y procesa cada mensaje entrante.</summary>
    public void Procesar(string cuerpo)
    {
        Interlocked.Increment(ref WebhooksRecibidos);
        UltimoWebhook = DateTime.Now;
        UltimoWebhookResumen = cuerpo.Length > 400 ? cuerpo[..400] + "…" : cuerpo;

        using var doc = JsonDocument.Parse(cuerpo);
        var raiz = doc.RootElement;
        if (!raiz.TryGetProperty("entry", out var entradas)) return;

        foreach (var entrada in entradas.EnumerateArray())
        {
            if (!entrada.TryGetProperty("changes", out var cambios)) continue;
            foreach (var cambio in cambios.EnumerateArray())
            {
                if (!cambio.TryGetProperty("value", out var valor)) continue;

                // Nombre del contacto (si viene)
                string? nombre = null;
                if (valor.TryGetProperty("contacts", out var contactos) && contactos.GetArrayLength() > 0 &&
                    contactos[0].TryGetProperty("profile", out var perfil) && perfil.TryGetProperty("name", out var n))
                {
                    nombre = n.GetString();
                }

                if (!valor.TryGetProperty("messages", out var mensajes)) continue; // p. ej. actualizaciones de estado

                // Número del negocio que recibió el mensaje (número de prueba de Meta o número real)
                string? numeroId = valor.TryGetProperty("metadata", out var meta) && meta.TryGetProperty("phone_number_id", out var pid)
                    ? pid.GetString()
                    : null;

                foreach (var m in mensajes.EnumerateArray())
                {
                    var id = m.TryGetProperty("id", out var i) ? i.GetString() ?? "" : "";
                    if (id.Length > 0 && !_procesados.TryAdd(id, 0)) continue; // Meta puede reenviar el mismo mensaje

                    var de = m.TryGetProperty("from", out var f) ? f.GetString() ?? "" : "";
                    var tipo = m.TryGetProperty("type", out var t) ? t.GetString() ?? "" : "";
                    var texto = tipo == "text" && m.TryGetProperty("text", out var tx) && tx.TryGetProperty("body", out var b)
                        ? b.GetString() ?? ""
                        : $"[{tipo}]";

                    Registrar(new MensajeWhatsApp(DateTime.Now, "Recibido", de, nombre, tipo, texto));
                    log.LogInformation("WhatsApp de {Telefono} ({Nombre}): {Texto}", de, nombre, texto);

                    if (_o.RespuestaAutomatica && de.Length > 0)
                    {
                        Entrada.Writer.TryWrite((de, nombre, tipo, texto, numeroId));
                    }
                }
            }
        }
    }

    public void Registrar(MensajeWhatsApp m)
    {
        _registro.Enqueue(m);
        while (_registro.Count > 100 && _registro.TryDequeue(out _)) { }
        if (_procesados.Count > 5000) _procesados.Clear();
    }
}

/// <summary>
/// Atiende en segundo plano los mensajes recibidos: pide la respuesta al bot y la envía por la Graph API de Meta.
/// </summary>
public class WhatsAppEnvioWorker(WhatsAppServicio servicio, IServiceScopeFactory scopes, WhatsAppEnviador enviador,
    ILogger<WhatsAppEnvioWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await foreach (var (telefono, nombre, tipo, texto, numeroId) in servicio.Entrada.Reader.ReadAllAsync(ct))
        {
            try
            {
                List<string> respuestas;
                if (tipo != "text")
                {
                    respuestas = ["Por ahora solo puedo leer mensajes de texto. ✍️ Escriba *menu* para ver las opciones."];
                }
                else
                {
                    using var scope = scopes.CreateScope();
                    var bot = scope.ServiceProvider.GetRequiredService<BotReservas>();
                    respuestas = await bot.ResponderAsync(telefono, nombre, texto, ct);
                }

                foreach (var r in respuestas)
                {
                    await enviador.EnviarTextoAsync(telefono, r, ct, numeroId);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Error atendiendo el mensaje de {Telefono}.", telefono);
            }
        }
    }
}

/// <summary>Envía mensajes de texto por WhatsApp Cloud API y los anota en el registro.</summary>
public class WhatsAppEnviador(WhatsAppServicio servicio, IHttpClientFactory fabrica, IOptions<WhatsAppOptions> opciones,
    ILogger<WhatsAppEnviador> log)
{
    /// <param name="numeroId">Phone Number ID desde el que se envía; si es null se usa WhatsApp:PhoneNumberId.</param>
    public async Task<bool> EnviarTextoAsync(string telefono, string texto, CancellationToken ct = default, string? numeroId = null)
    {
        var o = opciones.Value;
        var desde = string.IsNullOrWhiteSpace(numeroId) ? o.PhoneNumberId : numeroId;
        if (!servicio.PuedeEnviar)
        {
            log.LogWarning("No se respondió a {Telefono}: falta WhatsApp:AccessToken o WhatsApp:PhoneNumberId.", telefono);
            servicio.Registrar(new MensajeWhatsApp(DateTime.Now, "Error", telefono, null, "error", "Falta AccessToken o PhoneNumberId; no se envió: " + texto));
            return false;
        }

        try
        {
            var http = fabrica.CreateClient("whatsapp");
            using var req = new HttpRequestMessage(HttpMethod.Post, $"https://graph.facebook.com/{o.GraphVersion}/{desde}/messages")
            {
                Content = JsonContent.Create(new
                {
                    messaging_product = "whatsapp",
                    recipient_type = "individual",
                    to = telefono,
                    type = "text",
                    text = new { preview_url = false, body = texto },
                }),
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", o.AccessToken);

            using var resp = await http.SendAsync(req, ct);
            if (resp.IsSuccessStatusCode)
            {
                servicio.Registrar(new MensajeWhatsApp(DateTime.Now, "Enviado", telefono, null, "text", texto));
                return true;
            }

            var error = await resp.Content.ReadAsStringAsync(ct);
            log.LogWarning("Meta rechazó el envío a {Telefono} desde {Numero} ({Codigo}): {Error}", telefono, desde, (int)resp.StatusCode, error);
            servicio.Registrar(new MensajeWhatsApp(DateTime.Now, "Error", telefono, null, "error", $"HTTP {(int)resp.StatusCode}: {error[..Math.Min(error.Length, 300)]}"));
            return false;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Error al enviar WhatsApp a {Telefono}.", telefono);
            servicio.Registrar(new MensajeWhatsApp(DateTime.Now, "Error", telefono, null, "error", ex.Message));
            return false;
        }
    }
}
