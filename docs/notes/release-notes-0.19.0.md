# Steambirds Alliance Revive 0.19.0

**Status: released (21/12/2026).** English notes for GitHub. Full log: `docs/notes/update-notes-0.19.0.md`.

On top of 0.18.0. Client **201219.1413**. Plugin **Steambirds Quieter 1.43.0**: PLAY installs it.

## Play

- **Original boss scripts:** the fire dungeon's two phoenixes, The Grinder and the big poison head of the snake dungeon fight with the scripts the game had until May 2019, rebuilt.
- **Boss rooms lock** on new servers: the doors close behind the party until the room is clear, and open again if nobody alive is left inside.
- **Chat commands are for the host** on new servers. `/leave`, `/players`, `/redeem`, `/stall`, `/friends`, `/addfriend` and `/events` work for everybody.
- **The experimental planes need the plugin:** while Big Bird or Angler is in use, only games with Steambirds Quieter 1.43.0 or newer can join.
- **Open world:** a new option spawns only finished units.

## Editors

- **Grids, rulers, guides, snapping and a measure tool** in the map editor.
- **Who made it:** the first save of a map, a room, an AI or a formation asks for the author and how it was made.
- **Settings > Units redesigned,** with a view of the AI files and a default AI for every unit.

## Launcher and server

- **Much faster start:** on the maintainer's PC the window shows in 0.8 s instead of 1.9 s, and pages are built when they are opened. Less idle processor and memory. The download is a little bigger for it.
- **The server goes on** after an error in one turn instead of closing.

## Updating from 0.18.0

The update brings the release's maps, enemy AI, formations, rooms and loot tables. If you changed one of them, your copy goes to `server\_backup\update-<date>`. Your settings stay, so an existing server keeps its choices for chat commands and boss rooms.
