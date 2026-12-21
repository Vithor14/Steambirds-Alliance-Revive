# Steambirds Alliance Revive 0.19.0

**Status: released (21/12/2026).** English notes for GitHub: `release-notes-0.19.0.md`. Worked on as 0.18.1, so the
commits of the cycle carry that number.

Base: 0.18.0 (20/12/2026). Client **201219.1413**. Steambirds Quieter **1.43.0**.

## Map editor: grids, guides and snapping

- **A bar over the top right corner of the map** switches the grid, the rulers, your guides and snapping, and opens a panel with
  every setting (also View > Grids and guides). Everything is drawn by the editor only: nothing goes into the map file.
- **Grid:** lines at tiles, half tiles, wall cells or the snap step; over the whole view, the floor or only the open floor (it stops
  at the walls); solid, dashed or dots, in six colors, with a strength, a heavier line every few tiles and tile numbers.
- **Guides:** rulers, guide lines dragged out of them (kept per map and per room), wall outline, a striped margin beside the walls,
  center lines of the floor and a crosshair.
- **Snapping:** steps of 0.25 to 12 u, the middle of the cells, and catching on guides, on the u or v of other objects (on by
  default) and on wall edges. Shift keeps one axis while dragging, Ctrl does not snap. A readout follows the cursor while dragging.
- **Measure tool** (M): the distance between two points in u and tiles.
- Presets (Default, Wall work, Precise placement, Clean view), keys G, R, H and X, a help topic and Portuguese texts.
- **Fixed:** dragging an object or a gate slowly when zoomed in barely moved it.

## Enemy AI: the original boss scripts

- **The boss scripts the game shipped with until May 2019 are in the project as AIs** (`Server\ai\brains\original\`, ids
  `orig_190510_<unit>`): shields at health marks, their summons and their gun switches, for SN-Z, the Ice Boss, Sprinkles, High
  Priestess Tiffany, Dr. Notra, the Hypnotist, the eye, the spider boss, the two phoenixes, The Grinder, the Turbine King, the Bomb Maker,
  the three Solaris units, both banshee leaders, the Buried Guardian, the noble of the tutorial missions and the two dragon snake heads,
  plus the node master, the moon and the goliath missile they use. Movement and attacks are not in the scripts and are borrowed; each
  file's description says from where. Reconstructed from the scripts, not played.
- **Where they run:** the fire dungeon's two phoenixes, The Grinder and the big poison head of the snake dungeon now run theirs (they had
  a generic AI). Bosses that already have an AI of ours keep it; the original one is in the AI lists as another choice. In the open world an
  original AI runs by itself only for a unit with no AI in `brains\world`.
- **Summon lines** can be a ring measured from the unit's nose (`relative`) and can wait until the player is on a side and close enough
  (`arcFrom`, `arcTo`, `within`), in the server, the simulator and the Enemy AI tab (Summons), in English and Portuguese.

## Editors: who made a map, a room, an AI or a formation

- **The first save asks.** A new map, room, AI or formation opens a window before it is written: author, how it was made (by hand,
  AI assistant from my description, converted from the original game, AI assistant in batch and not reviewed), a description, what
  it was made from and, for AIs and formations, whether it is finished. A map and an AI also take their name there. Cancel writes
  nothing. The author and the way it was made are remembered for the next file.
- The same fields can be edited later: *About* in the map's page, in the room's page, in the AI's *Whole AI* and in the formation's
  *Leader* page. Imported files keep what they say; a copy says who made the copy.
- **How it was made is required:** an AI, behavior or formation file that does not say it is asked about before it is saved (imported
  ones and new behaviors too), the list in *About* has no empty entry, *By hand* is no longer picked by itself, and
  `Build launcher release.ps1` stops on a file without it.
- **The AIs and formations of the project say who made them** (`madeBy` and `author` in the file): Vithor14 by hand or with an AI
  assistant, Melchi88 with an AI assistant, Yebin by hand, the original boss scripts, and the ones generated in batch.
- New maps no longer get a default *Source* text.

## Open world: only finished units

- **New option** (`world.json` `enemies.readyOnly`, off by default; Server > Open world > Map > Enemies > *Only spawn finished
  units*): only units with an AI or a formation of their own marked finished spawn, bosses included. Units with only a generic AI,
  or with one generated in batch, stay out; the server log lists them. A boss with a batch AI and a converted original one runs the
  original. Units a tutorial mission asks for and a boss you spawn yourself come anyway. A boss arena stays on the map, empty, and a
  Pub quest that asks for a unit left out cannot be completed while the option is on. An older `world.json` gets the key.

## Launcher: Settings > Units redesigned

- Two views: **Units** and **AI files** (every AI, formation and behavior file, with who made it and whether it is finished).
- Filter pills by who made it, with counts; every column sorts; a panel on the right shows the selected line and holds the actions.
- Files can be marked finished (or how they were made changed), one or many at once, without rewriting the rest of the file.
- The six buttons and three check boxes above the table moved to the panel, the right click and an Options menu.
- Dark theme: the scroll bars of the launcher's tables are dark too.
- A **Default AI** column shows every unit with its default AI already selected (gray: the page's default; white: picked for that unit), with
  a drop-down on the cell and a *Default AI* entry in the right click, also for several units.
- **Add to**, **Take out of** and **Edit** show the places the units already have, have a search box and say what their button does.
  Confirmations of changes to many files say what will change.
- The right click only offers *Mark generic* or *Unmark generic* when it would change something.
- **Fixed:** the cards of *Settings > General* that sit side by side were cut off (the controller switch was hidden).
- **Fixed:** in a narrow window the tabs of the header ran over *Settings*; they now drop their icons and spacing to fit.
- Portuguese: two texts of the welcome page and two of Settings used the English names of *Settings* and *PLAY*.

## Performance and stability pass (launcher, server)

Measured on the maintainer's PC, runs interleaved and warm. Nothing was removed or redrawn.

| | before | after |
|---|---|---|
| Launcher, window on screen | 1.9 s | 0.8 s |
| Launcher, PLAY built (Client and Server tabs) | 3.0 s | 0.5 s |
| Launcher, CREATE built (editors) | 4.2 s | 1.1 s |
| Launcher, all of the above in one run | 9.4 s | 2.5 s |
| Launcher, idle on the Map editor tab (processor time per 10 s) | 330-450 ms | 30-50 ms |
| Server, start until it listens | 2.2 s | 1.5 s |
| Server, idle memory and threads | 219 MB, 40 | 156 MB, 24 |

- **Launcher: pages are made when they are opened.** The fifteen pages of the Server tab, Settings, the Map editor, the Room editor,
  Enemy AI and Formation were all built when PLAY or CREATE was clicked; each one is now built the first time it is shown
  (`LazyPage`). A page that fails to open says so in its own place and the rest goes on. What has to keep working while a page is
  closed (the server's console, the status of the server) stays in `LauncherContext`.
- **Launcher: the game's data is read in the background** while the welcome page is already on screen.
- **Launcher: text sizes are measured once** (`TextMeasure`): the same label was measured again on every layout pass.
- **Launcher: pages that watch a file or the server do it only while they are on screen** (Abuse reports, Accounts, Network,
  Redeem codes, Social, Store, the server clock) and look again when they are shown. Looking for the running game and Steam is
  cached for 1.5 s; Play, *Install plugin*, the map test and closing ask again at that moment.
- **Release build:** the launcher and the server are published ReadyToRun (precompiled) and not compressed. A compressed single file
  cannot use precompiled code and is unpacked and compiled again at every start. The price is size: the launcher is 167 MB
  instead of 64 MB and the server 117 MB instead of 46 MB (the zip grows from 59 + 41 MB to 70 + 49 MB). The first publish needs
  the ReadyToRun compiler package from NuGet, so it needs the internet once.
- **Server: the garbage collector for a workstation** (`ServerGarbageCollection` off in `SteambirdsServer.csproj`). The web
  template turns the server collector on, which keeps a heap per core and let the memory grow to about 700 MB before the first
  collection (an idle server grew 0.25 MB a second and never gave it back). The heap now stays flat at about 70 MB idle.
  The server starts 0.1 s later.
- **Server: a failure in one turn of a game server no longer ends the program.** Each turn of the Nexus, tutorial, dungeon, open
  world and combat-simulator loops is guarded: the error goes to the log (`turn of the server failed`, the first 20 and then every
  1000th) and the loop goes on. Before, one exception in any update (loot, quests, events, dungeons...) closed the whole server
  and every connected player.
- **Fixed:** the welcome page said the 0.18.0 notes were unreleased (and `--notes-selftest` failed) because a sentence about
  1.42.0 in them contained "not released"; only the *Status* line is read now.
- **Welcome page:** more room between the title and the update strip.
- **`SteambirdsLauncher.exe --startup-selftest`** starts the launcher out of sight, builds PLAY and CREATE, writes the times to
  `logs\startup-timing.txt` and closes. `--idle <seconds>` also reports the processor time every 10 s, `--tab <key>` picks the tab to
  leave in front, `--language <code>` switches the language as Settings does and `--shots <folder>` saves a picture of every page (what
  the checks of this pass used).

## Server defaults

- **Chat commands: the host only.** New installs start with `network.json` `chatCommands: "host"`: only the game on the server's PC can
  use commands such as `/item`, `/level` or `/god`. The player commands (`/leave`, `/players`, `/redeem`, `/stall`, `/friends`, `/addfriend` and `/events`)
  work for everybody, whatever the value. An existing `network.json` keeps its value.
- **Boss rooms lock.** New installs start with `dungeons.json` `lockBossRooms: true`, as in the original game: the doors close behind the
  players until the room is clear. They open again if nobody alive is left inside, so a party is never locked out. An existing
  `dungeons.json` keeps its value.
- **One unused map less.** The blank map `new_dungeon.json` is no longer shipped; the map editor's *New* still starts one.

## Setup tool

- **The item catalog is no longer part of the project.** The server writes it (`server\catalog\`) from the game's `configBinary` each
  time it starts; `SteambirdsGameFiles.exe` reports it at the end of the export. The tool also copies the game's `version.bytes`, so the
  catalog and the server log name the game build.

## Experimental planes need the plugin

- While Big Bird or Angler is in use on a server (in `startingUnlocks`, or unlocked or owned by any account), a game without Steambirds
  Quieter **1.43.0** or newer is turned away when it joins, with a message that says why: such a game breaks when another player flies
  one of them. The launcher's PLAY installs the current plugin.

## Launcher: notes of a version in progress

- A build of a version that is not released yet lists its own changes on the welcome page and in the full update log, marked
  *in progress*. Every other build still hides them.

## Build scripts

- `Push to GitHub.ps1` builds the testing copy first (`Build launcher.ps1 -ForPush`, which leaves out its pauses and the
  *open the launcher* question). A failed build stops it before anything is committed or pushed.
