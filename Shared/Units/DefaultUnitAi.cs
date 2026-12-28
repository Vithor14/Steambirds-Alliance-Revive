using System.Text.Json;

namespace SteambirdsShared;

// The AI a unit runs when nothing more specific names one: Settings > Units writes the page default in
// unit-origins.json ("options"."defaultAi") and a per-unit AI on the unit ("units".<name>."ai").
// Dungeons, summons, the Combat Sim and the last fallback of the open world use For(unit).
// A map type, a biome row, a formation or an AI made for the unit still wins. Missing or unreadable = generic_chase.
public static class DefaultUnitAi
{
    public const string BuiltIn = "generic_chase";
    public const string FileName = "unit-origins.json";

    private static readonly object Gate = new object();
    private static readonly JsonDocumentOptions ReadOptions = new JsonDocumentOptions
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static string folder = "";
    private static string current = BuiltIn;
    private static Dictionary<string, string> byUnit = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private static DateTime readAt = DateTime.MinValue;
    private static DateTime nextCheck = DateTime.MinValue;

    // The server folder that holds unit-origins.json. Called at startup; without it the built-in AI is used.
    public static void UseFolder(string serverFolder)
    {
        lock (Gate)
        {
            folder = serverFolder ?? "";
            nextCheck = DateTime.MinValue;
        }
    }

    public static string Current
    {
        get
        {
            lock (Gate)
            {
                if (DateTime.UtcNow >= nextCheck)
                {
                    nextCheck = DateTime.UtcNow.AddSeconds(1);
                    ReloadIfChanged();
                }
                return current;
            }
        }
    }

    // The AI of one unit: the one picked on its row in Settings > Units, else the page default.
    public static string For(string? unit)
    {
        string fallback = Current;
        if (string.IsNullOrWhiteSpace(unit)) return fallback;
        lock (Gate)
        {
            return byUnit.TryGetValue(unit.Trim(), out string? id) && id.Length > 0 ? id : fallback;
        }
    }

    // The AI picked on the unit's row in Settings > Units, "" when it follows the page default.
    public static string Picked(string? unit)
    {
        _ = Current; // reads the file again when it changed
        if (string.IsNullOrWhiteSpace(unit)) return "";
        lock (Gate)
        {
            return byUnit.TryGetValue(unit.Trim(), out string? id) ? id : "";
        }
    }

    // True when "ai" is empty or is the default AI now in force (the open world stores no AI in that case).
    public static bool IsDefault(string? ai) =>
        string.IsNullOrWhiteSpace(ai) || ai.Trim().Equals(Current, StringComparison.OrdinalIgnoreCase);

    private static void ReloadIfChanged()
    {
        string path = folder.Length == 0 ? "" : Path.Combine(folder, FileName);
        DateTime stamp = DateTime.MinValue;
        try
        {
            if (path.Length > 0 && File.Exists(path)) stamp = File.GetLastWriteTimeUtc(path);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            return;
        }
        if (stamp == readAt && current.Length > 0) return;
        readAt = stamp;
        (current, byUnit) = Read(path);
    }

    private static (string DefaultAi, Dictionary<string, string> ByUnit) Read(string path)
    {
        var units = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (path.Length == 0 || !File.Exists(path)) return (BuiltIn, units);
        try
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path), ReadOptions);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return (BuiltIn, units);
            string fallback = BuiltIn;
            if (doc.RootElement.TryGetProperty("options", out JsonElement options) && options.ValueKind == JsonValueKind.Object
                && options.TryGetProperty("defaultAi", out JsonElement value) && value.ValueKind == JsonValueKind.String)
            {
                string id = (value.GetString() ?? "").Trim();
                if (id.Length > 0) fallback = id;
            }
            if (doc.RootElement.TryGetProperty("units", out JsonElement list) && list.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty unit in list.EnumerateObject())
                {
                    if (unit.Value.ValueKind != JsonValueKind.Object) continue;
                    if (!unit.Value.TryGetProperty("ai", out JsonElement ai) || ai.ValueKind != JsonValueKind.String) continue;
                    string id = (ai.GetString() ?? "").Trim();
                    if (id.Length > 0) units[unit.Name] = id;
                }
            }
            return (fallback, units);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
        {
            return (BuiltIn, units);
        }
    }
}
