# Steambirds Alliance Revive 0.14.1

**Status: released (10/12/2026).** English notes for GitHub. Full log: `docs/notes/update-notes-0.14.1.md`.

On top of 0.14.0 (08/12/2026). Client **201219.1413** is unchanged. Plugin **Steambirds Quieter 1.34.0**: the same features as in 0.14.0, but it now reports its real version, so PLAY installs it in the game by itself on a PC that still has 1.33.0.

## Thanks

**Thank you, Melchi ([@Melchi88](https://github.com/Melchi88)).** Pull request [#13](https://github.com/Vithor14/Steambirds-Alliance-Revive/pull/13) is the part of this update that makes the open world's event bosses easier to meet: pilots see them at any distance, the quest pointer leads to them, and Kai, Jinn and Rei fight on an arena of their own. His pull request also fixed the version the plugin reports.

## Open world

- **Event bosses can be found.** Every pilot knows an event boss at any distance (its arrow on the radar), and while one is alive the quest pointer at the edge of the screen shows the nearest one, with its picture and distance. Both are settings of the World settings page.
- **Kai, Jinn and Rei fight in an arena.** Ground of its own is painted under the boss where it appears, for every pilot, and stays until the world is built again. The tile is a reconstruction (`egyptianboss`).
- **The starting beach has enemies again.** The safe zone around the spawn is 30 units, not 70, so the City Ruins beach gets its spawn sites. A host that already has a `world.json` keeps its own value: change it in Server > Open world > Enemies.
- **The Map tab draws what the settings do.** A *Show on the map* row: the safe zone, the spawn sites per biome, the reach of an enemy group at the mouse, the world edge and the carrier distance.

## Enemy AI

- **New options for the AI of a unit.** Fly an arc, sway, turn to the player or away or at random, become another unit, wait for the summoner's state, and cut a formation chain behind the piece that died. A summon line says which way its units point and a *ring* place fills fixed slots.
- **Four world units use them:** the Rhino, the Bomb Kitten, the Catipede and the Pufferfish (reconstructions from a description of the fights).
- **25 more AIs and 3 formations ship** for the Bomb Factory and the open world, and a checklist of every unit by biome and dungeon (`docs/enemy-ai-checklist.md`).
- **The editors show more.** The speed and spin fields show the unit's own numbers beside the box, the simulator draws the facing cone, the Formation simulator zooms and moves, and a new enemy type or formation is named after its unit.

## Launcher

- **Reset to defaults** on the Server pages that keep settings: it lists what differs, asks first, changes only those keys and keeps a copy in `server\_backup`.

## Gameplay

- **Dropped items land in a half circle below the plane**, so bags never stack and the plane does not pick them up again.
- **The welcome line in Rebel City is correct again.** It said buying did not work; the stores sell.

## First run

- **A PC that never ran the game no longer stops at the language picker and the EULA** when `SteambirdsGameFiles.exe` draws the editor pictures.
- **BepInEx's own log window no longer opens with the game.**
