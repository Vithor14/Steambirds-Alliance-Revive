# Steambirds Alliance Revive 0.17.3

**Status: not released.** Changes for 0.17.3 go here until the release.

Base: 0.17.2 (16/12/2026). Client **201219.1413**. Steambirds Quieter **1.37.0**.

## Open world

- **Generated island names.** The original islands were named on the server (Albatross Island, Cassin's Guyot, Graham Peninsula). The client never stored that list, and the portal drew the server's name with the players and the limit, as in "Graham Peninsula (6/60)". Server > Open world > World settings > **Generated island name** (`world.json` `generatedName`, off by default) builds a name in that style from the world seed (`Shared\Maps\IslandNames.cs`). The same seed always gives the same name; a new seed gives a new one. Players see it on the Nexus portal, in the island mission ("Free <name> from Imperial control") and on the friend list. Off, the written World name is used, as before. The line under the map shows the name of the current seed. An older `world.json` gains the switch, off, the next time the server or the Open world page starts.
