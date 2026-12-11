using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Cocomar.Web.Cloudbeds;

/// <summary>
/// Cliente de la API de Cloudbeds v1.3 (https://api.cloudbeds.com/api/v1.3/).
/// Autenticación con API key en el encabezado "x-api-key".
/// Documentación: https://developers.cloudbeds.com/reference
/// </summary>
public class CloudbedsClient : ICloudbedsClient
{
    private readonly HttpClient _http;
    private readonly CloudbedsOptions _opciones;
    private readonly ILogger<CloudbedsClient> _log;
    private static readonly JsonSerializerOptions Json = OpcionesJsonCloudbeds.Crear();

    public CloudbedsClient(HttpClient http, IOptions<CloudbedsOptions> opciones, ILogger<CloudbedsClient> log)
    {
        _http = http;
        _opciones = opciones.Value;
        _log = log;

        _http.BaseAddress = new Uri(_opciones.BaseUrl.EndsWith('/') ? _opciones.BaseUrl : _opciones.BaseUrl + "/");
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (!string.IsNullOrWhiteSpace(_opciones.ApiKey))
        {
            _http.DefaultRequestHeaders.Add("x-api-key", _opciones.ApiKey);
        }
    }

    public bool EsDemo => false;

    // ---------- Hotel ----------

    public async Task<Hotel> ObtenerHotelAsync(CancellationToken ct = default)
    {
        var r = await GetAsync<Hotel>("getHotelDetails", ConPropiedad("propertyID"), ct);
        return r.Data ?? throw new CloudbedsException("Cloudbeds no devolvió los datos del hotel.");
    }

    public async Task<List<TipoHabitacion>> ObtenerTiposHabitacionAsync(CancellationToken ct = default)
    {
        var p = ConPropiedad("propertyIDs");
        p["pageSize"] = "100";
        var r = await GetAsync<List<TipoHabitacion>>("getRoomTypes", p, ct);
        return r.Data ?? [];
    }

    // ---------- Disponibilidad ----------

    public async Task<List<HabitacionDisponible>> ConsultarDisponibilidadAsync(ConsultaDisponibilidad c, CancellationToken ct = default)
    {
        var p = ConPropiedad("propertyIDs");
        p["startDate"] = Fecha(c.Llegada);
        p["endDate"] = Fecha(c.Salida);
        p["rooms"] = c.Habitaciones.ToString();
        p["adults"] = c.Adultos.ToString();
        p["children"] = c.Ninos.ToString();
        p["sort"] = "room_price";
        p["pageSize"] = "100";

        var r = await GetAsync<List<PropiedadDisponible>>("getAvailableRoomTypes", p, ct);
        return (r.Data ?? []).SelectMany(x => x.Habitaciones ?? []).ToList();
    }

    // ---------- Reservas ----------

    public async Task<(List<ReservaResumen> Reservas, int Total)> ObtenerReservasAsync(FiltroReservas f, CancellationToken ct = default)
    {
        var p = ConPropiedad("propertyID");
        if (!string.IsNullOrWhiteSpace(f.Estado)) p["status"] = f.Estado;
        if (f.LlegadaDesde is { } desde) p["checkInFrom"] = Fecha(desde);
        if (f.LlegadaHasta is { } hasta) p["checkInTo"] = Fecha(hasta);
        if (!string.IsNullOrWhiteSpace(f.Nombre))
        {
            // Cloudbeds filtra por nombre o apellido por separado: se usa el apellido si hay dos palabras.
            var partes = f.Nombre.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (partes.Length == 2) { p["firstName"] = partes[0]; p["lastName"] = partes[1]; }
            else p["lastName"] = partes[0];
        }
        p["sortByRecent"] = "true";
        p["pageNumber"] = Math.Max(1, f.Pagina).ToString();
        p["pageSize"] = "50";

        var r = await GetAsync<List<ReservaResumen>>("getReservations", p, ct);
        return (r.Data ?? [], r.Total ?? r.Data?.Count ?? 0);
    }

    public async Task<ReservaDetalle> ObtenerReservaAsync(string reservationId, CancellationToken ct = default)
    {
        var p = ConPropiedad("propertyID");
        p["reservationID"] = reservationId;
        var r = await GetAsync<ReservaDetalle>("getReservation", p, ct);
        return r.Data ?? throw new CloudbedsException($"No se encontró la reserva {reservationId}.");
    }

    public async Task<ReservaCreada> CrearReservaAsync(NuevaReserva n, CancellationToken ct = default)
    {
        // postReservation recibe application/x-www-form-urlencoded con arreglos tipo rooms[0][roomTypeID].
        var campos = new List<KeyValuePair<string, string>>();
        void Add(string k, string? v) { if (!string.IsNullOrWhiteSpace(v)) campos.Add(new(k, v)); }

        Add("propertyID", _opciones.PropertyId);
        Add("startDate", Fecha(n.Llegada));
        Add("endDate", Fecha(n.Salida));
        Add("guestFirstName", n.Nombre);
        Add("guestLastName", n.Apellido);
        Add("guestEmail", n.Correo);
        Add("guestPhone", n.Telefono);
        Add("guestCountry", n.Pais);
        Add("rooms[0][roomTypeID]", n.RoomTypeId);
        Add("rooms[0][quantity]", "1");
        Add("rooms[0][roomRateID]", n.RoomRateId);
        Add("adults[0][roomTypeID]", n.RoomTypeId);
        Add("adults[0][quantity]", n.Adultos.ToString());
        Add("children[0][roomTypeID]", n.RoomTypeId);
        Add("children[0][quantity]", n.Ninos.ToString());
        Add("paymentMethod", n.MetodoPago);
        Add("sendEmailConfirmation", n.EnviarConfirmacion ? "true" : "false");

        using var contenido = new FormUrlEncodedContent(campos);
        var json = await EnviarAsync(() => _http.PostAsync("postReservation", contenido, ct), "postReservation", ct);
        var r = JsonSerializer.Deserialize<ReservaCreada>(json, Json) ?? throw new CloudbedsException("Respuesta vacía de Cloudbeds.");
        if (!r.Success) throw new CloudbedsException(r.Message ?? "Cloudbeds rechazó la reserva.");
        return r;
    }

    // ---------- Utilidades ----------

    private Dictionary<string, string> ConPropiedad(string nombreParametro)
    {
        var p = new Dictionary<string, string>();
        if (!string.IsNullOrWhiteSpace(_opciones.PropertyId)) p[nombreParametro] = _opciones.PropertyId;
        return p;
    }

    private static string Fecha(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private async Task<RespuestaCloudbeds<T>> GetAsync<T>(string metodo, Dictionary<string, string> parametros, CancellationToken ct)
    {
        var query = string.Join("&", parametros.Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));
        var url = query.Length > 0 ? $"{metodo}?{query}" : metodo;

        var json = await EnviarAsync(() => _http.GetAsync(url, ct), metodo, ct);
        RespuestaCloudbeds<T>? r;
        try
        {
            r = JsonSerializer.Deserialize<RespuestaCloudbeds<T>>(json, Json);
        }
        catch (JsonException ex)
        {
            _log.LogError(ex, "Respuesta inesperada de Cloudbeds en {Metodo}: {Json}", metodo, Recortar(json));
            throw new CloudbedsException($"Cloudbeds devolvió una respuesta que no se pudo leer ({metodo}).", ex);
        }

        if (r is null) throw new CloudbedsException($"Respuesta vacía de Cloudbeds ({metodo}).");
        if (!r.Success) throw new CloudbedsException(r.Message ?? $"Cloudbeds respondió con error en {metodo}.");
        return r;
    }

    private async Task<string> EnviarAsync(Func<Task<HttpResponseMessage>> enviar, string metodo, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_opciones.ApiKey))
            throw new CloudbedsException("Falta configurar la API key de Cloudbeds (Cloudbeds:ApiKey).");

        HttpResponseMessage resp;
        try
        {
            resp = await enviar();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _log.LogError(ex, "No se pudo conectar con Cloudbeds ({Metodo}).", metodo);
            throw new CloudbedsException("No se pudo conectar con Cloudbeds. Intente de nuevo en unos minutos.", ex);
        }

        using (resp)
        {
            var json = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode)
            {
                _log.LogWarning("Cloudbeds {Metodo} respondió {Codigo}: {Json}", metodo, (int)resp.StatusCode, Recortar(json));
                var mensaje = (int)resp.StatusCode switch
                {
                    401 or 403 => "Cloudbeds rechazó la API key o no tiene permiso para esta operación.",
                    429 => "Se alcanzó el límite de solicitudes de Cloudbeds. Espere un momento.",
                    _ => $"Cloudbeds respondió con el código {(int)resp.StatusCode}.",
                };
                throw new CloudbedsException(mensaje);
            }
            return json;
        }
    }

    private static string Recortar(string s) => s.Length <= 500 ? s : s[..500] + "…";
}
