using System.Text.Json;

// Host settings for the Combat Sim (combatsim.json). Created when missing, never replaced by an update
// (server\defaults\ via Build launcher release.ps1). The wave lists live here, not in C#.

static class CombatSimSettings
{
    public const string FileName = "combatsim.json";

    private static readonly JsonSerializerOptions ReadOptions = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static readonly object gate = new object();
    private static DateTime readAt = DateTime.MinValue;
    private static DateTime nextCheck = DateTime.MinValue;
    private static FileBody current = new FileBody();
    private static Action<string, string> log = (_, _) => { };

    public sealed class UnitLine
    {
        public string Role { get; set; } = "";
        public string Template { get; set; } = "";
        public int Count { get; set; } = 1;
        public bool Boss { get; set; }
    }

    public sealed class WaveDef
    {
        public string Name { get; set; } = "";
        public string DamageBuff { get; set; } = "";
        public List<UnitLine> Units { get; set; } = new List<UnitLine>();
    }

    public sealed class VariantRule
    {
        public string Style { get; set; } = "waves";
        public string List { get; set; } = "standard";
    }

    public sealed class RewardRule
    {
        public int Gold { get; set; }
        public string Ingredient { get; set; } = "";
        public int IngredientAmount { get; set; }
        public int PeriodGold { get; set; }
        public int PeriodIngredient { get; set; }
        public string Trail { get; set; } = "";
    }

    private sealed class FileBody
    {
        public Dictionary<string, List<WaveDef>> Lists { get; set; } = new Dictionary<string, List<WaveDef>>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, VariantRule> Variants { get; set; } = new Dictionary<string, VariantRule>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, RewardRule> Rewards { get; set; } = new Dictionary<string, RewardRule>(StringComparer.OrdinalIgnoreCase);
    }

    public static string FilePath => Path.Combine(Directory.GetCurrentDirectory(), FileName);

    public static void Start(Action<string, string> logTo)
    {
        log = logTo;
        if (!File.Exists(FilePath))
        {
            try
            {
                File.WriteAllText(FilePath, DefaultFileText);
                log("COMBATSIM", FilePath + " created with the default waves and rewards");
            }
            catch (Exception e)
            {
                log("COMBATSIM", "could not create " + FilePath + ": " + e.Message);
            }
        }
        Reload(true);
    }

    public static bool Climb(string variantId)
    {
        Touch();
        return Style(variantId) == "climb";
    }

    public static bool Survival(string variantId)
    {
        Touch();
        return Style(variantId) == "survival";
    }

    public static IReadOnlyList<WaveDef> Waves(string variantId)
    {
        Touch();
        lock (gate)
        {
            string list = "standard";
            if (current.Variants.TryGetValue(variantId, out VariantRule? rule) && rule.List.Length > 0)
                list = rule.List;
            if (current.Lists.TryGetValue(list, out List<WaveDef>? waves) && waves.Count > 0)
                return waves;
            if (current.Lists.TryGetValue("standard", out List<WaveDef>? fallback))
                return fallback;
            return Array.Empty<WaveDef>();
        }
    }

    public static RewardRule RewardsFor(bool flock)
    {
        Touch();
        lock (gate)
        {
            string key = flock ? "flock" : "solo";
            if (current.Rewards.TryGetValue(key, out RewardRule? rule)) return rule;
            return new RewardRule();
        }
    }

    private static string Style(string variantId)
    {
        lock (gate)
        {
            if (current.Variants.TryGetValue(variantId, out VariantRule? rule) && rule.Style.Length > 0)
                return rule.Style.Trim().ToLowerInvariant();
            return "waves";
        }
    }

    private static void Touch()
    {
        if (DateTime.UtcNow < nextCheck) return;
        nextCheck = DateTime.UtcNow.AddSeconds(1);
        Reload(false);
    }

    private static void Reload(bool atStart)
    {
        lock (gate)
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                DateTime modified = File.GetLastWriteTimeUtc(FilePath);
                if (!atStart && modified == readAt) return;
                readAt = modified;
                FileBody? read = JsonSerializer.Deserialize<FileBody>(File.ReadAllText(FilePath), ReadOptions);
                if (read == null) return;
                read.Lists ??= new Dictionary<string, List<WaveDef>>(StringComparer.OrdinalIgnoreCase);
                read.Variants ??= new Dictionary<string, VariantRule>(StringComparer.OrdinalIgnoreCase);
                read.Rewards ??= new Dictionary<string, RewardRule>(StringComparer.OrdinalIgnoreCase);
                foreach (List<WaveDef> list in read.Lists.Values)
                {
                    foreach (WaveDef wave in list)
                    {
                        wave.Units ??= new List<UnitLine>();
                        wave.DamageBuff ??= "";
                        foreach (UnitLine unit in wave.Units)
                        {
                            if (unit.Count < 1) unit.Count = 1;
                            if (unit.Count > 20) unit.Count = 20;
                            unit.Template ??= "";
                            unit.Role ??= "";
                        }
                    }
                }
                current = read;
                if (atStart)
                {
                    int lists = read.Lists.Count;
                    int waves = read.Lists.Values.Sum(l => l.Count);
                    log("COMBATSIM", FileName + ": " + lists + " wave list(s), " + waves + " wave(s), " + read.Variants.Count + " variant(s)");
                }
            }
            catch (Exception e)
            {
                log("COMBATSIM", "error in " + FilePath + " (" + e.Message + "): keeping the previous waves");
            }
        }
    }

    // Server\combatsim.json, built into the server. Written only when the file is missing.
    private static string DefaultFileText => SteambirdsShared.DefaultFiles.Text("combatsim.json");
}
