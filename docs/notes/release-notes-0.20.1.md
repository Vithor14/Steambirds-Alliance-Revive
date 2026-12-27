# Steambirds Alliance Revive 0.20.1

**Status: not released.** English notes for GitHub. Full log: `docs/notes/update-notes-0.20.1.md`.

On top of 0.20.0. Client **201219.1413**. Plugin **Steambirds Quieter 1.46.0**.

## Game

- **Thank you, Yebin.** Iron Lair is played on Yebin's arena (`dungeon_sneezy_by_yebin`). The earlier map stays available. A server that already has its own `dungeons.json` keeps the map that file names until the host picks the new one in *Server > Maps and dungeons*.

- When SN-Z dies in Iron Lair, the wreck it leaves faces the same way the boss was facing. The heading is on the boss AI (*When it dies*), so it can be changed.
- SN-Z throws its mines forward. Each mine shows an orange warning circle until it arms, then a red jagged ring, and goes off when a player flies into that ring.

## Launcher

- The Enemy AI editor's *Warning effect* now works like *Visual effect*: after you run `SteambirdsGameFiles.exe` again, the list shows a picture of each short effect, and the simulator draws the warning on the unit.

- In the Room editor, *Undo* (Ctrl+Z) puts back a room that *Delete* removed, while the launcher is open.

- The help no longer stops with "Out of memory" while an animated diagram draws a circle that is still almost nothing (the exit of the map editor's dungeon picture, among others).

## Updating from 0.20.0

Run `SteambirdsGameFiles.exe` again (the launcher's Set Up does it) so the warning-effect pictures are drawn.

The update brings the release's maps, enemy AI, formations, rooms and loot tables. If you changed one of them, your copy goes to `server\_backup\update-<date>`. Your own files, accounts and settings stay.
