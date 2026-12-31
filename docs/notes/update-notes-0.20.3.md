# Steambirds Alliance Revive 0.20.3

**Status: not released.** English notes for GitHub: `release-notes-0.20.3.md`.

Base: 0.20.2 (30/12/2026). Client **201219.1413**. Steambirds Quieter **1.46.0**.

## Launcher

- **Fix:** the first page no longer shows a sideways scroll bar under *What's new*. The page is built before it has a size, and the bar turned on at that moment stayed on screen although the text fit. The notes now start scrolling once their panel has a size (`Launcher\UI\WelcomePage.cs`).

## Videos (Release Tools and Steambirds Video Analyser)

- **Correct one plane alone.** A correction was of a unit, so it changed every plane the AI had given that unit: two different enemies taken for one could not be told apart. Clicking a plane in the redraw now offers *Swap…* and *Not here* for that plane only, in that frame. They are corrections of their own (`swapOne`, `removeOne`), which an older program leaves out instead of applying to every plane of the unit.
- **Loot is no longer to be taken for enemies.** The AIs listed the glowing icons lying on the ground as small planes. The instructions now describe loot, and a sheet of its pictures (with no numbers) goes with the photo sheets to Gemini, Claude Code, Grok Build and online services; a model on this PC gets the words only. Readings already made are not changed.

## Game files (export 1.48.0)

- The export also draws the loot icons as they lie on the ground, one of each family and a few of the trails and keys (96 pictures), into `editor-assets\items\` (`ExportPlugin\GameFilesExport.Items.cs`).
