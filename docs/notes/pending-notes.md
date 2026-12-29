# Waiting for the notes of the next version

What changed in the project since the last release notes. `tools\content_sync.ps1` adds a line for each file it changes
in `Server\`. At the start of the next cycle these lines move into that version's update notes and release notes
(`docs/releasing.md`) and leave this file.
- Changed the defaults of `hangarSlots` in `progression.json`. <!--changed progression.json-->
- Changed the defaults of `sizeScale`, `biomeSizes.beach`, `bossArenaSafeZone`, `bossArenaFleeDistance`, `eventBossQuietSeconds`, `enemies.freezeDistance`, `enemies.siteSpacingTiles` in `world.json`. <!--changed world.json-->
- Changed the defaults of `showPreRelease` in `stores.json`. <!--changed stores.json-->
