# Steambirds Alliance Revive 0.17.1

**Status: released (15/12/2026).** English notes for GitHub: `release-notes-0.17.1.md`. Later changes go to `update-notes-0.17.2.md`.

Base: 0.17.0 (14/12/2026). Client **201219.1413**. Steambirds Quieter **1.37.0**.

## The Dig

- **New layout**, a reconstruction by Ulisesvolador using the previous one as a base: 18 rooms (15), many more turrets, mines and grunts, 31 wall blocks (4 gates), six checkpoints with Repair Drones and supplies, two places to come back to, and a storage carrier at the entrance. The drill goes down `u = 1.5`.
- **Strafing runs:** the grunts fly in from the far end and cross the passage against the drill, shooting all the way; the War and Super Relics come from behind, fly beside the drill at its speed and wait when it waits. Both turn 90 degrees away once out of their room and leave the game.
- The turret missiles trail smoke.
- The map's values carry every number The Dig reads, under the current names.
- The map is now `maps\dungeon_rescue_by_ulisesvolador.json` (was `dungeon_rescue.json`). An install whose `dungeons.json` still names the old file is pointed to the new one when the update removes it, unless the host keeps a map of their own under that name.
- A `_by_<author>` at the end of a map's name is not part of the dungeon's name in the editors.
- The Dig is still off by default in `dungeons.json`.

## Other game content

- **Bomb Factory (procedural):** a new common room (assembly line) and destroyable walls in the large loot depot. Its host settings change too (the workers use `generic_turret`, the doors are random, more corridors, loops); an install that already has the file keeps its own.
- **Ghost Ship:** the second ring of Skulls comes after 20 seconds instead of 15.

## Dungeons and map editor

- **Flies in from** (map editor, unit type) now names a side of the unit's own point: **From V+**, **From V-**, **From U+** or **From U-**. The unit appears 100 units away on that side, flies straight to its point and slows down to its own speed as it gets there, so it takes the same time wherever the point is. Before, it came from an end of The Dig's route, and the time depended on where the point was.
- It works in every dungeon, not only on a map with a drill, and the fields are now in their own *Flying in* section of the Combat tab.
- A unit that does not move on its own (a turret) flies in too.
- The default speed before slowing down is 30 (it was 10). The map value is now `flyInSpeed`; `drillFlyInSpeed` is no longer read.
- Maps made with 0.17.0: `end` and `rocket` are read as V+, `start` as V-. `ends` (alternating) and `pop` are gone: those units appear at their point.

## Enemy AI

- New movement **Fly a straight course**: one straight line that the room, the walls and the other enemies do not bend, along the way the unit flew in, with an optional single turn (left, right or away from the middle of its room) and **Keep pace with the drill**. *Keep going straight* stayed as it was: it is held inside the room and every push of a neighbour stays, which is why units made with it curved in the air.
- New condition **Outside its room by** and new state option **Leaves the game when it starts** (the unit vanishes: no XP, no loot, no wreck).
- Two AIs made with them for The Dig: `escortgrunt_strafe_ai` and `escortspotter_escort_ai`.
- Saving a new AI of a dungeon unit goes to the folder of that dungeon, also when the unit was sent from the map editor or picked in *All game units* (it went to `world`).
- *Move to folder* is a list of the folders, not a text box.
- *Open folder* shows the folder of the open file with the file selected, in Enemy AI and in Formation.
