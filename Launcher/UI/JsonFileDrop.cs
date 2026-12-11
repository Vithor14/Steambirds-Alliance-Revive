using System.Text.Json;
using System.Text.Json.Nodes;
using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;
using SteambirdsLauncher.EnemyAi;
using SteambirdsProcedural;

namespace SteambirdsLauncher.UI;

internal enum DroppedJsonKind { Map, Room, Ai, Formation }

// One .json the user dropped on the launcher window, after it was read and recognized.
internal sealed class DroppedJson
{
    public DroppedJson(DroppedJsonKind kind, string path, string text)
    {
        Kind = kind;
        Path = path;
        Text = text;
    }

    public DroppedJsonKind Kind { get; }
    public string Path { get; }
    public string Text { get; }
}

// What a dropped .json is. A file that is not valid JSON, or that is not a map, a room, a formation or an AI, throws
// (FormatException, JsonException, IOException) with a message for the user. Recognition is by the shape of the file,
// not by the folder it came from:
//   map        "format": "steambirds-map"
//   room       "format": "steambirds-room", and the path is procedural_dungeons\<dungeon>\<type>\<id>.json
//   AI         a brain ("states"), a behavior ("move" / "fire" / "contact") or a package (kind "steambirds-ai-package")
//   formation  "leader" object and "members" array
internal static class JsonFileDrop
{
    public static DroppedJson Read(string path)
    {
        string full = Path.GetFullPath(path);
        string text = TextFiles.ReadShared(full);
        JsonObject root = ParseObject(text);
        DroppedJsonKind? kind = Classify(root);
        if (kind == null) throw new FormatException(L.T("This is not a map, a room, a formation or an AI file."));
        if (kind == DroppedJsonKind.Map) MapDocument.Parse(text);
        else if (kind == DroppedJsonKind.Room) CheckRoom(full);
        else if (kind == DroppedJsonKind.Ai) AiPackage.Read(text, Path.GetFileNameWithoutExtension(full));
        else ParseFormation(text);
        return new DroppedJson(kind.Value, full, text);
    }

    // True when path is a file inside folder (a folder that does not exist holds nothing).
    public static bool IsInside(string folder, string path)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return false;
        string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    // procedural_dungeons\<dungeon>\<type>\<file>.json anywhere in the path. False when the type folder is not a room type.
    public static bool TryRoomPlace(string path, out string dungeon, out RoomType type, out string id)
    {
        dungeon = "";
        type = RoomType.Common;
        id = "";
        string full = Path.GetFullPath(path);
        string marker = Path.DirectorySeparatorChar + "procedural_dungeons" + Path.DirectorySeparatorChar;
        int at = full.LastIndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (at < 0) return false;
        string[] parts = full.Substring(at + marker.Length).Split(Path.DirectorySeparatorChar);
        if (parts.Length != 3 || parts[0].Length == 0 || parts[0] == "." || parts[0] == "..") return false;
        if (!ProceduralRules.TryParseType(parts[1], out type)) return false;
        id = Path.GetFileNameWithoutExtension(parts[2]);
        if (id.Length == 0) return false;
        dungeon = parts[0];
        return true;
    }

    // The folder inside brains\ ("world", "dungeons/bomb", "generic", "" when the file sits directly in brains\).
    // Null when the path has no brains\ folder, or the folder is not one the editor allows.
    public static string? BrainOrigin(string path)
    {
        string full = Path.GetFullPath(path);
        string marker = Path.DirectorySeparatorChar + "brains" + Path.DirectorySeparatorChar;
        int at = full.LastIndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (at < 0) return null;
        string? dir = Path.GetDirectoryName(full.Substring(at + marker.Length));
        if (string.IsNullOrEmpty(dir)) return "";
        return AiStore.NormalizeOrigin(dir.Replace(Path.DirectorySeparatorChar, '/'));
    }

    private static JsonObject ParseObject(string text)
    {
        JsonNode? node;
        try
        {
            node = JsonNode.Parse(text, null, JsoncFile.ParseOptions);
        }
        catch (JsonException e)
        {
            throw new FormatException(L.T("This is not valid JSON:") + "\n" + e.Message);
        }
        if (node is not JsonObject root) throw new FormatException(L.T("The file is not a JSON object."));
        return root;
    }

    private static DroppedJsonKind? Classify(JsonObject root)
    {
        string format = Text(root, "format");
        if (format.Equals(MapDocument.FormatName, StringComparison.OrdinalIgnoreCase)) return DroppedJsonKind.Map;
        if (format.Equals(ProceduralRules.RoomFormat, StringComparison.OrdinalIgnoreCase)) return DroppedJsonKind.Room;
        if (Text(root, "kind").Equals(AiCatalog.PackageKind, StringComparison.Ordinal)) return DroppedJsonKind.Ai;
        if (root["states"] is JsonArray) return DroppedJsonKind.Ai;
        if (root["move"] is JsonObject || root["fire"] is JsonObject || root["contact"] is JsonObject) return DroppedJsonKind.Ai;
        if (root["leader"] is JsonObject && root["members"] is JsonArray) return DroppedJsonKind.Formation;
        return null;
    }

    private static void CheckRoom(string path)
    {
        if (!TryRoomPlace(path, out string dungeon, out _, out _))
            throw new FormatException(L.T("This is a room file. It has to sit in procedural_dungeons\\<dungeon>\\<room type>\\ (start, common, loot, miniboss, boss or trophy) so Save can put it in the right folder."));
        if (!File.Exists(DungeonSettingsFile.AssetsPath(dungeon)))
            throw new FileNotFoundException(L.F("There is no {0} in procedural_dungeons\\{1}.", DungeonSettingsFile.AssetsFileName, dungeon));
    }

    private static void ParseFormation(string text)
    {
        try
        {
            if (JsonSerializer.Deserialize<FormationFile>(text, AiJson.Options) == null)
                throw new FormatException(L.T("The file is not a JSON object."));
        }
        catch (JsonException e)
        {
            throw new FormatException(e.Message);
        }
    }

    private static string Text(JsonObject obj, string key)
    {
        return obj[key] is JsonValue value && value.TryGetValue(out string? text) ? (text ?? "").Trim() : "";
    }
}
