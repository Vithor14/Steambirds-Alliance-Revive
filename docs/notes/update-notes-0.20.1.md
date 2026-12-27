# Steambirds Alliance Revive 0.20.1

**Status: not released.** English notes for GitHub: `release-notes-0.20.1.md`.

Base: 0.20.0 (26/12/2026). Client **201219.1413**. Steambirds Quieter **1.46.0**.

## Dungeons

- **Thank you, Yebin.** Iron Lair's default map is Yebin's community arena, `maps\dungeon_sneezy_by_yebin.json`. The project's earlier rebuild stays as `dungeon_sneezy.json`, and a host can still pick it in *Server > Maps and dungeons*. A new install plays Yebin's map. An install that already has `dungeons.json` keeps the map that file names until the host changes it. The SN-Z fight on Yebin's map is the same as on the project's map: the wreck comes from the AI, and the mines are thrown forward.

## Enemy AI

- **SN-Z leaves its wreck from the AI.** When SN-Z dies, `sneezyDEATH` is left by `deathSummons` of `dungeon_sneezy_sneezy` (and of `orig_190510_sneezy`), on the spot, facing the same way the boss was facing. *Whole AI* > *When it dies* has *Facing* and *Turn* on that line, so the heading can be changed. The map no longer has `onDeath: "sneezyDEATH"` (the death bark stays). A `*DEATH` unit left by a death line is the wreck: still, the death effects, gone after 6 s, and the room does not wait for it.
- **SN-Z throws its mines forward.** Every 7 seconds (at most 3 alive) the AI `dungeon_sneezy_sneezy` throws one `sneezybomb` 8 units ahead, tumbling, the way the Robo Bomber throws its bombs. The map no longer drops them in place (`periodicSummon` removed). The mine (`dungeon_sneezy_sneezybomb`) shows the orange warning circle `detectionZoneYellow_2` while it flies and while it waits, arms only after every player has left the 7-unit circle, then wears the red jagged ring `enemyEffect_DamageZone_large`. A player who flies into the armed circle turns it into the blast (`dungeon_sneezy_sneezyblast`). Shot down, it just disappears. The mines die with SN-Z.

## Enemy AI editor

- **Warning effect, like Visual effect.** `SteambirdsGameFiles.exe` now draws a picture of every short effect of the game (`instantEffects`) into `editor-assets\warnings` (export plugin 1.47.0). The *Warning effect* field of a state, and the *Repeated effect* of the whole AI, open the same kind of picker as *Visual effect*: a tile with the picture of each effect, grouped (danger warnings, detection zones, explosions, enemy effects, Raptor mines, maneuvers, other). A sound with no picture stays in the list by name. The simulator draws the picture on the unit for as long as the game shows it, at the size of the picture; a repeated effect sits at its offset on the unit. Changing the warning while the simulator is running plays the new one at once. Run `SteambirdsGameFiles.exe` again after updating to get the pictures; without them the picker still works by name.

## Launcher

- **Room editor: Undo after Delete.** *Delete* on the Rooms page still asks first, then removes the room file. *Undo* (or Ctrl+Z) puts the last deleted room back, and *Redo* (or Ctrl+Y, or Ctrl+Shift+Z) deletes it again. The history lasts while the launcher is open. A text box keeps its own Ctrl+Z.

## Help

- **Fix:** an animated help diagram no longer stops the launcher with "Out of memory". GDI+ refuses to draw a circle whose radius is almost nothing, once the 720-wide sheet is scaled to the page, and .NET turns that refusal into `OutOfMemoryException`. The map editor's dungeon diagram did this when the exit ring first appeared; the spark of a shielded gate and any other ring, dot or pie that grows from nothing could do the same. `Sketch` now leaves out a circle of radius under 1, and a diagram that still fails to draw leaves the rest of the page standing (`UI\Help\HelpFigure.cs`).
