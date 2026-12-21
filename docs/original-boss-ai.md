# Original boss scripts and unit loot from old config versions

Last reviewed: 20/12/2026.

Study of 18/12/2026; the scripts were converted on 20/12/2026 (0.19.0). The unit loot is still not used.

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
- **38 bosses of the final game have a phase script.** Of those 38, 36 have the same gun mounts and 34 the same health in 201219
  as in 190510.
- **Unit loot** up to 191109.144 (gone on 191114): 142 units; 96 equal the local 190911, 32 changed after it, 14 are new.
  The server reads unit loot from the running build, and 201219 has none, so none of this is used today.
- **Not in any version:** the bosses' main behavior (movement, aim, most attacks), dungeon rooms, `named_loot_tables`,
  `named_spawn_rules` and the difficulty tables a script names (`"difficultyTable": "standardBoss"`).

## The converted AIs

`Server\ai\brains\original\`, one file per unit, `orig_190510_<unit>`. The script gives the shields, their health marks and
times, the summons with their places, and the gun switches. Each file's `description` says what was borrowed for the rest.

| Unit | From the script | Borrowed (not in any version) |
|---|---|---|
| `sneezy` | shields at 90/70/50/30/10% for 10 s; mines from the shoulder with a player in its arc, wider below half | route flight, guns of the unit type |
| `iceboss` | the same shields; a node master while shielded, shield until it is gone (5 s at least) | turret flight, guns |
| `icebossnodemaster` | six nodes, 3 units around it | it vanishes when its nodes die (below) |
| `sprinkles` | the same shields; removes its summons, a hyperdrive until it is destroyed | flight and attack turns of `sprinkles_ai` |
| `smokeboss` | the same shields for 10 s, red circle, eight shades | turret flight, guns |
| `notra` | the same shields; the starburst gun 1 s into each | flight and other attack turns of `notra_ai` |
| `hypnotist`, `octopus` | the same shields for 10 s | attack turns of `hypnotist_ai`; turret |
| `spiderboss` | shields at 83/33/17% | flight and weapon stages of `spiderboss_ai` |
| `phoenix3`, `phoenix5`, `wavemaster` | a shield at 50% for 15 s | the flight and guns their dungeon used |
| `turbineking` | at 67% three buzzards, at 33% six, shielded 5 s | turret flight, guns |
| `bombboss` | at 50% shielded 15 s with three big bombs | circle flight |
| `tut_05_navileader` | at 50% shielded 15 s with four catipede guards behind it | approach flight, guns |
| `solarisplanet`, `solarisplanet2` | three moons (first planet) and a shield until they die, then 4 s open and 6 s shielded with a spiral gun | flight, other guns |
| `solarismoon` | where the three start | its orbit |
| `solarissun` | 10 s shielded, then 4 s open and 6 s shielded | flight; guns take turns |
| `bansheeleader5`, `bansheeleader5treasureroom` | turns on the spot, five sacrifices 15 units away every 10 s | at most twelve alive; guns |
| `escortevilorb` | shields at 90 to 50% for 15 s with the side lasers on; charge and main gun every 15 s; charge and faster ring at the end of the route | the mission's route flight |
| `dragonsnake03`, `dragonsnake03_big` | sparks under a third of its health | the flight their dungeon used |
| `escortgoliathmissile` | a jet behind it, following its launcher | |

**Which run by default:** the dungeon types of `phoenix3`, `phoenix5` (fire), `wavemaster` (obstacle) and `dragonsnake03_big`
(snake) name theirs, as they ran a generic AI. A boss with an AI made by hand keeps it (`AiLibrary.WorldAiMadeFor` looks in
`world\` first and in `original\` only when `world\` has nothing for the unit).

## Choices made while converting

- **Shields once per mark.** The script latches each mark with a variable; here a `visited` condition does the same.
- **The node master.** The script never removes it, and it sits inside the boss, where bullets stop at the boss: the shield
  would never drop. It vanishes when its six nodes are destroyed. Its own respawner blocks never fire in the script (no
  transition leads to the second state), so the nodes come once per shield.
- **SN-Z's mines** wait until a player is on that side within 15 units, then every 17 s (15 s below half). The script waits 5 s
  after seeing the player and 12 or 10 s more; the 5 s are not expressible and are folded into the period. The dungeon map
  also drops mines of its own.
- **Ra Generator.** The script opens it only after a signal (`shieldtrigger`) that no script sets, probably the server's answer
  to the planets dying: here it opens after its first 10 s.

## Left out

| Script | Why |
|---|---|
| `dragonsnake01` | empty (only the difficulty table) |
| feeding on sacrifices (`smokeboss`, the banshee leaders) | the mark they look for is set by nothing in the files |
| `avatarnova1` to `6` | die near a mark that nothing in the files sets |
| `thiefchest`, `thiefkey` | does nothing, or drops a unit the final game does not have |
| chain reactions (`bombboss`, the bomb exploders, `fatblimp`) | a rule of the map (`chainReaction`), not of an AI |
| `escortmission` | the drill: already run by the server (`docs\the-dig.md`) |
| `kaijubigbubble2missile` | already part of the Kai fight (`loopEffect`) |

## Still open

- The unit loot (read the recovered `loot` blocks as the unit's own loot).
- Return home (`goinghome`: an enemy pulled too far shows `!`, flies home at speed 10 without shooting, some shielded, and
  heals half its health).
- The 37 other units with a script of their own that are not bosses.

## Fidelity

These scripts are from before the open beta (22/05/2019) and the launch. The developers reworked some fights later (the
temple dungeon in August 2019, for one), and the final game ran them on its server, so a script is the original of May 2019,
not proof of how the fight was in the final game. The developers' update posts are archived on web.archive.org under
`steambirds.com/2018/` and `/2019/`.
