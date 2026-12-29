using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools;

// The content files are JSON with comments and trailing commas. Comparing two of them key by key, and adding to a settings
// file of the testing copy the keys it lacks without touching the values the person set there.
internal static class Jsonc
{
    public static JsonDocument? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try { return JsonDocument.Parse(text.TrimStart('\uFEFF'), JsoncFile.ParseOptions); }
        catch (JsonException) { return null; }
    }

    // "a.b[Chase].c" -> the value as JSON text. Items of a list of objects are told apart by "id" or "name" when all have one.
    public static Dictionary<string, string> Flatten(JsonElement element)
    {
        var flat = new Dictionary<string, string>(StringComparer.Ordinal);
        Flatten(element, "", flat);
        return flat;
    }

    private static void Flatten(JsonElement element, string path, Dictionary<string, string> into)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                bool any = false;
                foreach (var property in element.EnumerateObject())
                {
                    any = true;
                    Flatten(property.Value, path.Length == 0 ? property.Name : path + "." + property.Name, into);
                }
                if (!any && path.Length > 0) into[path] = "{}";
                break;
            case JsonValueKind.Array:
                var items = element.EnumerateArray().ToList();
                if (items.Count == 0 || items.All(i => i.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array)))
                {
                    into[path] = "[" + string.Join(", ", items.Select(i => i.GetRawText())) + "]";
                    break;
                }
                var ids = items.Select(IdOf).ToList();
                bool named = ids.All(i => i != null) && ids.Distinct(StringComparer.Ordinal).Count() == ids.Count;
                for (int i = 0; i < items.Count; i++) Flatten(items[i], path + "[" + (named ? ids[i] : i.ToString()) + "]", into);
                break;
            default:
                into[path] = element.GetRawText();
                break;
        }
    }

    private static string? IdOf(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object) return null;
        foreach (var name in new[] { "id", "name" })
            if (item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String) return value.GetString();
        return null;
    }

    // The keys that differ, in the order of "after" then what only "before" has. A side that lacks the key has null.
    public static List<(string Key, string? Before, string? After)> Compare(JsonElement before, JsonElement after)
    {
        var a = Flatten(before);
        var b = Flatten(after);
        var rows = new List<(string, string?, string?)>();
        foreach (var (key, value) in b)
            if (!a.TryGetValue(key, out var old)) rows.Add((key, null, value));
            else if (old != value) rows.Add((key, old, value));
        foreach (var (key, value) in a)
            if (!b.ContainsKey(key)) rows.Add((key, value, null));
        return rows;
    }

    // The testing copy's text plus the keys (with their comments) that only the project's file has, objects inside objects
    // too. Lists are left alone. Null when there is nothing to add, or when either file cannot be read that way.
    public static (string Text, List<string> Added)? AddMissingKeys(string test, string project)
    {
        var added = new List<string>();
        try
        {
            var newline = test.Contains("\r\n") ? "\r\n" : "\n";
            var source = project.TrimStart('\uFEFF').Replace("\r\n", "\n");
            var target = test.TrimStart('\uFEFF').Replace("\r\n", "\n");
            var head = target.IndexOf('{');
            var sourceHead = source.IndexOf('{');
            if (head < 0 || sourceHead < 0) return null;
            var body = Merge(target.Substring(head), source.Substring(sourceHead), "", added);
            if (added.Count == 0) return null;
            var text = target.Substring(0, head) + body;
            using (var check = Parse(text))
                if (check == null) return null;
            return (text.Replace("\n", newline), added);
        }
        catch (FormatException) { return null; }
    }

    // target and source are the text of one object, from its { on.
    private static string Merge(string target, string source, string prefix, List<string> added)
    {
        var from = JsoncFile.ReadTopLevel(source);
        for (int i = 0; i < from.Count; i++)
        {
            var property = from[i];
            var into = JsoncFile.ReadTopLevel(target);
            var there = into.FirstOrDefault(p => p.Key == property.Key);
            if (there != null)
            {
                if (property.Kind != JsoncKind.Object || there.Kind != JsoncKind.Object) continue;
                var merged = Merge(there.RawValue, property.RawValue, prefix + property.Key + ".", added);
                target = target.Substring(0, there.ValueStart) + merged + target.Substring(there.ValueEnd);
                continue;
            }

            // The new key with the comment lines above it, as the project has them.
            int start = i == 0 ? 1 : Tail(source, from[i - 1].ValueEnd);
            var block = source.Substring(start, property.ValueEnd - start);

            // After the closest earlier key of the project that the testing copy has too.
            JsoncProperty? previous = null;
            for (int j = i - 1; j >= 0 && previous == null; j--) previous = into.FirstOrDefault(p => p.Key == from[j].Key);

            if (previous == null)
                target = target.Insert(1, block + (into.Count > 0 ? "," : ""));
            else
            {
                bool last = previous.ValueEnd == into[^1].ValueEnd;
                int at = Tail(target, previous.ValueEnd);
                if (last)
                {
                    if (!HasComma(target, previous.ValueEnd))
                    {
                        target = target.Insert(previous.ValueEnd, ",");
                        at++;
                    }
                    target = target.Insert(at, block);
                }
                else target = target.Insert(at, block + ",");
            }
            added.Add(prefix + property.Key);
        }
        return target;
    }

    private static bool HasComma(string text, int at)
    {
        while (at < text.Length && text[at] is ' ' or '\t' or '\r') at++;
        return at < text.Length && text[at] == ',';
    }

    // Past the comma and the // comment that follow a value on its line.
    private static int Tail(string text, int at)
    {
        while (at < text.Length && text[at] is ' ' or '\t') at++;
        if (at < text.Length && text[at] == ',') at++;
        int i = at;
        while (i < text.Length && text[i] is ' ' or '\t') i++;
        if (i + 1 < text.Length && text[i] == '/' && text[i + 1] == '/')
        {
            int end = text.IndexOf('\n', i);
            return end < 0 ? text.Length : end;
        }
        return at;
    }
}
