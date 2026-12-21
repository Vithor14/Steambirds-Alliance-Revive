# Steambirds Alliance Revive 0.17.1

**Status: released (15/12/2026).** English notes for GitHub. Full log: `docs/notes/update-notes-0.17.1.md`.

On top of 0.17.0. Client **201219.1413** and plugin **Steambirds Quieter 1.37.0** are unchanged.

## The Dig

- **New layout by Ulisesvolador**, built on the previous one: a much longer fight with 18 rooms, more turrets, mines and grunts, 31 wall blocks to break and a storage carrier at the entrance.
- **Grunts and spotters make strafing runs.** Grunts fly down the passage against the drill; War and Super Relics come from behind and fly beside it at its speed. All of them shoot the whole way, then turn away and leave.
- Turret missiles trail smoke.

The map file is now `dungeon_rescue_by_ulisesvolador`; existing installs are pointed to it by themselves. The Dig is still off by default: the host turns it on. It is a reconstruction.

## Other dungeons and enemies

- Bomb Factory: a new room and destroyable walls in a loot depot. New host settings for new installs only.
- The Ghost Ship sends its second ring of Skulls a little later.

## Editors

- **Enemy AI:** a new movement, **Fly a straight course**, that walls, rooms and other enemies do not bend; the condition **Outside its room by**; a state that **leaves the game**.
- **Map editor:** **Flies in from** now picks a side of the unit's own point (V+, V-, U+, U-), in every dungeon.
- **Fixed:** a new AI of a dungeon unit is saved in that dungeon's folder, **Move to folder** is a list, and **Open folder** opens the folder of the open file.

## Updating from 0.17.0

The update replaces the release's maps, enemy AI, rooms and loot tables that changed. If you edited one of them (The Dig's map, for example), your copy goes to `server\_backup\update-<date>`. Your own files, accounts and settings stay.

The strafing runs were not played in the game yet.
