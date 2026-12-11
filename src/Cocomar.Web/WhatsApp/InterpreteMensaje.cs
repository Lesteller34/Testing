using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Cocomar.Web.WhatsApp;

/// <summary>
/// Extrae fechas y cantidad de personas de un mensaje escrito por el cliente, por ejemplo:
/// "20/12 al 23/12, 2 adultos", "del 5 de enero al 8 de enero 2 personas y 1 niño", "mañana 3 noches".
/// </summary>
public static partial class InterpreteMensaje
{
    private static readonly Dictionary<string, int> Meses = new()
    {
        ["ene"] = 1, ["feb"] = 2, ["mar"] = 3, ["abr"] = 4, ["may"] = 5, ["jun"] = 6,
        ["jul"] = 7, ["ago"] = 8, ["set"] = 9, ["sep"] = 9, ["oct"] = 10, ["nov"] = 11, ["dic"] = 12,
    };

    /// <summary>Texto en minúsculas y sin tildes, para comparar con facilidad.</summary>
    public static string Normalizar(string texto)
    {
        var d = texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (var c in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Busca hasta dos fechas (llegada y salida). Si solo hay una y se indican noches, calcula la salida.</summary>
    public static (DateOnly? Llegada, DateOnly? Salida) Fechas(string mensaje, DateOnly hoy)
    {
        var t = Normalizar(mensaje);
        var fechas = new List<(int Pos, DateOnly Fecha)>();

        // dd/mm, dd-mm, dd.mm con año opcional
        foreach (Match m in FechaNumerica().Matches(t))
        {
            var dia = int.Parse(m.Groups["d"].Value);
            var mes = int.Parse(m.Groups["m"].Value);
            int? anio = m.Groups["a"].Success ? int.Parse(m.Groups["a"].Value) : null;
            if (anio is < 100) anio += 2000;
            if (Crear(dia, mes, anio, hoy) is { } f) fechas.Add((m.Index, f));
        }

        // "20 de diciembre", "20 dic", "5 enero 2027"
        foreach (Match m in FechaTexto().Matches(t))
        {
            if (!Meses.TryGetValue(m.Groups["m"].Value[..3], out var mes)) continue;
            var dia = int.Parse(m.Groups["d"].Value);
            int? anio = m.Groups["a"].Success ? int.Parse(m.Groups["a"].Value) : null;
            if (Crear(dia, mes, anio, hoy) is { } f) fechas.Add((m.Index, f));
        }

        // "hoy", "mañana", "pasado mañana"
        foreach (Match m in FechaRelativa().Matches(t))
        {
            var f = m.Value switch
            {
                "pasado manana" => hoy.AddDays(2),
                "manana" => hoy.AddDays(1),
                _ => hoy,
            };
            fechas.Add((m.Index, f));
        }

        // "del 20 al 23 de diciembre": el primer número toma el mes del segundo
        var rango = RangoMismoMes().Match(t);
        if (rango.Success && Meses.TryGetValue(rango.Groups["m"].Value[..3], out var mesRango))
        {
            int? anio = rango.Groups["a"].Success ? int.Parse(rango.Groups["a"].Value) : null;
            var ini = Crear(int.Parse(rango.Groups["d1"].Value), mesRango, anio, hoy);
            var fin = Crear(int.Parse(rango.Groups["d2"].Value), mesRango, anio, hoy);
            if (ini is not null && fin is not null) return Ordenar(ini.Value, fin.Value);
        }

        var ordenadas = fechas.OrderBy(x => x.Pos).Select(x => x.Fecha).Distinct().ToList();
        if (ordenadas.Count >= 2) return Ordenar(ordenadas[0], ordenadas[1]);

        if (ordenadas.Count == 1)
        {
            var noches = Noches().Match(t);
            if (noches.Success && int.TryParse(noches.Groups[1].Value, out var n) && n is > 0 and < 60)
                return (ordenadas[0], ordenadas[0].AddDays(n));
            return (ordenadas[0], null);
        }

        return (null, null);
    }

    /// <summary>"3 noches" → 3.</summary>
    public static int? CantidadNoches(string mensaje)
    {
        var m = Noches().Match(Normalizar(mensaje));
        return m.Success && int.TryParse(m.Groups[1].Value, out var n) && n is > 0 and < 60 ? n : null;
    }

    /// <summary>Cantidad de adultos y niños. "2 personas" cuenta como adultos.</summary>
    public static (int? Adultos, int? Ninos) Personas(string mensaje)
    {
        var t = Normalizar(mensaje);
        int? adultos = null, ninos = null;

        var a = Adultos().Match(t);
        if (a.Success) adultos = Numero(a.Groups["n"].Value);

        var n = Ninos().Match(t);
        if (n.Success) ninos = Numero(n.Groups["n"].Value);

        if (adultos is null)
        {
            var p = PersonasTotal().Match(t);
            if (!p.Success) p = Somos().Match(t);
            if (p.Success)
            {
                var total = Numero(p.Groups["n"].Value);
                if (total is not null) adultos = Math.Max(1, total.Value - (ninos ?? 0));
            }
        }

        if (adultos is null && t.Contains("pareja")) adultos = 2;
        if (adultos is null && (t.Contains("solo yo") || t.Contains("una persona"))) adultos = 1;

        return (adultos, ninos);
    }

    /// <summary>Un número suelto ("2", "dos"), para cuando el bot pregunta solo la cantidad.</summary>
    public static int? NumeroSuelto(string mensaje)
    {
        var t = Normalizar(mensaje).Trim(' ', '.', '!', '?');
        return Numero(t);
    }

    public static bool EsSi(string mensaje) =>
        Normalizar(mensaje).Trim(' ', '.', '!') is "si" or "s" or "ok" or "dale" or "confirmo" or "confirmar" or "de acuerdo" or "correcto" or "claro" or "listo" or "si, confirmo" or "1";

    public static bool EsNo(string mensaje) =>
        Normalizar(mensaje).Trim(' ', '.', '!') is "no" or "n" or "cancelar" or "2";

    private static int? Numero(string s) => s switch
    {
        "un" or "uno" or "una" => 1, "dos" => 2, "tres" => 3, "cuatro" => 4, "cinco" => 5,
        "seis" => 6, "siete" => 7, "ocho" => 8, "nueve" => 9, "diez" => 10,
        _ => int.TryParse(s, out var n) && n is >= 0 and <= 50 ? n : null,
    };

    private static DateOnly? Crear(int dia, int mes, int? anio, DateOnly hoy)
    {
        if (mes is < 1 or > 12 || dia is < 1 or > 31) return null;
        var a = anio ?? hoy.Year;
        if (dia > DateTime.DaysInMonth(a, mes)) return null;
        var f = new DateOnly(a, mes, dia);
        // Sin año: si la fecha ya pasó, se asume el próximo año.
        if (anio is null && f < hoy) f = f.AddYears(1);
        return f;
    }

    private static (DateOnly?, DateOnly?) Ordenar(DateOnly a, DateOnly b) => a <= b ? (a, b) : (b, a);

    private const string NumeroPalabra = @"(?<n>\d{1,2}|un|uno|una|dos|tres|cuatro|cinco|seis|siete|ocho|nueve|diez)";

    [GeneratedRegex(@"\b(?<d>\d{1,2})[/\-.](?<m>\d{1,2})(?:[/\-.](?<a>\d{2,4}))?\b")]
    private static partial Regex FechaNumerica();

    [GeneratedRegex(@"\b(?<d>\d{1,2})\s*(?:de\s+)?(?<m>ene\w*|feb\w*|mar\w*|abr\w*|may\w*|jun\w*|jul\w*|ago\w*|set\w*|sep\w*|oct\w*|nov\w*|dic\w*)(?:\s*(?:de|del)?\s*(?<a>20\d{2}))?")]
    private static partial Regex FechaTexto();

    [GeneratedRegex(@"\b(?:pasado manana|manana|hoy)\b")]
    private static partial Regex FechaRelativa();

    [GeneratedRegex(@"\b(?<d1>\d{1,2})\s*(?:al|a|-|hasta(?: el)?)\s*(?:el\s+)?(?<d2>\d{1,2})\s*(?:de\s+)?(?<m>ene\w*|feb\w*|mar\w*|abr\w*|may\w*|jun\w*|jul\w*|ago\w*|set\w*|sep\w*|oct\w*|nov\w*|dic\w*)(?:\s*(?:de|del)?\s*(?<a>20\d{2}))?")]
    private static partial Regex RangoMismoMes();

    [GeneratedRegex(@"(\d{1,2})\s*noches?")]
    private static partial Regex Noches();

    [GeneratedRegex(NumeroPalabra + @"\s*(?:adultos?|adts?|mayores)\b")]
    private static partial Regex Adultos();

    [GeneratedRegex(NumeroPalabra + @"\s*(?:ninos?|nenes?|menores|chicos?|hijos?|bebes?)\b")]
    private static partial Regex Ninos();

    [GeneratedRegex(@"\b(?:somos|seriamos|vamos)\s+" + NumeroPalabra + @"\b")]
    private static partial Regex Somos();

    [GeneratedRegex(NumeroPalabra + @"\s*(?:personas?|pax|huespedes?)\b")]
    private static partial Regex PersonasTotal();
}
