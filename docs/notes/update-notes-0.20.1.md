# Steambirds Alliance Revive 0.20.1

**Status: not released.** English notes for GitHub: `release-notes-0.20.1.md`.

Base: 0.20.0 (26/12/2026). Client **201219.1413**. Steambirds Quieter **1.46.0**.

## Enemy AI editor

- **Warning effect, like Visual effect.** `SteambirdsGameFiles.exe` now draws a picture of every short effect of the game (`instantEffects`) into `editor-assets\warnings` (export plugin 1.47.0). The *Warning effect* field of a state, and the *Repeated effect* of the whole AI, open the same kind of picker as *Visual effect*: a tile with the picture of each effect, grouped (danger warnings, detection zones, explosions, enemy effects, Raptor mines, maneuvers, other). A sound with no picture stays in the list by name. The simulator draws the picture on the unit for as long as the game shows it, at the size of the picture; a repeated effect sits at its offset on the unit. Changing the warning while the simulator is running plays the new one at once. Run `SteambirdsGameFiles.exe` again after updating to get the pictures; without them the picker still works by name.

## Maps

- **Iron Lair, from the original SN-Z fight video.** The players start in a small room with the storage carrier and fly into a diamond arena with a closed chamber in the middle. SN-Z starts at the top of the ring and circles that chamber clockwise, one lap in about 78 seconds, at its own speed. Crate piles sit on the ring, off the route. The exit carrier appears in the spawn room when SN-Z dies. The map uses the current format: territory 67, floor piece weights, and no world-floor keys. The shots, the mines and the half-health shield are the same as before. This is a reconstruction: the arena and the route come from the video, not from the empty dungeon file of the build.

## Help

- **Fix:** an animated help diagram no longer stops the launcher with "Out of memory". GDI+ refuses to draw a circle whose radius is almost nothing, once the 720-wide sheet is scaled to the page, and .NET turns that refusal into `OutOfMemoryException`. The map editor's dungeon diagram did this when the exit ring first appeared; the spark of a shielded gate and any other ring, dot or pie that grows from nothing could do the same. `Sketch` now leaves out a circle of radius under 1, and a diagram that still fails to draw leaves the rest of the page standing (`UI\Help\HelpFigure.cs`).
