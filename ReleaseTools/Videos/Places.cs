using System.Text.Json;
using System.Text.RegularExpressions;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos;

// A place a video can show: an open world zone (z:beach), a dungeon (d:temple), the event bosses (z:events) or Rebel City (nexus).
// Territory, walls and decor say how its ground is drawn (the game's "territoryTiles" and its ground pieces).
internal sealed record Place(string Key, string Name, string Color, string Kind, string Territory, double Walls, string Decor);

internal sealed class Places
{
    // key, name when no project file says it, color, territory, wall share, decor pieces
    private static readonly (string Key, string Name, string Color, string Territory, double Walls, string Decor)[] Known =
    [
        ("z:beach", "City Ruins", "#a58159", "beach", .10, "^(beach_bunker|ruins_.*(decor|building)|beach_rocks)"),
        ("z:lowlands", "Mecha Hunting Grounds", "#b8ab46", "lowlands", .16, "^lowlands_(lodge|forest)"),
        ("z:lowlands2", "Local Guard Post", "#bd834a", "lowlands2", .10, "^lowlands2_decor"),
        ("z:lowlands3", "Poison Farms", "#c05f3e", "lowlands3", .14, "^lowlands3_factory"),
        ("z:midlands", "Dog Base", "#ad8664", "midlands", .13, "^midlands_decor"),
        ("z:midlands2", "Graveyard", "#be7853", "midlands2", .14, "^midlands2_(statue|temple)"),
        ("z:midlands3", "Fishing Zone", "#6eb1a2", "midlands3", .05, "^midlands3_(lake|rig)"),
        ("z:highlands", "Robot Factory", "#7d59a5", "highlands", .12, "^highlands_(decor|factory)"),
        ("z:highlands2", "Hospital Area", "#b65748", "highlands2", .14, "^highlands2_decor"),
        ("z:highlands3", "Egyptian Dig", "#c7934b", "highlands3", .10, "^highlands3_(dig|obelisk)"),
        ("z:mountains", "Noble Estates", "#a75d69", "mountains", .10, ""),
        ("z:highmountains", "Imperial Palace", "#a55981", "highmountains", .12, "^highmountains_decor"),
        ("d:grind", "Home for Special Children", "#bdce30", "dungeongrind", .26, ""),
        ("d:eye", "Crypt of Cathulhu", "#55ba96", "dungeoneye", .30, ""),
        ("d:temple", "Temple of Bast", "#b7474b", "dungeontemple", .30, ""),
        ("d:fire", "Reeducation Camp", "#ce6e30", "dungeonfire", .22, ""),
        ("d:ice", "Frozen Owl Monastery", "#3bb0d1", "dungeonice", .24, ""),
        ("d:arena2", "The Elder Arena", "#b1856f", "dungeonarena2", .18, "^dungeonarena2_decor"),
        ("d:space", "Super Secret Base", "#538fb4", "dungeonspace", .24, ""),
        ("d:thief", "The Vaults", "#d09440", "dungeonthief", .24, ""),
        ("d:rescue", "The Dig", "#a5a259", "dungeonrescue", .26, ""),
        ("d:military", "Apex Military Academy", "#548fb5", "dungeonspace", .24, ""),
        ("d:arena", "The Arena", "#a77e5b", "dungeonarena", .18, "^dungeonarena_decor"),
        ("d:bomb", "Bomb Factory", "#a55982", "dungeonbomb", .20, ""),
        ("d:snake", "Venom Compound", "#bb4843", "dungeonsnake", .22, ""),
        ("d:sneezy", "Iron Lair", "#a459a5", "industrialboss", .18, ""),
        ("d:obstacle", "Laser Playground", "#9e35c9", "dungeonobstacle", .22, ""),
        ("d:orbitroid", "The Urchin's Sea", "#5e8ea8", "dungeonorbitroid", .10, "^crawlerboss_(decor|rocks)"),
        ("d:3brothers", "The Three Brothers", "#b74763", "finalboss2_dungeon", .20, ""),
        ("d:finalboss", "The Great Leader's Command Center", "#b24c90", "finalboss_dungeon", .20, ""),
        ("d:finalboss2", "The Great Leader's Inner Sanctum", "#b24c90", "finalboss2_dungeon", .20, ""),
        ("d:forward_base", "Forward Base", "#7f9c5b", "tut03", .22, ""),
        ("d:catipede_nest", "Catipede Nest", "#8a9a50", "tut03", .22, ""),
        ("d:tutorial", "Training Grounds", "#7b9a86", "dungeontutorial", .20, "^dungeontutorial_decor"),
        ("z:events", "Event bosses", "#a459a5", "sneezy", .18, ""),
        ("nexus", "Rebel City", "#8a7fa0", "beach", .10, ""),
    ];

    private readonly Dictionary<string, Place> _places = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _maps;
    private readonly List<(string Alias, string Key)> _aliases = [];

    public Places(AppPaths paths)
    {
        _maps = Path.Combine(paths.Project, "Server", "maps");
        foreach (var p in Known)
        {
            var kind = p.Key == "nexus" ? "nexus" : p.Key == "z:events" ? "event" : p.Key.StartsWith("z:", StringComparison.Ordinal) ? "zone" : "dungeon";
            _places[p.Key] = new Place(p.Key, p.Name, p.Color, kind, p.Territory, p.Walls, p.Decor);
        }

        // The project's own names win over the built-in ones.
        foreach (var (id, name) in ZoneNames(paths)) Rename("z:" + id, name);
        foreach (var (id, name) in DungeonNames(paths)) Rename("d:" + id, name);

        foreach (var place in _places.Values.Where(p => p.Kind != "event"))
            AddAlias(place.Name, place.Key);
        AddAlias("Welcome to Rebel City", "nexus");
        AddAlias("Training Grounds", "d:tutorial");
    }

    public IReadOnlyList<Place> All => _places.Values.ToList();

    public Place Get(string? key) =>
        key != null && _places.TryGetValue(key, out var place) ? place : new Place(key ?? "", key is null or "" ? "?" : key, "#8a7fa0", "", "beach", .1, "");

    public bool Contains(string key) => _places.ContainsKey(key);

    // Whether the project has a map of a dungeon (the tutorial maps are the Training Grounds'); true for other places.
    public bool HasMap(Place place)
    {
        if (place.Kind != "dungeon" || !Directory.Exists(_maps)) return true;
        var id = place.Key["d:".Length..];
        if (id == "tutorial") return Directory.EnumerateFiles(_maps, "tutorial_*.json").Any();
        return File.Exists(Path.Combine(_maps, $"dungeon_{id}.json")) || Directory.EnumerateFiles(_maps, $"dungeon_{id}_by_*.json").Any()
            || Directory.Exists(Path.Combine(_maps, "..", "procedural_dungeons", "dungeon_" + id));
    }

    // The names the game writes for its grounds (Texts/en-US/lore), as more spellings of the same places.
    public void AddGameNames(IReadOnlyDictionary<string, string> territoryNames)
    {
        foreach (var place in _places.Values.ToList())
            if (place.Kind != "event" && territoryNames.TryGetValue(place.Territory, out var name)) AddAlias(name, place.Key);
    }

    // The place a text of the screen names ("L20 Temple of Bast", "Welcome to Rebel City"), "" when none.
    public string Match(string? text)
    {
        var folded = Fold(text);
        if (folded.Length == 0) return "";
        foreach (var (alias, key) in _aliases)
            if (folded == alias) return key;
        // inside a longer line, the longest name first so "The Arena" does not win over "The Elder Arena"
        foreach (var (alias, key) in _aliases)
            if (alias.Length >= 6 && folded.Contains(alias, StringComparison.Ordinal)) return key;
        return "";
    }

    private void Rename(string key, string name)
    {
        if (name.Length > 0 && _places.TryGetValue(key, out var place)) _places[key] = place with { Name = name };
    }

    private void AddAlias(string name, string key)
    {
        var folded = Fold(name);
        if (folded.Length == 0 || _aliases.Any(a => a.Alias == folded)) return;
        _aliases.Add((folded, key));
        _aliases.Sort((a, b) => b.Alias.Length - a.Alias.Length);
    }

    internal static string Fold(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var lower = text.ToLowerInvariant().Replace('’', '\'').Trim();
        lower = Regex.Replace(lower, @"\s+", " ");
        return lower.Trim(' ', '.', ':', '!', '"');
    }

    private static IEnumerable<(string Id, string Name)> ZoneNames(AppPaths paths)
    {
        using var doc = Parse(Path.Combine(paths.Project, "Server", "world-enemy-defaults.json"));
        if (doc == null || !doc.RootElement.TryGetProperty("regions", out var regions)) yield break;
        foreach (var region in regions.EnumerateObject())
            if (region.Value.ValueKind == JsonValueKind.Object && region.Value.TryGetProperty("zone", out var zone) && zone.ValueKind == JsonValueKind.String)
                yield return (region.Name, zone.GetString()!);
    }

    private static IEnumerable<(string Id, string Name)> DungeonNames(AppPaths paths)
    {
        using var doc = Parse(Path.Combine(paths.Project, "Server", "dungeons.json"));
        if (doc == null || !doc.RootElement.TryGetProperty("dungeons", out var dungeons) || dungeons.ValueKind != JsonValueKind.Array) yield break;
        foreach (var dungeon in dungeons.EnumerateArray())
        {
            if (!dungeon.TryGetProperty("map", out var map) || !dungeon.TryGetProperty("name", out var name)) continue;
            var file = map.GetString() ?? "";
            if (!file.StartsWith("dungeon_", StringComparison.Ordinal)) continue;
            yield return (file["dungeon_".Length..].Split("_by_")[0], name.GetString() ?? "");
        }
    }

    private static JsonDocument? Parse(string file)
    {
        try { return File.Exists(file) ? JsonDocument.Parse(TextFiles.ReadShared(file), JsoncFile.ParseOptions) : null; }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }
}
