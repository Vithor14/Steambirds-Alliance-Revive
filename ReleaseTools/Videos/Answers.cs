using System.Text.Json;

namespace SteambirdsReleaseTools.Videos;

// What an AI that is not Gemini answered about some frames: the JSON of Prompts.ReadSchema, written by hand in a file or
// sent as a message, read the same way whatever wrote it.
internal static class Answers
{
    // The object in a text that may have words or a ```json fence around it; null when there is none.
    public static JsonDocument? Json(string text)
    {
        // A model that thinks out loud writes that first: it is left out, braces and all.
        var thought = text.LastIndexOf("</think>", StringComparison.OrdinalIgnoreCase);
        if (thought >= 0) text = text[(thought + "</think>".Length)..];
        int from = text.IndexOf('{'), to = text.LastIndexOf('}');
        if (from < 0 || to <= from) return null;
        try { return JsonDocument.Parse(text[from..(to + 1)], new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }); }
        catch (JsonException) { return null; }
    }

    // The frames of an answer. "at" puts a time on the grid of the frames that were asked (null: not one of them). A frame
    // answered twice counts once. A name it gave the place counts when it is one of the game's.
    public static List<(RawFrame Frame, string Place)> Frames(JsonElement root, Func<double, double?> at, Places places,
        UnitCatalog units, Dictionary<int, Look> looks, string fallback)
    {
        var result = new List<(RawFrame, string)>();
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("frames", out var frames) || frames.ValueKind != JsonValueKind.Array) return result;
        var taken = new HashSet<double>();
        foreach (var frame in frames.EnumerateArray())
        {
            // "t_00065.jpg" is how the frames are named; some answer with that.
            var text = Reader.TextOf(frame, "time").Trim();
            if (text.StartsWith("t_", StringComparison.OrdinalIgnoreCase)) text = Path.GetFileNameWithoutExtension(text)[2..];
            var seconds = Prompts.Seconds(text);
            if (seconds < 0 || at(seconds) is not { } t || !taken.Add(t)) continue;
            var place = places.Match(Reader.TextOf(frame, "place"));
            var raw = new RawFrame { T = t, S = Reader.Scene(Reader.TextOf(frame, "scene")), Pl = place.Length > 0 ? place : null };
            var texts = Reader.LinesOf(frame, "texts");
            if (texts.Count > 0) raw.X = texts;
            if (frame.TryGetProperty("units", out var list) && list.ValueKind == JsonValueKind.Array)
                foreach (var unit in list.EnumerateArray())
                    if (unit.ValueKind == JsonValueKind.Object && Reader.UnitFrom(units, unit, looks, place.Length > 0 ? place : fallback) is { } entry) raw.U.Add(entry);
            result.Add((raw, place));
        }
        return result;
    }
}
