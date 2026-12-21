# Steambirds Alliance Revive 0.17.0

**Status: released (14/12/2026).** English notes for GitHub. Full log: `docs/notes/update-notes-0.17.0.md`.

On top of 0.16.0. Client **201219.1413** is unchanged. Plugin **Steambirds Quieter 1.37.0**: PLAY installs it.

## Setup and updates

- **First run is one window** with three steps: download the game, set up, play. It says what will happen before the game opens to prepare the files, and the game's chat shows the progress meanwhile.
- **Preparing the files no longer touches your accounts.** It runs on the test server, on one map of its own.
- **Updates now bring the release's maps, enemy AI, formations, rooms and loot tables**, not only the new files.
- **RecompLauncher** no longer asks for the game folder.

## The Dig and dungeons

- Enemies and turrets that never appeared are back; enemies appear when the drill reaches their room.
- Turrets stand on stone towers and launch a faster missile every 7 seconds that can be shot down, mines and healing show the game's signs, and the Buried Guardian backs down the last tunnel.
- Dungeons no longer lose enemies to the unit limit.

## Formations and open world

- A unit with a formation always comes with it, and formations and bosses are born whole.
- No ordinary group spawns next to a boss arena (the host sets the distance).
- The Ghost Train has its cars and a straight track.
- The Robo Bomber's bombs land on an arc.

The fights and the rules of The Dig are reconstructions.

## Editors

- **Map editor:** the tools are in groups with icons; a **Selection** tab for the selected enemies (room, position, delay, bullet limit, a second unit on the same spot); a unit type can attack another unit; the side panel is in sections.
- **Room editor:** the selected room has its own header with Edit, Duplicate and Delete.
- **Enemy AI:** a card for the selected state, a list that shows what each state does, and how close each way out is in the simulator.
- **Formation:** the simulator runs the real AIs, the states have a graph, and the rows read at a glance.

## Updating from 0.16.0

The first start of 0.17.0 brings `maps`, `ai`, `procedural_dungeons` and `loot_tables` up to date. It cannot yet tell your changes from old release files, so **every release file that differs is replaced**, with a copy in `server\_backup\update-<date>`. Your own files, accounts and settings stay. If you changed a map or an enemy of the release and want it back, take it from that folder, and save it under another name so that later updates leave it alone.

The server and the game changes of this release were not played yet.
