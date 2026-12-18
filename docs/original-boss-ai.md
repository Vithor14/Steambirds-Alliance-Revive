# Original boss scripts and unit loot from old config versions

Study of 18/12/2026. Nothing here is implemented yet.

## Where it comes from

`https://static.drips.pw/steambirds/config/` (a third-party datamine) keeps 122 versions of `configBinary`, May 2018 to
December 2020. The 116 the maintainer did not have are in `VersoesAntigas\config-history\configBinary\`, and what was taken
out of all 122 is in `VersoesAntigas\config-history\extracted\` (outside git, game data: never commit it):

| Path | Content |
|---|---|
| `ai\<unit>.txt` / `.json` | the unit's state scripts, newest first, readable and raw, with the versions that had them |
| `ai\_namedUnitStates.*` | the shared behaviors (return home, deactivation) |
| `ai\_check_against_final.json` | whether the guns, effects and units a script names exist in build 201219.1413 |
| `loot\unit_loot_newest.json`, `unit_loot_history.json` | `loot` and `lootGlobal` of each unit |

## What exists

- **State scripts** (`additionalStates`): in versions up to 190510.2231. 174 units had scripts or shared behaviors over time.
  The local builds only keep them in 190426.2227.
- **38 bosses of the final game have a phase script** (17 of them already have an AI of ours). Of those 38, 36 have the same
  gun mounts and 34 the same health in 201219 as in 190510. Of the 93 units whose scripts act, 87 name only guns, effects
  and units that exist in the final game.
- **Unit loot** up to 191109.144 (gone on 191114): 142 units; 96 equal the local 190911, 32 changed after it, 14 are new.
  The server reads unit loot from the running build, and 201219 has none, so none of this is used today.
- **Not in any version:** the bosses' main behavior (movement, aim, most attacks), dungeon rooms, `named_loot_tables`,
  `named_spawn_rules` and the difficulty tables a script names (`"difficultyTable": "standardBoss"`).

## What a script looks like

The usual block is `toggle_safety`: at 90, 70, 50, 30 and 10% of health the boss is shielded, for 10 s or until its helpers
are gone, and does one thing meanwhile (summons, or wakes a gun). A variable latches each threshold.

| Boss | While shielded |
|---|---|
| Ice Boss | spawns the node master (a ring of six nodes); ends after 5 s once the master is gone |
| Sprinkles | removes its summons, spawns hyperdrives in a new pattern each phase (6, 6, 9, 9, 12) |
| Smoke Boss | spawns up to 8 swarms; a second block eats sacrificed mice to heal |
| SN-Z | shield only; two more blocks drop bombs from the shoulder that has a player in its arc |
| Notra | wakes the `notRastarburst` gun |
| Turbine King | spawns buzzards |

The attacks our reconstructions give a boss (the Ice Boss's missiles, hailstorms and snakes) are in no version, older ones
included. So a script replaces our **thresholds, shields and phase summons**, not the whole AI.

## Against our engine (`Shared\EnemyAi`)

| Original | Ours |
|---|---|
| `VariableSet` / `VariableBelow` latch | forward-only phase states (no engine change) |
| `StartEffect Shielded`, substates that repeat it | `shield` |
| `HealthBelow`, `Time`, `And`, `Auto`, `EnemyNear`, `NoTypeNear`, `ChildrenBelow`, `ReceivedDamage` | `healthBelow`, `timeInState`, condition lists, `always`, `playerWithin`, `summonsAtMost`, `hitInState` |
| `Spawn` with `max` | summon lines; `front` / `behind` / `left` / `right` / `ring` |
| `GunSleep` / `GunAwake`, `AdjustHealthBy`, `KillFamily`, `Speech`, `Emote` | `fire.guns`, `heal`, `despawnSummons`, `bark`, `emote` |
| `Spawn` with `delay`; an angle relative to the heading | **missing** (small) |
| `InstantEffect`, `EnemyWithinArc`, `TypeNear`, `ChooseTransition` | **missing** (small) |
| `SetMarker` / `NearMarker` | **missing**. `attack_$` and `moon*_$` are set and read by no script, so the Ice Boss and Solaris planets do not need them |
| several blocks running at once | **missing**: one state machine per unit (10 units need it) |

Counting the 38 bosses by the script's words alone: 12 can be written today, 9 need only the small additions, 17 need
markers or parallel blocks (some of those only for markers nobody reads).

## Suggested order

1. No engine change: Ice Boss first (ours has five different thresholds), then the 12 that are expressible today.
2. Small additions (summon delay, relative angle, instant effect): Sprinkles, Notra, Turbine King; SN-Z with the shoulder
   bombs as timed summons.
3. Parallel blocks and markers: Smoke Boss, the escort bosses, the Banshee leader.
4. Separate pieces: unit loot (read the recovered `loot` blocks as the unit's own loot); return home (`goinghome`: an enemy
   pulled too far shows `!`, flies home at speed 10 without shooting, some shielded, and heals half its health).

## Fidelity

These scripts are from before the open beta (22/05/2019) and the launch. The developers reworked some fights later (the
temple dungeon in August 2019, for one), and the final game ran them on its server, so a script is the original of May 2019,
not proof of how the fight was in the final game. The developers' update posts are archived on web.archive.org under
`steambirds.com/2018/` and `/2019/`.
