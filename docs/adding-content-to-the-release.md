# Adding content to the release

Last reviewed: 20/12/2026.

How a map, room, AI, loot table or setting (yours or one from the community) gets into the release zip, and how it becomes the
default. The example used here is the community Nexus by Ulisesvolador, the default since 0.11.0.

Written on 03/12/2026. When this note and `Build launcher release.ps1` disagree, the script is right.

## 1. Where things are

| Folder | What it is |
|---|---|
| `Server\` (the repository) | **The source of the release.** Only what is here is published |
| `Launcher\dist\server\` | Your testing copy. The launcher's editors write here. Never published |
| `server\defaults\` (inside the zip) | Where the release puts everything a player may change |

Something made in the launcher is in `dist` only. **Send it to `Server\`** or it does not ship: run `scripts\Sync content.ps1`
and pick the action for each file, or use the Release Tools' *Differences* screen. (The build only brings the project's changes
into `dist`.) *(reviewed 28/12/2026)*

| Status in the window | What it means | What it offers |
|---|---|---|
| New in test | only `dist` has it | copy to the project, delete from the test copy |
| New in test, clashes | the project has another copy: the same name, the same unit (AI, formation), the same room id or a map of the same place | also *copy and delete the previous* (references follow the new name) and *replace the previous, keeping its name* |
| Changed in test | you edited it in the launcher | copy to the project, or take the project's copy back |
| Changed in project / in both | the project moved on | take the project's copy, or copy yours over it |
| Deleted in test | you deleted or renamed it in the launcher | delete it from the project too, or restore it |
| Removed in project | the project removed or renamed it | delete it from the test copy, or copy it back |

A file the project added is copied to `dist` by itself. *Apply suggested* only copies what has one safe answer and never
deletes. Closing the window changes nothing, and every file that is overwritten or removed goes to `dist\server\_backup`
first. The window warns when a file you copy uses one that stays only in `dist`, when an AI file has no `madeBy` and when
`dungeons.json` uses a map you are about to delete. *(reviewed 27/12/2026)*

Every change it makes in `Server\` gets a line in `docs\notes\pending-notes.md`, for the notes of the next version
(`docs/releasing.md`). "Deleted in test" is only seen from the second run on: the first one records what both sides have
(`dist\server\content-sync.json`). *(reviewed 27/12/2026)*

`Build launcher release.ps1` prints the comparison before it compiles, and again at the end. For `maps`, `ai`,
`loot_tables` and `procedural_dungeons` it lists what is only in `dist`, what differs (the zip keeps the `Server\` copy,
and which file is newer) and what git has not committed under `Server\`. Host settings that differ are named on one line:
`dist` is this PC, the zip uses `Server\`. An AI that exists only in `dist`, or a file under `Server\ai` that is still
untracked, is not on GitHub and does not reach anyone else. The zip is still built from `Server\`.

## 2. What the zip takes

| From `Server\` | In the zip | Notes |
|---|---|---|
| `maps\`, `procedural_dungeons\`, `ai\`, `loot_tables\` | `server\defaults\<folder>\` | every file; the `README.md` files stay next to the server |
| host settings: `combatsim`, `crafting`, `death-clips`, `dungeons`, `enemies`, `items`, `network`, `progression`, `quests`, `redeem-codes`, `social`, `stores`, `unit-origins`, `world` (`.json`) | `server\defaults\` | the list is `$hostSettingFiles` in the script; the Release Tools' *Defaults* > *Release files* view compares it with the other lists |
| `appsettings.json` | `server\` | replaced by every update |

From outside `Server\`, `VideoData\` (the videos and what was read of them, written by the Release Tools) goes to
`video-analyser\shared\` for the Steambirds Video Analyser; every update replaces it. *(reviewed 30/12/2026)*

Also in the zip: the launcher, the server, `SteambirdsGameFiles.exe`, the plugin, `Launcher\lang\`, `recomplauncher.json`,
the READMEs and the LICENSE. And the Video Analyser: `Steambirds Video Analyser.exe` and `video-analyser\`.

**Never in the zip:** game files (pictures, audio, DLLs, `configBinary`, `server\data`, `editor-assets`), accounts, logs,
backups, and the files the server writes while it runs (`flocks.json`, `world-map.json`, `world-live.json`,
`world-enemies.json`, `world-enemy-defaults.json`). So the enemy lists edited in *Server > Open world* do **not** ship.
The script stops when it finds a forbidden file in the package.

A **new folder** of data has to be added to `$releaseFolders`, a **new settings file** to `$hostSettingFiles` and to `saves`
in `recomplauncher.json`. The script warns about both.

## 3. A community map, step by step (the new Nexus)

1. **Name the file.** Put it in `Server\maps\`. The file name is the id of the map (lower case, underscores):
   `nexus_by_ulisesvolador.json`. The `"id"` inside must be the same, or the server logs a warning.
   A Nexus or tutorial map must not start with `dungeon` or `map_maker`: the launcher does not offer those for them.
2. **English only.** Names, ids and notes inside the file. The community Nexus came with `Loja (Store)`, `Oficina (Workshop)`
   and notes in Portuguese; they were translated before it became the default.
3. **Credit the author** in the map's `"note"` (and in the file name if they like). Be sure they agree to publish it under the
   project's license.
4. **Check it has what the original has.** For a Nexus: `spawn`, `collisions` and the nine buildings, by `prefab`: Store 24
   (with `"store": "store_general"`), Storage 14, Pilot's Pub 23, Workshop 26, Flock Hall 28, Hangar 12, Pilot School 27,
   Combat Sim 29, Mission Transport 30. Format: `docs\map-format.md`.
5. **Test it.** Build, pick it in *Server > Maps and dungeons*, start the server and fly: dock at every building, check the
   walls and that no building is out of reach. Reading the file is not a test.
6. **Make it the default** (section 4).
7. **Write it down:** a line in the update notes of the version in progress, and `CHECKLIST.md` if a state changed.

## 4. Making a map the default

| Default of | In `Server\dungeons.json` | In the code |
|---|---|---|
| Nexus | `"nexusMap"` | `Shared\Maps\DefaultMaps.cs` (`Nexus`): used by the server and the launcher when the field is empty or names a missing file |
| Tutorial | `"tutorialMap"` | `DefaultTutorialMap` in `Server\Dungeons\DungeonCatalog.cs` **and** `Launcher\Core\DungeonCatalogFile.cs` |
| A dungeon | `"map"` of its entry in `"dungeons"` | nothing |
| A procedural dungeon | `"procedural": true` and `"proceduralFolder"` of its entry | nothing |

Keep the old map in the project: hosts can still choose it.

## 5. Other kinds of content

- **Dungeon map:** `Server\maps\dungeon_<name>.json`, then point the dungeon's `"map"` at it.
- **Procedural rooms:** `Server\procedural_dungeons\<dungeon>\<start|common|loot|miniboss|boss|trophy>\<id>.json`
  (`docs\procedural-dungeons.md`). A new dungeon folder needs `_dungeonassets.json` and `_dungeonhost.json`, and a line for
  its `_dungeonhost.json` in `saves` of `recomplauncher.json`.
- **Enemy AI:** brains in `Server\ai\brains\` (`generic`, `world`, `dungeons\<name>`), behaviors in `ai\behaviors\`, formations
  in `ai\formations\` (`Server\ai\README.md`). The file name is the id. Bring every file the AI refers to. A file exported with
  *File > Export* is a package: read it with *File > Import...* and copy the files that creates; a package dropped into
  `brains\` does not load. Do not keep `_Version2` copies.
- **Loot tables:** `Server\loot_tables\<id>.json` (`Server\loot_tables\README.md`).
- **Settings:** `Server\*.json`. They are the values of a **new** install.
- **Launcher texts:** `L.T(...)` plus the entry in `Launcher\lang\pt-BR.json` and `_template.json`.

## 6. What reaches players who already have the project

Maps, AI files, formations, rooms and loot tables **follow the release**: what you commit in `Server\maps`, `Server\ai`,
`Server\procedural_dungeons` and `Server\loot_tables` is what every player gets when they update, removals included. Settings
are only **created** when missing (`docs\recomplauncher.md`):

| You change in the release | On an existing install |
|---|---|
| add a new file (map, room, AI...) | it appears |
| change a map, AI file, formation, room or loot table that already shipped | it replaces theirs; theirs is copied to `server\_backup\update-<time>` if they had changed it |
| remove or rename one | the old one is removed, with a copy in `_backup`; a player's own files are never touched |
| change a setting that already shipped | **nothing**: the player keeps theirs (deleting theirs brings the new one) |
| change a setting, such as `"nexusMap"` | **nothing**: their `dungeons.json` stays |
| add a dungeon to `Server\dungeons.json` (a new `type`) | the entry is added to their `dungeons.json`, after the one before it in yours (`Shared\Defaults\DungeonListDefaults.cs`); a later change to that entry does not reach them |
| add units of a new group to `Server\unit-origins.json` | a unit their file has no entry for is added, once, when its group is one of `NewPlaces` (`Shared\Defaults\UnitOriginDefaults.cs`: add the new group there; now also `events`) |

So the new default Nexus reaches new installs by itself. Players who already have the project get the map file, and have to
pick it in *Server > Maps and dungeons*: say so in the release notes. A corrected map keeps its name and reaches everyone. The
installs keep their `dungeons.json`, so **a dungeon map that is renamed goes into `RenamedMaps`**
(`Shared\Defaults\DungeonListDefaults.Renames.cs`): their entry is pointed to the new name once the old file is gone. Do not remove
a map that `dungeons.json` names without one in its place (only the Nexus falls back to the default).

## 7. Release

1. Build what you touched (commands in `CLAUDE.md`, "Build and verify").
2. Test with the launcher:

```powershell
& "C:\Steambirds\scripts\Build launcher.ps1"
```

3. Close the update notes and write the short release text (`docs\notes\release-notes-<version>.md`).
4. Make the zip, and read the comparison it prints first (and again at the end): AI and other files that are only in
   `dist`, that differ, or that git has not committed. The zip still comes from `Server\`. Also read its warnings:

```powershell
& "C:\Steambirds\scripts\Build launcher release.ps1"
```

5. Unzip it into an empty folder, run `SteambirdsGameFiles.exe`, open the launcher and check that `server\maps\` was filled and
   the new content is there.
6. Commit and push:

```powershell
& "C:\Steambirds\scripts\Push to GitHub.ps1" "Release <version>"
```

7. In GitHub: *Releases > Draft a new release*, attach `Release\SteambirdsLauncher-<version>-win-x64.zip`.
