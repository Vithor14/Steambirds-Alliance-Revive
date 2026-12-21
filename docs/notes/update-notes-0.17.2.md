# Steambirds Alliance Revive 0.17.2

**Status: released (16/12/2026).** English notes for GitHub: `release-notes-0.17.2.md`. Later changes go to `update-notes-0.17.3.md`.

Base: 0.17.1 (15/12/2026). Client **201219.1413**. Steambirds Quieter **1.37.0**.

## The Dig and dungeons

- **Deep Leviathan flies like the spotters.** It comes in from behind (the unit type flies in from V-), flies one straight line beside the drill at the drill's speed, waiting when the drill waits, and when it leaves its room it turns 90 degrees away from the middle and is gone. The three Leviathan missiles under half health stay. A miniboss that leaves is not killed: the room counts it as gone.
- **The Deep Leviathan and the Stone Worm launch the turrets' missile at the drill** every 7 seconds (20 damage, goes through walls, can be shot down). Checked on the server code with a drill: a Leviathan alone costs the drill about 20 health every 7 seconds.
- **The Stone Worm is a formation** (`escorttrain1_stone_worm`: the head and six chained segments that blow up with it) instead of loose segments in the map; its head circles slowly at first.
- **The map's numbers** (the maker's tuning): a rock takes 17 seconds (30), the drill's head reaches 5 (6), a drone heals 50 a second (25) and spends 0.3 of its health per point (1). Mines show their ring at 5 and fly at 3.5 (3.5 and 3). A Steel Borer waits at the entrance and a drone in the second half of the first cave.
- **Strafing grunts and spotters shoot only at pilots in reach** (they fired all the time).
- **Time Ghost:** the minute hand's second state fires its gun 4 only (it fired guns 0 to 3).
- **Ambassador body (optional formation):** its leader runs `ambassador` and its pieces `ambassador_cat_inner` and `ambassador_cat_outer`, patrolling.

## Fixes

- **Open world, first biome: the trains no longer freeze.** The head of the shield convoy (`world_train_head`) had a state that turned the unit into its own body ("becomes" trainA01, same AI, same state). The swap hid the unit, showed it again, and the new AI started in that same state and swapped it again, about once a second: the train stood still with its front shaking. The state no longer has "becomes", and the server now ignores any "becomes" that points at the unit's own body (same game unit, same AI) and says so once in the log.
- **Graveyard: Ghost Train pieces die with their leader.** The formation `trainb01_ghost_train` listened for the death of `m1`, but a member with a count has no piece called `m1` (its pieces are `m1#1`, `m1#2`...), so the link never fired. It now listens to any piece (`died: any`, `killBehind`): a piece that falls takes the ones behind it, and the leader's death takes every car.
- **Robot Snake (`bonesnake01_robot_snake`):** the same kind of dead link (`died: "leader,m2"` is not a piece name). It is now two links, the leader's death and the tail's death, each killing the whole snake.
- **Formation links are checked.** A link that names a piece the formation does not have is reported: in the server log (`formation: ...`) and in the Formation tab's Problems list, with the pieces the name was probably meant for.
- **Loot: no more client errors from the UFO's portal drop.** `dungeon_space` and the other portal items have no art in the game's config, so the client threw an error (`ItemIcon.Render`, null art name) when their bag appeared. Items with no art are not dropped; the log says so once.
- **Saves retry.** Writing an account, inventory, social or store file now tries again a few times when Windows refuses for a moment ("Access to the path is denied"), and writes over the file as a last resort, so XP and items are not lost.
- **`network.json` with a repeated UDP port** (an older file had `combatSimPort` equal to `dungeonPort`): only the repeated port goes back to its default; the other ports stay as the host wrote them.

## Open world: unit limits

- **Higher limits.** One player (or group) may keep up to 600 enemies from spawn sites (was 320), the whole world 1500 (was 480), and `maxAlive` goes up to 300 (was 130). The instance limit is now the spawn sites' limit plus 300 for what the units make themselves (summons, formation pieces, event bosses), so a full world no longer refuses a Zookeeper's fence, a Ninja's grenade or a boss's minions (the log had thousands of "limit of N living enemies ... not created").
- **Players together share one limit.** Players within the spawn distance of each other (directly or through another player) are one group and share one `maxAlive` count; three players in the same place no longer make three times the enemies. The world limit counts groups, not players.
- **A limit per map region.** New `world.json` > `enemies` > `maxAlivePerRegion` (default 400, 0 = off): the most enemies from spawn sites one region keeps at once, whoever is in it. Server > Open world > Enemies > Counts has it.
- **Zookeeper:** it no longer leaves a second Laser Fence on a corner that already has one. A unit left "here" is skipped when a living unit of the same type stands within 2.5 units (the Zookeeper walks its square again and again; every lap stacked another fence).
- **Server > Open world > Map: the safe zone around boss arenas is drawn.** A new box, *Arena safe zone*, draws a pink dashed zone around each arena (the arena's square grown by `bossArenaSafeZone`, so a bigger diamond, not a circle: the server measures from the sides of the square). The same pink sample sits beside *Safe zone around boss arenas* in World settings, the zone follows the field before Save, the key in the corner names it, and the tooltip says when the pointer is in one. It is on by default on a new install; on an old one, tick the box.

## Open world: frequency of each enemy

- **Frequency per enemy.** Server > Open world > Enemies of each biome has a *Frequency* column and a *Frequency* box in the panel (world-enemies.json > a region > `frequency`, `{ unit: number }`). 1 is the normal chance, 0.25 a quarter as often, 3 three times as often, 0 never: weak enemies can be common and strong ones rare. A group is picked by the mean frequency of the units that start it, and inside a group each unit is picked by its own number; the group rows show the chance each has (a percentage). With nothing set every group has the same chance as before. It works on the game's own groups, with no need to turn them into your own list.
- **The pieces of a formation are no longer listed.** The train's cars, the snake's segments and the like come with their leader, so the biome list leaves them out (the server already never spawned them loose). A piece the host gave an amount of its own stays. The parts of a boss under *Kept in this biome* stay, except the ones that are pieces of the boss's own formation.
