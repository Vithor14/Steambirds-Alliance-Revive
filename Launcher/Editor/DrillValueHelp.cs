using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.Editor;

// The settings of The Dig's drill are ordinary named numbers of the map (`values`, edited in Points > Values), so a map
// that has no drill does not carry them. When the selected value is one of them, this says what it does and what the
// server uses without it; the same names are read by Server\Dungeons\DungeonServer.Drill.cs and DungeonMapData.cs.
// freeWakeDistance (the enemies of no room, DungeonServer.Free.cs) is described here too.
internal static class DrillValueHelp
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
        ["drillHealthRestoredEachSecond"] = E("Heal per second", "Health a repair drone gives the drill each second while it is inside the drill's circle.", "25"),
        ["drillGreenCircleOnTheDrill"] = E("Heal radius", "The drill's green circle. The drone heals only while it stays inside this. detectionZoneFriendly_1 is about 4, _2 about 7, _3 about 11. Set the drill's Visual effect to the same ring.", "4"),
        ["drillGreenCircleOnTheDrone"] = E("Call radius", "A repair drone's green circle. A pilot entering it sends the drone to the drill. Use the same size as the drone's Visual effect.", "4"),
        ["drillDroneHealthSpentPerHealPoint"] = E("Heal cost", "Health the drone spends for each point it restores. 1 = it can heal only as much as it has.", "1"),
        ["drillTurretMissileSpeed"] = E("Missile speed", "How fast a turret missile flies at the drill, in world units a second.", "1"),
        ["drillSecondsBetweenTurretMissiles"] = E("Missile gap (s)", "Seconds between missiles from one turret.", "3.2"),
        ["drillFlyInSpeed"] = E("Fly-in speed", "How fast grunts and spotters fly from an end of the route to their point.", "10"),
        ["drillMineRiseSpeed"] = E("Mine pop speed", "How fast a mine rises out of the floor to its point.", "14"),
        ["drillMineExplosionDistance"] = E("Mine radius", "How close the drill has to be before a planted mine blows up.", "1.5"),
        ["drillMineRingDistance"] = E("Mine ring distance", "How close the drill has to be before a planted mine shows its red ring.", "3.5"),
        ["drillMineChaseDistance"] = E("Mine chase distance", "How close the drill has to be before a planted mine leaves its place and flies at it.", "3"),
        ["drillMineChaseSpeed"] = E("Mine chase speed", "How fast a mine flies at the drill, in world units a second.", "3"),
        ["drillMineShareOfDrillHealth"] = E("Mine damage (fraction)", "Share of the drill's health one planted mine takes. 0.05 = 5 percent. The game data has no number for this.", "0.05"),
        ["freeWakeDistance"] = E("Free enemy wake distance", "How close a plane has to be, in world units, before an enemy of no room wakes up and fights. A hit wakes it too.", "24"),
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
        ["drillMissileSpeed"] = "drillTurretMissileSpeed",
        ["drillTurretBallSpeed"] = "drillTurretMissileSpeed",
        ["drillMissileGap"] = "drillSecondsBetweenTurretMissiles",
        ["drillSecondsBetweenTurretBalls"] = "drillSecondsBetweenTurretMissiles",
        ["drillFlySpeed"] = "drillFlyInSpeed",
        ["drillPopSpeed"] = "drillMineRiseSpeed",
        ["drillMineRadius"] = "drillMineExplosionDistance",
        ["drillMineFraction"] = "drillMineShareOfDrillHealth",
    };

    // What to show under the form of the selected value. Empty for a value that is not one of the drill's.
    public static string Describe(string? name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        if (Entries.TryGetValue(name, out Entry? entry))
            return L.T(entry.Label) + "\n" + L.T(entry.Help) + "\n" + L.F("Without this value the server uses {0}.", entry.Default);
        if (OlderNames.TryGetValue(name, out string? current))
            return L.F("This is an older name of {0}. The server still reads it, but rename it to {0}.", current);
        return "";
    }
}
