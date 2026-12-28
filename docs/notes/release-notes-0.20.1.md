# Steambirds Alliance Revive 0.20.1

**Status: not released.** English notes for GitHub. Full log: `docs/notes/update-notes-0.20.1.md`.

On top of 0.20.0. Client **201219.1413**. Plugin **Steambirds Quieter 1.46.0**.

## Thanks

**Thank you, Melchi ([@Melchi88](https://github.com/Melchi88)).** Pull request [#16](https://github.com/Vithor14/Steambirds-Alliance-Revive/pull/16) rebuilds the Jinn and Rei fights, adds the Enemy AI options they use, keeps common enemies out of boss arenas, and makes a dungeon key summon a drop ship.

**Thank you, Yebin.** Iron Lair is played on Yebin's arena (`dungeon_sneezy_by_yebin`).

## Game

- **The first mission no longer keeps you out of Rebel City:** you can go back before destroying the 3 Scavenger Convoys, and the mission waits for you with its count.
- Iron Lair is played on Yebin's arena (`dungeon_sneezy_by_yebin`). The earlier map stays available. A server that already has its own `dungeons.json` keeps the map that file names until the host picks the new one in *Server > Maps and dungeons*.
- When SN-Z dies in Iron Lair, the wreck it leaves faces the same way the boss was facing. The heading is on the boss AI (*When it dies*), so it can be changed.
- SN-Z throws its mines forward. Each mine shows an orange warning circle until it arms, then a red jagged ring, and goes off when a player flies into that ring.
- **Dungeon keys summon a drop ship:** it comes up under your plane, opens its doors and waits 60 seconds for everybody in the Nexus, then leaves. Fly into it to go to the dungeon.
- **Common enemies stay out of the boss fights:** in the open world, near a living boss's arena they turn around and fly away.
- **Time to loot:** after an event boss is killed, no enemy or boss spawns near its arena for 5 minutes.
- **Boss deaths:** bosses that leave a wreck play the game's light-beam prelude before the final explosion.
- **Bosses fly where they mean to:** a boss is no longer shoved off its way by the units it summoned.
- **Klaxon, Defense Bug and Poison Farmer use their own AI:** in the open world they ran a plain chase unless the host had picked one. The Poison Farmer now releases Defense Bugs. The same goes for a Scavenger Scanner or a Riflepup that appears without its leader.
- **Jinn** is rebuilt as four shielded phases: his Flame Disc and its small discs, Holy Serpents, Jinn Infernos, then a burn window after each disc is destroyed.
- **Rei** is rebuilt as a shielded loop that runs four times: Defence Orbs, storm clouds, the Defence Grid, shield planes and lightning bolts.

## Editors

- **Map editor, AI in one step:** a new unit type starts with *Use this unit's default AI*, which runs what Settings > Units shows for the unit (your pick, its formation, its own AI or the default), so no AI has to be chosen unit by unit. Hosts of procedural dungeons have the same choice for each unit.
- **Enemy AI:** the unit list shows in green the units whose AI is ready (the *Ready* column of *Settings > Units*).
- **Enemy AI:** *Only vanish* lets a state send away the summons of one unit only, and *Stays near home* keeps a unit on its ground.

## Launcher

- The welcome page and the update log no longer show stray asterisks around italic names.
- The Enemy AI editor's *Warning effect* now works like *Visual effect*: after you run `SteambirdsGameFiles.exe` again, the list shows a picture of each short effect, and the simulator draws the warning on the unit.
- In the Room editor, *Undo* (Ctrl+Z) puts back a room that *Delete* removed, while the launcher is open.
- The help no longer stops with "Out of memory" while an animated diagram draws a circle that is still almost nothing (the exit of the map editor's dungeon picture, among others).
- `world.json` `bossArenaFleeDistance` and `eventBossQuietSeconds`, and `dungeons.json` `keyCarrierSeconds` are new settings; older files get them by themselves.
- `/maxstats` puts the stat upgrades of your current plane at its class caps. `/enemy`, `/spawn`, `/guntest`, `/wreck` and the waves now place units around your plane in the open world.

## Updating from 0.20.0

Run `SteambirdsGameFiles.exe` again (the launcher's Set Up does it) so the warning-effect pictures are drawn.

The update brings the release's maps, enemy AI, formations, rooms and loot tables. If you changed one of them, your copy goes to `server\_backup\update-<date>`. Your own files, accounts and settings stay.
