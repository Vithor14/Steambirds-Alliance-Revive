# Steambirds Alliance Revive 0.18.0

**Status: released (20/12/2026).** English notes for GitHub: `release-notes-0.18.0.md`. Later changes go to `update-notes-0.18.1.md`.

Base: 0.17.3 (18/12/2026). Client **201219.1413**. Steambirds Quieter **1.42.1** (was 1.41.0; 1.42.0 was the sparks, not released).

## Thanks

- **Thank you, Melchi ([@Melchi88](https://github.com/Melchi88)).** Pull request [#14](https://github.com/Vithor14/Steambirds-Alliance-Revive/pull/14) is the main work behind this release: it rebuilds Kai's fight, adds the Enemy AI options used by it and stops boss minions from farming loot. Pull request [#13](https://github.com/Vithor14/Steambirds-Alliance-Revive/pull/13) also brought event-boss guidance and arenas, first released in 0.14.1 and included by this update


## Enemy AI: testing guns
## Enemy AI: testing guns

- **New chat command `/guntest` shows one gun mount of a unit on its own,** so an attack seen in the game can be tied to the mount name
  the game data gives it (the index an AI file's `fire.guns` uses). `/guntest UNIT` lists the unit's mounts with their fire mode, bullets
  per shot, burst, cooldown, speed, lifetime and damage; `/guntest UNIT MOUNT [seconds]` (MOUNT is the index or the name) puts that unit
  14 units in front of you, still, facing you and unhurtable, firing only that mount, and starts it again at most `seconds` (default 3)
  after each burst, even when the game's cooldown is 100000 (many boss mounts). Mounts that deal no damage (warnings, markers, charge-up
  rings) fire too, and a mount does not wait for the mount it follows (`syncTo`). A new `/guntest` replaces the last test unit;
  `/guntest off` or `/clear` removes it (`Server\Enemies.GunTest.cs`).

## Enemy AI: reloading guns

- **An AI state can reload its guns when it starts** (`fire.reload`, the Enemy AI tab's "Reload the guns when the state starts" under
  Weapons, the summary says "reloads on start"). The guns the state fires start over, even one still waiting out its cooldown; a mount
  that follows another (`syncTo`) waits its sync offset first, as when the unit wakes. Until now a gun kept its own clock across
  states, so the many boss mounts whose cooldown is 100000 seconds in the game data (Kai's blast, the Tidal Cannons'
  charge and fire) fired one burst per fight. The server (`Enemies.ReloadStateGuns`) and the simulator (`AiSimUnit.ReloadGuns`, which
  logs "guns reloaded") follow the same rule.
- **Kai (`kaiju_ai`) reloads in every state that fires,** so its red circles, its 4-way shot and its blast fire each time its dash comes
  round (Kai's second phase, below). They fire with `always`: without it a mount of that fire mode waits for the player to be within 60 degrees
  of the unit's front (`Server\ai\brains\world\kaiju_ai.json`).

## Enemy AI: shots per burst

- **An AI state can change how many shots a gun fires before its cooldown** (`fire.burst` and `fire.burstGuns`, the Enemy AI tab's "Shots per
  burst" and "Guns with that burst" under Weapons, the summary says "bursts of N"). The burst is in the game data, so until now a gun that
  fires in waves could only be slowed down. The bullets of each shot and the cooldown stay the gun's own. 0 = the gun's own burst. Server
  and simulator share the rule (`AiOutput.BurstOf`).

## Enemy AI: locking on one player

- **An AI state can lock on one player** (`lockTarget`, the Enemy AI tab's "Lock on one player" in the State section). Until now every
  unit looked at the nearest live player, so it changed target in the middle of a chase. A state with the lock stays on the player that
  made it start, however close the others come. A transition into such a state tries every live player, the nearest first, and the same
  player has to meet all its player conditions, so `playerWithin` with `facingTarget` is a real detection cone: a player in it is seen
  even when another one is closer behind the unit. When the locked player falls or leaves, a `hasTarget` `not` transition fires; without
  one the unit locks on the nearest player. Units without the option behave as before (`AiRuntime.LockedPlayer`, `Enemies.FocusLocked`).

## Enemy AI: guns fired on death

- **An AI can fire guns as its unit dies** (`deathGuns`, the Enemy AI tab's "Guns fired on death" in *Whole AI > When it dies*). It is a list of
  gun mounts, one shot of each, for every kind of death: shot down, blown up, out of time or killed with its summoner, not when the unit only
  vanishes. The unit stops, cannot be hurt any more, fires them and goes, 0.15 seconds after the last shot; a mount that follows another
  (`syncTo`) waits its sync offset. The client needs the unit to be there for the shot, and the bullets stay after it. Server
  (`Enemies.DeathGuns.cs`) and simulator (`AiSimUnit`) share the timing (`AiDeathGuns`).
- **A dash near the edge of a room or of the arena stays straight.** The server keeps a unit's destination inside the room, and the dash aimed
  40 units ahead, so it bent toward the middle long before the wall. It now aims 8 units ahead. The open world has no such limit.

## Enemy AI: shot down but not dead, blasts, warnings and dots

- **An AI can keep its unit alive when it is shot down** (`downedState`, "Shot down: goes to state" in *Whole AI > When it dies*). The first
  time the health runs out the unit goes to that state with an empty health bar instead of dying. `durationSeconds` stops counting and its
  `deathGuns` never fire after that (`Server\Enemies.Downed.cs`).
- **A state that blows up can destroy another unit with it** (`blastKills` and `blastRadius`, "Blast destroys" and "Blast radius" under State).
- **A state can play a short warning effect** (`warning`, `warningEvery`, under Look), such as the game's striped red circles
  `dangerCircle_1`, `_2`, `_2_1` and `_3`, and can take off the effects an earlier state put on (`clearEffect`).
- **A state can show a second visual effect at the same time as the first** (`effect2`, "Second visual effect" under Look). The game's
  units have two places for a lasting effect and the server only used one. Server and simulator.
- **"Its summons vanish" (`despawnSummons`) clears everything its unit has summoned, shielded ones too.** The summons go away as the state
  starts, with no explosion and without firing their `deathGuns`, and the ones that go no longer count for the caps of the state's own
  summon lines. On the server they go at the end of the tick and free their places on a ring. Kai uses it when its Hydrosphere breaks.
- **Summon lines of different states can share one timer** (`timer`, "Shared timer" on a summon line). Lines with the same name count
  one interval together, so a boss can summon every 8 seconds while it goes through its attacks. Until now each state had a timer of its own.
- **"Leaves the game when it starts" (`despawn`) also skips the unit's `deathGuns`,** so a unit can end without an explosion, XP, loot,
  death guns or death summons. Kai's small bubbles end this way. Server and simulator.
- **A state can fire harmless guns as ordinary shots** (`fire.harmlessGuns`, "Harmless guns it fires as plain shots" under Weapons): warnings
  and markers the game draws, such as Kai's seven red circles, which never appeared before because a gun that deals no damage never fired.
- **A state can fire guns that deal no damage** (`fire.tracerGuns`, "Harmless guns it fires too" under Weapons). Until now such a gun never
  fired. Each dot homes in on the player the unit looks at (the client's own homing flight), so turning away only bends the line and no dot
  flies past; the server ends it when it reaches that player (`Server\Enemies.Tracers.cs`, `Shared\EnemyAi\AiTracers.cs`). A player who flies
  straight away fast enough outlives a dot's flight time, and it fades before it gets there. The simulator follows the same rules.

## Enemy AI: Kai's first phase

- **Kai starts with a shielded phase** (`kaiju_ai`, states `waiting` and `hydrosphere`). Kai waits shielded until a player comes within
  30 units, then stays put, faces the player and takes no damage while the Hydrosphere (`kaijubigbubble`) lives on it. The Hydrosphere is
  the red orb that pulses from Kai's center (mount `core`, radius about 4, heavy damage), and its second mount slows to half speed, and
  frosts, every plane inside a radius of about 9.5. That shot is invisible in the game data, so the blue ring that pulses outward is the game's own
  effect `enemyShieldWaterZone_3` (radius about 10.7), shown as Kai's shield look. The game's red zapping ring in its large size (`enemyEffect_DamageZone_large`, radius about 4.4) covers Kai's model as long as the Hydrosphere lives. Two Water Serpents (`kaijuminion`) come after the player in steps: they stop for half a
  second to turn to the player, go straight ahead for 2 seconds at 2.5 units per second, and repeat.
  They fire from the moment they appear, however far the player is, and a red zapping ring (the game's `enemyEffect_DamageZone_small`, radius about 1.5) stays around them.
  Their flash gun fires one shot of 3 bullets every 2 seconds instead of the 3 waves of its game data (`fire.burst` 1).
- **Two volleys of three small Tidal Cannons (`kaijuspraylefty`) come before every wave of Timed Bombs,** the first wave included (states
  `sprays` and `sprays_turned`). They appear inside the blue ring (8 units from Kai), evenly spread, turn to the nearest player,
  wind up for half a second (mount `charge`), spray water for 1.5 seconds (mount `fire`), still turning after the player, and blow up. When
  all three are gone three more do the same, 15 degrees farther counter-clockwise, and the bombs fly out when those are gone. They cannot
  be hurt at any time. The first bombs now come about 5.5 seconds after Kai wakes. New AI: `kaijuspraylefty_ai`.
- **Kai's first phase is one loop of states now:** `sprays`, `sprays_turned`, `bombs`, `sirens`, `cannons` and back, about 22 seconds a round as
  before (it had the bomb and Siren states twice). The three big Tidal Cannons still come once per fight (`keepTimer` on their summon line).
- **Six Timed Bombs (`kaijubigbubblebomb`) fly out of Kai's center after the sprayers,** 60 degrees apart. They fly for 3 seconds at 3.5
  units per second, just past the blue ring, then keep drifting outward at 0.5 until they blow up, about 15.5 units from Kai. The game's red weak spot rings (`weakspot_stateful`) around each one say it can be shot. They fire their small water
  ring (mount `lasercharge`) all the time. For the last 3 seconds a bomb shows the game's striped red warning circle (`dangerCircle_2`,
  radius 6). It blows up after 10 seconds, and only then fires `explodegun` and `explodegun2`: one ring of 20 curving bullets each,
  0.2 seconds apart. While the Hydrosphere is up, six new ones come 12 seconds after each wave blew up (Kai's state `bombs`, about every 22 seconds).
- **A Timed Bomb that is shot down changes sides instead of exploding.** For 6 seconds it cannot be hurt and creeps after the closest
  player at 2.5 units per second, with a line of green dots (its `main` gun, no damage) toward them, still firing `lasercharge`, with no red
  rings and no warning circle. The dots home in on that player and go away when they reach them. Then it blows up without bullets. If it is inside Kai's blue ring at that moment it destroys the
  Hydrosphere. Shooting down a bomb gives no XP and no loot. The distances, the times, the one ring per gun (the game data has 3
  waves a second apart) and what a captured bomb does are reconstructions. New AI: `kaijubigbubblebomb_ai`.
- **Three big Tidal Cannons (`kaijuspraylefty2`) join when the first wave of bombs blows up** (state `cannons`). They appear 5 units from Kai in an even circle,
  northeast, south and northwest, each facing away from it. They wind up for a second, then spray water straight ahead without stopping (about 6 units of
  reach). They wander slowly near where they appeared until a player is in the cone in front of them (15 units, 30 degrees to each side),
  then lock on that player and creep after them at 2 units per second, still spraying, even when another player comes closer. When that
  player falls or leaves they wander again. A cannon that is destroyed does not come back, and none appear if the Hydrosphere breaks before
  that. New AI: `kaijuspraylefty2_ai`.
- **Three Sirens (`kaijuringminion`) circle Kai with every wave of Timed Bombs** (state `sirens`). They appear just
  inside the blue ring (9.3 units from Kai) 2 seconds before the bombs blow up and go around Kai clockwise, evenly spread, a lap every 5 seconds. Their circle
  shrinks to the edge of Kai's body (3.8 units) in 3 seconds, they stay on it for 7 more, always firing their splash, and then blow up.
  They cannot be hurt for the first second only. The lap time, the
  size of the small circle and the small explosion at the end are reconstructions. New AI: `kaijuringminion_ai`.
- **A locked orbit can go around by itself and close in** (Enemy AI > Movement, `orbit` with "Lock to the circle"): "Goes around (degrees/s)"
  (`revolve`) keeps units that start evenly spread evenly spread, and "Closes in over (s)" (`closeSeconds`) shrinks or grows the circle
  evenly to Distance. Until now a locked unit only turned with its summoner's body, and a free orbit let units push each other off the circle.
- **Breaking the Hydrosphere ends the phase,** with a captured Timed Bomb or by shooting it down (a reconstruction: its game data gives it
  health of its own and a line for when it is hit). The red pulse, the blue ring and the frost go, Kai can be hurt and says "Damage detected."
  (state `damaged`, 4.5 seconds), and everything it has out vanishes at once: Water Serpents, Tidal Cannons, Sirens and Timed Bombs, without
  explosions or bullet rings, because that many at the same moment dropped the frame rate. Then its bubbles take their places (below). New AIs: `kaijubigbubble_ai`, `kaijuminion_ai`.
- **Six bubbles (`kaijububblemedium`) fly out of Kai's center as the Hydrosphere breaks** and take their places in a big triangle around it, in
  about 4 seconds: three at the corners and three halfway between them. They fire both their weapons all the way, the damage core and the
  frost that slows a plane, and each one wears the red zapping ring over the core and the pulsing blue circle where the frost reaches. The bubbles cannot be hurt and go when Kai dies.
  The size (corners 14 units from Kai, the others 7) and the way it points (one corner up the map) are reconstructions.
  New AIs: `kaijububblemedium_corner_ai`, `kaijububblemedium_side_ai`.
- **Kai stands still in its second phase,** turned to the player, except for its dash (Kai's second phase, below). Until now it wandered
  between its gun groups.
- **Three small bubbles (`kaijububblesmall`) chase players in the second phase.** They appear inside Kai as the triangle opens, each facing one of its
  corners, lock on the nearest player and chase them for 10 seconds. They turn at 50 degrees a second, five times their
  game data, so they curve after the player instead of turning on the spot, and they leave a short line of water stars behind.
  Each wears the small red zapping ring (`enemyEffect_DamageZone_small`). Then they vanish. Three more come every
  8 seconds, so two waves are out together for 2 seconds. They cannot be hurt. New AI: `kaijububblesmall_ai`.
- **A unit that stands still keeps its aim when another enemy is close.** The rule that keeps enemies from stacking moves the point a unit steers
  to, and a unit in a `hold` state cannot move, so it only turned its body, and its guns, up to 50 degrees off the player
  (`Server\Enemies.Ai.cs`). It shows on Kai's sprayers when a Water Serpent or a Siren passes, and applies to every unit that holds.
- **A unit is born at the speed of its first AI state.** A unit that starts in a `hold` state is born at rest, and one whose first state has a
  `topSpeed` starts no faster than it. Until now every unit was born at its game speed and braked, so a Water Serpent (20 in the game data)
  lunged for 6 seconds before it crept, and a unit meant to stand still drifted about 1 unit. Server and simulator share the rule (`AiMotion.BirthSpeed`).

## Enemy AI: Kai's second phase

- **The bubbles weave the Breathing Vortex** (`kaiju_ai` states `formed`, `inhale_1` to `exhale_2`; `kaijububblemedium_corner_ai` and
  `kaijububblemedium_side_ai` follow Kai's state). 6 seconds after the triangle is whole, two cycles of 9.45 seconds, every bubble at the
  4 units per second it flew out at, with no stop and no easing: on the inhale (5.6 seconds) the outer trio spirals clockwise in to the ring
  the inner trio leaves, while the inner trio spirals counter-clockwise into Kai's center; on the exhale (3.85 seconds) the outer trio glides
  on clockwise along that ring while the hidden trio spirals out counter-clockwise through the gaps to the corners, so the triangle ends
  upside down; the second cycle turns it upright again. The trios never come closer than about 3 units. Kai fires
  nothing in phase two now: the old gun loop (ricochet, trail, blast, and all of them faster under 30% health) is gone.
- **Kai dashes at 75%, 50% and 25% health** (states `punish_75`, `punish_50`, `punish_25`, `aim`, `dash`, `blast`; it dashed when it lost a
  fifth of its health during the dance before). The first time its health is at or under each of them, from any state of its second phase or
  the Tidal Destroyers' warning, it becomes invulnerable, everything it has out vanishes, and it fires its gun 0 (`kaijuricochet`): seven red circles 15 units
  around it, on the points of a seven-pointed star, the first one straight ahead. The game makes each one last a second longer than the one
  before (4 to 10 seconds, the gun's `multiLifetime`). Kai stays still with a red rectangle ahead of it for 2 seconds, then dashes through the
  circles in star order at 35 units per second, each time to the other side of the arena, its body spinning at 270 degrees a second (720 at first, which looked shaky in the
  game: the client sees a turn about 10 times a second, and 72 degrees on a square body reads as a turn backwards) and firing
  its 4-way shot (`kaijuricochet4shot`). It reaches each circle as the game takes it away, plays the boosters' sound at every turn
  (`enemyDashMedium`), comes back to its middle and fires its blast (`kaijuricochetblast`). Its shield goes after the first dash (`shieldSeconds` 0.6, the
  first leg): from the second circle on it can be hurt. All through the dashing phase it also fires its trail (`kaijuricochettrail`).
- **From 5% health Kai never stops dashing** (states `final_punish` to `final_dash`, then `loop_blast`, `loop_punish`, `loop_aim`, `loop_dash`
  over and over): circles, a red rectangle, the dash and the blast again until it dies. Only the first dash of that run is shielded.
- **Then Tidal Destroyers run lanes out of Kai** (states `lefty_warn`, `lefty_1`, `lefty_2`; new AI `kaijugiantlefty_ai`), after the dash or when
  the two cycles end: the bubbles that are left vanish, Kai stays invulnerable with a big red circle on it (6 units, `dangerCircle_2`) for 2 seconds, then three Tidal Destroyers
  (`kaijugiantlefty`) appear 120 degrees apart around it, each with a red rectangle ahead, rush out in straight lines spraying water and vanish
  as they reach the edge of the arena square, 40 units from its middle (condition `outsideArena`, 8 seconds at the latest; 5 units per second
  an eighth of a second after they start, held for 0.4 seconds, then speeding up 19 units per second each second to 40); three more follow 60 degrees round, 4 seconds after the first, down the lanes that were safe. 4 seconds later Kai goes back to its
  first phase: a new Hydrosphere, the Water Serpents and the round of sprays and bombs.
- **The Tidal Destroyers fly straight to the end now:** their runs are a `course` (a line nothing bends) instead of a `dash`. A dash is kept
  inside the arena square the server holds units in (40 units from its middle), so at 40 units per second some slid along its edge and others
  pushed against it until they vanished. They also start slower: 5 units per second instead of 8 (`kaijugiantlefty_ai`).
- **Kai glides through its dash like a top, spinning counter-clockwise** (`spinRate` -270 in `dash`, `final_dash` and `loop_dash`). The wobble
  came from the server: for a unit that slides straight while its body spins, it told the client the unit moved the way its body pointed, and
  the client pushed it around a turning line between two updates. Every sliding unit now sends the way it moves (`Server\Enemies.Ai.cs`,
  `Enemies.Messages.cs`).
- **Kai's dash no longer sticks at the edge of the arena.** Its circles are 15 units around where it starts, so near the edge of the arena
  square one could be past it: Kai was held at the edge, never reached it and shook there, spinning, until the fight was cleared. A path point
  now counts as reached once its leg has taken twice the time it should (plus 0.75 seconds), so the path goes on to the next one. Every
  `path` move does this (`Shared\EnemyAi\AiRuntime.cs`), in the game and the simulator.
- **At or under 50% health Kai's first phase comes back upgraded** (state `hydrosphere_plus`, chosen when the second wave of Tidal Destroyers
  goes). The same Hydrosphere, Water Serpents and round of sprays, with no Timed Bombs (its own round of states, `plus_sprays` to
  `plus_cannons`; `plus_calm` takes the bombs' time and summons nothing), and also four orbs (`kaijubigbubble2bubble`, new AI
  `kaijubigbubble2bubble_ai`) that creep out of Kai to the north, east, south and west, to just past the blue ring, with a pulsing blue
  circle, firing `core2` and `water`; shot down, they cannot be hurt, fire `core` and `burst` and drift back into Kai, where they vanish.
  Since 16/12 the orbs stop at 11.1 units, where the blue ring covers about 40% of their circle, show the Timed Bomb's red target rings
  until they are downed, and fly back in 1.6 seconds instead of 6. When all four are back the Hydrosphere goes and Kai can be hurt: the
  triangle phase starts.
  And, 10 seconds after the upgraded Hydrosphere starts, four spear missiles (`kaijubigbubble2missile`, new AI `kaijubigbubble2missile_ai`)
  that cannot be hurt: they fly out between the orbs, to about 22 units, farther than the orbs, leaving a trail of slow bullets (`lasercharge`,
  three 120 degrees apart), turn to the nearest player for 3 seconds with a red rectangle ahead (`dangerRect_3`) and fly that way as far again,
  with the engine plume `darkSmoke` at the tail (the game's own `particlePositions` of that unit name it), sparks (`grindSparks`, matched by eye to a video of the original, whose yellow-to-red smoke is not found yet) and a yellow ring (`lockOnCrosshair`, a guess at the look). They burst in the Timed Bomb's spiral
  (`deathGuns`: `explodegun`, `explodegun2`); one that touches an orb blows up and downs it, so a pilot can lure a missile into
  one. The big Tidal Cannons still come once per fight across both rounds (shared timer `cannons` instead of `keepTimer`). What the orbs and missiles do is rebuilt from a description of the fight.
  Since 16/12 four new missiles come 10 seconds after the last ones blew up, as long as the upgraded Hydrosphere lasts, and the missiles
  show the red target rings in place of the sparks (the client has two effect slots).
- **Kai's hands in the upgraded Hydrosphere** (new AIs `kaijulefty_ai` and `kaijuboth_ai`, invulnerable): 2 seconds in, four small hands
  (`kaijulefty`) in a half circle 6 units ahead of where Kai faces, turned to the nearest player, fire `charge`, `charge2` and `charge3` in quick
  turn, then `fire` and `fire2` together, and vanish after 3.5 seconds; then four more in a half circle on the edge of the blue ring, the same
  way; then four big hands (`kaijuboth`) facing away from Kai to the north, east, south and west, with the same charges and shots, vanish
  after `fire2`. 10 seconds later it starts over. Rebuilt from a description of the fight.
- The timings of the dance, the speed of the dash, the size of the rectangles (`dangerRect_3`) and the sound are reconstructions from a
  description of the fight. Played in the game, and checked in a headless run of the shared simulator, which also showed the dash on each
  circle at the second it goes.

## Enemy AI: Kai from 50% health, its missiles and its lanes (16/12)

- **From 50% health Kai turns clockwise instead of facing the player,** 50 degrees a second, for the rest of the fight: in phase two, during
  the Tidal Destroyers and in the upgraded Hydrosphere. Its dashing phase (the circles, the aim, the dash and the blast) is unchanged
  (`move.spinBelow` 0.5 with `spinRate` 50 in those states of `kaiju_ai`; 30 at first).
- **From 50% health the Tidal Destroyers come in three waves of two,** one second apart: one straight ahead of where Kai faces and one
  straight behind it (states `lefty_plus_1` to `lefty_plus_3`), so with Kai turning each wave runs 50 degrees further round. 4 seconds after
  the last one the upgraded Hydrosphere starts. Above 50% the two waves of three stay, swapped: the first one now has a lane going south.
- **The Tidal Destroyers start slower** (4 units per second instead of 5) **and no longer vanish early.** They ended their run at the edge of
  the arena square of `enemies.json`, which in the open world is fixed around the middle of the world (0, 0), not around Kai: a Kai spawned
  with `/enemy` near the middle lost its lanes on one side at about 27 units, and one spawned with `/eventboss` far from the middle lost
  every lane as soon as its rush ended. They now vanish 40 units from Kai, wherever it is (`kaijugiantlefty_ai`, condition `summonerBeyond`).
- **The Tidal Destroyers stop speeding up at 12 units per second** (was 40, which they only reached about where they vanish, so they seemed to
  speed up forever). They gain speed at the same rate, 19 units per second each second (`kaijugiantlefty_ai`, `topSpeed` of `surge`).
- **The upgraded Hydrosphere has no small Tidal Cannons.** Its states keep the time of the sprayers' volleys (2.5 seconds each). Its Sirens
  were taken out too, and came back on 19/12 (below).
- **The orbs ("minihydrospheres") come out faster and stay closer:** 4 units per second for 2.25 seconds, to 9.2 units from Kai (were 2 for
  5.4, to 11.1) (`kaijubigbubble2bubble_ai`).
- **The spear missiles stay nearer Kai, aim a little slower and show their danger differently:** they fly out to 14 units (was 22), turn to
  the player at 2.4 times their turn rate (was 3), wear the red target rings of the Timed Bomb again (in place of the yellow lock-on ring,
  next to the sparks), and once they are done aiming the red rectangle ahead of them gives way to the striped red circle on the missile
  itself while it flies (`dangerCircle_2`, radius 6). They fly at the player at the 4 units per second they flew out at (was 9), for 5.75
  seconds, about the same distance as before (`kaijubigbubble2missile_ai`).
- **A spear missile that reaches the big Hydrosphere blows up there,** with its spiral, instead of flying through it (within 4.5 units of
  its center).
- **Three grenade hands come 10 seconds after the orbs,** once per upgraded Hydrosphere (new AIs `kaijugrenadelefty_ai` and
  `kaijugrenade_ai`). They appear 6 units around Kai, 120 degrees apart, and wander slowly there without firing until a player comes within 7 units
  or hits them (and again when no player is alive):
  each hand wakes by itself, so a player can draw one and leave the other two. A hand cannot be dragged out of the arena: when the nearest
  player is more than 18 units from it, or it is more than 18 units from Kai, it flies back and wanders near Kai again. An awake hand turns to the nearest player and creeps after it at
  1.5 units per second, turning slowly (45 degrees per second, an eighth of their own rate), and fire their `charge` mount every 3 seconds (a burst of 6,
  reloaded each time: its cooldown in the game data is 100000 seconds). After each burst a hand throws a grenade (`kaijugrenade`) ahead of
  it, one every 3 seconds, which flies about 13 units straight on at 6 units per second, firing its mount `core` all the way, and bursts with one more shot of
  `core` and a ring of 8 bullets (its mount `boom`), at once if it reaches a player. The hands can be shot down; the grenades cannot. They go with
  the rest of Kai's minions when the triangle phase starts. Speeds, distances and the 3-second rhythm are reconstructions.
- **A spear missile that hits an orb blows up without its spiral of bullets,** and so do the missiles still out when the triangle phase starts
  (all of Kai's other minions vanish then, as before).
- **New AI options for these:** `move.spinBelow` ("Spin only under health (0-1)": with Spin, the body spins only while the unit's health is at or
  under that fraction), the state field `noDeathGuns` ("Blows up without its death guns", with Blows up when it starts), the AI field
  `explodeOnDespawn` ("Blows up when its summoner sends it away": a summon sent away by its summoner's "Its summons vanish" blows up, with no
  XP, loot, death guns or death summons, instead of vanishing) and the condition `summonerBeyond` ("Farther from its summoner than (units)").
  Server, simulator and the editor.
- Checked in a headless run of the shared simulator and played in the game. The spin rate, the two-per-wave lanes and the distances are
  reconstructions from a description of the fight.

## Enemy AI: Kai's triangle, orbs and smart missiles (19/12)

- **The bubbles hold the upside-down triangle for 4 seconds** before the second cycle of the Breathing Vortex turns it upright again (new
  state `inverted` of `kaiju_ai`, between `exhale_1` and `inhale_2`). Kai can be hurt all that time, so its open phase is 4 seconds longer.
- **The orbs and the smart missiles of the upgraded Hydrosphere swapped places:** the orbs (`kaijubigbubble2bubble`) fly out to the
  northeast, southeast, southwest and northwest, the missiles (`kaijubigbubble2missile`) to the north, east, south and west.
- **A smart missile only locks on a player near it,** within 7.5 units (its red circle has a radius of 6); it aimed at the nearest player at
  any distance before. With nobody that close once it has flown out, it turns clockwise on the spot, 90 degrees a second, until somebody is
  (new state `search`). While it aims it stays on that player, and loses them when they get more than 9 units away: it then flies off at once
  the way it points. A missile that finds nobody for 10 seconds blows up where it is, with its spiral, so the next four (10 seconds after the
  last one is gone) are not held back. It fires its slow bullets (`lasercharge`) all its life now, also while it searches and aims.
- **A smart missile that flies at the big blue ring blows up at its edge** (10.7 units from Kai, was 4.5). The orbs reach a little past that
  edge, so a missile can still be lured into one, from close by and along the edge (`kaijubigbubble2missile_ai`).
- **The Sirens are back in the upgraded Hydrosphere,** three of them at the same moment of the round as in the normal one (state
  `plus_sirens`, 2 seconds before the bombs of the normal round would blow up).
- **Kai brings its Water Serpents (`kaijuminion`) back:** every 30 seconds of a Hydrosphere phase it makes new ones when none is left, two in
  the normal phase and three in the upgraded one (which starts with three too, was two). While one lives none come until the next check.
- **The Water Serpents wander until a player comes within 8 units** (they went after the nearest player at any distance): the same straight
  steps as in the chase, each in a random direction, within about 17 units of Kai. They give up past 12 units. They only fire the splash
  around them while they wander; the shot aimed at the player comes with the chase (`kaijuminion_ai`).
- **The grenade hands (`kaijugrenadelefty`) throw their grenades all the time,** one every 3 seconds, also while they wander and fly back (only
  in a chase before), and wake when a player comes within 9 units (was 7). A burst of the hand's own gun (`charge`) warns of every grenade;
  a wandering hand flies straight on during it and throws the way it faces. The first grenade comes 0.7 seconds after the hand appears
  (`kaijugrenadelefty_ai`).
- **The smart missiles fly a little farther out:** they stop about 16.7 units from Kai (was 14.7).
- **The Shielded Sphere says "Damage detected." each time an orb gets back to Kai,** just before the orb vanishes. The speaker is the game's own
  unit of that name (`kaijubigbubble2`, new AI `kaijubigbubble2_ai`), invisible and harmless beside the Hydrosphere. Kai still says it too
  when the phase ends.
- **Kai says "Shield test complete. Analyzing Data..." when it is destroyed,** in the dialogue box at the bottom right of the screen, with its
  portrait and the name Commander Kai, and in the chat (the game's own line, `kaijuDEATH`).
- **New in the Enemy AI editor:** *Said by* (`barkBy`, another unit of the same summoner says a state's speech), *Speech on death*
  (`deathBark`) and *Portrait of that speech* (`deathBarkPortrait`). Only the players who had the unit near them get a speech on death.
- Checked in a headless run of the shared simulator and played in the game. The lock distances and the turn rate are estimates.

## Enemy AI: effects that repeat in every state (19/12)

- **Kai's spear missiles have a jet of fire at the tail:** a small burst every 0.15 seconds, all the time they live (the original's state
  `fire_fx_loop`, effect `explosionSmallMuted`, from a listing of build 190510_2231, which played it every second) (`kaijubigbubble2missile_ai`).
- **Their sparks come out of the tail too** (Steambirds Quieter 1.42.0, `EngineSparks.cs`). The missiles wore `grindSparks` already, but the
  game's prefab sits 12 units off the flight plane, so the sparks were not drawn on them. Needs the new plugin.
- **New AI options for it:** `loopEffect` ("Repeated effect"), `loopEffectEvery` ("Repeated effect every (s)"), `loopEffectX` and `loopEffectY`
  ("Repeated effect to the right", "Repeated effect in front": the point of the unit it plays at), in Whole AI. The effect has a
  clock of its own, so it plays beside the warning circles and rectangles of the states and a change of state does not restart it.

## Enemy AI: even-paced circles, acceleration, turned paths and corner warnings

- **A locked orbit can keep an even pace** (`move.steady`, "Even pace along the spiral"): with "Closes in over", the unit flies the spiral at
  one speed (its length divided by those seconds) instead of closing the circle and turning evenly, and goes on into the next state without
  a stop, and "Goes around" only turns the place for those seconds, then it stays.
- **A path can hold the body's heading** (`move.facing` on a path, "Heading (hold, dash, path, toss)"): the unit slides along its points with
  the body held toward or away from the player, or on the heading it had at the start (`random`), instead of turning toward each point or
  spinning.
- **Two new conditions:** `visited` ("Has been in state": that state has started at least once in the unit's life; with `not` a transition
  runs once, such as a health breakpoint) and `siblingWithin` ("Summoner's other summon within": another live summon of the same
  summoner, of the type in `unit`, is at most that many units away; one gone down does not count). Server, simulator and the editor.
- **New condition `outsideArena`** ("Past the arena edge by (units)"): the unit is at least that many units past the edge of the square the
  server holds units in (the arena square of `enemies.json` in the open world, the room in a dungeon; in the simulator 40 units around
  where the main unit was born). Only a unit on a `course` gets past it.
- **A summon line can wait before its first summon** (`delay`, "First summon after (s)", Enemy AI > Summons): that many seconds after the
  state starts instead of at once, again on every entry. With a shared timer the wait is that timer's, so the lines of the same name in the
  states that follow summon when it runs out. Server, simulator and the editor (`Shared\EnemyAi\AiRuntime.cs`).
- **A summon line can count from its last unit gone** (`afterGone`, "Count Again every from the last one gone", Enemy AI > Summons): while
  a unit of the line (its unit and role) is alive nothing is summoned, and "Again every" starts when the last one is gone. Kai's spear
  missiles come back 10 seconds after they blow up this way. Server, simulator and the editor.
- **The side places of a summon fan out by a gap of your choice** (`gap`, "Fan gap (degrees)"): in front of the summoner, behind it, on its
  left or right, the units of one summon are that many degrees apart (0 = 40, as before); four at 60 make a half circle. The simulator now
  fans them out like the server (it put every unit in front, left or right on one point).
- **A blast downs a unit that has a downed state** (`blastKills` on a unit whose AI has `downedState`): it goes to that state instead of
  dying, and one already down is out of reach (`Server\Enemies.Downed.cs`, `AiSim.Blast`). The Hydrosphere has none, so the Timed
  Bombs still destroy it.
- **A state can set its acceleration** (`move.accel`, "Acceleration (units/s each second)"): how fast the unit gains or loses speed; 0 keeps
  the usual rule (1.5 x the top speed each second, 3 x on a slide, at least 3).
- **A path can be measured from where the unit is** (`move.frame` `entry`, "Points measured from"): x to its right and y ahead, from where it is
  and the way it points when the state starts, so the same path flies from anywhere toward wherever the unit faces.
- **A warning can play at each corner** (`warningOn` `corner`, "Warning plays again"): when a path reaches a point, a zigzag dash ends or a
  steps move ends a step, instead of on a timer. The warning list also offers the game's red rectangles (`dangerRect_1` to `_3`) and the
  boosters' sounds of a sudden dash (`enemyDashMild`, `enemyDashMedium`, `enemyDashHot`, `enemyDashDeadly`: a sound with no picture).
- Server and simulator share these (`Shared\EnemyAi\AiRuntime.cs`); the library reports an unknown `frame` or `warningOn` and a
  `visited` that names no state of the AI.

## Loot

- **Summons, formation pieces and the minions of bosses and event bosses only drop health and steam packs,** at the odds they had. Engines, armor,
  weapons, abilities, crafting ingredients and the other rewards of the loot tables no longer come from them, because a unit that keeps summoning,
  or a leader with several pieces, was a loot farm (killing a leader with five pieces dropped five lots of loot; a Water Serpent dropped copper a
  third of the time). It covers what any unit summons, what those summons make, the pieces of a formation, the parts placed with a boss in the
  open world, what a death leaves and the units a dungeon or a map makes for another unit. The leader of a formation keeps its loot. A summoned
  unit that is a boss itself keeps its loot, and so do the boss and the items of Pub quests. `items.json` `bossMinionLoot`: `packs` (default) or
  `all` (as before); Server > Items and loot > *Loot of summons, formation pieces and the minions of bosses*.

## Chat commands

- **`/god effects`: no damage, but slow, frost, burn and the other status effects work.** With `/god` the client takes 0 damage and, at exactly
  0, also ignores every status effect, so a frost zone looked broken while testing. `/god` still does that and now says so in the chat.
- **`/enemy` takes a game unit's name too: `/enemy clockboss` is the Time Ghost with its clock.** Before, only a type of `enemies.json` or an
  AI id worked (`/enemy time_ghost_ai`), and a unit name said the type did not exist. Now a unit runs the AI made for it, chosen as in the
  open world: the leader AI of the formation bound to it, else the one AI in `brains\world` that lists it (`Enemies.TypeFromUnit`).

- **`/eventboss` turns your quest pointer to the boss at once,** whatever your active quest (the first mission and the tutorial missions
  kept it on their own targets) and even with `eventBossGuidance` off, until no event boss is alive. As the squad leader (the first player
  in the world leads its squad) you can then teleport to it with the client's teleport to the quest target, instead of flying there.
- **`/eventboss` no longer gives up when no fitting zone is near the players:** the boss then appears in any fitting zone of the world, and
  the chat says so. The bosses that appear by chance still keep to 140 to 420 units from a player.

## Build

- **`Build launcher.ps1` asks which version to keep when `Server\` and `Launcher\dist\server` differ.** Maps, rooms, AI files, loot tables
  and settings are still created in `dist` only when missing. A file that is already there and differs opens a window: the files on the left
  (name, folder, which copy is newer, and the choice), and on the right the date and size of each copy, *Keep the testing copy* or *Use the
  project copy*, and a colored diff. A filter narrows the list. *Keep every testing copy* and *Use the project for every file* set every file.
  The footer counts the choices. *Continue build* applies them. Taking the project version first copies the testing copy to
  `dist\server\_backup\<date>`. Closing the window keeps every testing copy.

## Launcher

- **Settings > Units sets the default AI of every unit, and groups the units that belong to no dungeon and no biome.** The *Default AI* box
  starts as `generic_chase` and is saved in `unit-origins.json` (`options.defaultAi`). A dungeon type with an empty AI, a summon with no AI of
  its own, a Combat Sim wave unit and `/enemy` of a game unit with no AI made for it use that AI. A map, a biome row, a formation or an AI
  made for the unit still wins. The open world keeps its own picks in Server > Open world > Enemies of each biome; this AI is only the last
  fallback there. Units that belong to no dungeon and no biome are listed in leftover categories (daily quests, special missions, sky bosses,
  escort missions, Meowza, Combat Sim, event-boss parts, wrecks, chests, walls, belts, traps, shots, spawners, markers, tests, player planes
  and gear, dungeon extras, other enemies and other units), in Settings > Units and in every unit picker. *Fill from maps and world lists*
  also assigns the controllers a dungeon map names and the event bosses (`world` `events`).
- **Each row of Settings > Units has an AI drop-down** with the AIs made for that unit and the generic ones. Empty uses the
  *Default AI* of the page. The pick is saved on the unit in `unit-origins.json` (`ai`) and is what a dungeon type with an empty
  AI, a summon, the Combat Sim and `/enemy` use when nothing more specific names an AI.

- **The Enemy AI and Formation tabs open on a scaled screen (175%).** A list split of each tab (the states list over the graph, and the
  list pages of the Formation tab) set its minimum sizes while it was still 150 x 100 pixels, which does not fit them at that scale, so the
  tab showed "SplitterDistance must be between Panel1MinSize and Width - Panel2MinSize" instead of the editor. The split now starts
  large and its dock gives it the real size (`AiBrainEditor.States.cs`, `FormationTab.Pages.cs`).
- **The Console page lists every server command.** Under the console, a filter and the list of commands (command, group, what it does): a click
  puts the command in the box. Beside the list, the arguments of the selected command, each with whether it is required and what it is, and
  each word it accepts (`on`, `off`, `effects`...) as its own row: a click writes that word after the command. The list now also has the
  commands that were missing from it (`/conversation`, `/eventboss`, `/events`, `/seed`, `/wreck`, `/guntest`, `/redeem`, `/stall`,
  `/addfriend`) and the arguments of every command (`Launcher\UI\CommandBrowser.cs`, `Launcher\Core\ServerCommandList.cs`).
- **Settings is grouped by what the host is looking for.** *General* puts Appearance with Language, Start with the controller, and Community
  with Discord presence; the notes wrap to the width of the window. The old *Server* sub-tab is *This PC*: the report and the search port,
  with a line that the rules of the game are on the Server tab. *Folders and files* has four groups (game and launcher, server data with
  rooms and enemy AI, logs, every host settings file including `world.json`, `crafting.json` and `quests.json`). The Client tab, the world
  map and the settings pages that watch a file do that work only while they are on screen. The Enemy AI simulator does not redraw at 30
  frames a second while it is paused.

## Server

- **Enemies keep their distance with a grid of 4 units,** instead of each unit walking every other unit of the room 20 times a second
  (`Server\Enemies.Near.cs`). The push is the same. A bomb, a mine and a state's `pilotRadius` go off on any live plane inside the radius,
  not only the one the AI is looking at. A hit or a plane position that is not a finite number is ignored, so a NaN can no longer leave an
  enemy that never dies. An unreadable `account.json` or `inventory.json` is copied aside and the login is refused: the file is no longer
  replaced by an empty one. `AtomicFile` no longer writes over the real file when the move keeps failing.

## Plugin

- **Steambirds Quieter 1.42.1.** `StorageShortcuts` asked Harmony for `UGUIStorage.Init` with no argument list, and the storage class and its
  base both have that name, so `Awake` stopped there: the island mission, the radar at any distance, the GIF recorder and the storage scrap
  key never started (seen in `BepInEx\LogOutput.log` on 20/12/2026). The patch now names the storage `Init`, and a failure of the shortcuts
  no longer stops the features that follow. The engine trail reads the unit flags without boxing, and pauses only the unit's own mounts of
  that plume. The cargo drop keys reuse one argument array.
