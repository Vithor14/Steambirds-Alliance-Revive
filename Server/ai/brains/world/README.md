# AIs of the open world

Last reviewed: 30/12/2026.

AI files made for units of the open world (`Server\world.json`). File format: `..\..\README.md`; how to write one:
`docs\writing-enemy-ai.md`.

**Which AI a unit runs:** the one a host picked in Server > Open world; else the AI of the leader of the formation the unit leads;
else the AI of this folder whose `units` list names it; else the one of `brains\original` that does (when two files of a folder
name it, neither is chosen); else the default AI of Settings > Units (`generic\generic_chase.json` until the host picks another).

Every file here is a reconstruction (the original AI is not in the game files). Its `description` says what a watcher sees: that is
where the details of a fight are. Which units have an AI, and which lead or are part of a formation: `docs\enemy-ai-checklist.md`.

## What is here

- **Regular enemies and their leaders**, made by hand or with an AI assistant. The `world_*` files are pieces of the open-world
  formations (train head, turrets, Five Star leader, pod leader).
- **Bosses with a fight made for them** (below), with the AIs of what they summon.
- **The other world bosses** (`<unit>_ai`, `madeBy: batch`, not reviewed): each goes through the gun groups of its unit data, one
  state per group, and fires harder near the end of its health.
- **Targets of the tutorial missions** (`tutorial_*`).

## Fights made for a boss

- **Kai** (`kaiju`): `kaiju_ai` and the `kaiju*_ai` units it summons (the Hydrosphere, Timed Bombs, Tidal Cannons and Destroyers,
  Breathing Vortex bubbles, grenade hands, orbs and spear missiles).
- **Jinn** (`raijin`, four phases with limits at 75%, 50% and 25%): `raijin_ai` keeps the fight; his Flame Disc (`raijinring_ai`)
  follows his state and the five small discs (`raijinringminion_ai`) follow the disc's. Also `raijinminion_ai` (Holy Serpents) and
  `raijinthunderball_ai` (Infernos).
- **Rei** (`thunderboss`, one loop four times, limits at 75%, 50% and 25%): `thunderboss_ai` and the `thunderboss*_ai`,
  `thunderbolt*_ai` and `thunderminion_ai` files.
- **The Time Ghost** (`clockboss`): `time_ghost_ai` with the `time_ghost` formation (`..\..\formations\world\time_ghost.json`),
  `time_ghost_number_ai` for its twelve numbers and `time_ghost_hour_ai` / `time_ghost_minute_ai` for its hands.
- **The Ambassador:** the `ambassador*.json` files (the cats arrive as phase summons, not as a formation).
