using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.UI;

// The labels of social.json and quests.json.
internal static partial class SettingLabels
{
    private static void AddSocial(Dictionary<string, SettingInfo> labels)
    {
        // ---------------------------------------------------------------- social.json (friends, flocks, trading, stalls, teleport)
        labels["friendsEnabled"] = new SettingInfo("Friend list", "Off: the friend list stays empty.");
        labels["maxFriends"] = new SettingInfo("Friends per player", "Blocked and muted players do not count.");
        labels["flocksEnabled"] = new SettingInfo("Flocks", "Off: no flocks on this server (the Flock Hall answers with an error).");
        labels["requireFounderToken"] = new SettingInfo("Flock founder token is spent",
            "The game's rule: creating a flock takes one create_flock_token from the plane's cargo, and the Flock Hall only shows the create page to a player who carries one (give it with /item create_flock_token). Off: nothing is taken.");
        labels["maxMembers"] = new SettingInfo("Members per flock", "0 = the game's value, 60.", ValueNote: "the game's value: 60", NoteValue: 0m);
        labels["maxFlocksPerPlayer"] = new SettingInfo("Flocks per player", "0 = the game's value, 3.", ValueNote: "the game's value: 3", NoteValue: 0m);
        labels["rejoinSeconds"] = new SettingInfo("Wait between two flock joins (seconds)",
            "A player who already joined several flocks has to wait this long between two joins. -1 = the game's value, 86400; 0 = no limit.", ValueNote: "the game's value: 86400");
        labels["rejoinAfterJoins"] = new SettingInfo("Joins before the wait starts", "-1 = the game's value, 5.", ValueNote: "the game's value: 5");
        labels["autoBanMutes"] = new SettingInfo("Mutes that ban a member", "A member muted by this many flockmates is banned from the flock. -1 = the game's value, 5; 0 = never.", ValueNote: "the game's value: 5");
        labels["inactiveSeconds"] = new SettingInfo("Seconds until a member shows as inactive", "-1 = the game's value, 7 days.", ValueNote: "the game's value: 7 days");
        labels["nearbyMateXpBonus"] = new SettingInfo("Plane XP bonus for each flockmate near (%)",
            "A kill gives this many percent more plane XP for each member of one of the pilot's flocks who is close by, up to the cap below. -1 = the game's value, 10; 0 = no bonus. The game only gives the number: that it counts for each flockmate, and the cap, are the project's choice.", ValueNote: "the game's value: 10 %");
        labels["nearbyMateRadius"] = new SettingInfo("How close a flockmate must be (units)", "-1 = the game's value, 20.", ValueNote: "the game's value: 20");
        labels["nearbyMateXpCap"] = new SettingInfo("Most the flockmate bonus can reach (%)",
            "The bonus of all the flockmates near never goes above this many percent (50 = at most 50% more plane XP, so five flockmates at 10% each). -1 = no cap.", ValueNote: "no cap");
        labels["mateKillXpShare"] = new SettingInfo("Share of a flockmate's kill XP (%)",
            "The other way to read the game's flock numbers: when a pilot is given plane XP for a kill, each member of one of their flocks within the radius below also gets this many percent of it, as plane XP of their own plane. 0 = off.", ValueNote: "off", NoteValue: 0m);
        labels["mateKillXpRadius"] = new SettingInfo("How close for the shared XP (units)",
            "A flockmate gets the share of the kill XP only while they are within this many units of the pilot who made the kill. -1 = the same as the radius of the bonus above.", ValueNote: "the radius of the bonus");
        labels["zombieFlockMode"] = new SettingInfo("Tell pilots their flock is inactive",
            "The Sergeant's talk (\"your flock is getting dusty\") when a pilot arrives in Rebel City with a default flock that is older than a day and inactive, at most once a day. off = never. onePilot = only a flock with one active pilot or fewer (health 0.1). game = the game's own number: three active pilots or fewer (health 0.3). A pilot is active if they played in the last day.",
            new[] { "off", "onePilot", "game" });
        labels["tradeEnabled"] = new SettingInfo("Safe trade between players", "Player menu > Trade, or /trade NAME. Off: trades are refused.");
        labels["tradeTaxes"] = new SettingInfo("Fee on trades", "Off: a trade between two players costs nothing.");
        labels["tradeTokens"] = new SettingInfo("Trade tokens in the open world",
            "In the open world a request to trade costs one token; pilots start with a few and get one more every minute. The Rebel City, the dungeons and sale stalls are never limited. The game only names the numbers, so how they are used is a reconstruction. Off: no limit.");
        labels["tradeTokensAtStart"] = new SettingInfo("Trade tokens a pilot starts with (and can hold)", "-1 = the game's value, 2.", ValueNote: "the game's value: 2");
        labels["tradeTokenSeconds"] = new SettingInfo("Seconds to get a trade token back", "-1 = the game's value, 60.", ValueNote: "the game's value: 60");
        labels["chatRateLimit"] = new SettingInfo("Chat speed limit",
            "The game's own limit: a player can send 2 lines at once, then one a second (quick chat lines have their own limits). The server drops the lines of a player who sends faster, which only a modified game does. Off: no limit.");
        labels["chatRateFactor"] = new SettingInfo("Chat limit leeway (x)",
            "How much faster than the game the server refills the limit. 2 (the default) = twice as fast, so only a flood is dropped; 1.1 = the game's own server (10% more lenient than a normal player).");
        labels["chatRateWarn"] = new SettingInfo("Tell a player their chat is being limited",
            "On: a player whose lines are being dropped gets a chat message that says so (at most once every 15 seconds), so a flooder knows why nobody answers. Off: the lines are dropped silently.");
        labels["stallsEnabled"] = new SettingInfo("Sale stalls",
            "A vendor opens a stall with /stall (or the stall key of the Quieter plugin): it shows in the world for the other pilots. Off: stalls are refused.");
        labels["stallRadius"] = new SettingInfo("Radius of a stall (units)",
            "Pilots this close to a stall can trade with its vendor at once, and two stalls cannot be closer than twice this. The game's own value is 5.");
        labels["stallAutoTrade"] = new SettingInfo("Stall trades open without the vendor accepting",
            "A pilot inside the radius who picks Trade on the vendor gets the trade window at once. Off: the vendor answers each request as usual.");
        labels["toPlayersInWorld"] = new SettingInfo("Teleport to players in the open world",
            "The game's own teleport to a player on the same server (radar key, friend list, /tp NAME). Off: the open world turns it off for its players (applies when they join the world).");
        labels["joinPlayerServers"] = new SettingInfo("Join Server (friends and flockmates)",
            "Go to the server where a friend or flockmate is: Rebel City, the open world or a run of a dungeon (how far over the limit is set in the world, dungeon and Nexus settings). The tutorial and the dungeons of the tutorial missions are private.");
        labels["spawnNearTarget"] = new SettingInfo("Be born next to the friend you joined", "After Join Server the plane is born close to that friend instead of at the spawn point.");
        labels["arrivalDistance"] = new SettingInfo("Distance from the friend (units)", "How far from the friend the plane is born.");

        // Squads (Server\Social\Squads*.cs)
        labels["squadMode"] = new SettingInfo("Squads",
            "full = squads with power levels. grouping = squads without power levels: who flies with whom and who leads, so the radar shows your squad. off = no squads: outside the Rebel City nobody shows on the radar.",
            new[] { "full", "grouping", "off" });
        labels["squadGrouping"] = new SettingInfo("Who is grouped",
            "original = the game's own rule: pilots within the distance below fly together (a chain: A near B and B near C make one squad), the pilots of a flock fly together wherever they are, and a dungeon run is one squad. room = everybody in the same open world or the same dungeon run is one squad, however far apart (the rule before 0.20.0, kept by a file that has no squad settings).",
            new[] { "original", "room" });
        labels["squadAroundDistance"] = new SettingInfo("Distance that groups pilots",
            "Units between two pilots for them to fly together (original grouping, open world). -1 = the game's 30.", ValueNote: "the game's value");
        labels["squadFlocksStayTogether"] = new SettingInfo("Flocks fly together",
            "The pilots of one flock are one squad wherever they are in the open world (original grouping). The game never splits a flock.");
        labels["squadCheckSeconds"] = new SettingInfo("Seconds between two looks at the squads",
            "How often the pilots are grouped again. -1 = the game's 5.", ValueNote: "the game's value");
        labels["squadLeaderByXp"] = new SettingInfo("The leader has the most XP",
            "On: the leader of a squad is the pilot whose plane has the most XP. Off: the one who has been in the squad the longest.");
        labels["squadLeaderPickSeconds"] = new SettingInfo("Seconds before a leader is picked again",
            "After the squad changed, its leader is picked again at most this often; a leader who leaves is replaced at once. -1 = the game's 60.", ValueNote: "the game's value");
        labels["squadPowerDamage"] = new SettingInfo("Power levels: damage",
            "The damage of the weaker pilots of a squad is lifted towards the strongest pilot near them, and the damage of the stronger ones is lowered (the two switches below).");
        labels["squadPowerArmor"] = new SettingInfo("Power levels: armor",
            "The armor of the weaker pilots of a squad is lifted towards the strongest pilot near them. The game has no armor nerf.");
        labels["squadPowerCapByTier"] = new SettingInfo("Limit the lift to the tier of the place",
            "A weaker pilot is never lifted above the power a plane of the tier of the place has: the tier of the dungeon, or of the biome in the open world.");
        labels["squadPowerNerfByTier"] = new SettingInfo("Lower the stronger pilots to the tier of the place",
            "A pilot above the power a plane of the tier of the place has loses damage by how far above they are. Needs Steambirds Quieter 1.45.0 or newer on the player's PC: the game's client has this half switched off.");
        labels["squadPowerBuffTierBump"] = new SettingInfo("Tiers added to the lift limit",
            "Tiers added to the tier of the place for the limit of the lift: 0 = the tier itself, 2 = the game's own number. -1 = the game's value.", ValueNote: "the game's value");
        labels["squadPowerNerfTierBump"] = new SettingInfo("Tiers added to the lowering limit",
            "Tiers added to the tier of the place for the power above which a pilot is lowered: 0 = the tier itself (the game's own number). -1 = the game's value.", ValueNote: "the game's value");
        labels["squadPowerMaxDistance"] = new SettingInfo("Distance of the strongest pilot",
            "The strongest pilot of the squad has to be within this many units for the power levels to apply (the game's client checks the same number). -1 = the game's 1000.", ValueNote: "the game's value");
        labels["squadPowerSolo"] = new SettingInfo("Power levels for a pilot flying alone",
            "Off: a pilot with no squadmate near gets no lift and no lowering. On: the lowering also applies when flying alone, so a stronger pilot is held to the tier of the place alone too.");
    }

    private static void AddQuests(Dictionary<string, SettingInfo> labels)
    {
        // ---------------------------------------------------------------- quests.json (the Pilot's Pub: offers, limits and rewards)
        labels["questsEnabled"] = new SettingInfo("Pub quests", "Off: the Pilot's Pub offers nothing (bounties and the daily reward included).");
        labels["campaignLocksPub"] = new SettingInfo("Pub opens after the whole tutorial chain",
            "The original opened the Pub's quests and the bounties only after the fifth tutorial mission. Off (default): they open after the first one, and missions 2 to 5 are optional.");
        labels["pubQuestFiles"] = new SettingInfo("Quest files the Pub offers from",
            "Files of the game's quest config: quests_basic (hunts and collects), quests_bosses (one per world boss) and quests_daily (bounties and the daily reward). Take one out to remove that kind of quest from the Pub.");
        labels["offersPerDay"] = new SettingInfo("Ordinary quests offered a day", "Hunt and collect quests chosen for each player among the ones their plane level can take. The same list all day.");
        labels["bossOffersPerDay"] = new SettingInfo("World-boss quests offered a day", "Bounties on the open world's bosses, chosen for each player. The same list all day.");
        labels["dayStartsAtUtcHour"] = new SettingInfo("Hour the Pub's day changes (UTC, 0-23)", "The offers change at this hour. The game's daily events start at 8.");
        labels["maxActive"] = new SettingInfo("Quests a pilot can have taken at once", "A pilot who has this many has to hand one in (or let it expire) before taking another.");
        labels["extraHoursToFinish"] = new SettingInfo("Extra hours to finish a quest",
            "A quest taken ends when its offer ends (the next day change, or the bounty's event end) plus this many hours; then it is dropped as failed. 0 = the same day.");
        labels["collectDropChanceMultiplier"] = new SettingInfo("Quest item drop chance (x the game's)",
            "Multiplies the chance that a unit of a collect quest drops the quest item. The game's value is 1 = always; 0.5 = half the time.");
        labels["rewards"] = new SettingInfo("Rewards of Pub quests (edited as JSON)",
            "The original server chose the rewards, so they are a reconstruction: plane XP = the kills' XP times planeXpFactor, pilot XP and currency per tier of the quest, and an item from a loot table. Keys: planeXpFactor, bossPlaneXpFactor, minimumPlaneXp, pilotXpPerTier, currencyId, currencyPerTier, itemTable, bossItemTable, bossMultiplier.");
        labels["squadNearbyRadius"] = new SettingInfo("Squad bounty: range of the others (units)", "A kill of a squad bounty (\"Team up with 2 other Steambirds\") counts only with enough other players this close.");
        labels["squadPlayersOverride"] = new SettingInfo("Squad bounty: players needed",
            "-1 = the game's number (2 others). A smaller server can lower it; 0 = a pilot alone is enough.", ValueNote: "the game's number: 2 others");
        labels["bountyRewards"] = new SettingInfo("What each bounty pays on top (edited as JSON)",
            "By quest id (the _week5 copies use the same entry). The boss bounties' texts name their steel; the amounts and the squad bounties' steel are a reconstruction.");
        labels["dailyReward"] = new SettingInfo("Daily reward (edited as JSON)", "What \"Daily Reward: Monday\"... pays once a day: pilotXp, currencyId, currency and itemTable.");
    }
}
