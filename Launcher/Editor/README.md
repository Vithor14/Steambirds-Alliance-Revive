# Map editor (`Launcher\Editor`)

Last reviewed: 20/12/2026.

The **Map editor** tab of the launcher creates, opens, edits and saves the map files the server uses (`server\maps\*.json`, format in
`docs\map-format.md`). It draws them with the game's pieces, so what you see is what the server will build.

**Contents:** [Using it](#using-it) · [Room mode](#room-mode) · [Saving](#saving) · [Pictures and pickers](#pictures-and-pickers) ·
[Enemy AI](#the-enemy-ai-of-a-unit-type) · [Code](#code)

## Using it

**Help** (menu, or `F1`) has a topic for every menu, tool, option and tab, and what each does in the game (`MapEditorHelp.cs`,
`MapEditorHelp.Tabs.cs`; the window is in `UI\Help\`, shared with the Room editor, Enemy AI, Formation and Settings > Units). The
first topic is a tutorial with **Load the example** (`MapExample.cs`, a finished dungeon that is not saved) and **Show me** buttons
(`MapEditorTab.Help.cs`). The box at the top searches every topic: each word has to appear, and F3 / Shift+F3 move through matches.

### Opening and saving files

- **File → New map...** starts from a dungeon of the game (a copy; the original file is not touched) or from an **empty dungeon**.
  **Open...** loads any `.json` map and **Open a map of the server** lists `server\maps`. The Server tab (*Maps and dungeons*) has
  **Open in the editor** buttons for the Nexus, the tutorial and the selected dungeon, and dragging a map onto the launcher window
  opens it too.
- **Save** / **Save as...** write the file; the file name becomes the map id (lowercase letters, digits and `_`). A file that was not
  in `server\maps` stays unsaved until **Save** writes it there (if that id is taken, Save asks for a name). `Ctrl+N`, `Ctrl+O`,
  `Ctrl+S`.

### The window

- **Left: the tools**, in groups with their own color (`ToolIcons.cs`): Select / move and Measure; *Terrain* (Floor, Walls,
  Invisible walls, Door in room mode); *Start and end* (Entrance, Exit, Checkpoint); *Gates* (Destroyable box, Shielded box, Gate,
  Shielded gate); *Enemies and objects* (Enemy, Storage carrier, the *Auto rooms* button); *Markers* (Point, Group point, Area, Line,
  Route, Sign). A tool that needs something the map does not have yet is greyed out and its tip says what (Walls need floor, Gate a
  unit type, Enemy a unit type and a room).
- **Over the map** (`MapEditorTab.Tools.cs`): the chosen tool, how to use it and only the options it uses (enemy type and room, gate
  type, wall, group name, rectangle or tile, snap step...). In room mode also *Back to the Room editor*.
- **Middle: the map.** Left button uses the tool; middle button (or right with Select, or `Space`+drag) moves the view; the wheel
  zooms; `F` fits the map. `Delete` removes, `Q` / `E` rotate (`Shift` = 45°), arrows nudge, `Ctrl+D` duplicates, `Ctrl+Z` /
  `Ctrl+Y` undo and redo, `Esc` goes back to Select. Enemies, decoration, points and the entrance turn by their `rot`; floor pieces
  of `floor.pieces` are drawn with their rotation, counter-clockwise relative to the tile.
- **Right: the pages**, one per kind of data (below).

### The pages on the right

*(reviewed 30/12/2026)*

| Page | What it holds |
|---|---|
| *Map* | name, *Appearance* (terrain, music and sky, floor pieces), entrance, exit, floor, dungeon, next dungeon, notes (`docs/map-format.md`), in sections that open and close, each with a summary |
| *Rooms* | rooms, their enemies and waves (greyed out until the map has an area) |
| *Units* | unit types: combat, AI, death and summons |
| *Gates* | the gates |
| *Objects* | everything else placed: points, groups of points, areas, lines, routes, signs, checkpoints, invisible walls, decoration, floor pieces, buildings |
| *Script* | how the map plays: rules, the units that appear, the map's variables, stages and speakers and the `/step` jumps (`docs/map-script.md`) |
| *Hints* | what the game's client is told about the map ([below](#hints)) |
| *Selection* | only while enemies are selected ([below](#selected-enemies)) |

- The titles count what the map has. *Objects* and *Script* choose what they show with a row of icon buttons, each with its count
  (`CategoryBar.cs`; an empty kind is dimmed, and the row wraps in a narrow panel).
- Selecting an object on the map opens the first page that has its fields (an enemy: Selection; a gate: Gates; a point, area, line,
  route, checkpoint, sign or decoration: Objects; the entrance: Map).
- Hover a field or its name for a tip about what it changes. Fields a choice does not read are hidden or greyed (*Settings > General
  > Editors*).
- **Lists** (`CollectionPanel.cs`, rows drawn by `MapRows.cs`): an empty list says what to do. Under each one: Add, Duplicate,
  Delete, **Move up**, **Move down**, **Sort by name**, and a bar (`ListGrip.cs`) to drag it taller (double click: default height;
  kept per list in `<data>\map-editor-lists.json`). Moving and sorting rewrite the order in the file, are one undo step and keep the
  selection. Sort by name is natural and case-insensitive and is hidden where order means something (script rules and spawns, rooms,
  waves, checkpoints). A move stays inside its group (a room's own enemies, a group of waves).
- **Variables** are the map's `values`: named numbers the server reads (the tier, `maxEnemies`, the drill of The Dig), with a note
  under each one it knows (`VariableHelp.cs`).

### Selected enemies

The *Selection* page (`SelectionPage.cs`, in the color of the enemy tools, with the count when more than one) opens by itself with the
Select tool and gives the previous page back when the selection ends. Each selected enemy has its unit type (*Edit type* goes to
*Units*), room, exact position and heading (15° turns), arrows with a step, what it waits for before it appears and a delay after it,
its bullet limit (inherited, none or its own) and a second unit on the same spot. A button selects every unit of the type. A change
applies to every selected unit, and a field where they differ says so.

### Grids, guides and snapping

In the bar over the top right corner of the map, its panel and *View > Grids and guides* (`ViewAids.cs`). Nothing of it goes into the
map file.

- **Grid:** lines at tiles (12 u), half tiles (6 u), wall cells (3 u) and the snap step, over the whole view, only the floor or only
  the open floor (it stops at the walls); solid, dashed or dots; six colors, a strength, an optional heavier line every few tiles and
  tile numbers. Layers too close to tell apart are left out until you zoom in; the wall and gate tools show the wall cells by
  themselves.
- **Rulers and guides:** rulers on the top and left (`R`); drag out of one for a guide line (`H` shows or hides them), drag it with
  Select to move it, right-click it or drag it back to remove it, *Lock them* to protect them. Kept per map and room in
  `<data>\map-editor-guides.json`. Also a wall outline, a striped margin of 1.5 to 6 u beside the walls, the floor's center lines and
  a crosshair (`X`).
- **Snapping:** step of 0.25 to 12 u (or off), optionally to the middle of cells, catching on guides, on the u or v of other objects
  (a dashed line shows which) and on wall edges. While dragging, `Shift` keeps one axis and `Ctrl` does not snap.
- **Measure** (`M`): drag to read a distance in u and tiles, with its u and v parts.
- Four presets (Default, Wall work, Precise placement, Clean view). Settings are kept in `<data>\map-editor-view.json`.

### Looks and tracing

- **Appearance** (Map page; `AppearanceBox.cs`): the terrain (`territory`, the game's tile kind) decides palette, walls, light, fog
  and ground, so it is one card (`TerrainCard.cs`; walls and palette are view-only). **Change terrain...** opens a searchable table
  (`TerrainPickerForm.cs`, `TerrainTable.cs`: colors, number, name, floor, walls, where it is used) and applies the choice as one
  undo step: `territory`, the client terrain when the terrain belongs to one place, no `wallSets`, no `worldTile`, and the ground's
  pieces and game frequencies. **Music and sky** is the client terrain.
- **Floor pieces** (`FloorPieceList.cs`): one line per piece with a bar for how often it comes up and its share. Drag the bar (or
  wheel or arrows), click the picture to switch it off, or use *Add or remove pieces...* and *Game frequencies*. The file gets
  `floor.drawingPieces` and `floor.pieceWeights` (`Shared\Maps\FloorPieces.cs`, the same pick on the server).
- **View → Floor and wall look** (`MapLook.cs`): fog tint, wall contrast and shadow, outline and light edge, optionally on gates too.
  The editor's view only; the Room editor's list uses the same settings.
- **View → Game pictures** switches between the game's pictures and plain shapes.
- **View → Tracing image** (`TracingImage.cs`): a picture drawn under the walls to trace over, such as the outline Release Tools reads
  from a dungeon's radar (its scale comes with it, from the `.json` saved beside it). *Move* drags it (`Ctrl`: free) or nudges it
  with the arrows (3 u; `Shift`: a tile) until `Esc`; *Its width in the map* scales it; *Paint its floor and walls into the map* turns
  an outline into floor tiles and wall cells (what the map has stays, one undo step). Kept per map file in
  `<data>\map-editor-tracing.json`.

### Walls, gates and special objects

- **Invisible walls:** the Terrain tool drags a solid collision rectangle aligned to 3 u sub-cells; move, resize, name it in *Objects
  > Invisible walls*. It also works on maps with no floor, such as the Nexus.
- **Destroyable box** and **Shielded box** (also in room mode): a click puts one box of a destroyable wall of the dungeon (a gate of
  one sub-cell), the right button takes it away. *Wall* picks the variant, found by the terrain (`Shared\Maps\DungeonWalls.cs`). A
  shielded box has `shielded: true`: no damage, the enemy shield.
- **Shielded gate:** drag along a row or column (or click one tile) for a gate of invulnerable boxes with the enemy shield (the pink
  boxes before Meowza), opened by the gate's *Opens when*. The unit type is made by itself (`shielded_box`, game unit
  `meowzadungeondestroyablewall`) or the map's own type with that unit is used.
- **Storage carrier:** where the players dock to open their storage (the room before a boss in the original game): a `buildings` entry
  with prefab 21, drawn at its real size, with *Leaves after (s)* and *Leaves when* in *Objects > Buildings*. Which prefab a dungeon
  accepts is in `Shared\Maps\DungeonBuildings.cs`.

### Conditions, checkpoints and empty fields

- **Conditions** (gate *Opens when*, *Exit opens when*, room *Wakes up*, group *Appears when*) are drop-downs
  (`ConditionEditor.cs`): a kind (a room is cleared, a unit type dies, a quest is done) and what it points to. A field that takes
  several has a button to add more (all must be true; joined with `+` in the file).
- **Checkpoints** work once a plane passes a line: a height (`activeAtV`, the default) or a column (`activeAtU`, which the server uses
  instead when present). Selecting one draws its line; *Works when the plane passes* switches between the two.
- **Empty choices** show in muted text what empty means.
- A field that does not apply is greyed out. *Next dungeon* (next map, carrier point, the condition that opens it) is read by the
  server (`docs/dungeon-server.md`, *The chain carrier*).

### Hints

The *Hints* page (`ClientInfoPage.cs`) edits the `clientInfo` section of the file (`docs/map-format.md`, *Hints and events*). The top
shows the server's checks. *Flags and keys*: whether the game's own hints stay, teleport locks, the "any key" screen, the starting
plane. *Events*: **Add** offers templates (a hint, speech bubble, conversation or fireworks at a spot; a chat message on joining; a
tip at the first pickup) or a blank one; the selected event is edited with drop-downs from the client's own lists (the trigger, once
or every N seconds, *Only if all of these are true*, *Then it does*). A spot is a point of the map (*New point* makes one at the
entrance) or u and v. *Advanced* holds the section as JSON, checked before it is applied (for an "any of" condition). *Check map...*
lists the same problems (`ClientInfoValidator.cs`). The same editor is in Server > Open world (`UI\WorldClientInfoPage.cs`).

### Play test and the tools menu

- **Play test** (top right, `F5` or **Tools → Play test**; `MapTestRunner.cs`) saves the map, starts
  `SteambirdsServer.exe --test-map "<file>"` and opens the game on it. That server has only this map (no Nexus, tutorial, open world
  or server search; `dungeons.json` and `network.json` ignored), on this PC only and on its own ports (HTTP 6543, Nexus 1511, dungeon
  1513: `Shared\Network\MapTestPorts.cs`, `Server\Dungeons\MapTest.cs`), so the normal server can stay on.
  - The test pilot is a new walker in `server\maptest\accounts` with tier 10 guns, god items and max plane upgrades (unless Test
    loadout says otherwise), EULA and privacy policy already accepted. A death or `/leave` brings it back into the map.
  - Needs Steam open and the Client tab's game folder; the game can only be open once. After changing the map, save and type
    `/restart` in the game's chat.
  - The test server closes with the game (or **Tools → Stop the test server**); its output is in the Server tab console marked
    `[map test]` and in `logs\maptest-*.log`. A draft map is not tested.
- **Tools → Test loadout...** (`MapTestLoadoutForm.cs`) picks the plane, the item of each slot (main gun, alternate main gun,
  secondary, engine, armor; `LoadoutItemPicker.cs` searches by name, id, type, element or tier, with pills and sortable columns, and
  **Strongest** / **Use default**), a level for each plane upgrade, god items, God mode (no health loss) and a speed multiplier
  (1–5x, only for Play test). Applies on the next game launch.
- **Tools → Export fields to the clipboard** / **Import fields from the clipboard...** (`MapFieldTransfer.cs`): copies the map's lists
  (types, encounters, gates, points, areas, routes, decor, buildings, `floor.pieces`, the script's spawns, rules, steps... — not the
  *Map* page) as JSON (`format: "steambirds-map-fields"`) into another map. Each list has a tick and **Add** (keeps what the map has;
  same name or identical entries are left out) or **Replace**. The import is one undo step with a report. Off in room mode.
- **Tools → Edit the file text...** shows the JSON as it will be saved.

## Room mode

The Map editor also edits one **room** of a procedural dungeon (`docs/procedural-dungeons.md`, *Room mode of the Map editor*). The
Room editor tab opens a room here (*Edit...*, *New room*, *Copy from a map*), and *File > Back to the Room editor* returns. The file
label shows `dungeon\type\id.json`.

- `RoomDocument.cs` turns the room file into a map-format document (the room's sections plus the terrain, territory, floor art and
  unit types of its dungeon, with the room's `typeOverrides` on top) and back (`ToText`: types become `typeOverrides`, the floor keeps
  its drawing and pieces, the room is moved so its lowest tile is 0, 0).
- What changes: the **Room** page (`RoomSettingsPage.cs`) replaces *Map*; *Rooms* is called *Encounters*; *Objects* drops lines,
  invisible walls, checkpoints and signs; *Script* drops variables and steps; *Hints* and the tools a room has no use for are hidden
  (Entrance, Checkpoint, Line, Sign, Shielded gate; Exit outside a boss room). The *Units* page locks the game unit, the host's fields
  and the list of types.
- The **Door** tool (`RoomDoors.cs`, `MapCanvas.Room.cs`) puts and removes door markers and shows what a click would do: a
  see-through door (orange when it would leave the room out of the draw) or a cross on the one that would go.
- *Save* runs the server's own parser first (`RoomFile.Parse`, also *Tools > Check room*). *Play test* opens the game in a start room
  of the dungeon with this room beside it and copies of it on its other doors (`Core\RoomPlayTest.cs`).

## Saving

Saving checks the map first (**Tools → Check map** shows the same list):

- **Errors** (the dungeon would not work): no floor or floor pieces, floor outside the game grid, no entrance, no exit point, nothing
  that ends the dungeon, rooms without name or area, groups or gates pointing to a unit type, room or area that does not exist, bad
  conditions (`cleared:`, `death:`, `quest:`), empty terrain.
- **Warnings** (it works, but look): entrance or exit off the floor, rooms without units, gates that never open, no checkpoints, a unit
  outside its room's area.

A map with errors is not saved as a normal map: **Save as draft anyway** writes `"draft": true` so you can keep working. Only the
editor reads that mark, so a draft may not work on the server. Before the first save of a session the old file is copied to
`server\_backup\maps-<date>`.

## Pictures and pickers

**Game pictures** come from `editor-assets\` next to the launcher (`ground\<id>.png`, `units\<name>.png`, `thumbs.json`,
`ground_assets.txt`, `effects\<name>.png`, `emotes\<id>.png`), drawn by `SteambirdsGameFiles.exe` from your own copy of the game;
`Build launcher.ps1` copies them to `dist\editor-assets`. Without the folder the editor still works with shapes and flat colors. They
are previews (mesh shape and vertex colors, not textures); a unit without a picture is drawn as a letter. Lists and drop-downs of
unit types, decoration, floor pieces and game units show them too.

- **Ground asset picker** (*Objects > Decoration* and *Floor pieces*, and *Map > Floor pieces*): a window with big pictures instead
  of a list of hundreds of names. A tree on the left (All, Open world, Bosses, Dungeons, Rebel City, Other, then each ground), a name
  filter and a kind filter (floor, walls, cliffs, decoration, props, other) on top; the groups come from the game's names
  (`<ground>_<kind>_NN`, `AssetCatalog.cs`). It opens on the current value's ground. In *Floor pieces* a click ticks and unticks, and
  the order is kept; the file holds ids.
- **Unit picker** (every field that picks a unit, the Formation tab, *Add enemy...* of the open world and the Enemy AI tab's list):
  the same picker over the folders Dungeons > each dungeon, World > each biome, Generic and All game units
  (`EnemyAi\UnitCatalog.cs`). Each entry shows the file name, the game's name for the unit when it has one and, for an enemy type, its
  AI; the filter searches all of that. Ctrl + wheel or + / - go from big pictures to a plain list. Fields that name a **unit type of
  the map** (room groups, gates, *Leaves*, *Summons*, chest rewards, *Enemy type*, *Gate type*) open it over the types
  (`MapTypeCatalog.cs`).
- **Effect picker** (`statefulEffects`: *Units > Death and summons > Visual effect*; *Visual effect from here on* and *Shield look*
  of an AI state; a formation's shield link): a tile per effect with its picture and name, grouped (shields and fields, detection
  zones, detection cones, enemy effects, Paladin swords, other). Click, type to filter or use the arrows; pointing shows how far it
  reaches. The empty tile is the field's "none". Without pictures (an export made before plugin 1.24.0) it works by name: run
  `SteambirdsGameFiles.exe` again.

## The enemy AI of a unit type

A unit type may name an AI with `"ai": "<id>"`, a file of `server\ai\brains` made in the launcher's **Enemy AI** tab (format:
`server\ai\README.md`). The AI is **not stored in the map**, so one serves many maps and can be shared. *Units → Enemy AI* has the
field (AIs made for the type's game unit first, then generic ones) and **Load unit in the AI editor**, which opens the Enemy AI tab
with this type in the simulator (its game unit, speed / turn / fire rate multipliers, aim lead, free aim and AI).

- How a unit moves, shoots and blows up belongs to the AI editor, so the old `behavior`, `aggroRadius`, `preferredDistance`,
  `contactRadius`, `shotRange`, `aimLead` and `guns` fields are not shown any more. Values already in a map are kept and still work
  when the type has no AI (a room group's `behavior` too).
- Boss `phases` and `barks.phase` are not read any more: a boss that changes with its health is an AI with a state per phase (the
  shipped bosses are in `Server/ai/brains/dungeons/<dungeon>/`).
- *Combat* holds what an AI file does not say: role; health and multipliers; shooting (first-shot delay, free aim, homing bullets,
  bullet limit, shot range, contact radius); *Attacks another unit* (`DamageBox.cs`: points or percent, `targetDamage` /
  `targetDamageShare`); and, closed until used, *Escort missions* and *Built-in behaviors (escort and patrol)*.
- The editor keeps `ai` through open, save, undo, redo and renames. A new type starts with *Use this unit's default AI*
  (`"ai": "unit_default"`): what Settings > Units shows for the unit (`Shared\Units\UnitAiChoice.cs`).
- *Check map* warns about an AI that is not in the `ai` folder (the server then uses the type's normal behavior).
- Code: `EnemyAiHook.cs` (`IEnemyAiEditor`, implemented by `EnemyAi\AiEditorBridge`), the AI page of `UnitTypesPage.cs`,
  `MapValidator.cs`.

## Code

*(reviewed 30/12/2026)*

| File | What it is |
|---|---|
| `MapEditorTab.cs` | the tab: pages, status bar, room mode, keys, closing |
| `MapEditorTab.Menu.cs`, `.Files.cs`, `.Actions.cs`, `.Events.cs` | menu bar; open, drop and save; play test, check, field export / import, text edit; reacting to canvas, session and game data changes |
| `MapEditorTab.Tools.cs`, `ToolIcons.cs`, `MapRows.cs` | tool groups, the bar over the map and tab counts; tool icons and colors; list rows |
| `MapDocument.cs` | the map as a JSON tree and its session: undo / redo snapshots, dirty flag, file |
| `SettledRefresh.cs` | work that follows the whole map (the form on screen, palette lists, Script summary, room check) runs once an edit is finished |
| `MapCanvas.cs`, `.Paint.cs`, `.Hover.cs`, `.Tip.cs`, `HoverTip.cs` | the view: tools, mouse and keyboard, drawing, status bar text and the Alt tooltip |
| `MapObjects.cs` | the things on the map that can be selected, moved and deleted (a class per kind) |
| `MapCanvas.Multi.cs` | several enemies selected at once (Shift / Ctrl + click, rectangle) |
| `FloorGrid.cs`, `MapCoords.cs` | floor drawing and units (tile 12 u, slot 6 u, sub-cell 3 u) |
| `MapValidator.cs`, `MapFactory.cs`, `MapTransforms.cs`, `MapRefactor.cs`, `Territories.cs` | checks, new maps, moving / centering, renaming with references, client terrains and territories |
| `EditorAssets.cs`, `.Shots.cs`, `.Warnings.cs` | the pictures and name lists of `editor-assets`, bullet and warning pictures |
| `WorldFloors.cs` | territory looks and color strips (`floor.wallSets`: `Shared\Maps\WallMix.cs`) |
| `AppearanceBox.cs`, `TerrainCard.cs`, `TerrainTable.cs`, `TerrainPickerForm.cs`, `TerrainCatalog.cs` | the Appearance block and the terrain picker |
| `FloorPieceList.cs`, `FloorPieceSettings.cs` | floor pieces list and `drawingPieces` / `pieceWeights` |
| `AssetPickerBox.cs`, `AssetPickerForm.cs`, `AssetBrowser.cs`, `AssetGrid.cs`, `AssetListBox.cs` | the asset pickers: the field, its window, filters and tree, the tiles, the list field |
| `EffectCatalog.cs`, `InstantEffectCatalog.cs` | the headings of the effect and warning pickers |
| `MapThumbnail.cs` | a picture of a whole map, for Server > Maps and dungeons |
| `MapLook.cs`, `MapLookPanel.cs`, `MapCanvas.Look.cs` | View > Floor and wall look (kept in `map-editor-look.json`) |
| `ViewAids.cs`, `ViewAidsBar.cs`, `ViewAidsPanel.cs`, `MapEditorTab.Aids.cs` | grids, guides and snapping: settings, bar, panel, menu |
| `MapCanvas.Grid.cs`, `.Rulers.cs`, `.Snap.cs`, `MapGuides.cs` | drawing them, rulers, Measure, snapping, the guides file |
| `TracingImage.cs`, `MapCanvas.Tracing.cs`, `MapEditorTab.Tracing.cs` | the tracing image |
| `UnitRooms.cs`, `MapEditorTab.Rooms.cs`, `OutsideRoomsDialog.cs` | an enemy's room, *Auto rooms* and enemies of no room (`freeEnemies`) |
| `RoomPainter.cs`, `MapCanvas.Offscreen.cs` | rooms drawn for the Room editor's list by a canvas that is never shown |
| `JsonForm.cs`, `.Commits.cs`, `.Folds.cs`, `.Data.cs`, `FieldSpec.cs`, `CollectionPanel.cs`, `ItemSources.cs`, `EditorContext.cs` | table-driven forms: a page lists its fields (`FieldSpec`, `FieldKind`) and the form edits the JSON directly |
| `MapSettingsPage.cs`, `RoomsPage.cs`, `UnitTypesPage.cs`, `GatesPage.cs`, `PointsPage.cs` | the pages on the right (`PointsPage.cs` is *Objects*) |
| `SelectionPage.cs`, `BulletLimitBox.cs`, `DamageBox.cs` | the Selection page and two small controls it shares with *Units* |
| `UnitTypeFields.cs` | unit type fields shared with the Enemy types list of the Enemy AI tab |
| `GunMountList.cs`, `GunMountDetails.cs`, `GunBulletText.cs`, `GunPalette.cs`, `WideEditor.cs` | the weapon list of the Enemy AI tab and its *Wide view* (`docs/enemy-ai.md`) |
| `CategoryBar.cs` | the buttons that choose what *Objects* and *Script* show |
| `ScriptPage.cs`, `ScriptRulesPanel.cs`, `ScriptSpawnsPanel.cs`, `ScriptVariablesPanel.cs`, `ScriptStepsPanel.cs`, `ScriptSpeakersEditor.cs` | the Script page |
| `ScriptConditionEditor.cs`, `ScriptActionList.cs`, `ScriptTerms.cs`, `ScriptVerbs.cs`, `ScriptBinder.cs` | condition and action editors, one table each of kinds and verbs, widgets that write into the JSON |
| `ScriptWords.cs` | the words AI files tell the script (*Tell a word*), offered in the `heard` condition |
| `ScriptNames.cs`, `ScriptRefs.cs`, `ScriptRefactor.cs`, `ScriptValidator.cs`, `ScriptJson.cs` | the map's names, which field holds which, renaming, the check (the server's rules plus warnings), path helpers |
| `ClientInfoPage.cs`, `ClientInfoEditor.cs`, `ClientEventBody.cs`, `ClientInfoFields.cs`, `ClientInfoHost.cs` | the Hints page (the tables of triggers, conditions, reactions and checks are `Shared\Maps\ClientInfo*.cs`) |
| `VariableHelp.cs` | the note under a known script variable (the drill names are those `DungeonMapData.cs` and `DungeonServer.Drill.cs` read) |
| `RoomDocument.cs`, `RoomSettingsPage.cs`, `RoomDoors.cs`, `MapCanvas.Room.cs` | room mode |
| `MapEditorHelp.cs`, `MapEditorHelp.Tabs.cs`, `MapEditorTab.Help.cs`, `MapExample.cs` | the help topics, what they can photograph and point at, the tutorial's example |
| `MapCanvas.Gates.cs`, `MapEditorTab.Gates.cs` | gates and boxes: placing them on the canvas |
| `MapTestRunner.cs`, `MapTestLoadoutForm.cs`, `LoadoutSlotList.cs`, `LoadoutItemPicker.cs`, `LoadoutUpgradePanel.cs`, `..\Core\MapTestLoadoutFile.cs` | Play test and Test loadout |
| `MapFieldTransfer.cs`, `ImportFieldsDialog.cs` | export and import of the map's lists |
| `ListGrip.cs`, `NameOrder.cs` | the drag bar and the *Sort by name* of the lists |
| `EditorDialogs.cs`, `EditorTheme.cs`, `Json.cs`, `EnemyAiHook.cs` | dialogs, menu and button theme, JSON helpers, the AI slot |

A handler of `MapSession.Changed` runs on every step of a drag or held spin button: keep it cheap, and give anything that reads the
whole map or rebuilds a form to a `SettledRefresh` (see `MapEditorTab.OnSessionChanged`).

To support a new field of the map format, add a `FieldSpec` to the page that owns it (the key is the name in the file; dotted keys
edit nested objects) and a check to `MapValidator.cs` when the server needs it. Every text goes through `L.T` / `L.F` (or a
`FieldSpec` label or help) with its translation in `Launcher\lang`.
