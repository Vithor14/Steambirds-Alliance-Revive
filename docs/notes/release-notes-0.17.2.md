# Steambirds Alliance Revive 0.17.2

**Status: released (16/12/2026).** English notes for GitHub. Full log: `docs/notes/update-notes-0.17.2.md`.

On top of 0.17.1. Client **201219.1413** and plugin **Steambirds Quieter 1.37.0** are unchanged.

## The Dig

- **The Deep Leviathan flies like the War and Super Relics:** it comes in from behind, flies beside the drill at its speed, and when it leaves its room it turns away and is gone.
- **The Deep Leviathan and the Stone Worm launch the turrets' missile at the drill** every 7 seconds. It can be shot down.
- **The Stone Worm is a formation** (the head and six chained segments that blow up with it).
- The map's tuning: rocks take 17 seconds, drones heal 50 a second, mines wake at a longer distance. A Steel Borer waits at the entrance and a drone in the first cave.
- Strafing grunts and spotters shoot only at pilots in reach.

The Dig is still off by default, and its fights are reconstructions.

## Open world

- **No more frozen trains:** the shield convoy's head no longer swaps itself into its own body over and over. The Ghost Train and the Robot Snake lose all their cars with their leader.
- **Unit limits:** one player may keep up to 600 enemies from spawn sites, the world 1500, and a map region 400 (new `maxAlivePerRegion`). Players near each other share one limit. The Zookeeper no longer stacks fences on one corner.
- **Frequency of each enemy:** Server > Open world > Enemies of each biome has a *Frequency* column, so weak enemies can be common and strong ones rare. The pieces of a formation are no longer listed there.
- **Server > Open world > Map draws the safe zone around the boss arenas.**
- The Time Ghost's minute hand and the Ambassador's body formation were tuned.

## Fixes

- Portal items with no art are not dropped any more, which threw a client error.
- Saving an account, inventory, social or store file tries again when Windows refuses for a moment, so XP and items are not lost.
- A `network.json` with a repeated UDP port only resets the repeated one.
- A formation link that names a piece the formation does not have is reported in the server log and in the Formation tab.

## Updating from 0.17.1

The update brings the release's maps, enemy AI, formations, rooms and loot tables. If you changed one of them, your copy goes to `server\_backup\update-<date>`. Your own files, accounts and settings stay, so the new options of the open world are in Server > Open world for you to set.

The Dig's changes were checked on the server code and in the editor, not played in the game yet.
