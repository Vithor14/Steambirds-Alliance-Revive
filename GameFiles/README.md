# Steambirds Game Files (`GameFiles\`)

Last reviewed: 30/12/2026.

`SteambirdsGameFiles.exe` takes from the player's **own copy** of Steambirds Alliance the files that cannot be published (they
belong to the game) and puts them where the server and the editors read them. It ships in the launcher release zip
(`Build launcher release.ps1`) and in `Launcher\dist` (`Build launcher.ps1`).

## What it does

The launcher's setup window runs it (step *Set up*: `--prepare --game <folder>`, with a progress bar and the output under *Show
details*); it can also be run by hand at any time. **Steam must be open** for the export.

1. **Finds the game:** `--game`, `STEAMBIRDS_GAME`, then `<Steam>\steamapps\content\app_386010\depot_386011` (the folder of
   `download_depot 386010 386011 58813776496064724`). Without the game it shows that command and can open the Steam console.
2. **Copies the game's configs:** `configBinary` and `version.bytes` (the build number) to the server's `data` folder.
3. **Prepares the game folder:** installs **BepInEx 5** when it is missing (official zip from
   `github.com/BepInEx/BepInEx/releases`, 64- or 32-bit by the header of `Steambirds.exe`; a `BepInEx_win_x64_*.zip` next to the
   tool is used instead, for PCs without internet), copies `plugin\QuieterPlugin.dll` to `BepInEx\plugins`, creates
   `steam_appid.txt` and switches BepInEx's log window off (`Shared\Game\BepInExConsole.cs`).
4. **Starts the package's server in map test mode** (`--test-map maps\map_maker_terrain.json`, as the map editor's *Play test*:
   this PC only, ports 6543 / 1511 of `Shared\Network\MapTestPorts.cs`, a test pilot in `server\maptest\accounts`), so the host's
   accounts are never touched and a normal server can stay on. A test server already answering on port 6543 is used as it is. A
   deleted map is taken from `server\defaults\maps`; without the map or the server, the game opens with no server.
5. **Opens the game once in export mode**, like the launcher's *This PC* (`OZY_URL=http://localhost:6543/ozy`,
   `-connecttolocal -connecttolocalport 1511`), with `STEAMBIRDS_EXPORT=<temporary folder>` and `-locale en-US -skipInitMenu`
   (no language picker). The test mode accepts the EULA and the privacy policy for the pilot, so nothing waits for a click. The
   export plugin (`plugin\SteambirdsExport.dll`, `ExportPlugin\`) is in the game only for this run. It waits for the pilot to be in
   the map (up to 90 s), says in the game's chat that the game will be very slow and closes by itself, and reports the progress
   there. Then it:
   - writes the data files to the BepInEx folder (a normal game session writes none);
   - draws a top view of every floor piece and unit, and frames of the effects, warnings, chat icons, bullets and loot icons, with
     the game's own meshes, materials and a fixed light (flying around changes nothing);
   - writes `thumbs.json` and `export_done.txt`, and closes the game 10 seconds later.
6. **Stops the server it started** and copies the files. That server also wrote the item catalog (`server\catalog\`, from the
   `configBinary` of step 2; it does so at every start, so the catalog is not part of the project).

| From | To | Used by |
|---|---|---|
| `BepInEx\units_config.txt`, `actions_config.txt`, `mapinfo_config.txt`, `portraits_config.txt` | server `data\` | server (enemies, skill clouds, hints, portraits) |
| `BepInEx\ground_assets.txt` | `editor-assets\` | map editor (names of the floor pieces) |
| `ground\*.png`, `units\*.png`, `thumbs.json` | `editor-assets\` | map editor (pictures) |
| `effects\*.png` | `editor-assets\effects\` | effect pickers of the map editor, Enemy AI and Formation tabs |
| `warnings\*.png` | `editor-assets\warnings\` | the *Warning effect* and *Repeated effect* pickers of the Enemy AI tab, and the simulator |
| `emotes\*.png` | `editor-assets\emotes\` | the *Icon over the head* list of an AI state |
| `items\*.png` | `editor-assets\items\` | the sheet of loot (not enemies) that goes to the AI reading a video (Release Tools, Video Analyser) |
| `bullets\*.png`, `fx\*.png` | `editor-assets\bullets\`, `editor-assets\fx\` | the shots of the simulator: one picture per bullet config, palette and hue, and the frames of the muzzle flash, hit sparks and element trails. Which of them each gun mount uses is in six columns of `units_config.txt` |

## Where it writes

In the launcher package: server data in `server\data`, pictures in `editor-assets`, the log in `logs\game-files.log` and the test
server's output in `logs\game-files-server.log`.

With `--data <folder>` (or `RECOMPLAUNCHER_DATA`) everything written goes to that folder instead (`server\data`, `editor-assets`,
`logs`). The package's server still starts from its own program folder with `<folder>\server` as its working folder, and missing
host settings, maps, rooms, AI files and loot tables are created there from `server\defaults`. `--server` and `--editor-assets`
still win over it. Nothing is copied from an older install.

## Options

```
--game <folder>           game folder
--server <folder>         server folder
--data <folder>           one folder for what is written: server\, editor-assets\ and logs\ (default: RECOMPLAUNCHER_DATA, else next to the tool)
--editor-assets <folder>  where the editor pictures go
--plugin <file>           QuieterPlugin.dll to install (default: plugin\QuieterPlugin.dll next to the tool; SteambirdsExport.dll is taken from the same folder)
--copy-only               only copy configBinary and the data files already in BepInEx (installs nothing, does not open the game)
--no-server               open the game without starting the test server
--no-pause                never ask or wait for Enter
--prepare                 the launcher's setup window (below); implies --no-pause
--help                    the list of options
```

## `--prepare`: the launcher's setup window

The setup window runs `SteambirdsGameFiles.exe --prepare --game <folder>` (plus `--data <folder>` when it has one;
`Launcher\Core\GameFilesTool.cs`). It behaves as with `--no-pause`, plus:

- **`progress 0.4 Text` lines**, from 0 to 1. While the game is open, a line every 20 s says how long it has been and how many
  pictures were drawn (the bar creeps toward 0.85: the total is not known).
- **The reason last.** On a failure the last line printed is the error ("Steam is not open. Open Steam, sign in, then press Set Up
  again."), and the window shows that line. Exit code 0 only when the export ended as `ok`.
- **"Already built".** A good export writes `server\data\game-files.stamp`: the game build (`version.bytes`) and the SHA-256 of the
  two plugins. The next run with the same build and plugins, every exported file still there and BepInEx installed, only updates
  the plugin and prints `progress 1 Already built`, so a new release does not open the game again. The stamp is removed before a
  new export. Bump `PrepareStamp.Format` when the tool writes other files.

While developing, from the repository root (after `Build launcher.ps1`, which leaves both plugins in `Launcher\dist\plugin`):

```powershell
dotnet run --project GameFiles -- --server Server --editor-assets Launcher\editor-assets --plugin Launcher\dist\plugin\QuieterPlugin.dll
```

## Code

| File | What it is |
|---|---|
| `Program.cs` | the steps above |
| `Options.cs`, `ToolLayout.cs` | command line and the folders of each package |
| `GameInstallation.cs` | game folder, Steam, build, architecture, `steam_appid.txt` |
| `BepInExSetup.cs` | BepInEx download and the two plugins |
| `LocalServer.cs` | starting and stopping the test server, and finding the map |
| `ExportRun.cs` | opening the game in export mode and waiting for `export_done.txt` |
| `GameDataCopy.cs` | copying the files to the server and the editor |
| `PrepareStamp.cs` | what the last complete export was made from ("Already built") |
| `..\Shared\Defaults\SettingsDefaults.cs` | shared with the server and the launcher: creates missing host settings and server data from `server\defaults\` (this tool may be the first to run) |
| `ConsoleUi.cs` | console and log |

The pictures are drawn inside the game because only the game knows how to read its own assets (meshes, materials, the art pools of
`PoolManager`). Nothing of the game is stored in this repository.
