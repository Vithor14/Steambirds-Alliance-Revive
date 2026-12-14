# Steambirds Alliance Revive 0.16.0

**Status: released (14/12/2026).** English notes for GitHub: `release-notes-0.16.0.md`. Later changes go to `update-notes-0.16.1.md`.

Base: 0.15.1 (11/12/2026). Client **201219.1413**. Steambirds Quieter goes from 1.35.0 to **1.36.0** (export of the shot pictures).

## Tutorial missions

**The tutorial now goes on after the First Mission.**
The missions `tut_02` to `tut_05` of the game are in: destroy the Com Platform (open world), kill the Base Commander in the **Forward Base**, destroy the Depot Guardian (open world) and kill the Noble Crawler in the **Catipede Nest**.
Each one is taken at the Mission Transport, where it is the first, highlighted entry whatever `entryMode` says; when a mission ends, the next one can be picked from where the player is. The sergeant and the cats speak their own lines, and after the last one the campaign talk plays in Rebel City.
The Pilot's Pub stays open after the First Mission, as before. The original opened it only after the fifth mission: `quests.json` `"campaignLocksPub": true` brings that back.
An account that had done the First Mission is offered the second one. `/reset_tutorial` starts the whole chain over.
Reconstruction: the missions, their goals, talks and units are the game's; the two dungeons (`maps\dungeon_forward_base.json`, `dungeon_catipede_nest.json`), every AI and formation and where the open-world targets appear are ours (`docs\tutorial-campaign.md`).
Run from start to finish on a test server with a headless client; not played in the game yet.

**The two mission dungeons are in the dungeon list, and their maps can be edited.**
Server > Maps and dungeons now lists the **Forward Base** and the **Catipede Nest** with the other dungeons, also for a host whose `dungeons.json` is older than them (saving writes their entries). Their map, health multiplier, opening date and on/off switch are set there as for any dungeon, and "Open the selected dungeon in the editor" opens the map with its floor and walls (the editor now knows both terrains, and lists them in New map). `/dungeons` lists them too, marked as tutorial missions.
They work like the other dungeons: "In the Nexus" gives them a carrier in Rebel City (off by default: the Mission Transport is how the mission reaches them), and switching one off also stops its mission from being offered. Another map or rooms folder for one of them needs the unit the mission counts: `tut_03_gargantua` in the Forward Base, `tut_05_navileader` in the Catipede Nest.

**Both can be procedural.**
The "Procedural" box of the two dungeons now works, with their rooms in `procedural_dungeons\dungeon_forward_base\` (20 rooms) and `dungeon_catipede_nest\` (14 rooms), editable in the Room editor. Off by default.
Reconstruction: gameplay videos show the original dungeons were generated, but their rooms are not in the game files; ours are the encounters of the fixed maps on rectangular floors, in two sizes each.
The Room editor's check finds no problem in either folder (300 of 300 seeds make a layout); both were run to the boss and the exit on a test server with a headless client, not played in the game.

**The tutorial's units, walls and pieces are grouped like a dungeon's.**
Every unit picker (Enemy AI, Formation, map and room editor, Settings > Units) has the folders **tutorial** (now 45 units, walls and supply crates included), **forward_base**, **catipede_nest** and, under World, **Tutorial missions** (the open-world targets of missions 2 and 4). A host who already has `unit-origins.json` gets those groups once; what they had assigned is not changed.
The "Destroyable gate" and "Shielded gate" tools offer the tutorial's crate and cloud walls in the Training Grounds, the crates in the Forward Base (our choice: the game has no wall of its own for it) and the walls of the same look as Home for Special Children in the Catipede Nest.
The floor, wall and decoration pieces of the three terrains are under "Dungeons" in the piece pickers, and the Map Maker enemy catalog (`map_maker_enemies`) was made again with the new groups.

**The other three Training Grounds.**
The game has four: the walker's, the second walker training, and the basic and second trainings of the planes. Before, every request got the walker's. Now each plays its own floor signs, instructor lines, instructor, drones and supply crate (`maps\tutorial_walker2.json`, `tutorial_air.json`, `tutorial_air2.json`), and the planes' two have wider corridors. Only the walker's basic and the planes' basic lead to the First Mission; a second training goes back to Rebel City.
Reconstruction: these three layouts were not found anywhere, so they reuse the walker's course.
Each one run to the exit with the headless client; not played in the game yet.

**Maps: a radio line for an invisible unit.**
A unit type of a dungeon map can now have `radio` (a portrait, such as `sergeant`): an invisible unit with no gun, which the server does not create, then says its `onWake` bark as a dialogue when its room wakes.

## Open world

**Dungeon carriers can drop from the enemies players shoot down.**
Server > Maps and dungeons has a new tab, **Open world carriers**, where the host chooses how carriers come to the open world: on a timer at random places (the default, as before), dropped by enemies, or both.
With drops on, each enemy a player shoots down has a small chance (1%, 10% for a boss) to open a carrier a little way from where it fell. The tier of the biome picks the dungeon: an open one whose tier is at most 2 away, the closer the likelier.
A pilot who has not finished the tutorial missions also rolls, with 4 times the chance, for the dungeons of the missions they miss (the **Forward Base** and the **Catipede Nest**). Flying into the carrier of their next mission takes the mission, so the run counts.
Everything is a setting of that tab: the chances, the tier range, how many at once, the wait between drops, how long a carrier stays, where it appears, whether summoned units count, the chat message, and for each dungeon whether it drops and which tier decides its biomes. The timer's own values are there too. They live in `world.json` (`carriers.mode` and `carrierDrops`); an older file gets the new block by itself.
Walls never drop a carrier, and units another unit summoned do not either unless the host turns that on.
Reconstruction: how the hosted game decided where dungeons came from is not in the client.
Checked with the server's own drop code on a generated world (thousands of simulated kills) and in the launcher window; not played in the game yet.

**Summoned units do not stay behind for ever.**
A unit another unit summoned, whose summoner is gone, now disappears once no player is within the despawn radius. The spawn sites do not track summons, so they piled up in the world.

**A dungeon never has two carriers in the open world.**
The timer used to open a second carrier of a dungeon once every open dungeon had one; it now waits. `/carrier NAME` and the launcher's map also refuse a dungeon that already has a carrier.

## Enemy AI

**The Time Ghost fights with its clock.**
The world boss `clockboss` now comes with its twelve numbers standing on the clock face around it, facing out, and its two hands turning inside it (`formations\world\time_ghost.json`, `brains\world\time_ghost*_ai.json`). It stays still and shielded; its two flame jets make four lines that turn once in 20 s, the middle beam once in 40 s, and every 15 s its twelve wedge guns sweep a ring round it. Every 20 s an event takes turns: the numbers start their Y-shaped beams one second apart from 12 and all stop together, or a gap of three unshielded numbers travels round the clock, one step a second for a lap and then in threes.
With six numbers dead, the hands leave the body and go for the players, the boss loses its shield, wanders the arena and sweeps the ring every 5 s, and the numbers left stay where they are and fire. The numbers die with the boss.
It replaces the placeholder `clockboss_ai`. On a release install that file stays; the new AI wins because the formation brings it.
Reconstruction: from a description and three screenshots of the hosted fight. The units, guns, offsets and reload times are the game's; the distances, the health line and the timings are ours.
Checked in a headless run of the simulator with the game's gun offsets and in the launcher window; not played in the game yet.

**Formations can tell their pieces a signal.**
A new link of the Formation tab, **Tell pieces a signal**, names pieces and a word; while the link holds (its states, its "while" fields), an AI condition **Formation signals** (`signaled`) of those pieces is true. One AI for a whole ring can then act one piece after another.
**Sweep** (`fire.sweep`, a box of a state's weapons): each gun also waits its mount's start offset after the state begins, so mounts made to fire one after another sweep round instead of going off together.
**Leaves its formation place** now works from any place (ring, slot, chain, points), not only `follow`.

**One gun at a time.**
The Weapons section of a state (and of a behavior) has a new box, **One gun at a time** (`fire.oneAtATime`), off by default. With it on, the guns of the unit take turns instead of all shooting together: one fires its burst and the next starts only while that one is cooling down, so two never fire at once. A gun still cooling down, or whose arc or range the player is out of, passes its turn.
**Longest turn of a gun** (`fire.turnSeconds`) limits how long one gun keeps the turn and puts it into its cooldown; 0 means the whole burst. A gun that never cools down (an endless stream) keeps the turn 3 seconds, or the others would never fire.
No shipped AI turns it on. Checked in a headless run of the simulator with three units (no two guns ever fired at once) and in the launcher window; not played in the game yet.

**Wander can circle a place other than home.**
The `wander` move picks random points around where the unit was born. It now has an `around` field (the same one `orbit` already had): empty or `home`, `player`, `summoner` (the unit that summoned this one) or `leader` (the group leader).
The points are kept as an offset from that place, so a unit that wanders around its summoner follows it when it moves, and stays within `distance` of it.
A place that is not there this tick (no player, the summoner died, no leader) is replaced by home, so the unit never stops.
An AI with no `around` still wanders around home, as before.
New switch **Fixed points (wander)** (`absolute`): off (the default), the points move with the place; on, each point is picked around the place as it is at that moment and stays where it is on the map, so a unit that wanders around the player flies to a point even if the player moves away, and the next point is picked around the player's new position. Around home it changes nothing, because home does not move.
In the Enemy AI tab the field is **Around (orbit, wander)** and the movement is now called **Wander around a place**. An unknown value is a warning when the AI is checked.

**New condition: Summoner died.**
`summonerDead` is true once the unit's summoner is dead or gone (a summoner that is only a wreck playing its death counts as dead). It is false while the summoner lives, and for a unit nobody summoned. It reads no value; `"not": true` makes it "the summoner is still alive".
Together with the new `around` it makes the guards of a boss: a state that wanders around `summoner`, and a transition on `summonerDead` to a state that goes for the player. The server and the simulator both feed it (`AiSense.SummonerDied`).
Documented in `Server\ai\README.md` and `docs\writing-enemy-ai.md`, with a recipe in the examples table. Checked with the real `AiRuntime` outside the game; not flown in the game yet.

**Setter Master and Irish Setters.**
The Setter Master (`lasershipleader`, lowlands of the open world) now comes with three Irish Setters (`formations\world\laser_setter.json`) and both have their own fight (`lasershipleader_ai`, `lasership_ai`).
It drifts slowly; a player within 30 units is chased. Its main gun (three shots in a fan, aimed at the player) fires as soon as the player is in reach and never stops. Closer than 7.5 units it stops, turns to the player and, with them inside 25 degrees of its nose, the tip glows for 2 seconds; then it fires its laser straight ahead without turning at all. A player who leaves that cone during the glow cancels it: the ship waits 0.5 seconds and follows again.
The Irish Setters follow it, and charge the same laser by their own distance and their own cone: one leaving the leader's cone may still be inside theirs, and then only they fire. They start at 9 units, not 7.5: they fly behind the leader, and this way all four stop together.
The laser needs 10 seconds to reload (the game's value), so none of them charges again for 8 seconds. The three die 1 second after the leader (no XP or loot, as for any unit that goes with its summoner).
Reconstruction from a description of the fight: the distances are ours, the guns are the game's.
Checked in a headless run of the simulator with these files and in the launcher window; not played in the game yet.

**A follower can leave its place in a formation.**
New switch **Leaves its formation place** (`move.leavePlace`): while the state lasts, a piece in a `follow` place flies that move by itself (it can stop and aim on its own) and goes back to its place when a state without the switch begins. The other places ignore it. The server and the simulator run it.

**Fix: a unit that stands still keeps the heading its state gives it.**
Other units near a `hold` state pushed its nose aside (the push that keeps enemies from stacking changed where it turned to, without moving it). It no longer does.

**Formation states.**
A formation can now have states: phases of the whole formation, each with an id, a duration, the state that follows it, how far the ring pieces turn around the leader (`turn`), how far the glued pieces turn on themselves (`spin`) and whether that starts and stops gently (`ease`).
The turn adds up and is kept, so a turn of 420 degrees leaves a ring 60 degrees further round. The formation is born in `start` (or in its first state); a state of 0 seconds has no end of its own.
A link can be limited to some states (`inState`), and the new link action `{"state": "<id>"}` changes the state when a piece dies or falls under a percent of its health.
A ring can now be **held to the leader** (`relative`): the angle counts from the leader's nose, the circle turns when the leader turns and the pieces face the way the leader faces.
A glued piece that does not face the way it moves (a held ring during a turn, a piece that spins) now sends the client its real movement apart from its facing, so it is not pushed along its nose between updates. That movement includes the swing of a held ring while its leader turns.
The server, the Formation tab preview and the Enemy AI simulator run the same states (`Shared\EnemyAi\FormationClock.cs`).

**Disinfector (`sweeper`).**
The Hospital Area's Disinfector now comes with its three small Disinfectors (`formations\world\sweeper.json`), 120 degrees apart around it. All of them face the way it flies, also while they turn.
The big one is shielded while any of the three lives. Only one of the three can be hurt at a time: when it falls, the next one opens.
They hold ten seconds, then turn 420 degrees in four seconds, so the open one ends 60 degrees further round after every turn.
In the open world its group spawns as this formation alone, so no small Disinfector comes loose. That is a new formation option, `wholeGroup` (**In the open world it replaces a group of its own pieces**), off for every other formation.
Reconstruction: the movement and the shields follow a description of the original fight; the radius (5) and the shield look are ours.
Checked in a headless run of the formation code and in the Formation tab; not played in the game yet.

**The simulator draws the shots as the game does.**
The bullets of the Enemy AI simulator were dots of one color per gun. They are now the game's own: the bullet of each gun mount (shape, palette and hue, size, spin and pulse), the sprites side by side of a type with a **Damage multiplier**, the particles of its element behind it (fire, ice, lightning, water; the client's poison trail shows nothing), the flash at the gun, the sparks where it hits the player and the short fade at the end of its life. A bullet the client does not draw is a faint dotted ring.
The pictures are drawn by the game itself from each player's copy: the export has a new step (110 bullet looks and 15 shot effects on build 201219) and six new columns on every gun line of `units_config.txt` (`Shared\Bullets\BulletArt.cs`). **The game files have to be exported again** (SteambirdsGameFiles.exe; RecompLauncher does it by itself after the update); until then the shots stay dots and the simulator says why.
The **Game art** button of the simulator toolbar turns it off (dots, one color per gun); the gun list shows each gun's bullet next to its color.
Shots leave from where the client makes them, not from the middle of the unit: the mount's place on the unit, the side by side step of the bullets of one shot and the length of the barrel, so a boss fires from its turrets and the flash is at the gun. The values come from the game's config, so this needs no new export. Still not modeled: the random scatter of a gun (263 of the 1414 mounts that do damage have some) and the different speeds or lifetimes of the bullets of one shot (51).
Checked with an export on a copy of the game and in the launcher window; not compared side by side with a fight.

**Fix: a formation led by a generic AI went to every unit that ran that AI.**
`grunt_leader` names `generic_charge` as its leader's AI, so every unit running `generic_charge` was born with two grunts (the Riddle cubes and some Meowza copies of the Arena among them). A generic AI no longer brings a formation; `grunt_leader` still goes with the Grunt leader.

**Fix: a `near` summon with distance 0 stays on the summoner.**
The editor says 0 puts the units on the summoner, but the game read it as 5 and scattered them. It works now for a summon line, the single summon fields and the units left on death. A line with no distance still uses 5, and no shipped AI changes.
The help of the **Zigzag** movement also names the fields it reads: `distance` (the length of a dash), not `interval`.

**New movement: Thrown to a spot (`toss`).**
A grenade or a missile. The unit flies once from where it was born to a spot, fast at first and slowing to a stop there after `duration` seconds (**Flight time**). The spot is the point a summon line names in its new field `to` (**Lands at (thrown units)**, a formation point measured from the summoner as it is when it summons); without one it is `distance` units along `facing`.
It is not steered: it flies over walls, `spinRate` makes it tumble, and a unit born to be thrown pushes nobody, in the air or on the ground. The client gets the real direction of the flight apart from the way the body points.
The server and the simulator run it (`Shared\EnemyAi`), the Summons list shows where each line lands, and F1 explains it. The launcher's two languages have the new texts.

**Robo Bomber and Brother Bombers.**
The Robo Bomber (`flakboss`, Robot Factory) has its AI (`flakboss_ai`) and comes with a Brother Bomber at each side (`formations\world\robo_bomber.json`).
It flies slowly after the player. With the player closer than 10 units it stops, keeps turning to face them, and every 2 seconds throws five bombs from its right arm that land in a line across its front, 5 units ahead. A second after landing each bomb fires its own ring of 6 slow bullets and blows up.
The Brother Bombers follow at its sides and stop where it stops. With the player closer than 11 units each launches a missile at them every 3 seconds: it leaves hard, slows to a stop 10 units away and blows up in a blast that lasts 0.4 seconds. A Brother Bomber met on its own does the same, flying after the player by itself.
Bombs and missiles are the game's own units and guns, and can be shot down.
Reconstruction from a description of the fight and screenshots of the hosted game: the spacing of the line, the flight times, the range of the brothers and their 3 seconds are ours.
Checked in a headless run of the simulator and in the launcher window (Enemy AI and Formation tabs); not played in the game yet.

**Ghost Ship.**
The Ghost Ship (midlands of the open world) has its own AI (`ghostship_ai`) and its ring of Skulls works as in the videos of the hosted game.
It is born with eight Skulls around it. About fifteen seconds after it wakes, the first time a player is within 20 units, that ring moves out (3 to 4.7 units) and eight more Skulls come out of the middle of the ship into the gaps, also when some of the first ones are already gone.
When the Ghost Ship dies, each Skull left blows up on its own, half a second to a second and a half later.
The Skulls now keep a perfect ring that turns with the ship, instead of flying loosely to their places.
An install that already has `ai\formations\world\ghostship.json` keeps it (updates do not replace files); delete it to get the two rings. A host who picked another AI for the Ghost Ship (Server > Open world > Enemies) has to clear that pick.
Reconstruction: the radii and the times are ours.
Checked in a headless run of the simulator; not played in the game yet.

**Formations: rings that move out, the leader's AI as a trigger, deaths one by one.**
A state can move ring pieces away from the leader (**Move ring out**, by role). A link can change the state when the leader's AI enters one of its states (**Leader AI state**). *Kill everyone* and *Kill the pieces behind* have **Delay** and **Delay up to**, so the pieces can die one after another in no order. The server, the simulator and the Formation tab run the same code.

**`/enemy` brings the formation.**
A unit created with the chat command `/enemy` now comes with the formation bound to it, as it does in the open world: `/enemy flakboss` is the Robo Bomber with its two Brother Bombers, and the trains, the Sergeant Pup and the Five Star arrive whole too.

**Slave Driver and Slave Workers.**
The Slave Driver (`tunaleader`, mountains of the open world) and its Slave Workers (`tuna`) have their own fight (`brains\world\tunaleader_ai.json`, `tuna_ai.json`).
When the Slave Driver dies, every worker still alive blows up with it, each one 0.5 to 1.5 seconds later (no XP, no loot). The whole AI has a new field for this, **Summons die up to (s)** (`killSummonsAfterMax`): larger than *Summons die after*, each summon draws its own time between the two.
The Driver comes with sixteen Workers that fly around it and shoot, and drifts over a wide area at its own speed (0.2 units a second), firing its long bursts. At half health every Worker vanishes; a second later the Driver turns its back on the player and runs in a straight line at the speed of the Rhino's dash (16). About 25 units from the player it stops, heals to full and calls sixteen new Workers. It cannot run again for 30 seconds, and it does not shoot from the moment the Workers vanish until it has healed.
Reconstruction from a description of the fight.
Checked in a headless run of the simulator and in the launcher window; not played in the game yet.

**A state can send its summons away and heal.**
Two new fields in the "When it starts" part of a state: **Its summons vanish** (`despawnSummons`: every summoned unit still alive disappears, with no explosion, XP or loot) and **Health given back (0-1)** (`heal`).

**An AI can come alone.**
New box of the whole AI, **Comes alone in the open world** (`comesAlone`): the unit's group is placed as that unit only, because its AI summons its own escorts. A group whose amounts the host set keeps them. Only the Slave Driver uses it.

**Fix: `turned` right as a turn away starts.**
A state that turns its back on the player (`hold` facing `away`) counted a unit still facing the player as already turned on its first tick.

**Estate Guard.**
The open-world unit `vampire` of Noble Estates has its own AI (`brains\world\vampire_ai.json`). It flies at a player who comes within 40 units, at its own top speed, and fires its double shot once the gun can reach (about 8 units). Within 5 units it fights like the Rhino: it points at the player, dashes straight ahead with its fire trail and the purple engine plume, stops, fires one double shot where the Rhino fires its fan, and drifts for 3 to 5 seconds before chasing again.
Reconstruction: the original AI lived only on the server and is lost.
Run in the simulator's code; not played in the game yet.

## Units made or changed

Every unit below has an AI or a formation that is new in 0.16.0, or that fights differently than in 0.15.1. The original AI lived only on the server and is lost, so all of them are reconstructions.

### New

**Dog Base**
- **Terrier Carrier:** wanders near where it was born and shoots players within 20 units; six Mini-Terriers follow behind it, shooting.
- **Mini-Terrier:** wanders; between 5 and 12.5 units it stops and shoots, closer than that it closes in with its second gun.
- **Max-Terrier:** orbits the player and, when one is within 15 units, calls up to three Mini-Terriers.
- **Greyhound:** dashes at the player with engine smoke, flies off for a moment after passing, turns back and dashes again.
- **Alpha Dog:** leads eight Beta Dogs and is shielded until all of them are dead.
- **Beta Dog:** swarms around the Alpha Dog and shoots.

**Graveyard**
- **Ghost Train:** a train of six that circles the player; a car that dies takes the ones behind it.
- **Wraith:** weaves at the player and calls three Skulls that fly beside it, again every 30 seconds.
- **Zombie Herder:** wanders until a player is within 10 units, then raises up to twelve Zombies, one a second.
- **Zombie:** weaves at the player firing, and backs off for a few seconds after passing.

**Noble Estates**
- **Bureaucat:** moves in straight steps on a grid, stopping between them, and shoots all the time.
- **Estate Guard**, **Slave Driver** and **Slave Worker** (see Enemy AI).

**Robot Factory**
- **Robot Snake:** a swaying snake of eleven pieces; only the head and the tail can be damaged, and killing either destroys all of it.
- **Robo Bomber** and **Brother Bomber** (see Enemy AI).

**Hospital Area**
- **Disinfector** (see Enemy AI).

**Tutorial missions** (see Tutorial missions)
- Open world: **Com Platform**, **Com Grenadier**, **Depot Guardian**.
- Forward Base: **Base Commander**, **Catipede Guard**, **Guard Cat**, **Nefarious Lobber**.
- Catipede Nest: **Catipede Guard**, **Hunter Crawler**, **Noble Crawler**, **Laser Eye**, **Laser Turret**, **Firefly**.

**Others**
- **Laser Cannon** (The Three Brothers): stays put and shoots.
- **Hyena:** circles the player; below 40% health it dives and passes again and again, firing 60% faster.
- **Disciple of Bast:** drifts near its summoner and comes in to shoot, in turns.

### Changed
- **Guard Turret:** shoots from 22 units (was 10) and launches its three Cation Beams together, in a ring, every 30 seconds.
- **Zookeeper:** turns left or right at random after each step instead of walking a square, and keeps up to ten Laser Fences (was four).
- **Bomb Kitten:** turns more slowly after its run and shoots only once it faces the player, two seconds later at the soonest.
- **Dark Squid:** flies much faster (top speed 9 instead of 2).
- **Pufferfish:** after its first blast, it fires its ring only while a player is in reach.
- **Skull:** has its own AI: it hunts a player it sees from 60 units and shoots up close, in the open world, in the Ghost Ship's rings and beside the Wraith. The unused `formation_ghostship_m8` AI, which claimed the same unit, was removed.
- **Ghost Ship**, **Time Ghost**, **Setter Master** and **Irish Setter** (see Enemy AI).

### For players who update
An update never replaces a file you already have, so these units keep their old AI until you delete the file and `server\defaults-delivered.txt` and start the launcher again (that also brings back any other data file you had deleted):
- `server\ai\brains\world\`: `gridboss_ai.json`, `gridleader.json`, `ninjaa_ai.json`, `pufferfish_ai.json`, `squid_ai.json`, `lasership_ai.json`, `lasershipleader_ai.json`, `world_formation_turret.json`.
- `server\ai\formations\world\ghostship.json` (the two rings of Skulls).

For lone Skulls to use their new AI, also delete `server\ai\brains\world\formation_ghostship_m8.json`.

## Map and room editors

**Destroyable gate and Shielded gate tools.**
Two new tools in the Map editor, also in room mode: a click puts **one block** of a destroyable wall of the dungeon on a free cell, and the right button takes it away. Each block is a gate of its own, so breaking one takes only that block.
The **Wall** option on the left picks the variant the dungeon has (wall, strong wall, barricade; `Shared\Maps\DungeonWalls.cs`), found by the terrain of the map or room; a terrain of no dungeon with walls lists all of them. The line under it shows the health of the wall.
A **shielded** block takes no damage and wears the enemy shield, the same paint a shielded enemy has. It stays unless its **Opens when** becomes true.
A map gets the unit type of the wall by itself. A room of a procedural dungeon needs none: the gate names the wall and the server makes its unit.
New gate field `shielded` (and the **Shielded** box in the Gates tab).
The older **Shielded boxes** tool now sets it too, so its boxes wear the shield in the game, as its name says. Gates already drawn with it keep their look until **Shielded** is ticked in the Gates tab; no shipped map has one.
Checked in the editor window (map and room mode) and in a headless run of the server's readers and of the generator; the shield has not been seen in the game yet.

**Destroyable walls face 0.**
Gate pieces and destroyable walls now face **0** when nothing says otherwise (it was 315), so their art sits square with the cells instead of diamond-wise: the gates of every dungeon map and room, shielded or not, in the game and in the editor (`Shared\Maps\GateFacing.cs`). The Enemy tool and the Rooms tab start a destroyable wall unit at 0 too, and the one wall the Arena 2 map places as a unit is turned to 0.
The laser gate of Meowza's throne room stays at 315: it fires out of its sides. A **Piece rotation** typed in a gate still wins.

**The room list can show the game's things.**
Three check boxes on the Rooms page of the Room editor, off by default: **Game floor and walls**, **Enemy sprites** and **Gates and destroyable walls**. They work on the sheet of rooms and on the big picture of the selected room.
The floor and the walls are drawn with the art of the game, each enemy with its own picture turned the way it faces (waves included), and the gates with their boxes (destroyable, shielded and opening walls told apart by color), all by the Map editor's own drawing code (`Editor\RoomPainter.cs`, `MapCanvas.Offscreen.cs`).
With any of them on the rooms of the sheet are drawn bigger (28 pixels to a tile instead of 16) and no enemy is drawn smaller than 13 pixels, so they can be told apart. With all off the rooms are the plain plans of before. The choice is kept between sessions.
Checked in the launcher window with the Bomb Factory rooms.

**Gates get the shadow and contrast of the walls.**
View > Floor and wall look of the Map editor has a new box, **Also on gates** (on by default): the gates, destroyable and shielded walls among them, are drawn with the same contrast, dark outline, light edge and shadow as the walls, so a gate is easy to tell apart from the floor and from the walls.
The Rooms page of the Room editor has the same look: a check box, **Shadow and contrast** (off by default), and a **Floor and wall look** button with the same sliders. It works with the art of the game and on the plain plans, on the sheet and on the selected room. The two pages share one set of settings (`map-editor-look.json`).
The map previews of the Server tab and of the Room editor's Preview page already draw with the default look, so their gates get it too.
It only changes how the editor draws. Checked in the launcher window with a Bomb Factory room that has destroyable gates.

**The Door tool shows what a click will do.**
In room mode, with the Door tool, the map now draws the result under the cursor before you click: a see-through door with a dashed edge on the exact stretch of wall that would open (two cells wide, as deep as the wall is there), or a red cross over the door that would be taken away. No mark means a click does nothing there.
A door goes on the outermost tile of its line, so in a room with a gap (a U shape) the preview shows up there and not under the cursor.
A click now also works anywhere on a door and on the whole depth of a thick wall, not only near the outer edge. On a corner tile of a thick wall a new door no longer takes the wall of the other side for its own depth.
The see-through door turns **orange**, with the reason under it, when putting it would leave the room out of the draw: no wall to open, wall shared with another door, or no free floor behind the wall. It is the server's own rule for a door (`RoomDoor.Check` in `Shared\Procedural\RoomFile.cs`, now used by both). The click still puts the door, so the floor or the wall can be drawn afterwards.
Checked in the launcher window with a Bomb Factory room, with walls one and two cells thick; the reader of the room files answers the same as before on every room of the repository.

**Change the room of several enemies at once.**
With the Select tool of the Map editor, **Shift** or **Ctrl + click** adds enemies to the selection (or takes them out) and a drag from an empty place draws a rectangle around them. The selected enemies are dragged, nudged, turned, duplicated and deleted together, and the new list on the left, **Room of the enemy**, moves them all to another room. Before, the only way was to delete them and place them again. Each enemy keeps its group settings (appears when, route, mini-boss, note), and an enemy of a wave stays in a wave: the one of the same place in the new room, or a copy of its wave when that room has none.
**Auto rooms** (button on the left, and Tools > Set the rooms of the enemies by position...) gives every enemy that is outside the area of its room the room whose area it stands in (the smaller area when two hold it). The enemies outside every room are listed first: **Make them free**, **Ignore** (they stay as they are and are selected, so you can move them) or **Cancel**. One Undo takes it all back.

**Free enemies.**
A new list of a dungeon map, `freeEnemies`, holds enemies that belong to no room. In the editor they wear a dashed green ring. In the game such an enemy is born when a player is 36 u away, sleeps until one comes within `values.freeWakeDistance` (24 u when the map says nothing) or hits it, can fly anywhere on the floor, and never counts to clear a room. With `"enemyView": "room"` a player only knows it while close to it. This is our addition: in the original dungeons every enemy was part of a room, and no shipped map has a free one. Rooms of a procedural dungeon have none.
Checked with a scripted run of the editor on a test map (selection, the list, Auto rooms with each answer, Undo); **not played in the game**.

## Launcher

**The Server tab's side menu scrolls.**
When the window is not maximized (or the screen is small) the list of pages on the left of the Server tab was cut off, and the groups at the bottom (World, Connection: Maps and dungeons, Open world, Network and multiplayer) could not be reached.
The list now scrolls: the mouse wheel while the pointer is over it, a thin bar at its right edge (drag it, or click the track), and the arrow keys, Home and End, which keep the selected page in view.
The bar only shows when the list does not fit, and a maximized window looks as before.

**Save all shows what it saves.**
In the Enemy AI tab, *Save all* (menu and Ctrl+Shift+S) now opens a window that lists the files it will write: name, AI or behavior, folder, and whether the file is new or changed. Nothing is written until you confirm. A value still being typed in a field counts: it is taken in before the files are listed.
Closing the launcher (or updating it) with unsaved AI files shows the same window, asks whether to save them, and offers **Save**, **Don't save** and **Cancel**, in place of the old message that did not say which files.
Unsaved **formations** are in that list too: closing used to drop them without a word.
Changing the launcher language no longer drops unsaved formations: they stay, still marked, as unsaved AI files already did.

**Formation tab.**
New **States** tab (add, delete, move, rename with F2), **Starts in state** on the Leader and settings tab, **Turns and faces with the leader** on a ring member, the link rule **Change the state** and the link field **Only in states**. The preview shows the current state, the problems panel reports states that do not exist, and F1 has a States topic.
Fix: the points of a formation now turn with the leader in the preview, as the game turns a summon placed on a point (the Robo Bomber's arm and landing points). Before, they stayed fixed to the map while the leader turned, and a point added or dragged while it was turned showed up away from the mouse. Points that pieces walk (the Five Star) stay fixed to the map, as in the game.
