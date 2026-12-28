# Waiting for the notes of the next version

What changed in the project since the last release notes. `tools\content_sync.ps1` adds a line for each file it changes
in `Server\`. At the start of the next cycle these lines move into that version's update notes and release notes
(`docs/releasing.md`) and leave this file.

- Maintainer tools: new `Sync content.ps1`, and the same window in `Build launcher.ps1`. Maps, rooms, AI and loot tables
  made or changed in the launcher can be sent into the project, replacing or deleting the previous file; deletions and
  renames made in the launcher are seen too.
