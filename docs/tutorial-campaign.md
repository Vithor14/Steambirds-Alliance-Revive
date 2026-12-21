# The tutorial missions (tut_02 to tut_05)

Last reviewed: 20/12/2026.

The missions after the First Mission (`tut_01`, `docs\quests.md`). The other versions of the Training Grounds
are in `docs\tutorial.md`.

**Status:** built, and run from start to finish on 13/12/2026 on a test server with a headless client (every mission taken,
every target killed, both dungeons completed, no error). **Not played in the game yet**: nothing about how the fights feel, look
or read has been checked.

## What the game has, and what is rebuilt

From the game's `configBinary`: the four missions and their order (`Quests/quests_tutorial`), the goal of each, where each one is
played (the `missions` config), the sergeant's talks (conversations), the lines the cats say when a target is first met
(`dialogueOnFirstEncounterGoal0`), the units with their health and guns, the floor pieces and territories of the two dungeon
terrains, and their floor signs.

Rebuilt, because it lived only on the original server: the server logic, the room layout of the two dungeons, every unit's AI and
formation, and where the open-world targets appear. No layout or video of the two dungeons was found.

## The chain

| Mission | Where | Goal | Talks |
|---|---|---|---|
| `tut_02` | open world | destroy the Com Platform (`tut_02_fatblimp`) | `tut_02_start`, `tut_02_complete` |
| `tut_03` | dungeon Forward Base (`Dungeon_tut_03`) | kill the Base Commander (`tut_03_gargantua`) | `tut_03_start`, `tut_03_firstKillGoal0` |
| `tut_04` | open world | destroy the Depot Guardian (`tut_04_berserker`) | `tut_04_start`, `tut_04_complete` |
| `tut_05` | dungeon Catipede Nest (`Dungeon_tut_05`) | kill the Noble Crawler (`tut_05_navileader`) | `tut_05_start`, `tut_05_firstKillGoal0` |

`Server\Quests\TutorialCampaign.cs`:

- A mission is offered once the tutorial is done and the First Mission is not open. It is the first entry of the **Mission
  Transport** list, highlighted, whatever `dungeons.json` `entryMode` says. It is taken there.
- Taking it makes it the tracked quest, so the quest pointer shows the target in the open world.
- When it is finished, every mission but the last offers the next one from where the player is (the client's "press the missions
  key" banner), so it can be taken in the field or inside the dungeon.
- The sergeant's talk starts 1.5 seconds after the plane is flying where the mission is played. The cats' line is said the first
  time the target is within 24 units.
- After `tut_05` the client plays its own graduation talk (`tut_06`) in Rebel City; when it closes, the server starts the
  campaign talk `tutorial-quests-complete`, once.
- The account keeps the last mission finished (`account.json`, `quests.campaign`). An account that had done the First Mission is
  offered `tut_02`. `/reset_tutorial` starts the whole chain over.

**The Pilot's Pub.** The original opened it after `tut_05` (its quests require `tut_complete`). Here it stays open after the First
Mission, as before 0.16.0; `quests.json` `"campaignLocksPub": true` brings the original rule back.

## Open-world targets

`Server\World\WorldServer.Campaign.cs`: the target of the taken mission appears 90 to 220 units from the pilot, in a region of the
quest's tier when there is one close enough, and stays known to the client wherever the pilot goes. The chat says which area it is
in. It comes back 20 seconds after it dies, for the next pilot.

- **Com Platform**: drifts over its post with four Com Grenadiers around it (they throw homing bombs) and two supply crates
  (`formations\world\tutorial_com_platform.json`, `brains\world\tutorial_com_*.json`, `tutorial_grenade.json`).
- **Depot Guardian**: does not move; two sweeping lasers, claw beams that show their path and then rush along it, and mines.
  Under half health the long claw joins in (`brains\world\tutorial_depot_*.json`).

## The two dungeons

Maps `maps\dungeon_forward_base.json` and `maps\dungeon_catipede_nest.json` (format: `docs\map-format.md`), entries
`Dungeon_tut_03` and `Dungeon_tut_05` of `dungeons.json` (a host without them gets the same maps from the server). No random
modifier. By default they have no carrier in Rebel City: the Mission Transport is how the mission reaches them. When the host
turns on the carriers dropped by enemies (`world.json` `carriers.mode`, `docs\open-world.md`), their carriers can also drop in the
open world for pilots who have not finished those missions, and flying into the one of the next mission takes it.

**Host and editor.** Server > Maps and dungeons lists both, with or without the entries (`Shared\Maps\CampaignDungeons.cs`, used
by the server and the launcher), with everything another dungeon has: map file, "In the Nexus", health, opening date, on/off and
"Procedural". Switched off (or not open yet), the mission is not offered, so the pilot stays where they are in the chain. The map
editor opens them as any dungeon map (territories 62 `tut03` and 43 `dungeongrindhouse`). **The mission counts the death of one
unit, so any map or rooms folder chosen for the dungeon needs it:** `tut_03_gargantua` (Forward Base), `tut_05_navileader`
(Catipede Nest). The editors do not check this.
The editor writes the drawing on the tile grid, so the first save of these two maps changes many lines of `floor.drawing`; the
floor and walls the game gets are the same.

**Forward Base** (tier 2): entrance, yard, barracks, workshop, gate yard, storage, hall, assembly, antechamber and the command
room. Catipede Guards (a head, four body pieces and a tail), Nefarious Lobbers, Guard Cats, Mini Dicers and the Base Commander
with its two fists. A radio call of the sergeant is heard at the entrance (the `radio` field of an invisible unit type). Under half
health the Commander fires both guns and drops laser mines.

**Catipede Nest** (tier 3): mouth, brood, soot, hive, nest, swarm and the throne. Catipede Guards (one of them longer), Hunter
Crawlers, Fireflies, Laser Eyes, Laser Turrets and the Noble Crawler, who calls its brood, throws a great blade and, under half
health, does both at once.

Units, AIs and formations: `ai\brains\dungeons\forward_base\`, `ai\brains\dungeons\catipede_nest\` and the folders of the same
names under `ai\formations\dungeons\`. A host who finds the Noble Crawler too long a fight can lower the `healthMultiplier` of the
map's type.

**Procedural.** `procedural_dungeons\dungeon_forward_base\` and `dungeon_catipede_nest\` (`docs\procedural-dungeons.md`): a start room,
a main route of 4 or 5 rooms with one or two branches, the boss room at the end; no gates, chests or minibosses, as in the fixed
maps. The videos show generated dungeons; no room of them is in the game files, so ours are the encounters of the fixed maps on
rectangular floors (with their inner pillars), each in two sizes. The rooms are separate files: a change to a fixed map does not
reach them.

## Testing

- `/dungeon tut_03` and `/dungeon tut_05` go straight to a dungeon (no mission needed).
- `/reset_tutorial` starts the tutorial and the chain over.
- To skip to the chain on an account: finish the tutorial and the First Mission; `tut_02` is then on the Mission Transport.
