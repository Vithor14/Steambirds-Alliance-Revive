using System.Text.Json;
using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.Editor;

// The guide lines the user draws over one map: straight lines at a u (across the whole height) or at a v (across the
// whole width). They are only an aid of the editor: kept in map-editor-guides.json of the data folder under the name of
// the map (or of the room), never in the map file. A map that was never saved keeps them until the editor closes.
internal sealed class MapGuides
{
    public List<double> U { get; } = new List<double>();   // vertical lines
    public List<double> V { get; } = new List<double>();   // horizontal lines

    public int Count => U.Count + V.Count;

    public List<double> Lines(bool vertical) => vertical ? U : V;

    private static string FilePath => Path.Combine(LauncherPaths.DataFolder, "map-editor-guides.json");

    // The name the guides of a document are kept under; null while it has no file.
    public static string? KeyOf(MapDocument document)
    {
        if (document.Room != null)
        {
            return document.Room.Path == null ? null : "room/" + document.Room.Dungeon + "/" + document.Room.Id;
        }
        return document.FilePath == null ? null : "map/" + Path.GetFileNameWithoutExtension(document.FilePath).ToLowerInvariant();
    }

    public static MapGuides Load(string? key)
    {
        var guides = new MapGuides();
        if (key == null) return guides;
        try
        {
            if (ReadAll()?[key] is not JsonObject entry) return guides;
            Read(entry["u"] as JsonArray, guides.U);
            Read(entry["v"] as JsonArray, guides.V);
        }
        catch (Exception)
        {
            return new MapGuides();
        }
        return guides;
    }

    public void Save(string? key)
    {
        if (key == null) return;
        try
        {
            JsonObject all = ReadAll() ?? new JsonObject();
            if (Count == 0) all.Remove(key);
            else all[key] = new JsonObject { ["u"] = Write(U), ["v"] = Write(V) };
            TextFiles.WriteAtomic(FilePath, all.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), withBom: false);
        }
        catch (Exception)
        {
            // Guides are a convenience: they stay on screen, they are only not remembered.
        }
    }

    private static JsonObject? ReadAll()
    {
        try
        {
            return File.Exists(FilePath) ? JsonNode.Parse(File.ReadAllText(FilePath)) as JsonObject : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void Read(JsonArray? from, List<double> to)
    {
        if (from == null) return;
        foreach (JsonNode? node in from)
        {
            if (node is JsonValue value && value.TryGetValue(out double number)) to.Add(number);
        }
    }

    private static JsonArray Write(List<double> values)
    {
        var array = new JsonArray();
        // Added as plain JSON values: the generic Add makes a value that this serializer setting cannot write.
        foreach (double value in values) array.Add((JsonNode?)JsonValue.Create(Json.Round(value)));
        return array;
    }
}
