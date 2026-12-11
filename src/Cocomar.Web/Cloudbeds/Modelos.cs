using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cocomar.Web.Cloudbeds;

// Modelos de las respuestas de la API de Cloudbeds (v1.3).
// Solo se mapean los campos que usa la aplicación; el resto se ignora.
// Cloudbeds a veces envía números como texto ("2"), por eso el cliente lee números desde cadenas.

/// <summary>Envoltura común: { success, data, message }.</summary>
public class RespuestaCloudbeds<T>
{
    [JsonPropertyName("success")] public bool Success { get; set; }
    [JsonPropertyName("data")] public T? Data { get; set; }
    [JsonPropertyName("message")] public string? Message { get; set; }
    [JsonPropertyName("count")] public int? Count { get; set; }
    [JsonPropertyName("total")] public int? Total { get; set; }
}

// ---------- Hotel ----------

public class Hotel
{
    [JsonPropertyName("propertyID")] public string? PropertyId { get; set; }
    [JsonPropertyName("propertyName")] public string? Nombre { get; set; }
    [JsonPropertyName("propertyType")] public string? Tipo { get; set; }
    [JsonPropertyName("propertyDescription")] public string? Descripcion { get; set; }
    [JsonPropertyName("propertyPhone")] public string? Telefono { get; set; }
    [JsonPropertyName("propertyEmail")] public string? Correo { get; set; }
    [JsonPropertyName("propertyWebsite")] public string? SitioWeb { get; set; }
    [JsonPropertyName("propertyBookingUrl")] public string? UrlReservas { get; set; }
    [JsonPropertyName("propertyCurrency")] public MonedaHotel? Moneda { get; set; }
    [JsonPropertyName("propertyAddress")] public DireccionHotel? Direccion { get; set; }
    [JsonPropertyName("propertyPolicy")] public PoliticaHotel? Politica { get; set; }
    [JsonPropertyName("propertyAmenities")] public List<string>? Amenidades { get; set; }
}

public class MonedaHotel
{
    [JsonPropertyName("currencyCode")] public string? Codigo { get; set; }
    [JsonPropertyName("currencySymbol")] public string? Simbolo { get; set; }
}

public class DireccionHotel
{
    [JsonPropertyName("propertyAddress1")] public string? Linea1 { get; set; }
    [JsonPropertyName("propertyCity")] public string? Ciudad { get; set; }
    [JsonPropertyName("propertyState")] public string? Provincia { get; set; }
    [JsonPropertyName("propertyCountry")] public string? Pais { get; set; }
}

public class PoliticaHotel
{
    [JsonPropertyName("propertyCheckInTime")] public string? HoraCheckIn { get; set; }
    [JsonPropertyName("propertyCheckOutTime")] public string? HoraCheckOut { get; set; }
}

// ---------- Tipos de habitación ----------

public class TipoHabitacion
{
    [JsonPropertyName("roomTypeID")] public string? Id { get; set; }
    [JsonPropertyName("roomTypeName")] public string? Nombre { get; set; }
    [JsonPropertyName("roomTypeNameShort")] public string? NombreCorto { get; set; }
    [JsonPropertyName("roomTypeDescription")] public string? Descripcion { get; set; }
    [JsonPropertyName("maxGuests")] public int? MaxHuespedes { get; set; }
    [JsonPropertyName("adultsIncluded")] public int? AdultosIncluidos { get; set; }
    [JsonPropertyName("roomTypeUnits")] public int? Unidades { get; set; }
    [JsonPropertyName("roomTypeFeatures")] public List<string>? Caracteristicas { get; set; }
    [JsonPropertyName("roomTypePhotos")] public List<string>? Fotos { get; set; }
}

// ---------- Disponibilidad ----------

public class PropiedadDisponible
{
    [JsonPropertyName("propertyID")] public string? PropertyId { get; set; }
    [JsonPropertyName("propertyCurrency")] public List<MonedaHotel>? Moneda { get; set; }
    [JsonPropertyName("propertyRooms")] public List<HabitacionDisponible>? Habitaciones { get; set; }
}

public class HabitacionDisponible
{
    [JsonPropertyName("roomTypeID")] public string? RoomTypeId { get; set; }
    [JsonPropertyName("roomTypeName")] public string? Nombre { get; set; }
    [JsonPropertyName("roomTypeDescription")] public string? Descripcion { get; set; }
    [JsonPropertyName("maxGuests")] public int? MaxHuespedes { get; set; }
    [JsonPropertyName("roomRate")] public decimal? Tarifa { get; set; }
    [JsonPropertyName("roomRateID")] public string? RoomRateId { get; set; }
    [JsonPropertyName("ratePlanNamePublic")] public string? PlanTarifa { get; set; }
    [JsonPropertyName("roomsAvailable")] public int? Disponibles { get; set; }
    [JsonPropertyName("roomTypeFeatures")] public List<string>? Caracteristicas { get; set; }
}

// ---------- Reservas ----------

public class ReservaResumen
{
    [JsonPropertyName("reservationID")] public string? Id { get; set; }
    [JsonPropertyName("status")] public string? Estado { get; set; }
    [JsonPropertyName("guestName")] public string? Huesped { get; set; }
    [JsonPropertyName("startDate")] public string? Llegada { get; set; }
    [JsonPropertyName("endDate")] public string? Salida { get; set; }
    [JsonPropertyName("adults")] public string? Adultos { get; set; }
    [JsonPropertyName("children")] public string? Ninos { get; set; }
    [JsonPropertyName("balance")] public decimal? Saldo { get; set; }
    [JsonPropertyName("sourceName")] public string? Origen { get; set; }
    [JsonPropertyName("dateCreated")] public string? Creada { get; set; }
}

public class ReservaDetalle
{
    [JsonPropertyName("reservationID")] public string? Id { get; set; }
    [JsonPropertyName("status")] public string? Estado { get; set; }
    [JsonPropertyName("guestName")] public string? Huesped { get; set; }
    [JsonPropertyName("guestEmail")] public string? Correo { get; set; }
    [JsonPropertyName("startDate")] public string? Llegada { get; set; }
    [JsonPropertyName("endDate")] public string? Salida { get; set; }
    [JsonPropertyName("estimatedArrivalTime")] public string? HoraLlegada { get; set; }
    [JsonPropertyName("source")] public string? Origen { get; set; }
    [JsonPropertyName("dateCreated")] public string? Creada { get; set; }
    [JsonPropertyName("total")] public decimal? Total { get; set; }
    [JsonPropertyName("balance")] public decimal? Saldo { get; set; }
    [JsonPropertyName("assigned")] public List<HabitacionReserva>? Asignadas { get; set; }
    [JsonPropertyName("unassigned")] public List<HabitacionReserva>? SinAsignar { get; set; }
    // guestList es un objeto { guestID: huésped }, pero puede llegar como [] si está vacío; se lee a mano.
    [JsonPropertyName("guestList")] public System.Text.Json.JsonElement ListaHuespedes { get; set; }

    public List<HuespedReserva> Huespedes(System.Text.Json.JsonSerializerOptions opciones)
    {
        var lista = new List<HuespedReserva>();
        if (ListaHuespedes.ValueKind == System.Text.Json.JsonValueKind.Object)
        {
            foreach (var p in ListaHuespedes.EnumerateObject())
            {
                var h = p.Value.Deserialize<HuespedReserva>(opciones);
                if (h is not null) lista.Add(h);
            }
        }
        return lista;
    }
}

public class HabitacionReserva
{
    [JsonPropertyName("roomTypeName")] public string? Tipo { get; set; }
    [JsonPropertyName("roomName")] public string? Habitacion { get; set; }
    [JsonPropertyName("startDate")] public string? Llegada { get; set; }
    [JsonPropertyName("endDate")] public string? Salida { get; set; }
    [JsonPropertyName("adults")] public string? Adultos { get; set; }
    [JsonPropertyName("children")] public string? Ninos { get; set; }
    [JsonPropertyName("roomTotal")] public string? Total { get; set; }
}

public class HuespedReserva
{
    [JsonPropertyName("guestFirstName")] public string? Nombre { get; set; }
    [JsonPropertyName("guestLastName")] public string? Apellido { get; set; }
    [JsonPropertyName("guestEmail")] public string? Correo { get; set; }
    [JsonPropertyName("guestPhone")] public string? Telefono { get; set; }
    [JsonPropertyName("isMainGuest")] public bool? Principal { get; set; }
}

/// <summary>Respuesta de postReservation (los datos vienen en la raíz, no en "data").</summary>
public class ReservaCreada
{
    [JsonPropertyName("success")] public bool Success { get; set; }
    [JsonPropertyName("message")] public string? Message { get; set; }
    [JsonPropertyName("reservationID")] public string? Id { get; set; }
    [JsonPropertyName("status")] public string? Estado { get; set; }
    [JsonPropertyName("grandTotal")] public decimal? Total { get; set; }
}

// ---------- Parámetros de entrada ----------

public record ConsultaDisponibilidad(DateOnly Llegada, DateOnly Salida, int Adultos, int Ninos, int Habitaciones = 1);

public record FiltroReservas(string? Estado, DateOnly? LlegadaDesde, DateOnly? LlegadaHasta, string? Nombre, int Pagina = 1);

public class NuevaReserva
{
    public DateOnly Llegada { get; set; }
    public DateOnly Salida { get; set; }
    public string RoomTypeId { get; set; } = "";
    public string? RoomRateId { get; set; }
    public int Adultos { get; set; } = 2;
    public int Ninos { get; set; }
    public string Nombre { get; set; } = "";
    public string Apellido { get; set; } = "";
    public string Correo { get; set; } = "";
    public string? Telefono { get; set; }
    public string Pais { get; set; } = "CR";
    public string MetodoPago { get; set; } = "cash";
    public bool EnviarConfirmacion { get; set; } = true;
}

/// <summary>Estados de reserva de Cloudbeds y su nombre en español.</summary>
public static class EstadosReserva
{
    public static readonly Dictionary<string, string> Nombres = new()
    {
        ["not_confirmed"] = "Sin confirmar",
        ["confirmed"] = "Confirmada",
        ["canceled"] = "Cancelada",
        ["checked_in"] = "Hospedado",
        ["checked_out"] = "Salió",
        ["no_show"] = "No llegó",
    };

    public static string Nombre(string? estado) =>
        estado is not null && Nombres.TryGetValue(estado, out var n) ? n : estado ?? "—";
}
