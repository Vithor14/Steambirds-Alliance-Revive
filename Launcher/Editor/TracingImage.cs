using System.Text.Json;
using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.Editor;

// A picture drawn under the walls to trace over (View > Tracing image), such as the outline the Release Tools read from the
// radar of a video: where its middle is, how big and how strong. A view setting of the editor, kept per map file in
// map-editor-tracing.json of the launcher's data folder: it never reaches the map.
internal sealed class TracingImage
{
    public string File { get; set; } = "";
    public double U { get; set; }
    public double V { get; set; }
    public double UnitsPerPixel { get; set; } = 1;
    public int Opacity { get; set; } = 70;              // percent
    public bool Shown { get; set; } = true;

    private static string Store => Path.Combine(LauncherPaths.DataFolder, "map-editor-tracing.json");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public TracingImage Copy() => (TracingImage)MemberwiseClone();

    // The picture of a map or room file; null when it has none.
    public static TracingImage? Of(string map) => map.Length > 0 && ReadAll().TryGetValue(Key(map), out TracingImage? image) ? image : null;

    // Remembers the picture of a map file, or forgets it with null.
    public static void Keep(string map, TracingImage? image)
    {
        if (map.Length == 0) return;
        Dictionary<string, TracingImage> all = ReadAll();
        if (image == null) all.Remove(Key(map));
        else all[Key(map)] = image;
        try
        {
            Directory.CreateDirectory(LauncherPaths.DataFolder);
            TextFiles.WriteAtomic(Store, JsonSerializer.Serialize(all, Options), withBom: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Only where the picture was: the editor works on without it.
        }
    }

    private static string Key(string map) => Path.GetFullPath(map).ToLowerInvariant();

    private static Dictionary<string, TracingImage> ReadAll()
    {
        try
        {
            if (System.IO.File.Exists(Store))
                return JsonSerializer.Deserialize<Dictionary<string, TracingImage>>(System.IO.File.ReadAllText(Store), Options) ?? new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
        }
        return new();
    }
}

// What the Release Tools save beside an outline picture (the same name, .json): its scale, and its floor and walls written
// like a map's "floor.drawing" (one character per wall cell of 3 u, the first line at the top).
internal sealed record TracingOutline(double UnitsPerPixel, IReadOnlyList<string> Lines)
{
    public static TracingOutline? Beside(string picture)
    {
        try
        {
            string file = Path.ChangeExtension(picture, ".json");
            if (!System.IO.File.Exists(file) || JsonNode.Parse(System.IO.File.ReadAllText(file)) is not JsonObject root) return null;
            if ((string?)root["kind"] != "steambirds-outline" || root["lines"] is not JsonArray lines || root["unitsPerPixel"] is not JsonValue scale) return null;
            List<string> drawing = lines.Select(l => (string?)l ?? "").ToList();
            if (drawing.Count == 0 || drawing.Any(l => l.Length != drawing[0].Length)) return null;
            return new TracingOutline((double)scale, drawing);
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidOperationException or FormatException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
