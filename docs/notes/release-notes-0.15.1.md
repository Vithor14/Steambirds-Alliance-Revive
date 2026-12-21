# Steambirds Alliance Revive 0.15.1

**Status: released (11/12/2026).** English notes for GitHub. Full log: `docs/notes/update-notes-0.15.1.md`.

On top of 0.15.0 (11/12/2026). Client **201219.1413** and plugin **Steambirds Quieter 1.35.0** are unchanged. A patch for the map editor.

## Map editor

- **Taller lists.** Drag the thin bar under a list (Units, Gates, Points, Rooms, Script) to show more rows instead of four. Double click the bar for the normal height. Each list remembers its height.
- **Move up, Move down and Sort by name** on every list, next to Delete. Sorting is alphabetical and counts numbers by value (`unit2` before `unit10`). Rooms, waves, checkpoints and the script's rules and spawns only have Move up and Move down, because their order means something. Every move is one Undo step.
- **Export and import fields.** Tools > Export fields to the clipboard copies every list of the map as text. In another map, Tools > Import fields from the clipboard... lists what was copied and lets you tick the lists you want. Add keeps what the map has and skips what it already has; Replace swaps the ticked lists. One Undo takes back the whole import. The Map tab (name, terrain, floor, entrance, exit) is not copied.
- **Help.** F1 has a new topic, Lists on the right.
