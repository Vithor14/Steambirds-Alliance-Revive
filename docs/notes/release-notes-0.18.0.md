# Steambirds Alliance Revive 0.18.0

**Status: released (20/12/2026).** English notes for GitHub. Full log: `docs/notes/update-notes-0.18.0.md`.

On top of 0.17.3. Client **201219.1413**. Plugin **Steambirds Quieter 1.42.1**: PLAY installs it.

## Thanks

**Thank you, Melchi ([@Melchi88](https://github.com/Melchi88)).** Pull request [#14](https://github.com/Vithor14/Steambirds-Alliance-Revive/pull/14) is the main work behind this release: it rebuilds Kai's fight, adds the new Enemy AI options used by it, and stops boss minions from farming loot. Pull request [#13](https://github.com/Vithor14/Steambirds-Alliance-Revive/pull/13) also brought event-boss guidance and arenas, first released in 0.14.1 and included by this update.

## Kai

- Kai has a reconstructed fight: a shielded Hydrosphere, Water Serpents, Tidal Cannons, Timed Bombs and Sirens, then a triangle of bubbles, dashes at 75%, 50% and 25% health, and Tidal Destroyer lanes.
- From 50% health the first phase comes back upgraded, with orbs, spear missiles, hands and grenade hands. The fight was played in the game.

## Enemy AI

- New options: reload guns, shots per burst, lock on one player, guns on death, a downed state, blasts, warnings, a second effect, shared summon timers, harmless guns, even-paced orbits, and more.
- `/guntest` shows one gun mount of a unit. `/enemy` takes a game unit name. `/god effects` keeps status effects. `/eventboss` points the quest arrow at the boss.

## Loot and chat

- Summons, formation pieces and boss minions drop only health and steam packs (`bossMinionLoot`, default `packs`).
- The Console page lists every server command, with its arguments.

## Launcher

- Settings > Units sets the default AI of every unit and groups the units that belong to no dungeon and no biome.
- Settings is regrouped: General, Game, This PC, Units, Folders and files. The notes wrap to the window. Folders and files opens every host settings file.
- `Build launcher.ps1` asks which copy to keep when `Server\` and the testing copy differ.
- The Enemy AI and Formation tabs open on a scaled screen.

## Server and plugin

- Enemies keep their distance with a grid. A mine or a bomb goes off on any live plane in reach. A hit or a position that is not a finite number is ignored.
- An unreadable account or inventory file is kept aside and the login is refused, instead of being replaced by an empty file.
- Plugin 1.42.1: the storage shortcuts no longer stop the rest of the plugin, so the island mission, the radar, the GIF recorder and the storage scrap key start again. The spear missiles' sparks are drawn at the engine.

## Updating from 0.17.3

The update brings the release's maps, enemy AI, formations, rooms and loot tables. If you changed one of them, your copy goes to `server\_backup\update-<date>`. Your own files, accounts and settings stay.

Kai's fight was played in the game. The launcher Settings pages were checked in the launcher window. The plugin fix was seen in the BepInEx log.
