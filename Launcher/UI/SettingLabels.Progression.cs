using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.UI;

// The labels of progression.json, items.json and stores.json.
internal static partial class SettingLabels
{
    private static void AddProgression(Dictionary<string, SettingInfo> labels)
    {
        // ---------------------------------------------------------------- progression.json
        labels["planeXpMultiplier"] = new SettingInfo("Plane XP multiplier",
            "XP of each kill (1 = rebuilt formula: base health x xpTiers of the tier x xpMultiplier of the unit).");
        labels["pilotXpMultiplier"] = new SettingInfo("Pilot XP multiplier",
            "Multiplies the pilot XP the planes give (1 = original).");
        labels["capXpPerKill"] = new SettingInfo("Limit the XP per kill (original rule)",
            "Original rule: one kill gives at most half of the current level; at the top level, at most xpLimitForMaxLevel.");
        labels["permadeath"] = new SettingInfo("Permadeath",
            "On: a destroyed plane leaves the account for good, with the items it had (the pilot keeps the XP the plane already gave in real time). Off: the plane goes back to the hangar and keeps counting for the pilot; this is the rule of the last build of the game and the default of a new install. What a crash then costs the plane is the settings below, shown only while permadeath is off.");
        labels["deathItemWear"] = new SettingInfo("Items wear when a plane crashes",
            "Each crash takes one wear level off the items on the plane (the loadout in use and the alternative one), up to four levels; a supercharged item loses its extra stats first. The Workshop repairs worn items. The rule of the last build of the game.");
        labels["deathWearCargo"] = new SettingInfo("Cargo items wear too",
            "The items in the cargo wear with each crash like the equipped ones. The game's own rule leaves the cargo alone. Shown only while the items wear.");
        labels["deathUpgradeReduction"] = new SettingInfo("Share of the upgrades lost in a crash",
            "The share of the upgrades a plane has accumulated (damage, armor...) that a crash takes away: 0 = none, 0.5 = half (the game's own number in its last build), 1 = all.");
        labels["deathUpgradeRounding"] = new SettingInfo("How the lost upgrades are rounded",
            "When the share is not a whole number of upgrades: down = the plane keeps the extra one (a plane with one upgrade keeps it at half), nearest = the usual rounding, up = the plane loses it. Shown only while upgrades are lost.",
            new[] { "down", "nearest", "up" });
        labels["deathPilotXpBonus"] = new SettingInfo("Extra pilot XP when a plane goes down",
            "Pilot XP comes in real time: part of the value of each hangar plane (90% in this game version, 65% in older ones). The rest only came from retiring the plane, and this client has no button for it. How much of that rest the pilot gets when the plane goes down: 0 = original, 1 = all of it.");
        labels["skillLoadoutSlots"] = new SettingInfo("Skill loadouts per pilot",
            "0 = the game's base value; the original sold more in the store.");
        labels["hangarSlots"] = new SettingInfo("Hangar slots (planes per account)",
            "The original had 2 and sold more.");
        labels["startingPilotLevel"] = new SettingInfo("Starting pilot rank", "Rank of a new pilot.");
        labels["startingUnlocks"] = new SettingInfo("Starting unlocks",
            "Unlocks every new account gets (plane classes and other unlock items). The pre-release Big Bird and Angler, unfinished planes of the original game, come only from here or from an account's unlocks.");
        labels["unlockAllClasses"] = new SettingInfo("All classes unlocked", "Every plane class is unlocked from the start, except the pre-release Big Bird and Angler.");
        labels["unlockClassesByLevel"] = new SettingInfo("Unlock classes by plane level",
            "Classes are unlocked by the level of the planes, following the game's \"unlocks\" rules.");
        labels["postFightDetails"] = new SettingInfo("Show the damage done after bosses", "The \"you did X% of the damage\" text after bosses.");
        labels["killSkillTrigger"] = new SettingInfo("\"On kill\" pilot skills", "OnKill pilot skills fire when the player kills an enemy.");
        labels["randomPortrait"] = new SettingInfo("Random portrait for pilots without one",
            "Needs portraits_config.txt from plugin 1.20.0 or newer.");
        labels["validateSkills"] = new SettingInfo("Check pilot skills on the server",
            "The server checks the points, requirements and top level of the pilot skills.");
        labels["careerRewards"] = new SettingInfo("Career rewards",
            "Career rewards (Pilot School timeline). Example: { \"id\": \"career_reward_rank5\", \"pilotLevel\": 5, \"rewards\": [ { \"type\": \"PilotXp\", \"amount\": 10 } ] }. Types delivered today: PilotXp, PlaneXp and Unlock (id = unlock item).");
        labels["events"] = new SettingInfo("Scheduled events",
            "The game's own calendar (weekday double XP and the bounty weeks), read in UTC: whether the start and the end are announced, what a running event gives and where. Each bonus gives its XP and, in the same places, a superior salvage: lootTierBonus (tiers added to the loot of the place), materialChanceMultiplier (how much likelier its catalysts are) and materialExtraAmount (units added to each catalyst stack); 0 turns each one off. /events lists what runs and what comes next.");
    }

    private static void AddItems(Dictionary<string, SettingInfo> labels)
    {
        // ---------------------------------------------------------------- items.json
        labels["lootEnabled"] = new SettingInfo("Enemies drop loot", "Enemies drop loot bags.");
        labels["lootRolls"] = new SettingInfo("Loot rolls per kill", "How many times the loot of each kill is rolled (1 = original).");
        labels["normalLootTable"] = new SettingInfo("Loot table of common enemies",
            "Table used when the unit has no loot of its own (file in loot_tables, without .json).");
        labels["bossLootTable"] = new SettingInfo("Loot table of bosses and chests",
            "File in loot_tables (without .json) used by bosses and chests that have no loot of their own.");
        labels["useGameUnitLoot"] = new SettingInfo("Use the loot written in the game's units",
            "Also rolls the loot written in the game's units (built-in tables, like the dungeon key some enemies drop). Named tables (lootTableId) only existed on the original server: a file in loot_tables with that id (or a pattern in \"replaces\") takes their place.");
        labels["dungeonDifficulty"] = new SettingInfo("Dungeon loot difficulty",
            "Difficulty of the dungeons for \"..._normal\", \"..._difficult\" and \"..._lethal\" loot entries.",
            new[] { "normal", "difficult", "lethal" });
        labels["extraLootTables"] = new SettingInfo("Extra loot tables on every kill",
            "Also rolls the extra tables of loot_tables on every kill, on top of the unit's own loot: the crafting copper and catalysts. Off: enemies only drop their own loot.");
        labels["bossMinionLoot"] = new SettingInfo("Loot of summons and formation pieces",
            "What summons, formation pieces and the units a boss or an event boss brings or summons drop. packs = only health and steam packs, at their usual odds. all = the same loot as any other enemy. The leader and the boss itself are not affected.",
            new[] { "packs", "all" });
        labels["lootBagLifetime"] = new SettingInfo("Time a loot bag stays in the world (seconds)", "0 = the game's value, 30.");
        labels["sharedCargoForAllPlanes"] = new SettingInfo("Cargo shared by all planes", "Original rule: one cargo pod for every plane of the account.");
        labels["extraCargoSlots"] = new SettingInfo("Extra cargo slots", "Extra plane cargo slots for every account.");
        labels["extraStorageSlots"] = new SettingInfo("Extra storage slots", "Extra account storage slots for every account.");
        labels["keepCargoOnDeath"] = new SettingInfo("Keep the cargo when the plane goes down", "Original: a destroyed plane loses its cargo.");
        labels["keepEquippedOnDeath"] = new SettingInfo("Keep the equipped items when the plane goes down",
            "Original: a destroyed plane loses its equipped items.");
        labels["deathSalvageRandomEquipment"] = new SettingInfo("Equipped items saved when the plane goes down",
            "Equipped items that go to the storage when the plane goes down (DeathLootConfig.salvageRandomEquipment). The \"death\" config is empty in this game version, so the original here is 0.");
        labels["degradeSalvagedItems"] = new SettingInfo("Saved items lose condition",
            "Items saved when the plane goes down lose condition (wear), and supercharged ones lose the bonus. Shown only while a plane that goes down is lost (progression.json permadeath) and some of its items are saved.");
        labels["mulchOnTrash"] = new SettingInfo("Recycle items thrown in the trash",
            "Recycling an item in the inventory always destroys it. On: it also pays the recycling currency (the game's \"mulching\" config). Off: the item is destroyed for nothing.");
        labels["reforgeEnabled"] = new SettingInfo("Reforge and supercharge in the Workshop", "The game's \"reforging\" config.");
        labels["startingCurrencies"] = new SettingInfo("Starting currencies", "Currencies of a new account.");
        labels["startingIngredients"] = new SettingInfo("Starting ingredients",
            "Ingredients of a new account, for example { \"ingredient_copper\": 10 }.");
        labels["startingStorageItems"] = new SettingInfo("Starting storage items",
            "Items a new account gets in the storage, for example [\"armor_2\", \"engine_speed_2\"] (ids in catalog\\item_catalog.md).");
        labels["exportItemCatalog"] = new SettingInfo("Export the item catalog",
            "Writes catalog\\item_catalog.md and .json when the server starts and the game version changed.");
    }

    private static void AddStores(Dictionary<string, SettingInfo> labels)
    {
        // ---------------------------------------------------------------- stores.json
        labels["purchasesEnabled"] = new SettingInfo("Purchases enabled",
            "Off: the stores open, but every purchase is refused.");
        labels["priceMode"] = new SettingInfo("How prices are charged",
            "currency = the account pays with its own gold and iron (like the original, without the Steam packages; give gold with /currency gold N, items.json startingCurrencies or the Accounts tab). free = every product costs 0 and the game shows \"100% off\".",
            new[] { "currency", "free" });
        labels["discountPercent"] = new SettingInfo("Discount on every price (%)",
            "Percent taken off every price, from 0 to 100. The game shows it as \"x% off\". A product can have its own value in the product rules.");
        labels["showPreRelease"] = new SettingInfo("Sell pre-release products",
            "The game marks a few trails and emotes as pre-release and does not show them. On = they are sold too.");
        labels["stores"] = new SettingInfo("Rules per store",
            "Keys: store_general, store_hangar, store_storage, store_skill_loadouts. Each store has \"enabled\" and \"sections\" (section id, for example general_account, general_keys, general_sales) with \"enabled\", \"include\" and \"exclude\": lists of product ids or \"tag:<tag>\". \"include\" adds products to what the game's rule puts in the section. general_sales is the sale shelf: empty until you add products to its \"include\". Example: { \"store_general\": { \"sections\": { \"general_keys\": { \"enabled\": false } } } }");
        labels["products"] = new SettingInfo("Rules per product",
            "By product id (for example hangar_slot, store_skill_loadout_slot, store_key_eye). \"enabled\": false hides it everywhere. \"discount\": percent off (0-100). \"stock\": units the whole server can sell (0 = no limit). \"maxPerAccount\": times each account can buy it (0 = the game's own limit). Example: { \"hangar_slot\": { \"discount\": 50, \"maxPerAccount\": 5 } }");
    }
}
