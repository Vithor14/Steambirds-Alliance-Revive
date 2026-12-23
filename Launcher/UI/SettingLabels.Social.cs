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
