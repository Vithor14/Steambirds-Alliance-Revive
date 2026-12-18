# Steambirds Alliance Revive 0.17.3

**Status: not released.** Changes for 0.17.3 go here until the release.

Base: 0.17.2 (16/12/2026). Client **201219.1413**. Steambirds Quieter **1.38.0** (was 1.37.0).

## Fixes

- **Alpha Dog shield.** The Star Dog leader's formation shielded him while a piece named `m1` was alive. A counted member has no piece of that name (the dogs are `m1#1` through `m1#8`), so the link never fired and the leader had no shield. The shield now holds while any dog of that role is alive.
- **Spanish and French Mission Transport sign.** The game's own translation wrote a text tag as `<size = 100%>`, which the game cannot read, so the sign over the carrier showed the tag itself. Steambirds Quieter 1.38.0 puts such tags right as the game reads its texts (`TextTagFix.cs`). Every player needs the new plugin.
- **Settings pages cut off without a scroll bar.** With the launcher opened maximized, Server > Network and multiplayer showed no scroll bar and cut off its last part (*Other*). The settings pages now work the scroll bar out again when they come on screen.

## Map editor

- **Flying-in time on Selection.** Under Delay after that, the Selection tab says how many seconds a unit that flies in takes to reach its point. The time uses its flying-in speed and its own speed: full speed for the first 70 units, then it slows down over the last 30, the same way the server flies it (`Shared\Maps\ArriveDirections.cs`). A unit that does not fly in says it appears at its point.

- **Test loadout can max the pilot.** Tools > Test loadout has **God items** and **Plane upgrades**, both on when nothing was saved. God items wears `engine_god` and `armor_god` (the game marks them obsolete; the list offers them anyway) and stacks `upgrade_god` to the plane's upgrade cap. Plane upgrades stacks every other plane upgrade to that cap. A stat `upgrade_god` already fills is left to it. The guns stay tier 10, or whatever the loadout picked. Turn a switch off and save to test ordinary equipment. The test server applies this at every login (`maptest\loadout.json` `godItems` and `maxUpgrades`; a missing file means both on).

## The Dig

- **Spawn times follow the drill.** In a room that wakes when the drill enters it, the clock starts at the room's `minV`. The drill moves at 1 unit a second straight up +v, so the seconds until it reaches a point are that point's v minus the room's start. Grunts appear 14 seconds before that, spotters 2 seconds before the drill draws level with them, and mines and turrets 20 seconds before. A wait that would be negative is left off, so the unit appears when the room wakes. Grunts, spotters and mines that were listed on the Entrance (that room wakes when a pilot comes in) and stood in a later cave now belong to the cave they stand in, so their clock is the drill. The time the drill spends chewing a wall is not part of the wait.

## Open world

- **Generated island names.** The original islands were named on the server (Albatross Island, Cassin's Guyot, Graham Peninsula). The client never stored that list, and the portal drew the server's name with the players and the limit, as in "Graham Peninsula (6/60)". Server > Open world > World settings > **Generated island name** (`world.json` `generatedName`, off by default) builds a name in that style from the world seed (`Shared\Maps\IslandNames.cs`). The same seed always gives the same name; a new seed gives a new one. Players see it on the Nexus portal, in the island mission ("Free <name> from Imperial control") and on the friend list. Off, the written World name is used, as before. The line under the map shows the name of the current seed. An older `world.json` gains the switch, off, the next time the server or the Open world page starts.
