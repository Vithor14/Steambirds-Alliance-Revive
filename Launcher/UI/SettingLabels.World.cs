using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.UI;

// The labels of world.json and enemies.json.
internal static partial class SettingLabels
{
    private static void AddWorld(Dictionary<string, SettingInfo> labels)
    {
        // ---------------------------------------------------------------- world.json (open world)
        // "enabled" and "name" are generic keys: only world.json shows them through a settings page.
        labels["enabled"] = new SettingInfo("Open world on", "Off: no portal in the Nexus and /world refuses.");
        labels["name"] = new SettingInfo("World name", "Name on the Nexus portal and in the island mission (\"Free <name> from Imperial control\"). Used when Generated island name is off.");
        labels["generatedName"] = new SettingInfo("Generated island name",
            "On: the Nexus portal and the island mission use a name built from the world seed, in the style of the original islands (Albatross Island, Cassin's Guyot, Graham Peninsula). The same seed always gives the same name, and a new seed gives a new name. Players see it as Name (players/limit). Off: the World name above is used. The name of the current seed is shown under the map.");
        labels["seed"] = new SettingInfo("World seed", "The same seed always makes the same world. 0 = a new random world every time it is built. \"Reroll world\" writes a new random seed.");
        labels["sizeScale"] = new SettingInfo("World size", "1× = the game's own size (radius 650 units), 2× = twice as wide. The zones grow with it. The default is 1.33×. Drag the slider.");
        labels["biomeSizes"] = new SettingInfo("Biome sizes",
            "How big each biome is compared with the game (1×). The rings still fill the world, so a bigger biome takes room from the others. The ground, the borders and the spawn sites follow the new sizes the next time the world is built. City Ruins is the center, then the lowlands, midlands, highlands, Noble Estates and Imperial Palace. World size scales all of them together.");
        labels["layout"] = new SettingInfo("How the world is generated",
            "rings = concentric rings by the game's elevation, the tier going up outwards (Ruined City in the center, Imperial Palace around the whole map). original = the twelve zones placed like the Sergeant's map in the tutorial (highlands in the corners). random = islands made of random disks.",
            new[] { "rings", "original", "random" });
        labels["biomeScale"] = new SettingInfo("Island size (random layout)", "Only for the random layout: size of each island and biome (1 = the game's disk sizes).");
        labels["landFraction"] = new SettingInfo("Land fraction (random layout)", "Only for the random layout: how much of the world is land (0.1 to 1); the rest is water.");
        labels["wallDensity"] = new SettingInfo("Wall density (1 = the game's, 0 = no walls)",
            "How many wall strips the zones get. 1 = the game's own spacing (the strip distance of each zone in its config), 2 = twice as many strips, 0.5 = half as many, 0 = no walls in the zones. The start area and the boss arenas stay clear either way. A change builds the waiting world again.");
        labels["chatDistance"] = new SettingInfo("Chat reach (units, 0 = the whole world)",
            "How far a pilot's chat line and quick chat reach in the open world, in units. 0 = every pilot in the world hears it, as in the game (its own localChatDistance is 0). A number from 50 to 5000 = only the pilots within that distance of the sender hear it, so a big world can have local talk. Whispers and flock chat are not affected.");
        labels["friendJoinExtra"] = new SettingInfo("Pilots over the limit for friend joins",
            "How many pilots over the player limit may still come into the open world by using Join Server on a friend or a flockmate. -1 = always: the game's own rule for the open world (isFriendJoinIsAlwaysAllowed). 0 = the player limit is firm for everybody. A pilot who flies into the Nexus portal is always stopped at the limit, and the player limit of the whole server still applies.", ValueNote: "always (the game's rule)");
        labels["pregenerate"] = new SettingInfo("Build the world before players come in",
            "The world is built when the server starts and again when the map settings change, so it shows here and the first player does not wait. Off: it is built when the first player arrives.");
        labels["edgeMode"] = new SettingInfo("At the edge of the world",
            "wall = an invisible wall: a plane that gets close to the border is stopped and put back inside. nexus = no wall: a plane that flies out of the map is sent back to Rebel City, like the original game. none = no limit: the plane flies on past the border.",
            new[] { "wall", "nexus", "none" });
        labels["edgeMargin"] = new SettingInfo("Edge wall distance", "Only for the wall: how many units from the border the wall stands.");
        labels["edgeNexusDistance"] = new SettingInfo("Distance past the edge before Rebel City",
            "Only for nexus: how many units past the border a plane may fly before it is sent back to Rebel City (the original game used 20). It is warned in the chat as soon as it crosses the border.");
        labels["bossArenas"] = new SettingInfo("Boss arenas",
            "Each world boss (Ambassador, Ra Generator, Noble Politician, Lobbyist, Pharaoh...) lives in its own region of the game, with its own floor, cliffs and colors, inside its zone. Off: the bosses spawn on the zone's normal ground.");
        labels["bossArenaSize"] = new SettingInfo("Boss arena size", "Side of each square boss arena in units (24 to 240), rounded to whole 12-unit floor cells. One boss can have its own size in the file (bossArenaBosses).");
        labels["bossArenaMinDistance"] = new SettingInfo("Distance between boss arenas", "The arenas are placed at least this many units apart when the zone has room.");
        labels["bossArenaSafeZone"] = new SettingInfo("Safe zone around boss arenas", "No ordinary enemy group spawns closer than this to the sides of a boss arena, or of a live event boss's arena, in units (12 to 300).");
        labels["meowzaGuardMinTier"] = new SettingInfo("Lowest tier of Meowza's guards",
            "The island mission asks players to kill the remaining bosses guarding Meowza: every boss the zones keep with at least this tier (1 to 10). Each one counts once.");
        labels["meowzaGuardLevel"] = new SettingInfo("Meowza's guards by level (0 = by tier)",
            "0: the guards are chosen by the tier above. 1 to 99: the guards are the bosses the zones keep that the game's own island list (islandQuestEnemies) gives a level window with this level in it; the game's island is for level 9. The guards are chosen when the world is built.");
        labels["islandTimerSeconds"] = new SettingInfo("Island timer (seconds, 0 = never)",
            "The original server ended an island after about an hour. Here an island that has had pilots in it for this long ends, and the action below happens. 0 = never. A reconstruction: the game's own numbers are 3600, 3600 and 900 seconds.");
        labels["islandTimerRandomSeconds"] = new SettingInfo("Extra random island time (seconds)",
            "Each island gets a different amount from 0 to this many seconds added to the timer, so they do not all end together.");
        labels["islandTimerAction"] = new SettingInfo("When the island timer ends",
            "restart: the chat warns the pilots, and after the wait below everybody is sent back to Rebel City; the next pilot to come in finds a new world (the game's own choice). meowza: everybody goes to The Great Leader's Command Center, as when the guards are down (Go to Meowza must be on). The old servers did this with no word and new pilots died without knowing why, so the chat warns first here too, and says it is a boss fight.",
            new[] { "restart", "meowza" });
        labels["islandTimerWaitSeconds"] = new SettingInfo("Warning time before the island ends (seconds)",
            "How long the pilots have, after the warning in the chat, before the island ends: a restart island sends them back to Rebel City, a meowza island takes them to The Great Leader's Command Center. The chat warns again 60 seconds before.");
        labels["meowzaTransport"] = new SettingInfo("Go to Meowza when the guards are down",
            "When the last boss guarding Meowza dies, every player in the open world goes to The Great Leader's Command Center 10 seconds later. Off: they stay in the world.");
        labels["meowzaGuidance"] = new SettingInfo("Point at the nearest guard of Meowza",
            "While the island mission is the active quest, a pointer at the edge of the screen shows the nearest boss guarding Meowza, with its picture and distance. A guard that is not in the world yet comes in asleep where it lives so the pointer can show it.");
        labels["questGuidance"] = new SettingInfo("Point at the active Pub quest's units",
            "While a Pub quest is the active quest, the same pointer shows the nearest unit its unfinished goals need. A world boss the zones keep comes in asleep where it lives; an ordinary unit is only shown when one is alive somewhere in the world.");
        labels["eventBosses"] = new SettingInfo("Event bosses",
            "From time to time one of the game's event bosses (Kraken, Race Boss, White Spider, Kaiju, Raijin, Lightning Boss, Treasure Ship) appears in a zone near the players, announced in the chat with its direction. Which bosses and where is eventBossList in the file.");
        labels["eventBossChance"] = new SettingInfo("Chance of an event boss", "Rolled every check (0 to 1). The game's own value is 0.1.");
        labels["eventBossCheckSeconds"] = new SettingInfo("Event boss check every (seconds)", "How often the chance is rolled while a player is in the open world.");
        labels["eventBossMaxAlive"] = new SettingInfo("Event bosses alive at once", "No new one appears while this many are alive.");
        labels["eventBossLifetimeSeconds"] = new SettingInfo("Event boss stays for (seconds)", "An event boss nobody kills leaves after this long, when no player is near it. 0 = it stays until it is killed.");
        labels["eventBossAlwaysVisible"] = new SettingInfo("Event bosses seen from anywhere",
            "Every player in the open world knows an event boss at any distance, so its arrow shows on the radar right away. Off: it only shows within the enemy view radius, like any other enemy.");
        labels["eventBossGuidance"] = new SettingInfo("Point at the nearest event boss",
            "While an event boss is alive, the pointer at the edge of the screen shows the nearest one, with its picture and distance, before the active quest. When it dies or leaves, the pointer goes back to the quest.");
    }

    private static void AddEnemies(Dictionary<string, SettingInfo> labels)
    {
        // ---------------------------------------------------------------- enemies.json
        labels["chatWarnings"] = new SettingInfo("Wave and boss messages in the chat",
            "Server messages in the game chat when a wave starts or a boss shows up.");
        labels["mountSync"] = new SettingInfo("Gun mounts follow each other",
            "A gun mount starts its burst some seconds after the mount it follows reloads, as the game's config says (the Blizzard's seven mounts one after the other, a warning mount and then the attack). Off: every mount of a unit fires on its own clock, all at once.");
        labels["elementalSusceptibility"] = new SettingInfo("Enemy weakness and resistance to elements",
            "The elemental part of a hit is multiplied by what the enemy takes from that element, as the game's unit files say: weakness x2, weak x1.5, resist x0.5, resist more x0.25, armor x0 (a flamer takes double from water and half from fire). An element the unit does not list takes x0.99. Off: every enemy takes the element as it comes.");
        labels["wallCollision"] = new SettingInfo("Enemies stop at walls",
            "The enemies are stopped by the walls of the map (pillars, narrowings, the sides of a corridor, the wall lines of the open world) and slide along them, instead of flying through. Off: they are only kept inside the area of their room. A unit type with \"passesWalls\": true always goes through.");
        labels["globalHealthMultiplier"] = new SettingInfo("Health multiplier of all enemies",
            "Multiplies the health of every enemy of the server (tutorial, Nexus and dungeons). 1 = the game's health; in the dungeons it is multiplied by the health multiplier of each dungeon (Maps and dungeons tab).");
    }
}
