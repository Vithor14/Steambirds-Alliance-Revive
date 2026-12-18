# Steambirds Alliance Revive 0.17.3

**Status: not released.** Changes for 0.17.3 go here until the release.

Base: 0.17.2 (16/12/2026). Client **201219.1413**. Steambirds Quieter **1.38.0** (was 1.37.0).

## Fixes

- **Spanish and French Mission Transport sign.** The game's own translation wrote a text tag as `<size = 100%>`, which the game cannot read, so the sign over the carrier showed the tag itself. Steambirds Quieter 1.38.0 puts such tags right as the game reads its texts (`TextTagFix.cs`). Every player needs the new plugin.
- **Settings pages cut off without a scroll bar.** With the launcher opened maximized, Server > Network and multiplayer showed no scroll bar and cut off its last part (*Other*). The settings pages now work the scroll bar out again when they come on screen.

## Map editor

- **Test loadout can max the pilot.** Tools > Test loadout has **God items** and **Plane upgrades**, both on when nothing was saved. God items wears `engine_god` and `armor_god` (the game marks them obsolete; the list offers them anyway) and stacks `upgrade_god` to the plane's upgrade cap. Plane upgrades stacks every other plane upgrade to that cap. A stat `upgrade_god` already fills is left to it. The guns stay tier 10, or whatever the loadout picked. Turn a switch off and save to test ordinary equipment. The test server applies this at every login (`maptest\loadout.json` `godItems` and `maxUpgrades`; a missing file means both on).

## Open world

- **Generated island names.** The original islands were named on the server (Albatross Island, Cassin's Guyot, Graham Peninsula). The client never stored that list, and the portal drew the server's name with the players and the limit, as in "Graham Peninsula (6/60)". Server > Open world > World settings > **Generated island name** (`world.json` `generatedName`, off by default) builds a name in that style from the world seed (`Shared\Maps\IslandNames.cs`). The same seed always gives the same name; a new seed gives a new one. Players see it on the Nexus portal, in the island mission ("Free <name> from Imperial control") and on the friend list. Off, the written World name is used, as before. The line under the map shows the name of the current seed. An older `world.json` gains the switch, off, the next time the server or the Open world page starts.
