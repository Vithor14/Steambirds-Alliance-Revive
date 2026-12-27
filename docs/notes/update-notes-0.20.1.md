# Steambirds Alliance Revive 0.20.1

**Status: not released.** English notes for GitHub: `release-notes-0.20.1.md`.

Base: 0.20.0 (26/12/2026). Client **201219.1413**. Steambirds Quieter **1.46.0**.

## Enemy AI editor

- **Warning effect, like Visual effect.** `SteambirdsGameFiles.exe` now draws a picture of every short effect of the game (`instantEffects`) into `editor-assets\warnings` (export plugin 1.47.0). The *Warning effect* field of a state, and the *Repeated effect* of the whole AI, open the same kind of picker as *Visual effect*: a tile with the picture of each effect, grouped (danger warnings, detection zones, explosions, enemy effects, Raptor mines, maneuvers, other). A sound with no picture stays in the list by name. The simulator draws the picture on the unit for as long as the game shows it, at the size of the picture; a repeated effect sits at its offset on the unit. Changing the warning while the simulator is running plays the new one at once. Run `SteambirdsGameFiles.exe` again after updating to get the pictures; without them the picker still works by name.

## Help

- **Fix:** an animated help diagram no longer stops the launcher with "Out of memory". GDI+ refuses to draw a circle whose radius is almost nothing, once the 720-wide sheet is scaled to the page, and .NET turns that refusal into `OutOfMemoryException`. The map editor's dungeon diagram did this when the exit ring first appeared; the spark of a shielded gate and any other ring, dot or pie that grows from nothing could do the same. `Sketch` now leaves out a circle of radius under 1, and a diagram that still fails to draw leaves the rest of the page standing (`UI\Help\HelpFigure.cs`).
