# Steambirds Alliance Revive 0.15.0

**Status: not released.** Changes for 0.15.0 go here until the release.

Base: 0.14.1 (10/12/2026). Client **201219.1413**. Steambirds Quieter **1.34.0**.

## Open world

- **Enemy density.** The open world was thin: spawn sites sat 4 tiles apart and every player shared one cap of 100 enemies. Server > Open world > Enemies now has **Enemy density** (`world.json` > `enemies` > `density`, default 2). 2 places twice as many spawn sites and lets each player keep twice as many enemies alive nearby (100 before density means 200 near that player), instead of one cap for the whole world. 1 is the old spacing with a per-player count; 4 is the fullest. Sites change the next time the world is built; the count applies at once. An older `world.json` gains the key at 2.
- **Biome size.** Server > Open world > World settings has a slider for the world (`sizeScale`, 1× to 4×) and one per biome (`biomeSizes`: City Ruins, Lowlands, Midlands, Highlands, Noble Estates, Imperial Palace). 1× is the game's own share of the map. The rings still fill the world, so a bigger biome takes room from the others. The ground, the borders and the spawn sites follow the next time the world is built. Leaving every biome at 1× does not move a world that was already built that way.

## Launcher

- **Open world settings.** The world size and the six biome sizes are sliders. Enemy density is a number on the Enemies tab, next to the per-player count it multiplies. The map warns when the sites on screen were built with a different spacing than the density now asks for.
- **Drop a JSON file on the window.** Drag a `.json` onto the launcher. A map opens in the Map editor, a formation in the Formation tab, and an AI, a behavior or a shared package in the Enemy AI tab. A room file opens in the Map editor when its path is `procedural_dungeons/<dungeon>/<room type>/`. Save writes the file into that folder (`server\maps`, `server\ai\formations`, `server\ai\brains`, `server\ai\behaviors` or `server\procedural_dungeons`). A file that is already there opens in place. A file from somewhere else stays unsaved until Save, and Save does not change the file that was dropped. A brain dropped from outside `brains\world` or `brains\dungeons/<name>` is saved into `brains\world`, so it is not locked as a generic AI. When that id already exists, the new AI or formation gets another name and the launcher says so; a map asks for a file name. JSON that is broken, or that is not one of those files, shows an error and nothing opens.
