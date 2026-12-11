using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cocomar.Web.Cloudbeds;

/// <summary>
/// La API de Cloudbeds no siempre respeta los tipos: a veces envía números como texto ("2"),
/// texto como número o booleanos como "1"/"0". Estos convertidores aceptan cualquiera de esas formas.
/// </summary>
public static class OpcionesJsonCloudbeds
{
    public static JsonSerializerOptions Crear()
    {
        var o = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
        };
        o.Converters.Add(new TextoFlexible());
        o.Converters.Add(new BoolFlexible());
        return o;
    }
}

/// <summary>Lee un string aunque venga como número o booleano.</summary>
public class TextoFlexible : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString(),
            JsonTokenType.Number => reader.TryGetInt64(out var l) ? l.ToString() : reader.GetDecimal().ToString(System.Globalization.CultureInfo.InvariantCulture),
            JsonTokenType.True => "true",
            JsonTokenType.False => "false",
            JsonTokenType.Null => null,
            _ => SaltarYDevolverNull(ref reader),
        };

    private static string? SaltarYDevolverNull(ref Utf8JsonReader reader)
    {
        reader.Skip();
        return null;
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) => writer.WriteStringValue(value);
}

/// <summary>Lee un bool aunque venga como "1"/"0", "true"/"false" o número.</summary>
public class BoolFlexible : JsonConverter<bool>
{
    public override bool Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.True => true,
            JsonTokenType.False => false,
            JsonTokenType.Number => reader.GetDecimal() != 0,
            JsonTokenType.String => reader.GetString() is "1" or "true" or "True",
            _ => false,
        };

    public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options) => writer.WriteBooleanValue(value);
}
