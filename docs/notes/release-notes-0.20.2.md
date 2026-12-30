# Steambirds Alliance Revive 0.20.2

**Status: released (30/12/2026).** English notes for GitHub. Full log: `docs/notes/update-notes-0.20.2.md`.

On top of 0.20.1. Client **201219.1413**. Plugin **Steambirds Quieter 1.46.0**.

## Steambirds Video Analyser (new)

- **Help find the enemies.** `Steambirds Video Analyser.exe`, beside the launcher, reads gameplay videos of Steambirds Alliance with AI and notes which enemies show up, and when. It comes with 243 videos and what was already read of them, and *Get new analyses* brings newer ones.
- **Send your analyses** to the community with one button (or as a file when the server is closed).
- You need your own AI key (Gemini has a free plan) and the launcher's first-time setup done. YouTube videos as files need `yt-dlp` installed.
- In English, Portuguese, Spanish, French and Simplified Chinese.

## Dungeons and open world

- **Carriers come up again.** A new carrier (the exit of a dungeon, one that appears in the open world, one an item opens, the tutorial's) rises with its animation and sound before you can fly into it, about 5 seconds. Hosts can change the time with `portalRiseSeconds` in `dungeons.json`.
- **New settings for new servers:** 5 hangar slots (was 3), the pre-release trails and emotes on sale, a bigger open world with a larger City Ruins, enemy groups closer together, enemies that stay awake farther away and less clear space around the boss arenas. A server you already host keeps its settings.

## Editors

- **Renaming an enemy AI (F2) updates everything that uses it,** now including the procedural dungeons, the default AIs of Settings > Units and the units that turn into another one, such as the SN-Z mine and the Pufferfish.
- **Deleting an enemy AI or a formation shows where it is used** before you confirm.
- **The Enemy AI tab stays on your unit** after a rename or after saving the enemy types.
- **A tracing image in the map editor** (*View > Tracing image*): put a picture under the walls and build the map over it.

## Maintainer tools

- **A content window** (`scripts\Sync content.ps1`) sends the maps, rooms, enemy AI and loot tables made or changed in the launcher into the project.

## Updating from 0.20.1

The update brings the release's maps, enemy AI, formations, rooms and loot tables. If you changed one of them, your copy goes to `server\_backup\update-<date>`. Your own files, accounts and settings stay.
