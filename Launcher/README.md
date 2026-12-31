# Steambirds Alliance Revive — Launcher

Last reviewed: 20/12/2026.

The launcher gets the game ready, plays and hosts (**PLAY**) and makes content (**CREATE**).

**Using it:** [First start](#first-start-the-setup-window) · [Welcome page](#the-welcome-page) · [Client tab](#play-client-tab) ·
[Server tab](#play-server-tab) · [Playing with others](#play-playing-with-other-people) · [CREATE](#create) ·
[Settings](#settings) · [Files and command line](#files-command-line-and-controller)
**Changing it:** [Development](#development)

## Using the launcher

### First start: the setup window

It shows before the main window when `Steambirds.exe` is missing or the game's files were never prepared (and opens from the Client
tab while the game is missing). Three steps, one main button each:

1. **Download the game:** copies the command, opens the Steam console and follows the download (*I already have the game* picks a
   folder).
2. **Set up:** runs `SteambirdsGameFiles.exe --prepare`, which also installs BepInEx and the plugin, with a progress bar and the
   tool's output under *Show details*. The game opens and closes by itself.
3. **Play the game.**

The language is picked at its top right and *Set up later* leaves it for the next start. The build it needs is **not the latest
version of the game** (that one has its content removed): only the build of the Steam console command works, and a copy of another
build is used only after a warning. *(reviewed 21/12/2026)*

### The welcome page

The launcher opens on a welcome page **with nothing loaded**. It says whether the launcher is current, can install a newer GitHub
release and shows the notes of the latest one (with a newer patch above them when there is one). An update brings the release's
maps, rooms, enemy AI and loot tables and keeps settings and your own files; copies of what it replaced go to `server\_backup`.
Discord and Ko-fi sit under the two cards.

- **PLAY** (card or header button) builds the **Client** and **Server** tabs.
- **CREATE** builds the editors: Map editor, Room editor, Enemy AI, Formation and the *Units* page of Settings.
- A header button gives its place to its tabs and comes back only when the launcher is opened again. **Settings** (right end) is
  always there; *Settings → General → Open PLAY when the launcher starts* opens PLAY by itself.
- The header also shows the state of the server and of the game.
- The launcher opens in **English**; other languages in *Settings → General → Launcher language* (`lang\README.md`).
- Features the project does not have yet are **grayed out**, with a *(coming soon)* tag that says why.

### PLAY: Client tab

Four sub-tabs and a **Play bar** that stays in view: who it joins, *Playing as <name>*, *Start the server of this PC with the game*
and **PLAY**. *(reviewed 30/12/2026)*

| Sub-tab | What it holds |
|---|---|
| *Servers and game* | all that is needed to start: the server list on the left; the **Pilot**, **Game** and **Quieter plugin** cards on the right |
| *GIFs* | the GIFs this PC's game saved |
| *Quieter* | the options of the Quieter plugin |
| *Console* | `BepInEx\LogOutput.log` and the Unity `Player.log` while the game runs |

#### Servers

- The first row is **this PC**, then the **community server**, the servers found on the local network and on VPNs, and typed IPs. The
  dot before each name: green answers; yellow answers but is full or runs another game build; gray is offline (this PC: green
  running, yellow starting or stopping, gray stopped). The tooltip has the address and the full state.
- **Search** (*Search again*, or every minute with *Search by itself*) sends a UDP packet to port 6444 on every network of the PC:
  broadcast, the PCs of the ARP table and, on small home networks, every address (Radmin VPN and Hamachi are reached by broadcast
  and ARP). It also asks the typed and community servers over HTTP (`/revive/info`), so a server on the internet shows online even
  when its UDP search port is not forwarded.
- **Community server** (`LauncherInfo.FeaturedServers`, `186.208.148.5:6443`): in every launcher. *Remove from list* hides it on that
  PC (`launcher.json` `hiddenFeaturedServers`); *Connect by IP* brings it back.
- **Connect by IP:** the server PC's IP (plus `:port` when the login is not 6443). The launcher checks `/revive/info` and saves it.
- A click chooses a server, a double click opens the game.

#### Game and pilot

- **Game** card: the build of `Steambirds.exe` (green when it is 201219.1413), whether Steam is open (closed: the game asks for a
  username and password), the game folder and language (changed in Settings).
- **Download the game with Steam** (only while the game is missing or is the wrong build): copies
  `download_depot 386010 386011 58813776496064724`, opens the Steam console and follows the download. When it is done,
  `steamapps\content\app_386010\depot_386011` becomes the game folder and gets `steam_appid.txt` (386010), so the game logs in with
  Steam outside the library. The Steam account needs the game in its library. The depot has no BepInEx: without it the game runs
  without the plugin.
- **Pilot:** the name other players see; empty = the Steam account's name (from Steam's `loginusers.vdf`). With Steam open the
  **account** is the Steam account, so changing the name keeps the pilot and planes. With Steam closed the game asks for a username
  and password (Quieter plugin) and that username is the account (`user_<name>`); the box is not used.

#### Quieter plugin

The small mod that runs inside your own game: client bug fixes, the place's music, the radar and the island mission, quieter logs,
no telemetry, and the username and password screen when Steam is closed.

- The card shows its state (*Installed · version*, *Update available*, *Not installed*, *BepInEx missing*) with *Install plugin* /
  *Update plugin*, and *Configure* opens the *Quieter* sub-tab.
- **PLAY installs or updates it by itself** when the game has no plugin (and has BepInEx) or an older one; the console says so. The
  same or a newer build (copied by `Build plugin.ps1`) is kept, and the button reads *Use the launcher's*. If the copy fails (no
  permission), PLAY asks whether to open the game with what it has.
- Without the plugin the game works through Steam, with the client's bugs and noisy logs; without Steam the login screen does not
  open. PLAY asks for confirmation when it is still missing.
- The **Quieter** sub-tab has one switch per key of `BepInEx\config\local.steambirds.quieter.cfg`, in cards: *Sound and look of the
  world*, *Gameplay fixes*, *Login and reports*, *Capture* (the game's GIF recorder), *Storage window* (right-click moves an item;
  the scrap key recycles junk in the storage instead of the plane cargo) and *More fixes*. A change applies the next time the game
  opens; the switches stay off while it is open, because the plugin writes the file again when it closes. *Restore defaults* turns
  every option on; a key this launcher does not know is left as it is.

#### GIFs

The GIFs **this PC's game** saved on any server: one when your plane is destroyed and one when you press the *Capture GIF* key.
Newest first, with when, type, where, plane, level and server; the GIF plays beside the list. *Show* filters deaths and clips; *Open
the folder* (`%USERPROFILE%\AppData\LocalLow\SpryFox\Steambirds Alliance`), *Open the GIF*, *Save as...*, *Show in folder* and
*Delete* (to the Recycle Bin, several at once) act on the picked ones. The list refreshes by itself. It needs the plugin with *Record
GIFs of the game* on (`docs/admin-tools.md`, *Death clips*).

#### What PLAY does

- **This PC:** `OZY_URL=http://localhost:<port>/ozy` with `-connecttolocal`; with *Start the server of this PC with the game* checked,
  the server starts first.
- **Another PC:** `OZY_URL=http://<ip>:<port>/ozy` without `-connecttolocal`, so the login answers with that server's Nexus. The
  checkbox is then grayed out.
- A pilot name goes in the path (`/n/<name as hex>/ozy`), only for servers that accept it.

### PLAY: Server tab

Hosts the server of this PC, for this PC and for others. The header has **Start / Stop / Restart**, the state, the server name and
whether other PCs may join (hover it for the ports). A side navigation groups the pages: *(reviewed 30/12/2026)*

| Group | Pages |
|---|---|
| *Monitor* | Console, Chat (the player chat by map), Abuse reports (what players report from the friend list, read only), Deaths |
| *Game rules* | Progression, Enemies and difficulty, Quests |
| *Loot and economy* | Items and loot, Store, Crafting, Redeem codes (make and edit the host's codes and see their uses) |
| *Players* | Accounts, New account defaults, Social |
| *World* | Maps and dungeons, Open world |
| *Connection* | Network and multiplayer |

#### Console and Deaths

- **Console:** the server output and the list of every server command (filtered as you type, with each argument explained). *Run for*
  picks this PC's game, all players or one player; the command runs as that player, as if typed in the game chat, and ignores
  `chatCommands` (needs the server running). Enter sends; the arrows repeat earlier commands. *Write report now* writes
  `server-report.txt`.
- **Deaths > Death clips:** the GIF of every player's death (the server's `death-clips` folder and the host's own game), with a player
  filter.
- **Deaths > Discord:** posts every death to a Discord channel, with the GIF when there is one. It walks through getting the webhook
  address (kept hidden), sends a test, previews the sentence and can add the items lost. Saved in `discord.json`
  (`docs/discord-deaths.md`).

#### Settings pages

*Progression* (`progression.json`), *Enemies and difficulty* (`enemies.json` and `items.json` `dungeonDifficulty`), *Quests*
(`quests.json`: the Pub's hunts and collects by region, world-boss quests, event bounties and the daily reward), *Items and loot*
(`items.json`, with *Edit loot tables*) and the settings of the other pages are built from the server's `.json` files:

- one **tile** per setting, in titled groups (*Experience*, *Loot drops*, *Ports*...), with a filter box; a key a newer server adds
  falls in the group *Other*;
- a number that can mean "the game's value" says so beside its box (*= the game's value: 5*);
- a tile hides while another setting makes it moot (the wear and upgrade options follow `permadeath`, the squad settings follow
  `squadMode` and `squadGrouping`);
- **Reset to defaults** lists what differs from the project's own file, asks, puts those keys back (comments stay) and keeps a copy
  in `server\_backup`. *Store*, *Redeem codes* and *Maps and dungeons* replace the whole file instead. *(reviewed 23/12/2026)*

The server reads most changes again by itself, while running.

#### Accounts and new accounts

- **Accounts:** one per player (name, Steam ID, last played, rank, planes, portrait, kills...), with the planes of the selected one.
  *Edit account...* (money, portrait, planes, unlocks), *Reroll portrait* (a new set of pieces by the game's rules), *Remove account*
  and *Import account...* work only while the launcher's server is stopped; with it running, give money with `/currency gold 5000`.
- **Export account...** writes a `.sbaccount` file (a zip with `transfer.json`, `account.json`, `inventory.json`, `acceptances.json` and `store.json`;
  never friends, flocks or a password hash). **Import account...** shows whose it is, refuses an account id the server already has
  under another key and asks before replacing the same key (the old files go to `server\_backup`).
- **New account defaults:** pilot rank, unlocked plane classes, starting money (a field per currency), ingredients and storage items,
  with one Save. The unfinished Big Bird and Angler are marked *(pre-release)* and left out of *All*; while one is in use, only games
  with plugin 1.43.0 or newer can join. *(reviewed 21/12/2026)*

#### Social

*Flocks* lists the flocks and members of `flocks.json` (read only: players manage them in the Flock Hall). *Settings* edits
`social.json`: friends, flocks, trading and sale stalls, teleport and *Join Server*, *Squads* (power levels, grouping only or off;
who is grouped; the leader) and *Squad power levels* (damage, armor, tier cap and lowering, with their distances). More:
`docs\social.md`.

#### Store and crafting

- **Store** (`stores.json`): *General* (purchases on or off, gold and iron or free, a discount on every price, pre-release products),
  *Currency packages* (the free "Buy currency" window), *Sales* (the Sales shelf off, drawn daily or set by the host with dates, with
  a preview), *Prices and products* (the game's 294 products: price, host's discount, stock, limit per account, filters and bulk
  changes) and *Shelves* (which stores are open and what each section sells). The game draws the price itself, so **prices can only
  go down**: the discount is the dial.
- **Crafting** (`crafting.json`): the Workshop's 398 recipes. A tick turns one on or off and *Change what it makes...* sets its
  output; the costs are the game's own, read only (`docs\crafting.md`).

Both keep the comments of their files.

#### Maps and dungeons

`dungeons.json`, in six tabs. *(reviewed 22/12/2026)*

| Tab | What it does |
|---|---|
| *Maps* | the Nexus and tutorial maps (`nexusMap`, `tutorialMap`; originals `nexus`, `tutorial_walker`) and the table of dungeons: map file, on / off, carrier in the Nexus, health multiplier, opening date, *Repeats every* and *Open for* (minutes; empty = always open), *Freeze at* (empty = the number of the *Enemies* card). A **procedural** dungeon has a switch, its rooms folder, a *Seed* and *Reroll* (preview, then *Use this seed*) |
| *Procedural* | the host's `_dungeonhost.json`: route, side rooms, corridors and loops, gates, unit AI, a full preview and *Play test this layout* |
| *Dungeon settings* | four cards: *Entering a dungeon* (how players enter, carriers in the Nexus, quest arrow), *During a run* (exit time, boss-room locks, chain carrier, modifiers), *Enemies* (fire rate and bullet limits, freeze distance, target choice) and *What players see* (enemy arrows by room, fog of war) |
| *Joining* | closes every dungeon; pilots per run, join window and how far over them a friend may come (-1 = always), for all or per dungeon; the carriers an item opens (`docs\dungeon-server.md`) |
| *Difficulty* | scales enemies to the pilots near them, for all dungeons or one, with a preview for 1, 2 and 4 pilots |
| *Open world carriers* | `world.json` `carriers` and `carrierDrops`: on a timer, dropped by enemies or both, chances, tier range, tutorial boost, and which dungeons drop from which biomes |

- Save and Undo are above *Maps* and *Dungeon settings*; *Joining*, *Difficulty*, *Procedural* and *Open world carriers* save on their
  own.
- The *Map preview* shows the selected map (wheel zooms, drag moves). **Open in the editor** loads it in the Map editor; to make
  another Nexus or tutorial, open it there, *Save as* and pick the new file here.
- *Procedural settings...* goes to the *Procedural* tab; *Open in the Room editor* (once CREATE was opened) goes to the rooms.

#### Open world

The open world (`world.json`, `docs\open-world.md`), in three tabs. *(reviewed 30/12/2026)*

**Map** draws the world by zone with the players and dungeon carriers (hover for data).

- Right click spawns a boss of that biome (with its parts) or a carrier there; *Spawn dungeon* picks a random place. **Spawn event
  boss** calls one of `eventBossList`, like `/eventboss` (all need a player in the world).
- Checkboxes show the safe zone, spawn sites, reach, world edge and carrier ring.
- Beside it: *Legend*, *Enemies*, *World settings* and *Difficulty* (`world.json` `difficulty`, with its own Save).
- **Enemies** (`world.json` `enemies`): density, enemies per player, spawn / wake / view / despawn distances, respawn, health, safe zone
  radius, spawn pacing, *Only spawn finished units* (`readyOnly`), *Home leash* (`homeLeash`: how far a player can pull leashed
  enemies; 1 = the game's, 0 = off), *Freeze* (`freezeDistance`: an enemy family with no pilot that near stands still; 20 = the
  game's, 0 = never) and target choice (`aiTargetPriority`). Density 2 places twice the spawn sites and lets each player keep twice as
  many enemies alive. Distances are drawn as circles around the pointer. A biome with no spawn site shows red in the legend.
- **World settings:** on / off, name, maximum players, `friendJoinExtra` (-1 = always), chat reach (`chatDistance`, 0 = whole world),
  how the world is built, size, a slider per biome (1× = the game's share; a bigger one takes room from the others), seed, build in
  advance, wall density (1 = the game's), edge wall, Meowza's guards and the *Island timer*. *Reroll world* writes a new seed (with
  the server closed, the map shows a preview of it). Carriers and the spawn point are edited in the file.

**Enemies of each biome** (`world-enemies.json`): what the biome keeps (bosses, parts, units with a minimum) and each spawn group,
with pictures. The panel and the right-click menu set the AI, forms, amount, minimum and wait. *Duplicate with another formation*
gives a unit a second form: a spawn picks one at random, or keeps one of each when the minimum covers every form (the two trains are
`shield_convoy` and `shield_convoy_2`).

**Hints and events:** the `clientInfo` of `world.json`, with the editor of the map editor's *Hints* tab; each change is written at
once.

#### Network and multiplayer

**How other players join** (a card that folds, keeping a state pill and the best address with *Copy*):

- the **addresses to share**: one per network (local, Radmin VPN, Hamachi...) and your public IP when the router ports are open;
- **Router ports**: asks your router for the public IP (UPnP) and tries every port of the running server through it (✓, ✗ or ? per
  port). Nothing outside your network is asked and nothing in the router changes; a router that does not let this PC reach its own
  public IP leaves it *not confirmed*;
- **Allow in the Windows Firewall**: an inbound rule for `server\SteambirdsServer.exe` on every network (needs administrator).

Below it, the settings of `network.json`: server name, players of other PCs, server search, maximum players, the **Nexus** (how many,
ports, players per Nexus, **Nexus combat**: players shoot and use skills there and others see it), who can use chat commands
(`everyone`, `host`, `none`; default the host; player commands such as `/redeem` work for everybody), welcome message and the ports.
Ports, number of Nexus and "players of other PCs" change when the server restarts; the rest is read again by itself. An older
`network.json` gets the keys it lacks when this page is built or the server starts. *(reviewed 21/12/2026)*

### PLAY: Playing with other people

1. **The host** opens *Server → Network and multiplayer*, checks that other PCs are accepted, clicks *Allow in the Windows Firewall*
   (once) and starts the server. The addresses to share are on that page.
2. **The others** open the *Client* tab, where the server shows in the list (same network or VPN) or is added with *Connect by IP*;
   they choose it and click **PLAY**.
3. **Over the internet without a VPN**, the host's router must forward the login port (TCP 6443) and the game ports (UDP 1111 to 1115,
   plus 1121 on for extra Nexus; the page lists them), and players type the host's public IP. If a player sent to another server of
   the host does not arrive within 20 s, the console shows `WARNING: ... did not arrive` with the UDP port to check.
   *(reviewed 21/12/2026)*

Every player has an account on the host's PC. Players see each other in the Nexus, open world and dungeons (planes, shots, chat,
skills; one instance per dungeon type, each with their own XP and loot); the tutorial is private. The chat says who joins and leaves,
`/players` lists who is online, and friends, flocks and *Join Server* are in `docs\social.md`.

### PLAY: Discord Rich Presence

*Settings → General → Discord Rich Presence* (on by default; Discord open on the same PC) shows on your profile what you are doing,
updated every 15 seconds when something changed. It uses Discord's local pipe (`Core\DiscordIpc.cs`), no SDK or DLL.

- **Playing:** plane class and level, pilot rank, where you are (Rebel City, Training Grounds, open world or dungeon) and "N of M"
  players (from the server's `/revive/info`).
- **Hosting:** the server name, pilots online and pilots in dungeons.
- **Never shown:** IP, ports, account, Steam name or ID, or player name. A button opens the community Discord.

### PLAY: Help

F1 on the Client or Server tab (or **Help (F1)**) opens the help of the page on screen: a tutorial first (play on a server; host your
first), a topic per page and *Problems and answers*, with numbered pictures, diagrams and **Show me** buttons. The **?** of a setting
opens a note with chips (default, changed, when it takes effect, plugin version needed), a short text and links. *(reviewed 25/12/2026)*

## CREATE

### Map editor

Creates, opens, edits and saves the server's map files (`server\maps\*.json`: dungeons, Nexus, tutorial), drawn with the game's
pieces: floor and walls, entrance and exit, checkpoints, gates, rooms with enemies and waves, unit types, objects and the map's
script. **Play test** (`F5`) opens the game straight on the map, and *Help* (F1) explains every tool. See `Editor\README.md`.

### Room editor

The rooms of the procedural dungeons (`docs/procedural-dungeons.md`); a drop-down picks the dungeon (a folder of
`server\procedural_dungeons`).

- **Rooms:** thumbnails by type, with boxes to show floor, walls, enemies and gates. *+ New room* frames, *New room...* and *Copy from
  a map...* make rooms; *Edit...* opens one in the Map editor (room mode). The selected room has a header with what it holds, whether
  it is in the draw, *Edit...*, *Duplicate* and *Delete* (with *Undo* / *Redo*).
- **Dungeon** (the creator's `_dungeonassets.json`: *Look*, *Limits*, *Unit types*), **Check**, **Preview** and *+ New dungeon*.

### Enemy AI

Builds the enemies' AI (states, movement, when to shoot) and reusable behaviors, one `.json` each in `server\ai`, and simulates them
with the art and guns of any game unit. The server rereads the folder when a file changes. F1 opens the help, with a search box.
Format: `server\ai\README.md`; code: `docs\enemy-ai.md`; design: `docs\enemy-ai-ux-redesign.md`. Panel sizes, folded panels and
open sections are remembered.

- **Context bar:** the unit, the **AI picker** (the AIs made for it, then generic ones, other AIs, behavior files and a file from this
  computer), what runs on it, rename (F2, which follows every reference), *Unsaved*, problems and **Save**. Opened from the map
  editor or from the open world's enemies, picking an AI sets it on that unit type or enemy.
- **Unit data:** a strip below it lists what the game's data says about the unit (spawn protection, regeneration, immunities...).
- **Left** (Ctrl+B): **Units** in folders by origin (dungeons, biomes, generic, all game units), with a filter; and **Enemy types**, the
  types of `enemies.json` with their fields (the same ones as the map editor's Unit types; saving keeps the file's comments and
  other fields).
- **Middle:** **States**, as a list or a graph (Ctrl+G), with the sections Behavior, Movement, Weapons, Transitions, Summons, Markers
  and variables, Shield, Look and Name and events; and **Whole AI** (About, The unit, When it dies). A state has its own values, a
  behavior of this AI or a behavior file.
- **Right:** the **simulator**, running the server's code (`Shared\EnemyAi`): the unit's art, speed and guns against a player plane
  that follows your clicks, circles or stands still; health loss and "player gone" test the conditions. Shots and effects are drawn
  as the game draws them (from your own game files).
- **Bottom** (Ctrl+J): *Problems* (the server's checks), *Log* (state changes) and *Routes* (into and out of the selected state).
- **Menu:** New, Save all (lists the files first), Import / Export (an AI with its behaviors, never overwriting), Duplicate, Move to
  folder, Delete (to `server\_backup`), and the rest. Closing the launcher with unsaved AI files or formations lists them and asks.

To use an AI, write `"ai": "<id>"` in a unit type of `enemies.json` or a map. In the game chat, `/brains` lists what the server loaded
and `/enemy ai_chaser` (or `ai_bomber`, `ai_charger`, `ai_skirmisher`, `ai_sentry`, `ai_berserker`) tries the demo types.

### Formation

Who is born with a leader, where they sit and the links between them (`server\ai\formations`). Tabs: *Leader*, *Members*, *Links*,
*Points*, *States* (phases of the whole formation, list or graph) and *Summons*. The simulator runs the real AIs, with points edited by
mouse; problems are listed at the bottom; F1 explains everything. A piece can be born with the leader or be *summoned* later by the
leader's AI (`member:<id>`); *Repeat...* copies a piece around a clock face. The file name is the formation's name (F2 renames it).

### Settings > Units

Where each unit comes from and who made its AI. Two views with search, filters, sortable columns, multiple selection and a panel (or
right click) for the actions. Changes are saved at once, and the server reads the file again.

- **Units:** origin, the AI made for it, its **default AI** (gray when it follows the page's default, white when picked), author,
  finished, formation, guns, health, **Role** and **Crowd resistance** (less of each hit when many pilots are near: none, the game's
  ladder, a formula of `x` = pilots near, or *Not set*, with a chart and the distance that counts). Bosses, minibosses and boss parts
  have the game's ladder by default. It holds wherever the unit appears (`docs\enemies.md`, *Crowd resistance*).
- **AI files:** every AI, formation and behavior file, to mark finished or say how it was made, many at once (only `madeBy` and
  `ready` are written; the rest of the file, comments included, stays).

The data is `server\unit-origins.json`, which also gives the folders of every unit picker (*Options* sets the folders shown and
*Fill from maps and world lists*).

### The help of the editors

Each editor (Map, Room, Enemy AI, Formation, Settings > Units) has a help window (F1) with a tutorial first: numbered steps, animated
diagrams, numbered pictures, **Show me** buttons and **Load the example** (not saved). *Beside the editor* narrows it to a column, and
the first time an editor opens a line offers the tutorial. *(reviewed 26/12/2026)*

### Who made a file, and dropping files

- The first save of a new map, room, AI or formation asks author, how it was made, description, sources and (AIs and formations)
  whether it is finished (fields: `Server\ai\README.md`). The author and the way are remembered. An AI, behavior or formation is never
  saved without *How it was made*, files taken from others included.
- **Drag a `.json` onto the window:** a map or room opens in the Map editor (a room when the path is
  `procedural_dungeons/<dungeon>/<type>/`), a formation in Formation, an AI, behavior or package in Enemy AI. Save writes it into the
  server's folder. Anything else shows an error.

## Settings

| Sub-tab | What it holds |
|---|---|
| *General* | theme and language, start and game controller, updates, editors, community and Discord presence |
| *Game* | game folder and language |
| *This PC* | the report when the server stops and the server search port (game rules stay on the Server tab) |
| *Units* | [Settings > Units](#settings--units) (once CREATE was opened) |
| *Folders and files* | every folder and host settings file |

## Files, command line and controller

### What the launcher keeps in its folder

| Path | What it is |
|---|---|
| `launcher.json` | launcher settings (game folder, player name, chosen server, typed IPs, search port, theme, languages, window) |
| `lang\` | launcher languages |
| `editor-assets\` | pictures and names the map editor draws (optional: without them it draws shapes) |
| `logs\` | server, client and launcher logs and `server-report.txt` |
| `server\` | the server and its data: `maps`, `procedural_dungeons`, `ai`, `loot_tables`, `data`, `catalog` and the host settings (`*.json`) |
| `server\accounts\<key>\` | one account per player (`steam_<SteamID>`, or `user_<name>` without Steam): `account.json`, `inventory.json`, `acceptances.json`, `login.json`, `store.json`, `social.json` |
| `server\_backup\` | copies made before files are replaced or accounts changed or removed |
| `plugin\` | `QuieterPlugin.dll` (installed in the game) and `SteambirdsExport.dll` (in the game only while `SteambirdsGameFiles.exe` runs) |
| `SteambirdsGameFiles.exe` | takes the game's files from your copy (`GameFiles\README.md`) |
| `recomplauncher.json` | manifest of [RecompLauncher](https://recomplauncher.com) (`docs\recomplauncher.md`) |

In a release zip the settings, maps, rooms, AI files and loot tables are in `server\defaults\`, and each one is created in `server\`
when missing, so an update never replaces what you made or changed. A shipped map, room, AI or loot table you delete stays deleted;
to get it back, delete its line in `server\defaults-delivered.txt` too.

Before sharing the `dist` folder, delete `server\accounts`, `server\client-uploads`, `server\_backup`, `logs`, `launcher.json` and
`lang\*.missing.json`.

### Command line

```
SteambirdsLauncher.exe [--data <folder>] [--game <folder>] [--open-ai <id> [--unit <unit>]]
SteambirdsLauncher.exe --video-analyser [--data <folder>]
```

- **`--data <folder>`** (or `RECOMPLAUNCHER_DATA`; the option wins): one folder for everything written (`launcher.json`, `logs\`,
  `editor-assets\`, `server\` with accounts and content). The programs, `lang\`, `plugin\` and `server\defaults\` stay next to the
  launcher, which passes the folder on to the server and `SteambirdsGameFiles.exe`. Nothing is copied from an older install.
  RecompLauncher passes it (`docs\recomplauncher.md`).
- **`--game <folder>`**: the folder with `Steambirds.exe`, remembered in `launcher.json`.
- **`--open-ai <id>`** (with `--unit <unit>`): opens that AI in the Enemy AI tab, in the launcher already open if there is one.
  *(reviewed 29/12/2026)*
- **`--video-analyser`**: runs Steambirds Video Analyser instead (`docs\video-analyser.md`); `Steambirds Video Analyser.exe` starts it
  this way. *(reviewed 30/12/2026)*

### Game controller

*Settings > General > Game controller*, with an XInput pad (Xbox pads, Steam Deck, anything Steam Input maps): D-pad or left stick
moves, **A** presses, **B** goes back, **LB** / **RB** change tabs, **Start** opens PLAY and then presses Play, the right stick
scrolls. It only reads the pad while a launcher window is in front; typing text still needs a keyboard.
`RECOMPLAUNCHER_MODE=bigpicture` maximizes the window and keeps the hint strip; `RECOMPLAUNCHER_PAD=playstation` uses PlayStation
button names. `--controller-selftest` checks the logic.

## Development

### Building

In the project folder run **`scripts\Build launcher.ps1`** (right click → *Run with PowerShell*; the maintainer runs it from the
Release Tools). It *(reviewed 30/12/2026)*:

1. looks for duplicated `.cs` files (copies like `Name-1.cs`, or one file in two folders);
2. builds the server, both plugins, the launcher, `SteambirdsGameFiles.exe` and the Video Analyser starter; the server and launcher are
   self-contained (nobody needs .NET), ReadyToRun and not compressed (faster to start, about 100 MB bigger each; the first publish
   needs the internet for the ReadyToRun package);
3. assembles **`Launcher\dist`**, with the languages and the editor pictures (`Launcher\editor-assets`, not in git).

Then open `Launcher\dist\SteambirdsLauncher.exe`. The log is `Launcher\build\build.log`. Maps, rooms, AI files, loot tables and
settings: the build brings into `dist\server` what the project added, changed or removed, for the files you did not change there;
`scripts\Sync content.ps1` opens a window for the rest (`docs\adding-content-to-the-release.md`).

### Code

`Launcher\` is WinForms on .NET 8, with no designer files.

| Folder | What is in it |
|---|---|
| `Core\` | what is not a screen: processes, logs and report, `.json` files with comments, accounts, server search, Steam and the depot download, firewall, languages (`Lang`). `Core\GameData\` reads the game's configBinary; `PerfLog.cs` times `--startup-selftest` |
| `Controller\` | pad input, focus movement, hint strip and self-test |
| `Editor\` | the map editor ([its README](Editor/README.md)) |
| `EnemyAi\` | the Enemy AI tab (`AiTab*`, `AiBrainEditor*`, `AiSimView*`, `AiFields.*`, `AiHelp.*`) and the Formation tab (`Formation*`). The AI core is `..\Shared\EnemyAi`, shared with the server; its messages go through `..\Shared\Text\Msg.cs`. Unit pickers cache the files they read until one changes (`UnitLists.Forget`, in `UnitTreeBox.cs`) |
| `UI\` | the screens, one file (plus partials) per page: `MainForm`, `ClientTab`, `ServerTab`, `SettingsTab`, the `...Page.cs` pages, `Setup\`, `Store\`, `Crafting\`, `Help\`. `Theme.cs` (palettes) and `LauncherContext.cs` (state shared by the tabs) |
| `UI\Controls\` | the controls the launcher draws itself, following both themes. New screens use them and `Ui.*` instead of plain WinForms |

- **Text:** every text on screen goes through `L.T("...")` / `L.F("... {0}", value)` and has its entry in `lang\pt-BR.json` and
  `_template.json`.
- **Controls to know:** `LazyPage` (a page built when first shown; its timers act only while `Visible`), `NumberBox` (replaces
  `NumericUpDown`), `TextMeasure` (cached; use it in layouts instead of `MeasureText`).
- **Help:** topics are `HelpTopic`s written with the marks described in `UI\Help\HelpTopic.cs`; `HelpIds` marks what can be
  photographed and pointed at; `UI\SettingLabels.*.cs` holds the setting texts and `UI\SettingBadges.cs` the chips. A diagram leaves
  out a circle of radius under 1 on its 720-wide sheet (GDI+ fails with "Out of memory").

### Look and feel

Colors of the project branding (`Branding\README.md`): plate black, steam yellow (main action, selected tab, "on") and ember, in a
dark and a light (parchment) theme. Only the project's own emblem is used: no icon, picture or font of the game. Tabs and pages have
icons from Windows' Segoe MDL2 Assets; long explanations are behind a **?**; the minimum window is 1000 × 660 and the header adapts
to a narrow one; `Ctrl+Tab` goes through the main tabs.

### Self-tests

`--startup-selftest` (with `--idle <seconds>`, `--tab <key>`, `--language <code>`, `--shots <folder>`) starts out of sight, builds PLAY
and CREATE, writes the times to `logs\startup-timing.txt` and closes. `--quieter-config-selftest`, `--controller-selftest`,
`--notes-selftest` and `--self-update-selftest` check one part each.

### Discord application ID

Set up once by the maintainer: create an application at <https://discord.com/developers/applications>, put its *Application ID* in
`LauncherInfo.DiscordApplicationId` (or `launcher.json` `"discordApplicationId"`) and upload `Branding\icon.png` as the Rich Presence
asset `logo`. Without an ID the feature does nothing.
