using System.Net;
using System.Text.RegularExpressions;

namespace Cocomar.Web.Utilidades;

public static partial class Texto
{
    /// <summary>Quita las etiquetas HTML (Cloudbeds guarda descripciones con HTML) y recorta el texto.</summary>
    public static string Resumen(string? html, int maximo = 160)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        var texto = WebUtility.HtmlDecode(Etiquetas().Replace(html, " "));
        texto = Espacios().Replace(texto, " ").Trim();
        return texto.Length <= maximo ? texto : texto[..maximo].TrimEnd() + "…";
    }

    [GeneratedRegex("<.*?>")] private static partial Regex Etiquetas();
    [GeneratedRegex(@"\s+")] private static partial Regex Espacios();
}
