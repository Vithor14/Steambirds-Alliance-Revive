# Writing an enemy AI or a formation

This is the procedure for adding the behavior of a unit: read it before you make or change one. It is written for a person and for an LLM (Cursor, Claude and the same kind of tool). `CLAUDE.md` (repository root) holds the project rules and this guide applies them to units: when the two disagree, `CLAUDE.md` wins. The field lists below are the ones the server runs. When this file and `Server\ai\README.md` disagree, trust the code in `Shared\EnemyAi`, then the README, then this guide, and fix the one that is wrong.

The original enemy AI lived only on the servers and is empty in every client build. Everything here is a reconstruction. Say that in the AI's `description`. Do not present a rebuilt fight as captured original data.

## Ground rules

1. **The behavior is a file, not C#.** An AI is `Server\ai\brains\...\*.json`. A shared way of moving is `Server\ai\behaviors\*.json`. A formation is `Server\ai\formations\...\*.json`. Do not add a `switch` on the unit's name in `Enemies.cs` or anywhere else. The server already runs whatever the file asks.

2. **If the editor cannot express it, add it to the editor.** A move, a condition, a summon place, a formation place or a link that the fight needs and `AiCatalog` does not list is a missing tool, not a reason to fake the fight with a pile of states or with code that only that unit runs. Add it once, in the shared core, so every unit can use it and the launcher can edit it:
   - `Shared\EnemyAi\AiCatalog.cs`: the id, the label and the help. The editor's lists are built from this file.
   - `Shared\EnemyAi\AiModels.cs`: a new field of the file.
   - `Shared\EnemyAi\AiRuntime.cs`: what it does. The simulator runs this same code. A condition or a move that needs to know something new reads it from `AiSense`, which both the server (`Server\Enemies.Brains.cs`) and the simulator (`AiSim.cs`, `AiSimUnit.cs`) have to fill.
   - A formation feature goes in `Shared\EnemyAi\FormationFile.cs`, `FormationMotion.cs` (`FormationRules` holds the links), `FormationClock.cs` (the states), `Server\Enemies.Formations.cs` and the Formation tab (`Launcher\EnemyAi\FormationTab*.cs`, `FormationEditors.cs`, `FormationHelp.cs`). A rule the server and the launcher both need lives once, in `Shared\`.
   - `Shared\EnemyAi\AiLibrary.cs`: reject an unknown value (`CheckMove` and the condition check). A value the runtime reads must not be reported as an error.
   - `Launcher\EnemyAi\AiFields.cs`: the field, and `EnabledWhen` / `UsedBy` so a field the choice does not read is gray or hidden. `DescribeCondition` must not print a number a condition does not read.
   - `Launcher\EnemyAi\AiHelp.cs`: one short paragraph. F1 shows it.
   - `Launcher\lang\pt-BR.json` and `Launcher\lang\_template.json`: every new or changed English string, the whole string, as the key. A changed sentence is a new key. The Portuguese value goes in `pt-BR.json`; `_template.json` keeps `""`.
   - `Server\ai\README.md` and `docs\enemy-ai.md`: the field, in the same change.
   - The update notes of the version in progress (`docs\update-notes-<version>.md`; `CLAUDE.md` says which): one line, in the Enemy AI section.
   - This guide, when the rule or the list of moves and conditions changed.
   The Great Pooper is the example. `flee` keeps turning toward "away from the player" and `recentlyHit` stays true for the hit that just entered the state, so neither could express "point away once, and drop another bomb only on a *new* hit". `dash` and `hitInState` were added to the editor, then the AI file used them. A hardcoded `if (template == "minelayer")` would have been the wrong fix.

3. **English in every file you write.** Identifiers, comments, JSON, docs, update notes, the `description` inside an AI. The one Portuguese text you write is in `Launcher\lang\pt-BR.json`.

4. **The file name is the id.** Lowercase letters, digits and `_`. The `"name"` inside the file is the same text. The launcher rewrites `name` on save. Two files with the same id are an error even when they sit in different folders.

5. **Do not edit a generic AI.** `Server\ai\brains\generic\` (the `generic_*` flights and the other all-round files) and a behavior file one of them uses are protected. The editor will not save a change to them. A unit that needs something else gets its own file. A generic AI is what a unit runs when nobody made one for it.

6. **One folder, one owner.**
   - `brains\world\` — an open-world unit. **One** file whose `units` list names that template is the AI the open world runs when the host did not pick another (`AiLibrary.WorldAiMadeFor`). Two files for the same template means the host has to pick, and the unit falls back to `generic_chase`.
   - `brains\dungeons\<dungeon>\` — a unit of that dungeon. The tutorial is a dungeon.
   - `brains\generic\` — only an AI that really is for any unit, and only by the rule above.
   - `brains\original\` — the game's own boss scripts, converted (`orig_<version>_<unit>`, `docs\original-boss-ai.md`). Do not edit one to match a video or a wish: copy it and make a new AI in `world\` or `dungeons\`. That one takes over in the open world by itself.
   - `formations\world\` and `formations\dungeons\<dungeon>\` — the same split.
   Do not write `world-enemies.json` or `map_maker_enemies.json`. The first is the host's own list. The catalog map is generated.
   Make the files in `Server\`. `Launcher\dist\server\` is the testing copy. `Build launcher.ps1` creates the files that are missing there. When a file already in dist differs from `Server\`, the build opens a window with the differences and asks which version to keep; taking the project's version first copies the dist file to `dist\server\_backup`.

7. **Read the unit before inventing numbers.** `Server\data\units_config.txt` (the header says what each column is): health, `minSpeed`, `maxSpeed`, `turn` in degrees per second, radius, and one `gun` line per mount. A gun line is `unit`, `index`, `name`, then `fireMode`, `mountAngle`, `firingArc`, `slewRate`, `rof`, `burst`, `cooldown`, `damage`, `speed`, `duration`, `range`, `multiBullets`, then `offsetX`, `offsetY`, `group`, `curve`. A newer export goes on with the gun type, its pattern (`AiGunPattern.cs`) and how its shot is drawn (`Shared\Bullets\BulletArt.cs`); the header of your file lists the columns it has. The file is exported from the player's own game and is not in git. Fire mode 7 is JustShootDammit (shoots where the mount points; a 360 degree arc fires without facing the player). The spread, the sprinkler turning and the mount sync are read from the game's `configBinary` (`AiGunConfig.cs`), with the export as the fallback. With neither, several bullets on a 360 degree arc are a ring with a gap of `360 / bullets` (`GunPattern.Spread`). Use the unit's own gun. Do not summon an invisible shooter when the unit already has the ring.

8. **Speed is a fraction of the unit's top speed.** `move.speed` 1 is `maxSpeed`. `move.topSpeed` replaces that top speed for the state (a unit whose game speed is 0, or a bolt that has to be faster than the airframe). `move.turnMult` multiplies `turn`. The body still accelerates. `AiMotion.Steer` slows a sharp turn and turns at `turn` degrees per second, so a unit that must *face* somewhere before it *moves* can spend the whole state turning. `dash` slides along the locked heading while the body catches up, which is why a distance you care about belongs on `dash` (or on `arc`, which also slides) and not on `flee` plus a hope. A slow unit that leaves a fast state coasts, because the flight slows by 1.5 times the *new* state's top speed a second: to stop it, give the next state a `hold` with `topSpeed` 100 (the Slave Driver after its run).

9. **Say it is a reconstruction.** The `description` says what the unit does, in the order a reader would watch it, and that the original AI is lost. Numbers you were given (a second, 10 units, 4 units, 3 seconds) go in the file as those numbers, not as a nearby round value you liked better, unless the airframe cannot hit them and the description says what you used instead. Stay as close to the original game as you can: use the unit's own guns, art, effects, emotes and barks from the game data, and what is known of the hosted game (the request, `docs\original-game-history.md`, gameplay videos).

10. **Build, check, and update the checklist with the script.** After the change:

    ```
    dotnet build Server\SteambirdsServer.csproj -nologo -v q -clp:ErrorsOnly
    dotnet build Launcher\SteambirdsLauncher.csproj -nologo -v q -clp:ErrorsOnly
    python tools/make_ai_checklist.py
    ```

    Build the projects whose code you touched (`Shared\EnemyAi` is compiled into both; a change of JSON files only needs no build). If the server build fails on a locked file, the server is running: ask the user to stop it. Open a new or changed AI or formation in its tab, or read the server log (`[ENEMY] ai: ...`): no error and no warning. A change to the editor is also checked in the real launcher window (run `SteambirdsLauncher.exe` from a scratch copy, click it, screenshot it), not only compiled.

    Do not tick `docs\enemy-ai-checklist.md` by hand. The script rewrites it. A new or changed unit gets a line in the update notes of the version in progress, not only a change to the editor. A new editor capability also gets one short `- [x]` line in `CHECKLIST.md` and the summary table is recounted. A new unit alone gets no line there: the generated checklist already lists it.

11. **Do not claim an in-game playtest you did not do.** The simulator (right-click hits the unit, the player plane can be walked into range) is the check you can make. Say "not played in the game" when that is true.

12. **Ask before guessing, and propose before adding.** When the request leaves open something that changes how the fight plays, ask the person who asked for the unit before you write it. An idea that goes beyond the request is proposed, not applied.

## Where the code lives

| Piece | File |
|---|---|
| File shape | `Shared\EnemyAi\AiModels.cs`, `FormationFile.cs` |
| Formation places, links and states | `Shared\EnemyAi\FormationMotion.cs`, `FormationClock.cs`, `Server\Enemies.Formations.cs` |
| The simulator | `Shared\EnemyAi\AiSim.cs`, `AiSimUnit.cs` |
| The Formation tab | `Launcher\EnemyAi\FormationTab*.cs`, `FormationEditors.cs`, `FormationHelp.cs` |
| The lists the editor shows | `Shared\EnemyAi\AiCatalog.cs` |
| Load, check, compile | `Shared\EnemyAi\AiLibrary.cs` |
| What a state does each tick | `Shared\EnemyAi\AiRuntime.cs` |
| Flight, gun aim, bullet spread | `Shared\EnemyAi\AiMath.cs`, `AiGunPattern.cs` |
| The server applying it | `Server\Enemies.Brains.cs`, `Server\Enemies.Ai.cs` |
| The editor | `Launcher\EnemyAi\AiFields.cs`, `AiHelp.cs`, `AiBrainEditor*.cs` |
| The format, with the tables | `Server\ai\README.md` |
| The history of the editor | `docs\enemy-ai.md` |

A behavior the server runs and the editor cannot show is a bug. The two are fed by `AiCatalog`.

## How a unit gets its AI

1. The file's `units` array lists the game template (`"minelayer"`, not the display name "Great Pooper").
2. Open world, when the host picked no AI for the unit in that biome: the leader AI of the formation bound to the unit, else the single world-folder AI that lists the template (with none in that folder, the single `original` one), else the default AI of Settings > Units (`generic_chase` until the host picks another). You do not also write a biome row.
3. A dungeon map or `enemies.json`: `"ai": "<id>"` on the unit type. Prefer the file's `units` list plus the folder; set the map type when that dungeon already names an AI and you are replacing it.
4. A summon line: **write `summonAi` (or `ai` on a line of `summons`).** With it empty the server takes the type of that name (a dungeon map's `<map>/<name>` first, then `enemies.json`); else an AI file whose id is that name, or the only one that starts with `<name>_`; else it creates `summon/<unit>` with the default AI of Settings > Units. Do not count on that guess.
5. A formation's leader `ai`, and each member's `ai`, is the same kind of id. Empty on a member means that unit's own AI.
6. On a map row and on a biome row, Formation and AI are not both set. A formation wins and turns the AI cell off. The leader still runs the AI named in the formation file.

## Procedure

1. Find the template in `units_config.txt` and in `docs\enemy-ai-checklist.md` (biome or dungeon, armed or not, already in a formation or not). Read the guns.
2. Read one existing AI that is shaped like the request. The table of examples is below. Copy its shape, not its numbers.
3. Decide the states as a watcher would narrate them: what it is doing, what ends that, what the next thing is. One state per thing it is doing. A phase is just a state that a `healthBelow` transition leads to.
4. If a sentence of the request is not a move, a condition, a summon or a formation place that already exists, stop and add that tool (ground rule 2) before writing the file.
5. Write the JSON. Comments and trailing commas are allowed.
6. Build, run the checklist script, add the update-notes line, and the translations if you touched the editor. Then tell the user which files changed and what to test in the game.

## The brain file

```json
{
  "format": 1,
  "id": "minelayer_ai",
  "name": "minelayer_ai",
  "author": "who asked for it",
  "madeBy": "assisted",
  "description": "What a watcher sees, then the sentence that it is a reconstruction.",
  "units": ["minelayer"],
  "initial": "wander",
  "states": []
}
```

Whole-AI fields, all optional:

| Field | Use it when |
|---|---|
| `firstShotDelay` | The first shot must not wait the default 1.5 s. `0` shoots on the first tick firing is on. |
| `durationSeconds` | The unit blows up this long after it first wakes. A death, so `deathSummons` runs. |
| `loopEffect`, `loopEffectEvery`, `loopEffectX`, `loopEffectY` | A short effect (`instantEffects`) repeats on the unit its whole life, whatever the state, at a point of its body (x right, y in front): a jet (`kaijubigbubble2missile_ai`). For one state only, use the state's `warning`. |
| `excludeFromRoomClear` | A bomb, a ring shooter, a trail. A dungeon room must not wait for it. |
| `killSummonsOnDeath`, `killSummonsAfter`, `killSummonsAfterMax` | Its summons die with it (the Bomb Kitten's bombs). With the max, each one at its own time between the two (the Slave Driver's workers, 0.5 to 1.5 s). Not for a mine that should still go off. |
| `comesAlone` | Its summons are its escort: the open world places the group as this unit only (the Slave Driver). |
| `downedState` | Shooting it down must not end it: it goes to this state instead, once, with an empty health bar. Give that state a `shield` and a way to end (`timeInState`, then a `selfDestruct` state). No `deathGuns` after that (`kaijubigbubblebomb_ai`). |
| `deathGuns` | Its own guns go off as it dies: a list of mount indexes, one shot of each. Leave them out of every state's `fire.guns`, and give those states a list, since an empty one fires every mount (`kaijubigbubblebomb_ai`). When the ring belongs to another unit, use `deathSummons`. |
| `deathBark`, `deathBarkPortrait` | It has last words: a speech key, shown in the dialogue box at the bottom right with that portrait (`kaiju_ai`). |
| `explodeOnDespawn` | When its summoner's `despawnSummons` sends it away it blows up (explosion only: no XP, loot, `deathGuns` or `deathSummons`) instead of vanishing. |
| `deathSummons` | Something is left where it dies. One line: `unit`, `ai`, `place`, `count`, `distance`, `angle`, `facing`, `turn`. They are not its summons. |
| `formation` | This AI brings that formation when the unit is the leader. |

A state is either `"behavior": "<id>"` or its own `move` / `fire` / `contact`, plus summons, look, shield and `transitions`. `lockTarget` true on a state keeps the unit on the player that made the state start, instead of the nearest one; enter it with `playerWithin` and `facingTarget` together for a detection cone, and give it a way out with `hasTarget` `not` (`kaijuspraylefty2_ai`). `effect` on a state shows a lasting visual effect of the game from that state on, and `effect2` a second one at the same time (`kaijububblemedium_corner_ai`); `clearEffect` true takes both off. `trail` on a state plays an engine plume while the state lasts: `darkSmoke` (the Rhino's purple dash trail) or `darkSmokeSlow`. Empty plays nothing. Any unit can use either. The game already hangs one of these on some units (`particlePositions`), buried under the ground; the plugin lifts the one the state names onto the flight plane. The editor's unit list and the bar at the top say which plume a unit already has. The simulator draws the plume, and the visual effect of the state, at the size they have in the game. Transitions are checked in order, every tick. Every condition in `when` must be true. No `when` means always. For "or", write two transitions. Up to eight can chain in one tick. A transition back into the same state **re-enters**: the clock starts over, a summon line without `keepTimer` summons again, and `dash` / `arc` / a random `hold` pick their heading again.

The other fields of a state:

| Field | What it does |
|---|---|
| `shield`, `shieldSeconds`, `shieldEffect` | Ignores all damage, for that many seconds or for the whole state when 0, with that look (empty = `tankShield`). |
| `warning`, `warningEvery`, `warningOn` | A short effect of the game on the unit when the state starts and every `warningEvery` seconds; `warningOn` `corner` plays it at each corner of the move instead (a path point, a zigzag dash, a steps corner). Red circles `dangerCircle_*`, rectangles ahead `dangerRect_*`, the dash sound `enemyDash*` (Kai's dash). |
| `effect` | A `statefulEffects` look from this state on. |
| `homing` | `"on"` / `"off"`: homing bullets from this state on. |
| `barkBy` | Another live summon of the same summoner says the `bark`, under its own name (Kai's orbs and the Shielded Sphere). |
| `message`, `bark`, `emote` | A chat line, a speech key of the client, an icon over the head (`AiCatalog.Emotes`; `Enemy_Exclamation` is the red "!" of the original enemies). |
| `despawn` | The unit itself vanishes (no XP, no loot, no wreck): it flew off the map. |
| `despawnSummons` | Its live summons vanish (no explosion, XP or loot) when the state starts, before the state's own summons. |
| `heal` | Health given back when the state starts, as a fraction of the maximum. A state entered again heals again. |
| `becomes`, `becomesAi`, `becomesState` | The unit turns into another game unit. |

A behavior only this AI uses can be written inside the file, in `"behaviors": [ ... ]`.

`selfDestruct` blows the unit up when the state is entered (no XP, no loot). With `blastKills` (a unit name) and `blastRadius` it takes those units along (a unit with a `downedState` goes down instead); `noDeathGuns` true makes it the explosion alone, without the AI's `deathGuns` (`kaijubigbubble2missile_ai`, `hit`). To end a unit with no explosion, use `despawn` true instead (`kaijububblesmall_ai`); `despawnSummons` true does the same to everything the unit summoned (`kaiju_ai`, `damaged`). Prefer these when many units go at once: many explosions together cost frame rate. `warning` `dangerCircle_2` with `warningEvery` 0.95 on the state before it shows the striped red circle. Give the guns a short state first if the explosion has to be a shot. `contact.explodeRadius` blows it up when a player is that close, and it does **not** pass through a firing state. A bomb that must shoot and then die uses a transition, not `explodeRadius`.

## Moves

`speed` is a fraction of top speed. `topSpeed` `0` means the unit's own. `accel` `0` means the usual speed-up (1.5 x the top speed each second, 3 x on a slide such as a dash or a path, at least 3); set it in units per second each second for a unit that must be at full speed sooner (Kai's Tidal Destroyers: 40). `turnMult` `1` means the unit's own turn rate.

| mode | What it does | Fields it reads |
|---|---|---|
| `wander` | Random points around a place: `around` is empty or `home` (where it was born), `player`, `summoner` or `leader`. The points follow the place when it moves; with `absolute` true each point is picked around the place as it is at that moment and stays where it is on the map (the next one is picked around the place's new position). A place that is not there (no player, the summoner died, no leader) is replaced by home. | `around`, `absolute`, `distance` (radius), `interval`, `speed` |
| `hold` | Does not move. Turns to `facing`: empty (the Face switch), `player`, `away`, `random`. `spinRate` spins it; with `spinBelow` (a health fraction) only from that health down. | `face`, `facing`, `spinRate`, `spinBelow` |
| `flee` | Away from the player, retargeted every tick. | `speed` |
| `course` | One straight line that ignores the room, the walls and the other enemies, along the heading of entry, bent once to `side` (`left`, `right`, `out`) in a curve. For strafing runs and for leaving the map. `straight` cannot do this: the room holds it in and every push of a neighbour stays. | `side`, `angle`, `curve`, `speed`, `keepPace` |
| `dash` | Heading locked at entry: `away`, `player`, `random`, or empty for the way it already points. Slides along it; the body turns to face it. Re-entry locks again. | `facing`, `speed` |
| `straight` | Keeps the heading it has now. It is not locked: if the body is turned, the path follows. | `speed` |
| `arc` | Heading turns `curve` degrees per second. `spin` 1 right, -1 left, 0 tosses a coin at entry. Starts from the heading it has, so a `hold` before it aims it. | `curve`, `spin`, `speed` |
| `approach` | At the player, aiming `lead` seconds ahead. | `speed`, `lead` |
| `orbit` | Circle around `around` (`player`, `summoner`, `leader`, `home`). | `distance`, `deviation`, `speed`, `farSpeed`, `farFactor`, `spin`, `around`, `lock`, `faceForward`, and with `lock`: `revolve` (degrees per second it goes around by itself), `closeSeconds` (time to shrink or grow to `distance`), `steady` (with `closeSeconds`: the spiral at one speed, its length / `closeSeconds`, with no stop into the next state, and `revolve` turns only for those seconds: Kai's bubbles) |
| `orbitLeader` | Circle the group leader; without one, a wider circle on the player. | `distance`, `deviation`, `speed`, `farSpeed`, `farFactor`, `spin` |
| `toss` | Thrown: one flight to a spot, fast then stopping, in `duration` seconds. The spot is the summon line's `to`, else `distance` along `facing`. No steering, no walls, pushes nobody. `spinRate` tumbles it. | `duration`, `distance`, `facing`, `spinRate` |
| `home` | Back to where it was born, then a small circle. | `speed` |
| `path` | Points relative to birth, `{x,y}` or `[x,y]`. `loop` false stops at the last. `frame` `entry` measures them from where the unit is and the way it points when the state starts (x to its right, y ahead): Kai's dash. A `facing` makes it slide with the body held that way (`player`, `away`, or `random`: the heading of the start), steadier than a fast `spinRate`, which the client sees in jumps of a tenth of a second. | `points`, `frame`, `facing`, `speed`, `loop` |
| `zigzag` | Straight dashes toward the player, swapping side. | `distance` (length of a dash), `deviation`, `speed`, `pause`, `jitter` |
| `steps` | Straight steps that do not follow the player, then a turn. `shape`: `square`, `hexagon`, `triangle`, `octagon`, `grid`, `custom`. | `shape`, `distance`, `angle`, `spin`, `pause`, `speed` |
| `builtin` | An old flight: `chase`, `circle`, `charge`, `turret`, `route`, `kamikaze`, `patrol`, `escort`, `fixed`, `idle`, `mine`. Empty uses the unit type. The simulator only approximates these. | `builtin`, `speedMult` |

`waveAngle` (0 to 80) and `wavePeriod` sway `orbit`, `orbitLeader`, `approach`, `straight`, `wander`, `flee`, `home` and `path`. A formation chain follows the path the head flew, so a swaying head draws a swaying body (the Catipede). `dash`, `arc`, `hold`, `steps`, `zigzag` and `builtin` do not sway.

Outside `zigzag` and `steps` the server still applies a `pause` (stop and go) or a `jitter` (a random shove) left in the file, while the editor grays both there. Do not leave them.

`turned` is true when the body is within `value` degrees of the heading a `hold` is turning to, or of the heading a `dash` locked. In any other state it is the same as `facingTarget`.

## Conditions

Checked in order. `"not": true` flips one condition.

| type | True when | Reads |
|---|---|---|
| `always` | Always. | nothing |
| `timeInState` | `value` seconds in the state. `max` rolls a time between the two, once per entry. | `value`, `max` |
| `playerWithin` / `playerBeyond` | A player is closer / farther than `value`. False when there is no player. | `value` |
| `hasTarget` | A live player exists. | nothing |
| `healthBelow` / `healthAbove` | Health fraction at or under / over `value` (0 to 1). | `value` |
| `recentlyHit` | Damage in the last `value` seconds. **Includes the hit that just entered the state.** | `value` |
| `recentlyHealed` | Got health back, or gave health to another unit (a repair drone), in the last `value` seconds. | `value` |
| `hitInState` | Damage *after* this entry. The entering hit does not count, so a transition back into this state runs once per new hit. | nothing |
| `facingTarget` | The player is inside `value` degrees of the nose. | `value` |
| `turned` | Pointing at the `hold` or `dash` heading, within `value` degrees. | `value` |
| `summonerInState` | This unit was summoned and its summoner's AI is in `state` right now. | `state` |
| `summonerDead` | This unit was summoned and its summoner is dead or gone. False while it lives and for a unit nobody summoned. | nothing |
| `signaled` | A piece of a formation: the formation is telling it this word now (a `signal` link). `not` = the signal stopped. | `signal` |
| `summonsAtMost` | Its own live summons number at most `value`. `unit` and `role` filter. | `value`, `unit`, `role` |
| `siblingsAtMost` | For a summoned unit, its summoner's *other* live summons number at most `value`. | `value`, `unit` |
| `siblingWithin` | For a summoned unit, another live summon of its summoner (that type) is at most `value` units away; one gone down does not count. | `value`, `unit` |
| `visited` | The state `state` has started at least once in the unit's life. With `not`: a transition that runs only once (a health breakpoint). | `state` |
| `legsDone` | That many zigzag dashes, path points or `steps` corners in this state. | `value` |
| `chance` | Probability per second. | `value` |
| `outsideRoom` | More than `value` units outside the room it was placed in. Never in the open world. | `value` |
| `routeDone` | A route flown once has reached its last point and the unit has stopped. False on the way, and when it is not on a route. The simulator never finishes one. | nothing |
| `outsideArena` | At least `value` units past the edge of the square the server holds units in (the arena square of `enemies.json` in the open world, the room in a dungeon). Only a `course` gets past it: a lane runner that vanishes at the edge. | `value` |
| `summonerBeyond` | More than `value` units from its summoner, wherever it stands. For a summon's run out of a boss in the open world, where `outsideArena` is a fixed square around the world's middle, not around the boss. | `value` |

The trap: a state entered *because* of `recentlyHit` still sees `recentlyHit` on the next lines of the same tick. A transition from that state back to itself on `recentlyHit` chains until the guard stops it and drops a summon on every hop. `hitInState` is the condition that means "a hit since I arrived". Put it above the timer. The timer is what happens when the second runs out with no new hit.

`healthBelow` transitions that a single hit crosses all run, in order, in that tick. That is how a phase chain works.

## Weapons

```json
"fire": { "enabled": true, "always": false, "guns": [0], "rateMult": 1, "range": 0 }
```

`enabled` false means this state does not shoot. `guns` empty means every mount; a list is the mount indexes from `units_config.txt`. `always` true shoots with no player and ignores `range`; the shot still aims at a player who is there, and along the mount otherwise. A unit that is asleep still does not shoot. `rateMult` multiplies the fire rate, `range` 0 is the gun's own, and `aimLead` (how far ahead of a moving player it aims) missing is the unit type's. `reload` true starts the state's guns over each time the state starts, even a gun still waiting out its cooldown: use it when a boss mount has a reload of 100000 s in the game data, which otherwise fires one burst per fight (`brains\world\kaiju_ai.json`). `tracerGuns` is for mounts that deal no damage (a line of dots that home in on the player); they read `range` even with `always`. `harmlessGuns` fires such mounts as ordinary shots (warnings and markers the game draws: Kai's red circles); a mount that deals no damage and is in neither list never fires, even when `guns` names it. `burst` with `burstGuns` sets how many shots those mounts fire before their cooldown, instead of the gun's own burst (`kaijuminion_ai`: one shot every 2 seconds, not three).

`sweep` true: each gun also waits its mount's start offset (the game's `syncOffset`) after the state begins. Use it on a state that turns on a ring of mounts made to fire one after another, after a state that did not shoot: without it they are all loaded and go off together. The state has to last longer than the largest offset, and shorter than the reload if the ring must come out once (the Time Ghost: offsets up to 3.3 s, reload 3.6 s, state 3.5 s).

`oneAtATime` true: the guns take turns instead of shooting together, in mount order. One fires its burst and the next starts only while that one is cooling down, so two never fire at once. A gun that is cooling down, or whose arc or range the player is out of, passes its turn. A gun with an endless stream (a burst of 1000 or more in `units_config.txt`) keeps the turn 3 seconds; `turnSeconds` sets that time and also cuts a longer burst short (a `burst` of 100 at `rof` 2 is 50 seconds of one gun). It changes nothing with a single gun, so check that the unit has two that do damage.

```json
"fire": { "enabled": true, "oneAtATime": true, "turnSeconds": 4 }
```

`firstShotDelay` is from the moment the unit wakes, not from the moment a state turns firing on. A bomb that waits 3 seconds and then shoots is fine with the default 1.5. A bomb a player can touch in the first second needs `firstShotDelay` 0, or the ring is late.

Match the firing state to the gun. Burst 1 and a rate of 20 is one shot if the state lasts about 0.12 s and ends before the reload (the Waste Bomb, the Bomb Kitten's grenade). A state that stays on `always` keeps firing.

## Summons

On the state, either the single fields (`summon`, `summonAi`, `summonRole`, `summonCount`, `summonPlace`, `summonDistance`, `summonEvery`, `summonMax`, `summonKeepTimer`, `summonFacing`, `summonTurn`, `summonAngle`, `summonOn`) or a `summons` array of lines (`unit`, `ai`, `role`, `count`, `place`, `distance`, `every`, `max`, `keepTimer`, `facing`, `turn`, `angle`, `on`). Count 0 summons nothing, a line makes at most 30 units, and `every` is at least 0.1 s. The line runs when the state is entered, then every `every` seconds. `keepTimer` true means leaving and coming back does not summon early and does not reset the clock. The first entry still summons. `timer` (a name) shares one clock between lines of different states: repeat the line in each state to summon every `every` seconds through all of them (`kaiju_ai`). `delay` (seconds) makes the first summon wait that long after the state starts; with a `timer`, write the delay on the line of the state that starts the wait and the line without it in the states that follow (Kai's spear missiles). `relative` on a `ring` line counts `angle` from the summoner's nose; `arcFrom`, `arcTo` and `within` hold a due line back until the nearest player is on that side and that close (angles clockwise from the nose, -180 to 180; SN-Z drops mines from the shoulder the player is on); `afterGone` makes `every` count from the moment the last unit of the line is gone (the missiles come back 10 s after they blow up), and `gap` sets how many degrees apart the units of `front`, `behind`, `left` or `right` fan out (0 = 40; Kai's half circles of hands are four at 60).

| place | Where |
|---|---|
| `here` | On the summoner, facing up the map. A fixed gun keeps its pattern. Distance is ignored. |
| `behind`, `front`, `left`, `right` | That side, `distance` away (0 means 5), fanned 40 degrees when several spawn. |
| `near` | Random within `distance`, mostly close. 0 stays on the summoner; a line with no `distance` uses 5. |
| `random` | Spread over the whole circle. 0 means radius 5. |
| `ring` | Fixed slots on the circle. `max` is the slot count (`count` when `max` is 0). `angle` is slot 0. |
| `point:<formation>/<id>` | On a point of a formation. |
| `member:<id>` | The next free place of a summoned piece of this AI's formation. `unit` and `ai` may be empty; the piece names them. |

`facing`: empty (the unit's default), `same` (the summoner's heading), `away`, `toward`, `map` (`turn` is the heading, 0 = up). `on` `corner` waits for a `steps` move to finish a straight step instead of using the timer.

A unit that moves with `toss` also reads `to` on its line: the formation point it lands on (`point:<formation>/<id>`, x to the right and y in front of the summoner as it is when it summons), while `place` is where it leaves from. Five lines with one `place` and five `to` points are a volley into a line.

A summoned unit joins the summoner's group and room. In the open world it stays free to roam. A dungeon type is looked up as `<map>/<name>` first.

## Formations

A formation is not an AI. It says who is born with the leader, where they sit, and which links tie them together. Each piece still has its own AI. Glued pieces (`chain`, `slot`, `ring`, `points`) do not fly their AI's move; the formation places them, and the AI only shoots. `free` flies its own AI. `follow` flies toward its offset and may stop there (the Sergeant Pup's pods). A state of a piece's AI with `move.leavePlace`, in any of these places, makes that piece fly the state's move by itself until a state without it begins (the Irish Setters, the Time Ghost's numbers and hands). `chain` rides the path the leader has already flown, `distance` behind the piece in front (0 uses the file's `spacing`).

```json
{
  "format": 1,
  "id": "centipede",
  "name": "centipede",
  "bindToUnit": true,
  "leader": { "unit": "centipede01", "ai": "centipede_ai" },
  "spacing": 1.7,
  "members": [],
  "links": [],
  "points": []
}
```

**A unit with a formation always comes with it, whatever its AI.** `bindToUnit` true binds the formation to the leader's unit: every enemy of that unit is born with it, in the open world, in a dungeon, from a map script, a wave or a summon (the server adds it when the unit is first shown; no spawn path asks for it). So giving a unit a new AI never needs anything done about its formation. Only these leave it out: `"formation": "none"` on a unit type, *No formation* (`"none"`) for the unit on a biome, or an AI picked for it on a biome that no formation runs on. False means only an AI, a map or a biome that names the file brings it (the Ambassador body). Do not both bind a formation and also summon the same pieces from the AI: the Ambassador's cats are summons of `ambassador.json`, and `ambassador_body.json` stays unbound so they are not born twice.

In an open-world group, what a formation is born with is not picked as an escort too, and a group with no leader that holds a train's cars is that train. The unit limit never cuts a formation: once the leader is made, every piece is (`docs/open-world.md`).

`points` are x to the right and y in front of the leader. A member `place.kind` of `points` uses `motion`: `patrol` (vertex to vertex, `pause`, `speed`, `spin`), `fixed`, `toward`, `orbit` (`orbitRadius`). `place.point` empty plus `count` spreads the copies across the vertices. A `ring` with `count` 1, repeated by 30 degrees, is a clock face.

A member with `"summoned": true` is not born with the leader. A summon line `member:<id>` creates it later and it joins the formation, including shields and kill links.

Links are one row each. The kinds in use: `shield` while some piece is alive (`whileAlive`, `whileRole`, `whileAnyAlive`; the shielded piece takes no damage, and with an empty `effect` no bubble is shown), `killAll` when a piece dies, `killBehind` when any piece dies (the Catipede: only the pieces behind the dead one), unshield the next shield when a role is first alive and under a health fraction, heal, and `signal` (the pieces of `to` are told a word while the link holds, usually limited to some formation states with `inState`; their AI waits for it with the condition `signaled`, so one AI serves a whole ring whose pieces act one after another). The Formation tab's help (F1) is the field-by-field text; the format is `FormationFile.cs` and the link rules are `FormationRules` in `FormationMotion.cs`.

The leader's own flight is its AI. A chain will look like whatever that AI does: a wander, a sway, a dash. Write the leader's AI first, then the formation.

### States

`states` makes the formation change as a whole. Without it the formation behaves the same all the time.

```json
"start": "hold",
"states": [
  { "id": "hold", "duration": 10, "next": "turn" },
  { "id": "turn", "duration": 4, "next": "hold", "turn": 420, "ease": true }
]
```

| Field | Meaning |
|---|---|
| `id` | the name links and other states use |
| `duration` | seconds the state lasts. 0 (or no field) has no end of its own: only a link changes it |
| `next` | the state that follows. Empty = the next in the list, and the first one after the last |
| `turn` | degrees every `ring` piece advances around the leader during the state, clockwise. The advance is kept, so 420 leaves the ring 60 degrees further round |
| `spin` | degrees every glued piece turns on itself during the state. 360 ends facing as before |
| `push` | map units the `ring` pieces move away from the leader during the state (negative = closer), by role: `{"first": 1.7, "second": 2.9}`, `"*"` = every ring piece. Kept when the state ends. A ring piece born with a tiny `radius` (0.1) appears on the leader and a push brings it out |
| `ease` | true = the turn, the spin and the push start and stop gently |

`start` is the state the formation is born in (empty = the first). A ring with `"relative": true` in its `place` counts `angle` from the leader's nose, turns when the leader turns and keeps the pieces facing the way the leader faces; without it the angle is on the map. The states run on the formation's age; the server, the simulator and the Formation tab share `FormationClock.cs`.

A link takes `"inState": ["turn"]` to count only in those states. Outside them a health line waits, while a death is not heard later. `"do": {"state": "turn"}` sends the formation to a state when the piece in `when.died` dies (`any` = each piece that dies), or when the piece in `when.member` (else the first living one of `when.role`) is down to `when.healthBelow`. The pieces that are left carry on after the leader dies, but the Formation tab does not offer the leader's death as this trigger.

`"when": {"leaderState": "spread"}` fires (once) when the leader's AI is in its state `spread`. Use it with `"do": {"state": "<formation state>"}`: the AI holds the conditions (time, distance to the player, health), the formation holds the movement. The same AI state can carry the `member:<id>` summon line of the pieces that join at that moment.

`killAll` and `killBehind` take `delay` and `delayMax`: `"do": {"kind": "killAll", "delay": 0.5, "delayMax": 1.5}` makes every piece blow up on its own, between half a second and a second and a half later.

A member with a `count` above 1 has no piece called by its own id: its pieces are `m1#1`, `m1#2`... A link that says `died: "m1"` for a counted member never fires (the Ghost Train's cars stayed alive that way). Name one of the numbered pieces, or use `died: "any"` to hear every piece and the leader. The Formation tab's Problems list and the server log (`formation: ...`) report a link that names a piece the formation does not have.

## Examples to copy from

| Shape of the fight | Read |
|---|---|
| Wander until a player is close, then a round of aim, arc, shoot | `brains\world\ninjaa_ai.json` and `ninjaagrenade_ai.json`. The arc drops bombs with `facing` `same`. The bombs sit on `summonerInState` of `"aim"` and also on a timer, then fire one shot and `selfDestruct`. `killSummonsOnDeath` takes the bombs with the kitten. |
| Guards that wander around their summoner, then hunt the player when it dies | A summon line on the boss makes the guards with an AI of two states. `guard`: `wander` with `around` `summoner`, a small `distance` and `interval`. `hunt`: `approach` (or `orbit`). The transition `guard` to `hunt` has one condition, `summonerDead`. With `killSummonsOnDeath` on the boss's AI the guards die with it instead, so leave that off. |
| Sit still, blow up when a player is close, leave a ring shooter | `bombbarrel_ai.json` and `dungeons\bomb\new_bombbarrelboom_ai.json`. The ring unit has `firstShotDelay` 0, `durationSeconds` 1.5, `excludeFromRoomClear`, `always` fire. |
| Grenades thrown from an arm into a line, and missiles that stop and burst | `brains\world\flakboss_ai.json` with `formations\world\robo_bomber.json` (the arm and the landing points), `flakbossexploder_ai.json`, `flakblimp2_ai.json` and `flakblimp2exploder_ai.json`. `toss`, a wait, one `always` shot, `selfDestruct`. |
| Strafing runs: a straight line down the passage or beside the drill, out of the room a turn away, and gone | `brains\dungeons\rescue\escortgrunt_strafe_ai.json` and `escortspotter_escort_ai.json`: `course`, `outsideRoom`, `despawn`, `keepPace`. The unit type says where it flies in from (`arrive`). |
| A boss that flies like the spotters and launches the turrets' missile at the drill | `brains\dungeons\rescue\dungeon_rescue_escortgoliath.json` (the `course` states of `escortspotter_escort_ai.json` plus a summon line of `escortturretmissile`) and `dungeon_rescue_escorttrain1.json` |
| Hunt another unit instead of the players: a planted mine that rings, flies and blows up, a turret that launches slow missiles | `brains\dungeons\rescue\dungeon_rescue_escortbomb.json`, `..._escortturret.json` and `..._escortturretmissile.json`. The unit type of the map says `attacks`; inside the AI "the player" is that unit. |
| A hit starts a straight bolt and each new hit extends it | `brains\world\minelayer_ai.json` and `minelayergrenade_ai.json`. `dash` plus `hitInState`, described below. |
| An escort that is sent away at half health, a run, a full heal and a new escort, once every 30 s | `brains\world\tunaleader_ai.json` with `tuna_ai.json`: `despawnSummons`, `heal`, `comesAlone`. The 30 s is a state with no `healthBelow` transition. |
| Walk a shape and leave something at each corner | `gridleader.json` (`steps`, summon `on` `corner`) and `beequeen.json` (a hexagon, summons that walk a smaller one). |
| Born as another unit, then swell back | `puffer_small.json` and `pufferfish_ai.json`. `becomes` on a state. As the *first* state it is a swap at birth. |
| A chain that follows the head, and dies from the break backward | `formations\world\centipede.json` plus `centipede_ai.json` (`waveAngle` on the head). |
| Pods that fly to a slot and may stop | `formations\world\sergeant_pup.json`, place `follow`. |
| Followers that keep up with a leader but aim and shoot on their own | `formations\world\laser_setter.json` with `brains\world\lasershipleader_ai.json` and `lasership_ai.json`: place `follow`, `leavePlace` on the aiming states, `killSummonsOnDeath`. The followers' range is a little longer than the leader's because they fly behind it. |
| A ring that holds, then turns, and opens one shield at a time | `formations\world\sweeper.json`: states, a `relative` ring and shields that wait for the piece before. |
| A boss with a ring around it that runs timed events: pieces that act one after another, a gap in the shields that travels, hands that break loose | `formations\world	ime_ghost.json` with `brains\world	ime_ghost_ai.json`, `time_ghost_number_ai.json`, `time_ghost_hour_ai.json` and `time_ghost_minute_ai.json`: formation states as a timeline, `signal` links, shields by state, `leaderState` links, `leavePlace` and `sweep`. |
| A ring that opens and a second one that comes out of the middle; pieces that die one by one after the leader | `formations\world\ghostship.json` with `brains\world\ghostship_ai.json`: two `ring` members (the second `summoned`, `radius` 0.1), a state with `push`, a `leaderState` link and a `killAll` with `delay` and `delayMax`. |
| Phases, summons on a ring, a shield that waits for siblings | `brains\world\ambassador.json`. Not `formations\world\ambassador_body.json`. |
| Summons that dance to the boss's states, health breakpoints that run once, a dash through points it shot | `brains\world\kaiju_ai.json` with `kaijububblemedium_corner_ai.json` (`summonerInState`, even-paced locked orbits), `healthBelow` with not `visited`, and the `dash` state: a `path` with `frame` `entry` on the gun's red circles, `warningOn` `corner` for the sound. |

## The Great Pooper, as a worked case

The request, turned into states:

- Until it is hit, wander slowly. The unit's top speed is 1.5, so `speed` 0.55 is about 0.8 units per second. It has no guns, so `fire.enabled` is false.
- On a hit: face away from the player, drop a Waste Bomb on the spot (`place` `here`), move about 10 units in about 1 second.
- Then drop one more bomb and wander again.
- A hit during that second drops a bomb immediately and the bolt continues. The closing bomb is pushed back by one for every such hit.

`flee` cannot do the heading: it retargets every tick, and at 45 degrees per second a turn of 180 degrees takes four seconds, so the "10 units" would be a curve. `dash` with `facing` `away`, `topSpeed` 12 and `speed` 1 slides, and from a standstill the acceleration of a slide (`max(3, topSpeed * 3)`) covers about 10 units in one second. `turnMult` 10 brings the nose around at 450 degrees per second while it is already moving.

`recentlyHit` cannot do the extra bomb: the hit that *enters* the bolt is still "recent", so a self-transition on it would drop a bomb every chained hop of the same tick. `hitInState` is false for that entering hit and true for the next one. The bolt's transitions, in order, are `hitInState` back to `bolt`, then `timeInState` 1 to `close`. `close` summons the last bomb and leaves for `wander` on `always`, in the same tick. Each re-entry of `bolt` summons, locks the away heading again, and starts the second over. That is "a hit between the second and the third goes on to a fourth".

The Waste Bomb is the gun the unit already has: mode 7, arc 360, 16 bullets, burst 1, rate 20, reload 1.5. It waits with firing off. `playerWithin` 4 or `timeInState` 3 goes to a 0.12 second `always` shot, then `selfDestruct`. `firstShotDelay` 0 so a player who is already close gets the ring now. `excludeFromRoomClear` so a room does not wait for it. `contact.explodeRadius` is not set: that would destroy it without the shot.

The dungeon twin, Greater Pooper (`DQ_CS_21MID_minelayer`, grenade `DQ_CS_21MID_minelayergrenade`), is a different unit. A request for one template does not silently cover the other. Its gun line is not the same.

## Before you finish

- The id, the file name and `name` match. `units` has the template. The folder is `world` or `dungeons\<name>`, not `generic`.
- Every summon line names the AI the summoned unit should run.
- A bomb that shoots does it in a firing state and only then dies. `explodeRadius` is only for a blast with no shot.
- A distance you were asked for was checked against `topSpeed`, acceleration and turn rate, not against `speed` 1 and a wish.
- No field is set on a mode that does not read it, apart from values the editor leaves in place.
- New editor text exists in both language files, as the full English string.
- The update notes of the version in progress have a line. `docs\enemy-ai.md` and `Server\ai\README.md` mention a new move or condition.
- The projects whose code changed build, and no AI or formation problem is listed. `python tools/make_ai_checklist.py` was run.
- A change to the editor was looked at in the real launcher window.
- The description tells a reader what they would see, and that it is a reconstruction.
- **Every** file (AI, behavior and formation) has `author` and `madeBy` (`Server\ai\README.md`, *Who made a file*): `assisted` for
  a unit made from a person's description of it, `batch` for units generated together that nobody described or reviewed (they are
  left out of a world that only spawns finished units). Never leave it out. If you do not know how a file you were given was made,
  ask.
- The user was told which files changed and what to test in the game.
