namespace Cocomar.Web.Cloudbeds;

/// <summary>
/// Cliente de demostración: devuelve datos de ejemplo y guarda en memoria las reservas creadas.
/// Se usa mientras no haya API key (Cloudbeds:ModoDemo = true). No llama a Cloudbeds.
/// </summary>
public class CloudbedsDemoClient : ICloudbedsClient
{
    private static readonly List<TipoHabitacion> Tipos =
    [
        new() { Id = "D1", Nombre = "Habitación Estándar", NombreCorto = "STD", Descripcion = "Cama queen, baño privado y aire acondicionado.", MaxHuespedes = 2, AdultosIncluidos = 2, Unidades = 8, Caracteristicas = ["Aire acondicionado", "Wi-Fi", "TV"] },
        new() { Id = "D2", Nombre = "Habitación Vista al Mar", NombreCorto = "VMAR", Descripcion = "Balcón con vista al mar, cama king.", MaxHuespedes = 3, AdultosIncluidos = 2, Unidades = 6, Caracteristicas = ["Vista al mar", "Balcón", "Wi-Fi"] },
        new() { Id = "D3", Nombre = "Suite Familiar", NombreCorto = "SUITE", Descripcion = "Dos ambientes, ideal para familias.", MaxHuespedes = 5, AdultosIncluidos = 2, Unidades = 3, Caracteristicas = ["Sala", "Cocineta", "Wi-Fi"] },
    ];

    private static readonly decimal[] Tarifas = [65m, 95m, 140m];

    private static readonly object Candado = new();
    private static readonly List<ReservaDetalle> Reservas = CrearReservasIniciales();

    public bool EsDemo => true;

    public Task<Hotel> ObtenerHotelAsync(CancellationToken ct = default) => Task.FromResult(new Hotel
    {
        PropertyId = "DEMO",
        Nombre = "Hotel Cocomar (demo)",
        Tipo = "Hotel",
        Descripcion = "Datos de ejemplo. Configure la API key de Cloudbeds para ver la información real.",
        Telefono = "+506 0000 0000",
        Correo = "reservas@ejemplo.com",
        Moneda = new MonedaHotel { Codigo = "USD", Simbolo = "$" },
        Direccion = new DireccionHotel { Ciudad = "—", Pais = "CR" },
        Politica = new PoliticaHotel { HoraCheckIn = "15:00", HoraCheckOut = "11:00" },
        Amenidades = ["Piscina", "Restaurante", "Wi-Fi", "Parqueo"],
    });

    public Task<List<TipoHabitacion>> ObtenerTiposHabitacionAsync(CancellationToken ct = default) => Task.FromResult(Tipos.ToList());

    public Task<List<HabitacionDisponible>> ConsultarDisponibilidadAsync(ConsultaDisponibilidad c, CancellationToken ct = default)
    {
        var huespedes = c.Adultos + c.Ninos;
        var lista = Tipos
            .Select((t, i) => new HabitacionDisponible
            {
                RoomTypeId = t.Id,
                Nombre = t.Nombre,
                Descripcion = t.Descripcion,
                MaxHuespedes = t.MaxHuespedes,
                Tarifa = Tarifas[i] * Math.Max(1, c.Salida.DayNumber - c.Llegada.DayNumber),
                RoomRateId = $"R{t.Id}",
                PlanTarifa = "Tarifa estándar",
                Disponibles = Math.Max(0, (t.Unidades ?? 0) - (c.Llegada.Day % 3)),
                Caracteristicas = t.Caracteristicas,
            })
            .Where(h => h.MaxHuespedes >= huespedes && h.Disponibles > 0)
            .ToList();
        return Task.FromResult(lista);
    }

    public Task<(List<ReservaResumen> Reservas, int Total)> ObtenerReservasAsync(FiltroReservas f, CancellationToken ct = default)
    {
        lock (Candado)
        {
            IEnumerable<ReservaDetalle> q = Reservas;
            if (!string.IsNullOrWhiteSpace(f.Estado)) q = q.Where(r => r.Estado == f.Estado);
            if (f.LlegadaDesde is { } d) q = q.Where(r => DateOnly.Parse(r.Llegada!) >= d);
            if (f.LlegadaHasta is { } h) q = q.Where(r => DateOnly.Parse(r.Llegada!) <= h);
            if (!string.IsNullOrWhiteSpace(f.Nombre)) q = q.Where(r => r.Huesped!.Contains(f.Nombre.Trim(), StringComparison.OrdinalIgnoreCase));

            var lista = q.OrderByDescending(r => r.Creada).Select(r => new ReservaResumen
            {
                Id = r.Id, Estado = r.Estado, Huesped = r.Huesped, Llegada = r.Llegada, Salida = r.Salida,
                Adultos = r.SinAsignar?.FirstOrDefault()?.Adultos, Ninos = r.SinAsignar?.FirstOrDefault()?.Ninos,
                Saldo = r.Saldo, Origen = r.Origen, Creada = r.Creada,
            }).ToList();
            return Task.FromResult((lista, lista.Count));
        }
    }

    public Task<ReservaDetalle> ObtenerReservaAsync(string reservationId, CancellationToken ct = default)
    {
        lock (Candado)
        {
            return Task.FromResult(Reservas.FirstOrDefault(r => r.Id == reservationId)
                ?? throw new CloudbedsException($"No se encontró la reserva {reservationId}."));
        }
    }

    public Task<ReservaCreada> CrearReservaAsync(NuevaReserva n, CancellationToken ct = default)
    {
        var tipo = Tipos.FirstOrDefault(t => t.Id == n.RoomTypeId) ?? throw new CloudbedsException("Tipo de habitación no válido.");
        var noches = Math.Max(1, n.Salida.DayNumber - n.Llegada.DayNumber);
        var total = Tarifas[Tipos.IndexOf(tipo)] * noches;

        lock (Candado)
        {
            var id = "DEMO" + (1000 + Reservas.Count + 1);
            Reservas.Add(NuevaDemo(id, "confirmed", $"{n.Nombre} {n.Apellido}", n.Correo, n.Llegada, n.Salida, tipo, n.Adultos, n.Ninos, total, "Aplicación Cocomar"));
            return Task.FromResult(new ReservaCreada { Success = true, Id = id, Estado = "confirmed", Total = total });
        }
    }

    private static List<ReservaDetalle> CrearReservasIniciales()
    {
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        return
        [
            NuevaDemo("DEMO1001", "confirmed", "Ana Rodríguez", "ana@ejemplo.com", hoy.AddDays(3), hoy.AddDays(6), Tipos[1], 2, 0, 285m, "Booking.com"),
            NuevaDemo("DEMO1002", "checked_in", "Carlos Méndez", "carlos@ejemplo.com", hoy.AddDays(-1), hoy.AddDays(2), Tipos[0], 2, 1, 195m, "Directo"),
            NuevaDemo("DEMO1003", "not_confirmed", "Laura Jiménez", "laura@ejemplo.com", hoy.AddDays(10), hoy.AddDays(12), Tipos[2], 2, 2, 280m, "WhatsApp"),
        ];
    }

    private static ReservaDetalle NuevaDemo(string id, string estado, string huesped, string correo, DateOnly llegada, DateOnly salida,
        TipoHabitacion tipo, int adultos, int ninos, decimal total, string origen) => new()
    {
        Id = id, Estado = estado, Huesped = huesped, Correo = correo,
        Llegada = llegada.ToString("yyyy-MM-dd"), Salida = salida.ToString("yyyy-MM-dd"),
        Origen = origen, Creada = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), Total = total, Saldo = total,
        SinAsignar =
        [
            new HabitacionReserva { Tipo = tipo.Nombre, Llegada = llegada.ToString("yyyy-MM-dd"), Salida = salida.ToString("yyyy-MM-dd"),
                Adultos = adultos.ToString(), Ninos = ninos.ToString(), Total = total.ToString("0.00") },
        ],
    };
}
