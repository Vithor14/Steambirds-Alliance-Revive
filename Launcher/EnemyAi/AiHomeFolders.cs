using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;

namespace SteambirdsLauncher.EnemyAi;

// The folder of server\ai\brains an AI belongs to: the one a unit's new AI goes into when its row of the unit list does not say
// (a plain unit of "All game units", a type the map editor sent here), and the folders "Move to folder" offers.
internal static class AiHomeFolders
{
    // unit: the game unit. mapFile: the map the unit type comes from ("" = the tab was not opened from a map).
    // A unit of a dungeon goes to the folder of that dungeon (unit-origins.json), else to the folder of the map; anything else goes
    // where the Formation tab would put it, and never to generic, whose files cannot be changed.
    public static string Of(string unit, string mapFile)
    {
        string map = DungeonOfMap(mapFile);
        UnitOriginsFile? origins = UnitOriginsFile.TryLoad();
        if (origins != null && unit.Length > 0 && origins.Units.TryGetValue(unit, out UnitOrigin? origin) && origin.Dungeons.Count > 0 &&
            (map.Length > 0 || origin.World.Count == 0))
        {
            // A copy of a map is named after its dungeon ("rescue_fix" is The Dig, "rescue").
            string dungeon = origin.Dungeons.FirstOrDefault(d => map.Equals(d, StringComparison.OrdinalIgnoreCase))
                             ?? origin.Dungeons.FirstOrDefault(d => map.StartsWith(d + "_", StringComparison.OrdinalIgnoreCase))
                             ?? origin.Dungeons.OrderBy(d => d, StringComparer.OrdinalIgnoreCase).First();
            return Dungeon(dungeon);
        }
        if (map.Length > 0) return Dungeon(map);
        string home = FormationOrigins.ForUnit(unit);
        return home == AiCatalog.GenericFolder ? AiCatalog.WorldFolder : home;
    }

    // generic, world and every dungeon there is: the ones with a folder already, the ones of unit-origins.json (of the maps, without
    // that file) and the tutorial.
    public static List<string> All(string brainsFolder)
    {
        var dungeons = new SortedSet<string>(StringComparer.OrdinalIgnoreCase) { UnitOriginsFile.TutorialId };
        string root = Path.Combine(brainsFolder, AiCatalog.DungeonsFolder);
        if (Directory.Exists(root))
            foreach (string path in Directory.EnumerateDirectories(root))
                dungeons.Add(AiCatalog.CleanId(Path.GetFileName(path)));
        UnitOriginsFile? origins = UnitOriginsFile.TryLoad();
        if (origins != null)
        {
            foreach (string id in origins.DungeonIds()) dungeons.Add(AiCatalog.CleanId(id));
        }
        else
        {
            string maps = Path.Combine(LauncherPaths.ServerFolder, "maps");
            if (Directory.Exists(maps))
                foreach (string path in Directory.EnumerateFiles(maps, "dungeon_*.json"))
                    dungeons.Add(AiCatalog.CleanId(UnitOriginsFile.DungeonIdOfMap(Path.GetFileNameWithoutExtension(path))));
        }
        var folders = new List<string> { AiCatalog.GenericFolder, AiCatalog.WorldFolder, AiCatalog.OriginalFolder };
        folders.AddRange(dungeons.Where(d => d.Length > 0).Select(Dungeon));
        return folders;
    }

    private static string Dungeon(string id) => AiCatalog.DungeonsFolder + "/" + AiCatalog.CleanId(id);

    // "dungeon_rescue.json" -> "rescue", the tutorial's maps -> "tutorial", a room of a procedural dungeon -> its dungeon; "" = none.
    private static string DungeonOfMap(string mapFile)
    {
        if (string.IsNullOrWhiteSpace(mapFile)) return "";
        string[] parts = mapFile.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "";
        int rooms = Array.FindIndex(parts, p => p.Equals("procedural_dungeons", StringComparison.OrdinalIgnoreCase));
        string name = rooms >= 0 && rooms + 1 < parts.Length ? parts[rooms + 1] : Path.GetFileNameWithoutExtension(parts[^1]);
        if (name.StartsWith("tutorial", StringComparison.OrdinalIgnoreCase)) return UnitOriginsFile.TutorialId;
        if (name.StartsWith("dungeon_map_maker", StringComparison.OrdinalIgnoreCase)) return "";
        return name.StartsWith("dungeon_", StringComparison.OrdinalIgnoreCase) ? AiCatalog.CleanId(UnitOriginsFile.DungeonIdOfMap(name)) : "";
    }
}
