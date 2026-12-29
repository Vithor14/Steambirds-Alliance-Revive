# Steambirds Alliance Revive 0.20.2

**Status: not released.** English notes for GitHub. Full log: `docs/notes/update-notes-0.20.2.md`.

On top of 0.20.1. Client **201219.1413**. Plugin **Steambirds Quieter 1.46.0**.

## Editors

- **Renaming an enemy AI (F2) updates everything that uses it,** now including the procedural dungeons, the default AIs of Settings > Units and the units that turn into another one, such as the SN-Z mine and the Pufferfish.
- **Deleting an enemy AI or a formation shows where it is used** before you confirm.
- **The Enemy AI tab stays on your unit** after a rename or after saving the enemy types.
- **A tracing image in the map editor** (*View > Tracing image*): put a picture under the walls and build the map over it.

## Maintainer tools

- **A content window** (`scripts\Sync content.ps1`) sends the maps, rooms, enemy AI and loot tables made or changed in the launcher into the project.

## Updating from 0.20.1

The update brings the release's maps, enemy AI, formations, rooms and loot tables. If you changed one of them, your copy goes to `server\_backup\update-<date>`. Your own files, accounts and settings stay.
