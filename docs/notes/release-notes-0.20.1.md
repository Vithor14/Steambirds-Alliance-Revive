# Steambirds Alliance Revive 0.20.1

**Status: released (27/12/2026).** English notes for GitHub. Full log: `docs/notes/update-notes-0.20.1.md`.

On top of 0.20.0. Client **201219.1413**. Plugin **Steambirds Quieter 1.46.0**.

## Thanks

**Thank you, Melchi ([@Melchi88](https://github.com/Melchi88)).** Pull request [#16](https://github.com/Vithor14/Steambirds-Alliance-Revive/pull/16) rebuilds the Jinn and Rei fights, adds the Enemy AI options they use, keeps common enemies out of boss arenas, and makes a dungeon key summon a drop ship.

**Thank you, Yebin.** Iron Lair is played on Yebin's arena (`dungeon_sneezy_by_yebin`).

## Game

- **The first mission no longer keeps you out of Rebel City:** you can go back before destroying the 3 Scavenger Convoys.
- **Jinn** is rebuilt as four shielded phases: Flame Disc, Holy Serpents, Jinn Infernos, then a burn window after each disc is destroyed.
- **Rei** is rebuilt as a shielded loop that runs four times: Defence Orbs, storm clouds, the Defence Grid, shield planes and lightning bolts.
- **Iron Lair** is played on Yebin's arena. A server with its own `dungeons.json` keeps its map until the host picks the new one in *Server > Maps and dungeons*.
- **SN-Z** throws its mines forward: an orange circle until the mine arms, then a red jagged ring that sets it off. Its wreck faces the way the boss was facing.
- **Dungeon keys summon a drop ship** under your plane: it waits 60 seconds for everybody in the Nexus. Fly into it to go to the dungeon.
- **Boss fights:** common enemies near a living boss's arena turn around and fly away, and bosses are no longer shoved off their way by what they summoned.
- **Time to loot:** after an event boss is killed, nothing spawns near its arena for 5 minutes.
- **Boss deaths:** bosses that leave a wreck play the game's light-beam prelude before the final explosion.
- **Klaxon, Defense Bug and Poison Farmer use their own AI** in the open world instead of a plain chase, as do a Scavenger Scanner or a Riflepup without its leader. The Poison Farmer now releases Defense Bugs.

## Editors

- **AI in one step:** a new unit type of a map starts with *Use this unit's default AI*, what *Settings > Units* shows for the unit. Hosts of procedural dungeons have the same choice.
- **Enemy AI:** the unit list shows in green the units whose AI is ready. *Warning effect* has a picture of each effect, and the simulator draws it. *Only vanish* and *Stays near home* are new.
- **Simulator:** dragging the mouse no longer freezes the test, which showed with the heavy bosses.
- **Room editor:** *Undo* (Ctrl+Z) puts back a room that *Delete* removed.

## Launcher and server

- **World map:** *Spawn event boss* (button and right click) calls Jinn, Rei, Kraken and the other event bosses, to try them.
- The help no longer stops with "Out of memory" on some animated diagrams, and the welcome page shows no stray asterisks.
- New settings: `bossArenaFleeDistance` and `eventBossQuietSeconds` (`world.json`), `keyCarrierSeconds` (`dungeons.json`). Older files get them by themselves.
- `/maxstats` puts the stat upgrades of your plane at its class caps. `/enemy`, `/spawn` and the waves now place units around your plane in the open world.

## Updating from 0.20.0

Run `SteambirdsGameFiles.exe` again (the launcher's Set Up does it) to get the warning-effect pictures.

The update brings the release's maps, enemy AI, formations, rooms and loot tables. If you changed one of them, your copy goes to `server\_backup\update-<date>`. Your own files, accounts and settings stay.
