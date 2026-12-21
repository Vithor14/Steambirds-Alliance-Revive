# Steambirds Alliance Revive 0.17.3

**Status: released (18/12/2026).** English notes for GitHub. Full log: `docs/notes/update-notes-0.17.3.md`.

On top of 0.17.2. Client **201219.1413**. Plugin **Steambirds Quieter 1.41.0**: PLAY installs it.

## The Dig

- **Mission panel:** entering shows "Defend the Drill" and its five goals. It leaves when the drill is destroyed or every goal is done. Needs the new plugin.
- **Repair drones shoot the drill** to heal it, and leave for the entrance when it is full.
- **Stone Worm:** only the last segment can be hurt. The next one opens 1 second later, up to the head. If the head dies, any segment left blows up.
- **Buried Guardian:** shields for 15 seconds at 90, 80, 70, 60 and 50 percent of its health. At the end of the tunnel it launches turret missiles and magnet bombs at the drill.
- Spawns follow the drill. A grunt or spotter that would appear on a pilot is moved ahead. After the drill dies, the map stays 18 seconds.

A new install has The Dig on. Its fights are reconstructions. An existing `dungeons.json` keeps the host's own switch.

## Client

- **Storage window:** right-click moves an item to the other inventory, and the scrap key recycles the storage. Each has a switch.
- The chat filter can be turned off. The Spanish and French Mission Transport sign no longer shows a broken text tag.

## Editors

- Selection says how long a unit takes to fly in. The test loadout can max the pilot and set each plane upgrade.
- The Enemy AI simulator draws visual effects, shields and engine trails. A transition can wait until a route is finished.

## Open world and fixes

- Optional generated island name from the world seed (`generatedName`, off by default).
- The Alpha Dog keeps its shield. Maximized settings pages get their scroll bar back.

## Updating from 0.17.2

The update brings the release's maps, enemy AI, formations, rooms and loot tables. If you changed one of them, your copy goes to `server\_backup\update-<date>`. Your own files, accounts and settings stay.

The Dig's changes were checked on the server code and in the editor, not played in the game yet.
