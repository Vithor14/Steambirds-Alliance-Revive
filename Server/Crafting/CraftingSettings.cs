using System.Text.Json;
using System.Text.Json.Serialization;

// Host settings of the Workshop crafting (crafting.json, next to items.json). Created with the defaults on the first start and
// read again when it changes, also while the server runs.
public sealed class CraftingSettings
{
    // false: the Workshop shows no recipe (reforge and supercharge stay, they follow items.json "reforgeEnabled").
    public bool CraftingEnabled { get; set; } = true;

    // Recipe ids the Workshop leaves out (ids of Quests/quests_crafting, for example "NEW_fusion_laser_8").
    public List<string> DisabledRecipes { get; set; } = new List<string>();

    // What a recipe makes, for the recipes whose name does not say it, or to change one. Recipe id -> output.
    public Dictionary<string, CraftOutput> Outputs { get; set; } = new Dictionary<string, CraftOutput>(StringComparer.Ordinal);

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? UnknownKeys { get; set; }
}

public static class CraftingSettingsFile
{
    public const string FileName = "crafting.json";

    private static readonly JsonSerializerOptions ReadOptions = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private static CraftingSettings current = new CraftingSettings();
    private static DateTime readAt = DateTime.MinValue;
    private static DateTime nextCheck = DateTime.MinValue;
    private static Action<string, string> log = (_, _) => { };
    private static readonly object gate = new object();

    public static string FilePath => Path.Combine(Directory.GetCurrentDirectory(), FileName);

    // Time of the file that was read (changes when the host saves it).
    public static DateTime ReadAt
    {
        get { lock (gate) return readAt; }
    }

    public static CraftingSettings Current
    {
        get
        {
            lock (gate)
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

    public static void Start(Action<string, string> log)
    {
        lock (gate)
        {
            CraftingSettingsFile.log = log;
            if (!File.Exists(FilePath))
            {
                try
                {
                    File.WriteAllText(FilePath, DefaultFileText);
                    log("CRAFT", FilePath + " created with the default values (edit and save: the server reloads it by itself)");
                }
                catch (Exception e)
                {
                    log("CRAFT", "could not create " + FilePath + ": " + e.Message);
                }
            }
            ReloadIfChanged();
        }
    }

    private static void ReloadIfChanged()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            DateTime modified = File.GetLastWriteTimeUtc(FilePath);
            if (modified == readAt) return;
            readAt = modified;

            CraftingSettings? read = JsonSerializer.Deserialize<CraftingSettings>(File.ReadAllText(FilePath), ReadOptions);
            if (read == null) return;
            read.DisabledRecipes ??= new List<string>();
            read.Outputs = new Dictionary<string, CraftOutput>(read.Outputs ?? new Dictionary<string, CraftOutput>(), StringComparer.Ordinal);
            current = read;
            log("CRAFT", FilePath + " read: crafting " + (read.CraftingEnabled ? "on" : "off") + ", " + read.DisabledRecipes.Count +
                " recipe(s) turned off, " + read.Outputs.Count + " output(s) listed");
            if (read.UnknownKeys != null && read.UnknownKeys.Count > 0)
                log("CRAFT", "key(s) this version does not use in " + FileName + ": " + string.Join(", ", read.UnknownKeys.Keys));
        }
        catch (Exception e)
        {
            log("CRAFT", "error in " + FilePath + " (" + e.Message + "): keeping the previous configuration");
        }
    }

    private static string DefaultFileText => SteambirdsShared.DefaultFiles.Text("crafting.json");
}
