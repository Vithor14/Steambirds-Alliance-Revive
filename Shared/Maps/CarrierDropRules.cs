namespace SteambirdsShared;

// Dungeon carriers of the open world dropped by the enemies the players shoot down (world.json: carriers.mode and the
// carrierDrops object). Compiled into the server (it rolls the drops) and the launcher (Server > Maps and dungeons >
// Open world carriers edits them and shows which biomes open which dungeon), so the two cannot disagree.
public static class CarrierDropRules
{
    // carriers.mode: how carriers come to the open world.
    public const string ModeTimer = "timer";   // one every carriers.everySeconds, at a random place (the default)
    public const string ModeKills = "kills";   // only dropped by enemies
    public const string ModeBoth = "both";

    public static string Mode(string? text)
    {
        string mode = (text ?? "").Trim().ToLowerInvariant();
        return mode == ModeKills || mode == ModeBoth ? mode : ModeTimer;
    }

    public static bool UsesTimer(string? mode) => Mode(mode) != ModeKills;
    public static bool UsesKills(string? mode) => Mode(mode) != ModeTimer;

    // The defaults of carrierDrops. Chances are percentages for each enemy shot down.
    public const float DefaultChance = 1f;
    public const float DefaultBossChance = 10f;
    public const int DefaultTierRange = 2;
    public const float DefaultTutorialBoost = 4f;
    public const int DefaultMaxAtOnce = 2;
    public const float DefaultCooldownSeconds = 120f;
    public const float DefaultLifetimeSeconds = 600f;
    public const float DefaultDistance = 40f;

    public const int MaxTier = 10;

    // Where the game keeps the tier of a dungeon (the number its carrier shows).
    public const string DungeonTextsFile = "Texts/en-US/dungeons";

    // A dungeon can come out of an enemy of a biome when their tiers are at most "range" apart.
    public static bool Similar(int biomeTier, int dungeonTier, int range) => Math.Abs(dungeonTier - biomeTier) <= Math.Max(0, range);

    // Among the dungeons that are similar, the closer the tier the likelier.
    public static int Weight(int biomeTier, int dungeonTier, int range) =>
        Similar(biomeTier, dungeonTier, range) ? Math.Max(0, range) + 1 - Math.Abs(dungeonTier - biomeTier) : 0;

    // The carrierDrops object of a new world.json, and what an older file gets (WorldFileEnsure).
    public const string Snippet =
@"{
  ""carriers"": {},
  // Carriers dropped by the enemies the players shoot down (carriers.mode ""kills"" or ""both""; ""timer"" uses only the carriers
  // above). The tier of the biome where the enemy fell picks the dungeon: one whose tier is at most tierRange away, the closer
  // the likelier. The same dungeon never has two carriers. chance and bossChance are percentages for each enemy. tutorialBoost
  // multiplies them for the carriers of the tutorial mission dungeons, which only drop for a pilot who has not finished that
  // mission; takeTutorialMission gives the pilot the mission when they fly into its carrier. nearEnemy: the carrier appears
  // about ""distance"" units from the enemy (false: at a random place, as the timer does). ""dungeons"" holds what differs per
  // dungeon type: { ""DungeonBomb"": { ""enabled"": false, ""tier"": 4 } }. Edited in the launcher: Server > Maps and dungeons.
  ""carrierDrops"": {
    ""chance"": 1.0,
    ""bossChance"": 10.0,
    ""tierRange"": 2,
    ""tutorialBoost"": 4.0,
    ""takeTutorialMission"": true,
    ""maxAtOnce"": 2,
    ""cooldownSeconds"": 120,
    ""lifetimeSeconds"": 600,
    ""nearEnemy"": true,
    ""distance"": 40,
    ""countSummoned"": false,
    ""announce"": true,
    ""dungeons"": {}
  }
}";
}
