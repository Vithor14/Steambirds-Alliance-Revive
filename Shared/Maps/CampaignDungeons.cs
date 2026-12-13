namespace SteambirdsShared;

// The dungeons of the tutorial missions (docs\tutorial-campaign.md). The Mission Transport leads a pilot on the mission to
// them; otherwise they are dungeons like the others: the host may give one a carrier in Rebel City, another map or the
// procedural mode (every boss room of the rooms folder has to hold the mission's target).
//
// Compiled into the server (it plays them even when dungeons.json has no entry for them) and the launcher (Server > Maps and
// dungeons lists them in the same case), so the two cannot disagree.
public static class CampaignDungeons
{
    public sealed class Info
    {
        public Info(string type, string map, string name, string target)
        {
            Type = type;
            Map = map;
            Name = name;
            Target = target;
        }

        // Client terrain of the dungeon, the map it plays unless the host picks another, and its name.
        public string Type { get; }
        public string Map { get; }
        public string Name { get; }

        // The unit whose death finishes the mission: another map of this dungeon needs it too.
        public string Target { get; }
    }

    public static readonly Info[] All =
    {
        new Info("Dungeon_tut_03", "dungeon_forward_base", "Forward Base", "tut_03_gargantua"),
        new Info("Dungeon_tut_05", "dungeon_catipede_nest", "Catipede Nest", "tut_05_navileader")
    };

    public static bool IsCampaign(string type) => type.StartsWith("Dungeon_tut_", StringComparison.OrdinalIgnoreCase);
}
