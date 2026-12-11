using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using Cocomar.Web.Cloudbeds;

namespace Cocomar.Web.WhatsApp;

/// <summary>Paso de la conversación en el que está cada cliente.</summary>
public enum PasoBot
{
    Menu,
    EsperandoFechas,
    EsperandoPersonas,
    EsperandoOpcion,
    EsperandoNombre,
    EsperandoCorreo,
    EsperandoConfirmacion,
    ConPersona,
}

/// <summary>Estado de la conversación de un número de WhatsApp.</summary>
public class Conversacion
{
    public required string Telefono { get; init; }
    public string? NombrePerfil { get; set; }
    public PasoBot Paso { get; set; } = PasoBot.Menu;
    public DateTime UltimoMensaje { get; set; } = DateTime.Now;
    public DateTime? AtencionHumanaDesde { get; set; }

    public DateOnly? Llegada { get; set; }
    public DateOnly? Salida { get; set; }
    public int? Adultos { get; set; }
    public int Ninos { get; set; }
    public List<HabitacionDisponible> Opciones { get; set; } = [];
    public HabitacionDisponible? Elegida { get; set; }
    public string Moneda { get; set; } = "";
    public string? Nombre { get; set; }
    public string? Apellido { get; set; }
    public string? Correo { get; set; }

    public void Reiniciar()
    {
        Paso = PasoBot.Menu;
        Llegada = Salida = null;
        Adultos = null;
        Ninos = 0;
        Opciones = [];
        Elegida = null;
        Nombre = Apellido = Correo = null;
        Moneda = "";
        AtencionHumanaDesde = null;
    }
}

/// <summary>
/// Bot de reservas por WhatsApp. Guía al cliente: fechas → personas → elegir habitación → nombre → correo → confirmar,
/// y crea la reserva en Cloudbeds. También da información del hotel y puede pasar la conversación a una persona.
/// El estado se guarda en memoria: si el sitio se recicla, las conversaciones en curso vuelven al menú.
/// </summary>
public class BotReservas(ICloudbedsClient cloudbeds, ILogger<BotReservas> log)
{
    private static readonly ConcurrentDictionary<string, Conversacion> Conversaciones = new();
    private static readonly TimeSpan Vencimiento = TimeSpan.FromHours(2);
    private static readonly TimeSpan DuracionAtencionHumana = TimeSpan.FromHours(12);
    private static readonly CultureInfo Cr = new("es-CR");

    public static IReadOnlyCollection<Conversacion> Activas => Conversaciones.Values.ToList();

    /// <summary>Devuelve el bot a un número que estaba con atención humana.</summary>
    public static void ReactivarBot(string telefono)
    {
        if (Conversaciones.TryGetValue(telefono, out var c)) c.Reiniciar();
    }

    /// <summary>Procesa un mensaje y devuelve las respuestas a enviar (puede ser ninguna).</summary>
    public async Task<List<string>> ResponderAsync(string telefono, string? nombrePerfil, string mensaje, CancellationToken ct = default)
    {
        var c = Conversaciones.GetOrAdd(telefono, t => new Conversacion { Telefono = t });
        lock (c)
        {
            c.NombrePerfil = nombrePerfil ?? c.NombrePerfil;
            if (c.Paso != PasoBot.ConPersona && DateTime.Now - c.UltimoMensaje > Vencimiento) c.Reiniciar();
            c.UltimoMensaje = DateTime.Now;
        }

        var t = InterpreteMensaje.Normalizar(mensaje);

        // Atención humana: el bot no responde mientras dure, salvo que el cliente escriba "menu".
        if (c.Paso == PasoBot.ConPersona)
        {
            if (t is "menu" or "bot" || DateTime.Now - c.AtencionHumanaDesde > DuracionAtencionHumana) c.Reiniciar();
            else return [];
        }

        // Comandos que funcionan en cualquier momento
        if (t is "menu" or "inicio" or "hola" or "buenas" or "buenos dias" or "buenas tardes" or "buenas noches" or "0")
        {
            c.Reiniciar();
            return [Menu(c)];
        }
        if (t is "cancelar" or "salir" && c.Paso != PasoBot.Menu)
        {
            c.Reiniciar();
            return ["Listo, cancelé la solicitud. Escriba *menu* cuando quiera empezar de nuevo. 🙂"];
        }
        if (t.Contains("eliminar mis datos") || t.Contains("borrar mis datos"))
        {
            c.Paso = PasoBot.ConPersona;
            c.AtencionHumanaDesde = DateTime.Now;
            log.LogWarning("Solicitud de eliminación de datos de {Telefono}.", c.Telefono);
            return ["Recibimos su solicitud para eliminar sus datos. 🗑️ Una persona del hotel la atenderá y le confirmará por este chat " +
                    "en un plazo máximo de 5 días hábiles."];
        }
        if (t.Contains("asesor") || t.Contains("persona real") || t.Contains("humano") || t.Contains("recepcion"))
        {
            return PasarAPersona(c);
        }

        try
        {
            return c.Paso switch
            {
                PasoBot.Menu => await EnMenuAsync(c, mensaje, t, ct),
                PasoBot.EsperandoFechas => await EnFechasAsync(c, mensaje, ct),
                PasoBot.EsperandoPersonas => await EnPersonasAsync(c, mensaje, ct),
                PasoBot.EsperandoOpcion => EnOpcion(c, t),
                PasoBot.EsperandoNombre => EnNombre(c, mensaje),
                PasoBot.EsperandoCorreo => EnCorreo(c, mensaje),
                PasoBot.EsperandoConfirmacion => await EnConfirmacionAsync(c, mensaje, ct),
                _ => [Menu(c)],
            };
        }
        catch (CloudbedsException ex)
        {
            log.LogError(ex, "Error de Cloudbeds atendiendo a {Telefono}.", telefono);
            return ["Disculpe, en este momento no puedo consultar el sistema de reservas. 😔 " +
                    "Escriba *asesor* y una persona del hotel le atenderá, o intente de nuevo en unos minutos."];
        }
    }

    // ---------------- Pasos ----------------

    private async Task<List<string>> EnMenuAsync(Conversacion c, string mensaje, string t, CancellationToken ct)
    {
        if (t is "1" || t.Contains("reserv") || t.Contains("disponib") || t.Contains("habitacion") || t.Contains("precio") || t.Contains("tarifa"))
        {
            // Si el mensaje ya trae fechas, se aprovechan.
            var (ll, sa) = InterpreteMensaje.Fechas(mensaje, Hoy());
            if (ll is not null)
            {
                c.Paso = PasoBot.EsperandoFechas;
                return await EnFechasAsync(c, mensaje, ct);
            }
            c.Paso = PasoBot.EsperandoFechas;
            return [PedirFechas()];
        }

        if (t is "2" || t.Contains("info") || t.Contains("horario") || t.Contains("check") || t.Contains("ubicacion") || t.Contains("direccion"))
        {
            return [await InformacionAsync(ct), "Escriba *1* para consultar disponibilidad o *menu* para ver las opciones."];
        }

        if (t is "3") return PasarAPersona(c);

        // ¿Escribió directamente fechas? ("tienen campo del 20 al 23 de diciembre")
        var (llegada, _) = InterpreteMensaje.Fechas(mensaje, Hoy());
        if (llegada is not null)
        {
            c.Paso = PasoBot.EsperandoFechas;
            return await EnFechasAsync(c, mensaje, ct);
        }

        return [Menu(c)];
    }

    private async Task<List<string>> EnFechasAsync(Conversacion c, string mensaje, CancellationToken ct)
    {
        var hoy = Hoy();
        var (f1, f2) = InterpreteMensaje.Fechas(mensaje, hoy);
        var (adultos, ninos) = InterpreteMensaje.Personas(mensaje);
        var noches = InterpreteMensaje.CantidadNoches(mensaje);

        DateOnly? llegada = f1, salida = f2;
        if (f2 is null && c.Llegada is { } previa)
        {
            // Ya teníamos la llegada y ahora escribe solo la salida o las noches.
            if (f1 is { } unica && unica > previa) { llegada = previa; salida = unica; }
            else if (f1 is null && noches is not null) { llegada = previa; salida = previa.AddDays(noches.Value); }
        }

        if (llegada is null)
            return ["No logré entender las fechas. 🤔 Escríbalas así: *20/12 al 23/12*, o *del 5 al 8 de enero*."];
        if (salida is null)
        {
            c.Llegada = llegada;
            if (adultos is not null) c.Adultos = adultos;
            if (ninos is not null) c.Ninos = ninos.Value;
            return [$"¿Hasta qué fecha se quedaría? Llegada: *{Fecha(llegada.Value)}*. Escriba la salida (ej. *23/12*) o las noches (ej. *3 noches*)."];
        }
        if (llegada < hoy)
            return ["La fecha de llegada ya pasó. Por favor indique una fecha a partir de hoy. 📅"];
        if (salida <= llegada)
            return ["La salida debe ser después de la llegada. ¿Me confirma las fechas?"];
        if (salida.Value.DayNumber - llegada.Value.DayNumber > 30)
            return ["Para estadías de más de 30 noches, escriba *asesor* y le atenderá una persona del hotel."];

        c.Llegada = llegada;
        c.Salida = salida;
        if (adultos is not null) c.Adultos = adultos;
        if (ninos is not null) c.Ninos = ninos.Value;

        if (c.Adultos is null)
        {
            c.Paso = PasoBot.EsperandoPersonas;
            return [$"Perfecto: del *{Fecha(llegada.Value)}* al *{Fecha(salida.Value)}*. ¿Cuántas personas viajan? Por ejemplo: *2 adultos y 1 niño*."];
        }

        return await BuscarAsync(c, ct);
    }

    private async Task<List<string>> EnPersonasAsync(Conversacion c, string mensaje, CancellationToken ct)
    {
        var (adultos, ninos) = InterpreteMensaje.Personas(mensaje);
        adultos ??= InterpreteMensaje.NumeroSuelto(mensaje);

        if (adultos is null or < 1)
            return ["¿Cuántos adultos y niños viajan? Escríbalo así: *2 adultos* o *2 adultos y 1 niño*."];
        if (adultos > 10)
            return ["Para grupos de más de 10 personas, escriba *asesor* y le atenderá una persona del hotel."];

        c.Adultos = adultos;
        c.Ninos = ninos ?? 0;
        return await BuscarAsync(c, ct);
    }

    private async Task<List<string>> BuscarAsync(Conversacion c, CancellationToken ct)
    {
        var opciones = await cloudbeds.ConsultarDisponibilidadAsync(
            new ConsultaDisponibilidad(c.Llegada!.Value, c.Salida!.Value, c.Adultos!.Value, c.Ninos), ct);
        opciones = opciones.Where(o => o.Disponibles is null or > 0).OrderBy(o => o.Tarifa).Take(6).ToList();

        if (opciones.Count == 0)
        {
            c.Paso = PasoBot.EsperandoFechas;
            return [$"Lo siento, no hay habitaciones disponibles del *{Fecha(c.Llegada.Value)}* al *{Fecha(c.Salida.Value)}* para {Personas(c)}. 😔\n\n" +
                    "¿Desea probar otras fechas? Escríbalas (ej. *27/12 al 30/12*), o escriba *asesor* para hablar con el hotel."];
        }

        c.Opciones = opciones;
        c.Paso = PasoBot.EsperandoOpcion;
        var moneda = await MonedaAsync(ct);
        c.Moneda = moneda;
        var noches = c.Salida.Value.DayNumber - c.Llegada.Value.DayNumber;

        var sb = new StringBuilder();
        sb.AppendLine($"🏨 Disponibilidad del *{Fecha(c.Llegada.Value)}* al *{Fecha(c.Salida.Value)}* ({noches} noche{(noches == 1 ? "" : "s")}, {Personas(c)}):");
        sb.AppendLine();
        for (var i = 0; i < opciones.Count; i++)
        {
            var o = opciones[i];
            sb.AppendLine($"*{i + 1}.* {o.Nombre} — *{moneda}{o.Tarifa:N2}* total");
        }
        sb.AppendLine();
        sb.Append("Responda con el *número* de la habitación que desea, o escriba otras fechas para buscar de nuevo.");
        return [sb.ToString()];
    }

    private List<string> EnOpcion(Conversacion c, string t)
    {
        if (int.TryParse(t.Trim('.', ' '), out var n) && n >= 1 && n <= c.Opciones.Count)
        {
            c.Elegida = c.Opciones[n - 1];
            c.Paso = PasoBot.EsperandoNombre;
            var sugerido = string.IsNullOrWhiteSpace(c.NombrePerfil) ? "" : $" (por ejemplo: *{c.NombrePerfil}*)";
            return [$"Excelente elección: *{c.Elegida.Nombre}*. ✨\n\n¿A nombre de quién hago la reserva? Escriba *nombre y apellido*{sugerido}."];
        }

        // Puede que haya escrito otras fechas
        var (ll, _) = InterpreteMensaje.Fechas(t, Hoy());
        if (ll is not null)
        {
            c.Paso = PasoBot.EsperandoFechas;
            c.Opciones = [];
            return ["Entendido, busquemos otras fechas. Escríbalas de nuevo con la llegada y la salida, por favor (ej. *20/12 al 23/12*)."];
        }

        return [$"Por favor responda con un número del *1* al *{c.Opciones.Count}*, o escriba *cancelar*."];
    }

    private List<string> EnNombre(Conversacion c, string mensaje)
    {
        var partes = mensaje.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length < 2 || mensaje.Length > 80 || partes.Any(p => p.Any(char.IsDigit)))
            return ["Por favor escriba su *nombre y apellido* (ej. *Ana Rodríguez*)."];

        c.Nombre = Capitalizar(partes[0]);
        c.Apellido = Capitalizar(string.Join(' ', partes.Skip(1)));
        c.Paso = PasoBot.EsperandoCorreo;
        return [$"Gracias, {c.Nombre}. ¿Cuál es su *correo electrónico*? Ahí le llegará la confirmación. 📧"];
    }

    private List<string> EnCorreo(Conversacion c, string mensaje)
    {
        var correo = mensaje.Trim().Trim('.').ToLowerInvariant();
        if (!new EmailAddressAttribute().IsValid(correo) || !correo.Contains('.'))
            return ["Ese correo no parece válido. Escríbalo de nuevo, por ejemplo: *ana@gmail.com*."];

        c.Correo = correo;
        c.Paso = PasoBot.EsperandoConfirmacion;
        var e = c.Elegida!;
        return [
            "📋 *Resumen de su reserva*\n\n" +
            $"🛏️ {e.Nombre}\n" +
            $"📅 {Fecha(c.Llegada!.Value)} → {Fecha(c.Salida!.Value)}\n" +
            $"👥 {Personas(c)}\n" +
            $"👤 {c.Nombre} {c.Apellido}\n" +
            $"📧 {c.Correo}\n" +
            $"💵 Total estimado: *{c.Moneda}{e.Tarifa:N2}*\n\n" +
            "¿Confirmo la reserva? Responda *SÍ* para confirmar o *NO* para cancelar.",
        ];
    }

    private async Task<List<string>> EnConfirmacionAsync(Conversacion c, string mensaje, CancellationToken ct)
    {
        if (InterpreteMensaje.EsNo(mensaje))
        {
            c.Reiniciar();
            return ["Entendido, no realicé la reserva. Escriba *menu* cuando quiera empezar de nuevo. 🙂"];
        }
        if (!InterpreteMensaje.EsSi(mensaje))
            return ["Responda *SÍ* para confirmar la reserva o *NO* para cancelarla."];

        var reserva = await cloudbeds.CrearReservaAsync(new NuevaReserva
        {
            Llegada = c.Llegada!.Value,
            Salida = c.Salida!.Value,
            RoomTypeId = c.Elegida!.RoomTypeId!,
            RoomRateId = c.Elegida.RoomRateId,
            Adultos = c.Adultos!.Value,
            Ninos = c.Ninos,
            Nombre = c.Nombre!,
            Apellido = c.Apellido!,
            Correo = c.Correo!,
            Telefono = "+" + c.Telefono,
            Pais = PaisPorTelefono(c.Telefono),
            MetodoPago = "cash",
            EnviarConfirmacion = true,
        }, ct);

        log.LogInformation("Reserva {Id} creada por WhatsApp para {Telefono}.", reserva.Id, c.Telefono);
        var nombre = c.Nombre;
        var moneda = c.Moneda;
        c.Reiniciar();
        return [
            $"✅ ¡Listo, {nombre}! Su reserva quedó registrada.\n\n" +
            $"🔖 Número de reserva: *{reserva.Id}*\n" +
            (reserva.Total is not null ? $"💵 Total: *{moneda}{reserva.Total:N2}*\n" : "") +
            "\nLe enviamos la confirmación por correo. Si necesita algo más, escriba *menu*. ¡Le esperamos en Cocomar! 🌊",
        ];
    }

    // ---------------- Utilidades ----------------

    private static string Menu(Conversacion c)
    {
        var saludo = string.IsNullOrWhiteSpace(c.NombrePerfil) ? "¡Hola!" : $"¡Hola, {c.NombrePerfil.Split(' ')[0]}!";
        return $"{saludo} 👋 Bienvenido al *Hotel Cocomar* 🌊\n\n" +
               "¿En qué le puedo ayudar? Responda con un número:\n\n" +
               "*1.* Consultar disponibilidad y reservar 🛏️\n" +
               "*2.* Información del hotel ℹ️\n" +
               "*3.* Hablar con una persona 🙋\n\n" +
               "_También puede escribir directamente sus fechas, por ejemplo: 20/12 al 23/12, 2 adultos._";
    }

    private static string PedirFechas() =>
        "📅 ¿Para qué fechas busca? Escriba la llegada y la salida, y cuántas personas viajan.\n\n" +
        "Ejemplos:\n• *20/12 al 23/12, 2 adultos*\n• *del 5 al 8 de enero, 2 adultos y 1 niño*\n• *mañana, 3 noches, 2 personas*";

    private List<string> PasarAPersona(Conversacion c)
    {
        c.Paso = PasoBot.ConPersona;
        c.AtencionHumanaDesde = DateTime.Now;
        log.LogInformation("El cliente {Telefono} pidió atención de una persona.", c.Telefono);
        return ["🙋 Con gusto. Una persona del hotel le responderá por este mismo chat lo antes posible.\n\n" +
                "_Si desea volver al asistente automático, escriba *menu*._"];
    }

    private async Task<string> InformacionAsync(CancellationToken ct)
    {
        var h = await cloudbeds.ObtenerHotelAsync(ct);
        var sb = new StringBuilder($"ℹ️ *{h.Nombre}*\n\n");
        if (h.Politica?.HoraCheckIn is { } ci) sb.AppendLine($"🕒 Check-in: {ci}");
        if (h.Politica?.HoraCheckOut is { } co) sb.AppendLine($"🕚 Check-out: {co}");
        var dir = string.Join(", ", new[] { h.Direccion?.Linea1, h.Direccion?.Ciudad, h.Direccion?.Provincia }.Where(x => !string.IsNullOrWhiteSpace(x) && x != "—"));
        if (dir.Length > 0) sb.AppendLine($"📍 {dir}");
        if (!string.IsNullOrWhiteSpace(h.Telefono)) sb.AppendLine($"📞 {h.Telefono}");
        if (!string.IsNullOrWhiteSpace(h.Correo)) sb.AppendLine($"📧 {h.Correo}");
        if (h.Amenidades is { Count: > 0 }) sb.AppendLine($"\n✨ {string.Join(" · ", h.Amenidades.Take(10))}");
        return sb.ToString().TrimEnd();
    }

    private async Task<string> MonedaAsync(CancellationToken ct)
    {
        try
        {
            var h = await cloudbeds.ObtenerHotelAsync(ct);
            return h.Moneda?.Simbolo ?? (h.Moneda?.Codigo is { } cod ? cod + " " : "");
        }
        catch (CloudbedsException)
        {
            return "";
        }
    }

    private static DateOnly Hoy() => DateOnly.FromDateTime(DateTime.Today);

    private static string Fecha(DateOnly d) => d.ToString("ddd d 'de' MMMM", Cr);

    private static string Personas(Conversacion c) =>
        $"{c.Adultos} adulto{(c.Adultos == 1 ? "" : "s")}" + (c.Ninos > 0 ? $" y {c.Ninos} niño{(c.Ninos == 1 ? "" : "s")}" : "");

    private static string Capitalizar(string s) =>
        string.Join(' ', s.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Length == 1 ? p.ToUpperInvariant() : char.ToUpperInvariant(p[0]) + p[1..].ToLowerInvariant()));

    /// <summary>Código de país ISO a partir del prefijo del teléfono (los más comunes para el hotel).</summary>
    private static string PaisPorTelefono(string telefono) => telefono switch
    {
        var t when t.StartsWith("506") => "CR",
        var t when t.StartsWith("1") => "US",
        var t when t.StartsWith("52") => "MX",
        var t when t.StartsWith("34") => "ES",
        var t when t.StartsWith("507") => "PA",
        var t when t.StartsWith("505") => "NI",
        var t when t.StartsWith("57") => "CO",
        var t when t.StartsWith("49") => "DE",
        var t when t.StartsWith("33") => "FR",
        var t when t.StartsWith("44") => "GB",
        _ => "CR",
    };
}
