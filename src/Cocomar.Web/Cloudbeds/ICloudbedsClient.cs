namespace Cocomar.Web.Cloudbeds;

/// <summary>Configuración de la conexión con Cloudbeds (sección "Cloudbeds" de appsettings).</summary>
public class CloudbedsOptions
{
    public string BaseUrl { get; set; } = "https://api.cloudbeds.com/api/v1.3/";

    /// <summary>API key de la propiedad. Nunca se guarda en el repositorio.</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>ID de la propiedad en Cloudbeds (opcional si la key es de una sola propiedad).</summary>
    public string PropertyId { get; set; } = "";

    /// <summary>Si es true, la app usa datos de ejemplo y no llama a Cloudbeds.</summary>
    public bool ModoDemo { get; set; } = true;
}

/// <summary>Error devuelto por Cloudbeds (success = false) o por la conexión.</summary>
public class CloudbedsException(string mensaje, Exception? interna = null) : Exception(mensaje, interna);

/// <summary>Operaciones de Cloudbeds que usa la aplicación.</summary>
public interface ICloudbedsClient
{
    bool EsDemo { get; }
    Task<Hotel> ObtenerHotelAsync(CancellationToken ct = default);
    Task<List<TipoHabitacion>> ObtenerTiposHabitacionAsync(CancellationToken ct = default);
    Task<List<HabitacionDisponible>> ConsultarDisponibilidadAsync(ConsultaDisponibilidad consulta, CancellationToken ct = default);
    Task<(List<ReservaResumen> Reservas, int Total)> ObtenerReservasAsync(FiltroReservas filtro, CancellationToken ct = default);
    Task<ReservaDetalle> ObtenerReservaAsync(string reservationId, CancellationToken ct = default);
    Task<ReservaCreada> CrearReservaAsync(NuevaReserva reserva, CancellationToken ct = default);
}
