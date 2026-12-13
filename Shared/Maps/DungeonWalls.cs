using System;
using System.Collections.Generic;
using System.Linq;

namespace SteambirdsShared;

// The destroyable walls of the dungeons of the game: the units the blocks of the "Destroyable gate" and "Shielded gate" tools are made of (map editor,
// room editor). A gate may name one of them as its "type" without declaring it in "types": the server makes an idle unit of it
// (Server\Dungeons\DungeonMapData.cs), and a room of a procedural dungeon may use any of them. The unit names are the game's (configBinary).
public static class DungeonWalls
{
    public sealed class Wall
    {
        internal Wall(string unit, string label)
        {
            Unit = unit;
            Label = label;
        }

        public string Unit { get; }

        // What tells it apart from the other walls of its dungeon (English; the launcher translates it).
        public string Label { get; }
    }

    public sealed class Set
    {
        internal Set(string terrain, string dungeon, params Wall[] walls)
        {
            Terrain = terrain;
            Dungeon = dungeon;
            Walls = walls;
        }

        // The "terrain" of a map or of a procedural dungeon.
        public string Terrain { get; }

        // The name of the dungeon in the game.
        public string Dungeon { get; }

        public IReadOnlyList<Wall> Walls { get; }
    }

    private const string Plain = "Wall";
    private const string Strong = "Strong wall";
    private const string Barricade = "Barricade";
    private const string TutorialTerrain = "DungeonTutorial";

    public static readonly IReadOnlyList<Set> All = new[]
    {
        new Set("DungeonBomb", "Bomb Factory",
            new Wall("bombdungeondestroyablewall", Plain), new Wall("bombdungeondestroyablewallstrong", Strong)),
        new Set("DungeonObstacle", "Laser Playground",
            new Wall("obstacledungeondestroyablewall", Plain), new Wall("obstacledungeondestroyablewallstrong", Strong),
            new Wall("obstacledungeondestroyablewall_barricade", Barricade)),
        new Set("DungeonGrind", "Home for Special Children",
            new Wall("grindhousedungeondestroyablewall", Plain), new Wall("grindhousedungeondestroyablewallstrong", Strong)),
        new Set("DungeonEye", "Crypt of Cathulhu",
            new Wall("eyedungeondestroyablewall", Plain), new Wall("eyedungeondestroyablewallstrong", Strong),
            new Wall("eyedungeondestroyablewall_barricade", Barricade)),
        new Set("DungeonFire", "Reeducation Camp", new Wall("prisondestroyablewall", Plain)),
        new Set("DungeonIce", "Frozen Owl Monastery", new Wall("icedungeondestroyablewall", Plain)),
        new Set("DungeonSnake", "Venom Compound",
            new Wall("snakedungeondestroyablewall", Plain), new Wall("snakedungeondestroyablewallstrong", Strong),
            new Wall("snakedungeondestroyablewall_barricade", Barricade)),
        new Set("DungeonSpace", "Super Secret Base", new Wall("spacedungeondestroyablewall", Plain)),
        new Set("DungeonTemple", "Temple of Bast",
            new Wall("templedungeondestroyablewall", Plain), new Wall("templedungeondestroyablewallstrong", Strong)),
        new Set("DungeonRescue", "The Dig", new Wall("escortdungeondestroyablewall", "Stone wall")),
        new Set("DungeonFinalBoss", "The Great Leader's Command Center", new Wall("meowzadungeondestroyablewall", Plain)),
        new Set("Dungeon3Brothers", "The Three Brothers", new Wall("3brothersdungeondestroyablewall", Plain)),
        new Set("DungeonArena1", "The Arena", new Wall("arena2_destructiblewall1", Plain)),
        new Set("DungeonArena2", "The Elder Arena",
            new Wall("arena2_destructiblewall1", Plain), new Wall("arena2_destructiblewall2", "Wall 2"), new Wall("arena2_destructiblewall3", "Wall 3")),
        // The tutorial's crate and cloud walls. The set of the Training Grounds covers every "DungeonTutorial..." terrain.
        new Set(TutorialTerrain, "Training Grounds",
            new Wall("tutorialwall0", "Crate wall"), new Wall("tutorialwall", "Crate gate"), new Wall("tutorialwallboss", "Boss gate"),
            new Wall("tutorialwallcloud", "Cloud wall"), new Wall("tutorialwallcloud_short", "Short cloud wall")),
        // The dungeons of the tutorial missions. The game has no wall of its own for them: Forward Base gets the tutorial's crates
        // (our choice), Catipede Nest the walls of the terrain it shares its look with.
        new Set("Dungeon_tut_03", "Forward Base", new Wall("tutorialwall0", "Crate wall"), new Wall("tutorialwall", "Crate gate")),
        new Set("Dungeon_tut_05", "Catipede Nest",
            new Wall("grindhousedungeondestroyablewall", Plain), new Wall("grindhousedungeondestroyablewallstrong", Strong)),
    };

    private static readonly HashSet<string> units =
        new HashSet<string>(All.SelectMany(set => set.Walls).Select(wall => wall.Unit), StringComparer.OrdinalIgnoreCase);

    // The unit is one of the walls above.
    public static bool IsWall(string? unit) => unit != null && units.Contains(unit);

    // The walls of the dungeon that uses this terrain; null when the terrain is not one of them (the editor then offers all of them).
    public static Set? OfTerrain(string terrain) =>
        All.FirstOrDefault(set => string.Equals(set.Terrain, terrain, StringComparison.OrdinalIgnoreCase)) ??
        (terrain != null && terrain.StartsWith(TutorialTerrain, StringComparison.OrdinalIgnoreCase) ? All.First(set => set.Terrain == TutorialTerrain) : null);

    // What a wall of the list is called where no type of the map names it.
    public static string LabelOf(string unit) =>
        All.SelectMany(set => set.Walls).FirstOrDefault(wall => string.Equals(wall.Unit, unit, StringComparison.OrdinalIgnoreCase))?.Label ?? Plain;
}
