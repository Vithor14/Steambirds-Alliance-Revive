using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.Editor;

// What the known variables of a map (its named numbers, `values`, edited in Script > Variables) do, shown under the selected
// one: the drill of The Dig (a map that has no drill does not carry them; the same names are read by
// Server\Dungeons\DungeonServer.Drill.cs), the tier, the bullet and unit limits, the boss room territory and
// freeWakeDistance (the enemies of no room, DungeonServer.Free.cs).
internal static class VariableHelp
{
    private sealed class Entry
    {
        public string Label = "";
        public string Help = "";
        public string Default = "";
    }

    private static Entry E(string label, string help, string standard) => new Entry { Label = label, Help = help, Default = standard };

    private static readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>
    {
        ["drillSecondsToBreakOneRock"] = E("Seconds to dig one block", "How long one stone of a barricade would last under the drill alone. The drill breaks every block inside its head reach at eight times this rate.", "30"),
        ["drillHeadReach"] = E("Head reach", "How far from the drill's nose a block is still chewed, in world units. Every block inside it takes the same damage, so the one in front breaks first.", "6"),
        ["drillSameWallDistance"] = E("Same wall distance", "How far along the route two blocks can be and still count as one wall. A block further than this is the next wall and is left alone.", "3.2"),
        ["drillDistanceBeforeItStarts"] = E("Start radius", "A pilot has to be this close to the drill, in world units, before it starts moving.", "24"),
        ["drillSecondsBeforeItStarts"] = E("Start delay (s)", "Seconds after the dungeon starts before the drill may move, once a pilot is close.", "5"),
        ["drillHealthRestoredEachSecond"] = E("Heal per second", "Health a repair drone's shots give the drill each second while the shots are hitting it. The drone's own gun fires them. Out of that gun's range, nothing is restored.", "25"),
        ["drillGreenCircleOnTheDrill"] = E("Shooting distance", "How far from the drill the drone stops to shoot, in world units. A larger number is cut down so the stop stays inside the gun's range. The green circle on the drill is the picture, not the heal.", "4"),
        ["drillGreenCircleOnTheDrone"] = E("Call radius", "A repair drone's green circle. A pilot entering it sends the drone to the drill. Use the same size as the drone's Visual effect.", "4"),
        ["drillDroneHealthSpentPerHealPoint"] = E("Heal cost", "Health the drone spends for each point it restores. 1 = it can heal only as much as it has.", "1"),
        ["flyInSpeed"] = E("Fly-in speed", "How fast a unit whose type has Flies in from flies before it slows down. A unit type may set its own.", "30"),
        ["freeWakeDistance"] = E("Free enemy wake distance", "How close a plane has to be, in world units, before an enemy of no room wakes up and fights. A hit wakes it too.", "24"),
        ["tier"] = E("Dungeon tier", "Difficulty tier of the dungeon (1 to 10): the level of its loot and of its enemies. Map tab, Dungeon, edits it too.", "5"),
        ["bossTerritory"] = E("Boss room territory", "Only when the boss room used another territory in the original dungeon. Map tab, Dungeon, edits it too.", ""),
        ["maxBulletsPerSecond"] = E("Bullets per second of one unit", "The most bullets one unit puts out in a second: its guns slow down together until they fit. 0 = no limit. A unit type or one placed unit may set its own.", ""),
        ["maxEnemies"] = E("Unit limit", "The most units the dungeon keeps alive at once. Without it the server counts every unit and gate box of the map and adds 200.", ""),
    };

    // The names a map saved before 0.15.0 may still carry. The server reads them when the new name is missing.
    private static readonly Dictionary<string, string> OlderNames = new Dictionary<string, string>
    {
        ["drillDigSeconds"] = "drillSecondsToBreakOneRock",
        ["drillStartRadius"] = "drillDistanceBeforeItStarts",
        ["drillStartDelay"] = "drillSecondsBeforeItStarts",
        ["drillHealPerSecond"] = "drillHealthRestoredEachSecond",
        ["drillHealRadius"] = "drillGreenCircleOnTheDrill",
        ["drillHealCallRadius"] = "drillGreenCircleOnTheDrone",
        ["drillHealCost"] = "drillDroneHealthSpentPerHealPoint",
    };

    // Values of The Dig nothing reads any more: its mines and turret missiles are AI files now (Enemy AI tab).
    private static readonly HashSet<string> Unread = new HashSet<string>
    {
        "drillTurretMissileSpeed", "drillSecondsBetweenTurretMissiles", "drillMineRiseSpeed", "drillMineExplosionDistance",
        "drillMineRingDistance", "drillMineChaseDistance", "drillMineChaseSpeed", "drillMineShareOfDrillHealth", "drillMissileSpeed", "drillTurretBallSpeed",
        "drillMissileGap", "drillSecondsBetweenTurretBalls", "drillPopSpeed", "drillMineRadius", "drillMineFraction"
    };

    // The fly-in speed of The Dig before units flew in from a side of their own point.
    private static readonly HashSet<string> OldFlyIn = new HashSet<string> { "drillFlyInSpeed", "drillFlySpeed" };

    // What to show under the form of the selected value. Empty for a value that is not one of the drill's.
    public static string Describe(string? name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        if (Unread.Contains(name)) return L.T("Nothing reads this value any more: the mines and the turret missiles are AI files now (Enemy AI tab).");
        if (OldFlyIn.Contains(name)) return L.T("Nothing reads this value any more: units fly in at flyInSpeed.");
        if (Entries.TryGetValue(name, out Entry? entry))
            return L.T(entry.Label) + "\n" + L.T(entry.Help) + (entry.Default.Length > 0 ? "\n" + L.F("Without this value the server uses {0}.", entry.Default) : "");
        if (OlderNames.TryGetValue(name, out string? current))
            return L.F("This is an older name of {0}. The server still reads it, but rename it to {0}.", current);
        return "";
    }
}
