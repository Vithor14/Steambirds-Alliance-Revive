using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace SteambirdsReleaseTools;

// One setting's value as JSON text: compared by what it means ("1.0" is "1", comments and spacing do not count) and
// written back in the file's own style.
internal static class SettingValue
{
    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Canonical(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                return "{" + string.Join(",", element.EnumerateObject().Select(p => JsonSerializer.Serialize(p.Name, Plain) + ":" + Canonical(p.Value))) + "}";
            case JsonValueKind.Array:
                return "[" + string.Join(",", element.EnumerateArray().Select(Canonical)) + "]";
            case JsonValueKind.Number:
                // dividing by 1.000… drops the trailing zeros of a decimal
                return element.TryGetDecimal(out var number)
                    ? (number / 1.0000000000000000000000000000m).ToString(CultureInfo.InvariantCulture)
                    : element.GetRawText();
            case JsonValueKind.String:
                return JsonSerializer.Serialize(element.GetString(), Plain);
            default:
                return element.GetRawText();
        }
    }

    // null when the text is missing or is not one JSON value
    public static string? Canonical(string? raw)
    {
        if (raw == null) return null;
        using var document = Jsonc.Parse(raw);
        return document == null ? null : Canonical(document.RootElement);
    }

    public static bool Same(string? a, string? b) => Canonical(a) == Canonical(b);

    // A number that replaces one written with a decimal point keeps one.
    public static string Styled(string literal, string? current)
    {
        if (current == null || !current.Contains('.') || literal.Contains('.') || literal.Contains('e')) return literal;
        return decimal.TryParse(literal, NumberStyles.Number, CultureInfo.InvariantCulture, out _) && !current.TrimStart().StartsWith('"')
            ? literal + ".0"
            : literal;
    }
}
