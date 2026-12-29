using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools;

// One value of a settings file, by its path ("enemies", "density"), read or changed in place: comments and layout stay.
internal static class JsoncEdit
{
    // The JSON text of the value as the file writes it; null when the file does not have it.
    public static string? Raw(string text, IReadOnlyList<string> path)
    {
        var property = Find(JsoncFile.ReadTopLevel(text), path[0]);
        if (property == null) return null;
        if (path.Count == 1) return property.RawValue;
        return property.Kind == JsoncKind.Object ? Raw(property.RawValue, path.Skip(1).ToList()) : null;
    }

    // The text with the value set (the key is added when its object lacks it); null when the object is not there.
    public static string? Set(string text, IReadOnlyList<string> path, string literal)
    {
        var properties = JsoncFile.ReadTopLevel(text);
        var property = Find(properties, path[0]);
        if (path.Count > 1)
        {
            if (property == null || property.Kind != JsoncKind.Object) return null;
            var inner = Set(property.RawValue, path.Skip(1).ToList(), literal);
            return inner == null ? null : text[..property.ValueStart] + inner + text[property.ValueEnd..];
        }
        return property != null
            ? text[..property.ValueStart] + literal + text[property.ValueEnd..]
            : Add(text, properties, path[0], literal);
    }

    // The text without the key (unchanged when it is not there).
    public static string Remove(string text, IReadOnlyList<string> path)
    {
        var properties = JsoncFile.ReadTopLevel(text);
        var property = Find(properties, path[0]);
        if (property == null) return text;
        if (path.Count > 1)
        {
            if (property.Kind != JsoncKind.Object) return text;
            return text[..property.ValueStart] + Remove(property.RawValue, path.Skip(1).ToList()) + text[property.ValueEnd..];
        }

        var key = text.LastIndexOf(JsoncFile.FormatString(property.Key), property.ValueStart, StringComparison.Ordinal);
        if (key < 0) return text;
        var lineStart = text.LastIndexOf('\n', key) + 1;
        var from = string.IsNullOrWhiteSpace(text[lineStart..key]) ? lineStart : key;
        var to = property.ValueEnd;
        while (to < text.Length && text[to] is ' ' or '\t') to++;
        var comma = to < text.Length && text[to] == ',';
        if (comma) to++;
        var end = text.IndexOf('\n', to);
        if (from == lineStart && end >= 0)
        {
            var rest = text[to..end].Trim();
            if (rest.Length == 0 || rest.StartsWith("//", StringComparison.Ordinal)) to = end + 1;
        }
        var result = text[..from] + text[to..];
        // the last key: the comma before it goes too
        var at = properties.IndexOf(property);
        if (!comma && at == properties.Count - 1 && at > 0)
        {
            var previous = properties[at - 1].ValueEnd;
            var i = previous;
            while (i < result.Length && char.IsWhiteSpace(result[i])) i++;
            if (i < result.Length && result[i] == ',') result = result.Remove(i, 1);
        }
        return result;
    }

    private static JsoncProperty? Find(List<JsoncProperty> properties, string key) =>
        properties.FirstOrDefault(p => p.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    private static string Add(string text, List<JsoncProperty> properties, string key, string literal)
    {
        var entry = JsoncFile.FormatString(key) + ": " + literal;
        var newline = text.Contains("\r\n") ? "\r\n" : "\n";
        if (properties.Count == 0)
        {
            var open = text.IndexOf('{');
            return text[..(open + 1)] + newline + "  " + entry + newline + text[(open + 1)..].TrimStart();
        }
        var last = properties[^1];
        var lineStart = text.LastIndexOf('\n', last.ValueStart) + 1;
        var indent = new string(text[lineStart..].TakeWhile(c => c is ' ' or '\t').ToArray());
        var at = last.ValueEnd;
        while (at < text.Length && text[at] is ' ' or '\t') at++;
        if (at >= text.Length || text[at] != ',') text = text.Insert(last.ValueEnd, ",");
        // the new key goes on its own line, after the rest of the last one (a comment)
        var end = text.IndexOf('\n', last.ValueEnd);
        var close = text.IndexOf('}', last.ValueEnd);
        if (end < 0 || (close >= 0 && close < end)) return text.Insert(last.ValueEnd + 1, " " + entry);
        if (text[end - 1] == '\r') end--;
        return text.Insert(end, newline + indent + entry);
    }
}
