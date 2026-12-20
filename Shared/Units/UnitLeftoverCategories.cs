namespace SteambirdsShared;

// Units that belong to no dungeon and no biome, grouped so the pickers and Settings > Units can find them.
// The id is stored in unit-origins.json ("category"); the label is the English folder name (the launcher translates it).
// tools/make_ai_checklist.py and tools/make_map_maker_helper.py use the same rules.
public static class UnitLeftoverCategories
{
    public readonly record struct Category(string Id, string Label);

    public static readonly Category[] All =
    {
        new("player_planes", "Player planes"),
        new("player_gear", "Player turrets and mines"),
        new("event_bosses", "Event bosses"),
        new("daily_quests", "Daily quests"),
        new("special_missions", "Special missions"),
        new("sky_bosses", "Sky bosses"),
        new("escort_missions", "Escort missions"),
        new("meowza", "Meowza"),
        new("combat_sim", "Combat Sim"),
        new("dungeon_extras", "Dungeon extras"),
        new("wrecks", "Wrecks"),
        new("chests", "Chests and loot"),
        new("walls_gates", "Walls and gates"),
        new("belts", "Belts and carts"),
        new("traps_lasers", "Traps, mines and lasers"),
        new("shots", "Shots and bombs"),
        new("spawners", "Spawners and controllers"),
        new("markers", "Markers and beacons"),
        new("tests", "Tests"),
        new("other_enemies", "Other enemies"),
        new("other", "Other units")
    };

    private static readonly string[] EventBosses =
    {
        "kaiju", "kraken", "spiderboss", "thunderboss", "raijin", "raceboss", "treasureship", "squidclone"
    };

    private static readonly string[] DungeonPrefixes =
    {
        "3brothers", "arena2", "arena", "finalboss", "orbitroid", "sneezy", "snake", "temple", "thief", "space", "fireeye"
    };

    public static string LabelOf(string id)
    {
        foreach (Category category in All)
        {
            if (category.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) return category.Label;
        }
        return id;
    }

    public static bool IsKnown(string id) => All.Any(c => c.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    // The category of a unit that is in no dungeon and no biome. "stored" wins when the file names a known id.
    public static string Of(string name, bool wall, bool player, bool boss, bool armed, string? stored = null)
    {
        if (!string.IsNullOrWhiteSpace(stored) && IsKnown(stored.Trim())) return stored.Trim();
        return Classify(name, wall, player, boss, armed);
    }

    public static string Classify(string name, bool wall, bool player, bool boss, bool armed)
    {
        string n = (name ?? "").Trim();
        if (n.Length == 0) return "other";
        string lower = n.ToLowerInvariant();

        if (player || lower.EndsWith("classplane") || lower == "playerplane") return "player_planes";
        if (lower.StartsWith("ally")) return "player_gear";
        if (lower.StartsWith("dq_")) return "daily_quests";
        if (lower.StartsWith("sp_")) return "special_missions";
        if (lower.StartsWith("sky_") || lower.StartsWith("skyboss") || lower.StartsWith("skydungeon")) return "sky_bosses";
        if (lower.StartsWith("escort")) return "escort_missions";
        if (lower.StartsWith("meowza")) return "meowza";
        if (lower.Contains("combatsim")) return "combat_sim";
        if (EventBosses.Any(e => lower == e || lower.StartsWith(e))) return "event_bosses";
        if (lower.EndsWith("death")) return "wrecks";
        if (lower.Contains("chest") || lower.Contains("treasure") || lower.Contains("crate")) return "chests";
        if (wall || lower.Contains("wall") || lower.Contains("gate") || lower.StartsWith("wallgate")) return "walls_gates";
        if (lower.Contains("belt") || lower.StartsWith("cart")) return "belts";
        if (lower.Contains("trap") || lower.Contains("laser") || lower.Contains("mine") || lower.StartsWith("bulletbelt") || lower.Contains("spinner"))
            return "traps_lasers";
        if (ContainsAny(lower, "missile", "grenade", "bomb", "bolt", "icicle")) return "shots";
        if (ContainsAny(lower, "marker", "beacon", "compass", "capturepoint")) return "markers";
        if (lower.StartsWith("test") || lower.Contains("weapontest") || lower.Contains("roftest") || lower.EndsWith("test")) return "tests";
        if (lower.EndsWith("master") || lower.EndsWith("masterbaby") || lower.Contains("spawner") || lower.Contains("controller"))
            return "spawners";
        if (DungeonPrefixes.Any(p => lower.StartsWith(p))) return "dungeon_extras";
        if (armed || boss) return "other_enemies";
        return "other";
    }

    private static bool ContainsAny(string text, params string[] parts) => parts.Any(text.Contains);
}
