# Original boss scripts

Last reviewed: 20/12/2026.

The AIs here are converted from the scripts the game's own config carried until version **190510_2231** (May 2019). Each file is named
`orig_<version>_<unit>.json`, so it never collides with an AI made by hand. What a script holds is small: shields, summons, a few guns that
turn on and off. Movement and most attacks are in no version of the game, so each file borrows them from what the project already used and
says so in its `description`. They are not proof of how the fight was in the final game: see `docs\original-boss-ai.md`.

## When one of them runs

1. A map or `enemies.json` type that names it (`"ai": "orig_190510_..."`), or a host who picks it in the launcher.
2. In the open world and for `/enemy <unit>`, only when `brains\world` has no AI for that unit.

So an AI made by hand always wins in the open world, and the original one is an option beside it.

## Remaking a fight

Do not edit these to match a video. Make a new AI for the unit in `brains\world` or `brains\dungeons\<dungeon>` (copy the original one
as a start, with **Duplicate** in the Enemy AI tab and **Move to folder**) and, for a dungeon, name it on the unit type of the map. The
file here stays as the record of what the script said.
