# Steambirds Alliance Revive 0.20.2

**Status: not released.** English notes for GitHub: `release-notes-0.20.2.md`.

Base: 0.20.1 (27/12/2026). Client **201219.1413**. Steambirds Quieter **1.46.0**.

## Enemy AI editor

- **Fix:** renaming an AI (F2) now also rewrites `states[].becomesAi`, the AI a unit runs after it turns into another one. Before, that field kept the old name, so the new unit ran the built-in behavior (the server logged that the AI does not exist), and the AIs that only named it this way were missing from the *is used in* question. `dungeon_sneezy_sneezybomb`, `pufferfish_ai` and `puffer_small` use the field (`Launcher\EnemyAi\AiReferences.cs`).
- **Fix:** renaming an AI or a formation now follows the procedural dungeons (`_dungeonhost.json`) and the default AIs of Settings > Units (`unit-origins.json`); before, they kept the old name and pointed at a file that no longer existed. The *Procedural* page, if it was already open, follows too, so a later **Save** does not write the old name back.
- **Fix:** renaming a formation now also rewrites the landing spot of a thrown unit (`summons[].to`, used by the Robo Bomber's bombs) and the copy of the leader's AI at the top of a formation file (`leaderAi`).
- **Delete** of an AI or a formation now lists the places that use it (maps, `enemies.json`, procedural dungeons, the open world, Settings > Units, formations, other AIs) before you confirm. Before, deleting an AI only named the types of `enemies.json`, and deleting a formation named nothing.
- **Fix:** with an enemy type whose unit is not marked generic in Settings > Units open from *Enemy types*, renaming its AI or saving the types jumped to another unit; the type now stays on screen.

## Maintainer tools

- New `Sync content.ps1`, and the same window in `Build launcher.ps1`. Maps, rooms, AI and loot tables made or changed in the launcher can be sent into the project, replacing or deleting the previous file; deletions and renames made in the launcher are seen too.
- New **Release Tools** (`ReleaseTools\`, opened with `Open release tools.ps1`; never part of a release): a window with the scripts of the project root as buttons and their output in a console, their questions as Yes/No buttons, a preview of what *Push to GitHub.ps1* will send that points out game files, passwords, large files and forgotten copies, and a start page with what needs you. The screens for differences, default settings, videos and publishing come later (`docs/release-tools.md`).
- `Build launcher release.ps1` stops if Release Tools is in the zip; `Clean project.ps1` removes its build output.
