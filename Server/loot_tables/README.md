# Loot tables

Last reviewed: 30/12/2026.

Each `.json` file in this folder is **one loot table**. To create one, drop a file here: the server rereads the folder by itself
(every 2 seconds) and no code changes. Files may sit in subfolders and accept `//` comments. From 0.18.x on, newer versions read
tables made with older ones as they are.

On an installed release, updating brings the release's tables: one the release changed or removed replaces yours (with a copy in
`server\_backup`), and your own files stay. A table of yours with a new file name is never touched.

The format is the same `LootTableDef` the game uses in its unit configs, so tables can be copied from the game to here and back.

## The shipped tables

| File | Used for |
|---|---|
| `normal.json` | regular enemies with no loot of their own (`items.json` `normalLootTable`) |
| `boss.json` | bosses with no loot of their own (`bossLootTable`), and the game's boss and treasure tables it `replaces` |
| `dungeon_chest.json`, `dungeon_chest_big.json`, `dungeon_miniboss.json` | the chests and minibosses of each dungeon, listed in `units` |
| `dungeon_no_loot.json` | walls, barrels, bombs, mines and debris of the dungeons (an empty roll, on purpose) |
| `tutorial_walker_chest.json` | the walker tutorial's supply crate: one of the four tier 1 engines |
| `quest_reward.json`, `quest_reward_boss.json` | item rewards of the Pub quests (`quests.json` `rewards.itemTable` / `bossItemTable`) |
| `ingredients\` | crafting ingredients ([below](#crafting-ingredients-ingredients)) |
| `meowzadb\` | bosses and minibosses with meowzaDB drop rates ([below](#meowzadb-tables-meowzadb)) |

The values are reconstructions: the original server's named tables (`tier7minion`, `tiernboss`, `tier10treasure`...) are not in the
client. To recreate one faithfully, create a file with that `id`: it takes effect at once. The dungeon tables were first generated
by a script that is gone, so edit the files by hand.

## File fields

| Field | What it does |
|---|---|
| `id` | Name of the table (without it, the file name). It is the name used in `items.json` and in `lootTableId`s. |
| `description` | Free text. |
| `replaces` | `lootTableId`s of the game's units that this table replaces. Accepts `*` (`"*boss*"`, `"tier7minion"`). |
| `units` | Units (`templateName`) that **always** use this table instead of the game's loot. Accepts `*`. |
| `extra` | `true`: rolled on **every kill, on top of** whatever table the unit used (never picked through `units`, `replaces` or `normalLootTable` / `bossLootTable`). Its rolls say where they count with the kill conditions below. `items.json` `extraLootTables: false` turns them all off. |
| `rolls` | List of rolls. Each roll picks **one** group of items by weight. A file with a single roll may be that roll itself. |

Each roll (`LootTableDef`):

| Field | What it does |
|---|---|
| `lootTable` | Groups with `weight` and `items`. A group without `items` means "nothing". |
| `usableChance` | 0 to 100: chance that the random items are something the player's class can equip. |
| `ensureUsableSlots` | E.g. `["MainGun"]`: items of those slots always fit the class. |
| `conditions` | All must hold. The game's: `pilotLevelAboveOrEq`, `planeClass`, `planeLevelAboveOrEq`, `quest`, `buff`, `isAdmin`, `isAlways`, `or`, `not`, `and`. Server extras: `difficulty` (`normal`, `difficult`, `lethal`) and, about the kill, `place` (`nexus`, `tutorial`, `dungeon`, `world`), `dungeon` (terrain, e.g. `DungeonBomb`), `region` (open-world region under the enemy, e.g. `lowlands2`), `unit` (templateName), `boss` (true / false), `tierAboveOrEq`, `tierBelowOrEq`. Text conditions accept `*`. |

Each item:

| Form | Result |
|---|---|
| `{ "id": "armor_3" }` | Exactly that item (see `catalog\item_catalog.md`). |
| `{ "slot": "Armor", "tier": 2 }` | A random item of that slot and tier. |
| `{ "tier": 1 }` | A random main weapon, secondary, engine or armor. |
| `{ "slot": "Health", "tier": 1 }` | Health (or `Energy`, steam): collected at once. |
| `{ "instant": { "currency_id": "newscrap", "currency_amount": 10 } }` | Delivered at once, without a bag. Also: `planeXp`, `pilotXp`, `unlocks`, `ingredient_id` + `ingredient_amount`, `buff`. |

`tier` is **relative to the enemy**, as in the game: 1 = the enemy's tier, 2 = one above. The result stays between 1 and 10.

## Which table each enemy uses

1. If some table lists the unit in `units`, only that table counts (so list a unit in one table only).
2. Otherwise, the loot the unit has in the game (`loot` and `lootGlobal`): embedded tables (e.g. the dungeon key some enemies drop)
   are rolled as they are, and each `lootTableId` uses the table with that `id`, or the one with the most specific `replaces`.
   `items.json` `useGameUnitLoot` turns this off.
3. If none of that resolved: `normalLootTable` (regular enemies) or `bossLootTable` (bosses) of `items.json`.

Game entries named `..._normal`, `..._difficult` and `..._lethal` only count at the difficulty set in `items.json`
(`dungeonDifficulty`).

## Testing

In the game chat: `/loot` (regular enemy), `/loot boss 3` (tier 3 boss), `/loot tutorialwalkerdungeontreasure`, `/bags` (your
bags in the world and the loaded tables) and `/clear_bags`.

## Crafting ingredients (`ingredients\`)

`extra` tables with the ingredients of the Workshop recipes (`docs\crafting.md`; the steels come from the Pub's bounties,
`docs\quests.md`), dropped as ingredient pickup bags (`ingredient_<id>_x<N>_ingpickup`: the amount goes to the wallet when picked
up). The original rates are not in the client; where each ingredient came from is in its text in the game.

| File | What drops |
|---|---|
| `copper.json` | Copper: 35% of regular enemies in the open world, 15% in dungeons (1, 3, 5 or 10 by tier); bosses 15 or 25 |
| `dungeon_catalysts.json` | `catalyst_D_<x>` in the dungeon `Dungeon<X>`: regular 4% (1), bosses 3 or 5 |
| `island_catalysts.json` | `catalyst_O_*` by world region (Mecha Hunting Grounds = `lowlands` ... Imperial Palace = `highmountains`): regular 5% (1), bosses 3 |
| `boss_catalysts.json` | boss-arena catalysts `B1` / `B2` / `B3` (by boss tier) from every boss, Soul Crystal (`E`) from half of the world bosses, Meowzanium (`M`) from the final-boss dungeons |

## meowzaDB tables (`meowzadb\`)

One table per unit (`drops_<templateName>`, listed in `units`) with the drop rates of [meowzaDB](https://meowzadb.com/database/):
40 bosses and minibosses (world bosses of The Island, dungeon bosses and minibosses, Godleader Meowza 1 and 2). meowzaDB says its
rates are datamined, based on a pattern or estimated from observation (none could be datamined after 2019/11).

- Each drop is its own roll: rate 0.2 = 20%; 1 or more = that many guaranteed copies (1.25 = one copy and 25% of a second).
- Drops with separate Normal / Difficult / Lethal rates have one roll per difficulty; drops with one rate count on every one.
- Obsolete crafting gems (`craft_*gem`) drop the ingredient pickup the client turns them into. 0% entries and ids that are not
  items of build 201219 (`iron`) are left out and listed in the header of the file.
- These units no longer get the generic `dungeon_miniboss` / `boss` loot (tier items, health, scrap).

The files were generated once from meowzaDB's unit pages (`https://meowzadb.com/unit/<templateName>`): edit them by hand (the
comment at the top of each still says the script can be rerun; it cannot).
