# Enemy AI and Formation editors: design and decisions (redesign of 07-08/12/2026, 0.14.0; revised 14/12/2026, 0.17.0)

Last reviewed: 20/12/2026.

**Status: built.** This note keeps what is still useful about the redesign: the limits it kept, the principles and the layout, the
shortcuts, the names, the visual rules, the controls and files as built, the decisions taken and the revision of 0.17.0. The
inventory of every old control, the audit, the wireframes and the before/after screenshots (they show the game's unit pictures and
stayed on the maintainer's PC) were dropped once the work was done and checked; they are in git history. `docs/enemy-ai.md` and
`Launcher\README.md` describe the tabs as they are now.

The Enemy AI tab and its sister tab Formation grew one feature at a time. The redesign only changed organization, usability and look.
Hard limits it kept, and any later change to these tabs keeps:

- No function disappears, and no file format changes: the JSON written to `server\ai` (brains, behaviors, formations),
  `enemies.json`, `world-enemies.json` and the maps comes out the same for the same edit.
- `Server\` and `Shared\EnemyAi\` do not change for the sake of the screen. Everything is in `Launcher\`.
- Themed controls only (`UI\Controls`, `Ui.*`), light and dark themes, every text through `L.T` / `L.F`, tabs found by key, one topic per file.

## 1. Principles

| Principle | How |
|---|---|
| One place per thing | each function is one button at most; menus, keys and right-click menus repeat it. File actions leave the top bar for the menus and the file chip's right-click menu. |
| Group by scope and task | the editor has two pages, *States* and *Whole AI*; the state's sections sit under the state; everything that only changes the test is in the simulator column, behind its own toolbar, never next to file fields. |
| Clear hierarchy | one primary button per area (Save in the context bar; *New AI for <unit>* in the empty state), secondary buttons quiet, Delete red and last, rare actions in menus. |
| Progressive disclosure | collapsible sections with a one-line summary when closed; fields a mode does not read are hidden in Movement (decision 6) and gray elsewhere. |
| System status always visible | a fixed context bar: unit, origin, AI, file, a status chip, *Unsaved*, the problems count. |
| Recognition over recall | the same name for the same thing in both tabs (section 4); the mouse legend behind a **?** on the simulator toolbar; summaries on closed sections; the state list marks the first and the running state. |
| Error prevention and recovery | the problems are a clickable list (goes to the state, transition or section); the count is in the context bar; F8 jumps to the next one. |
| Consistency | Enemy AI and Formation use the same simulator toolbar, the same list toolbar, the same section control and the same label grid. |
| Useful empty states | no unit, unit without AI, AI without states, unreadable file: each says the next step and has its button. |

## 2. Layout

```
+-- menu bar ------------------------------------------------------------------------------------------------+
+-- context bar (fixed, one line at 1920, two at 1366) -------------------------------------------------------+
+-- notice strip (only when something needs saying; dismissable) ---------------------------------------------+
+-- left panel --+-- editor -----------------------------------+-- simulator --------------------------------+
|  collapsible   |  pages + sections                           |  shared toolbar (2 rows at most)            |
|  (Ctrl+B)      |                                             |  canvas with HUD and status strip           |
|                +---------------------------------------------+---------------------------------------------+
|                |  bottom panel: Problems (n) | Log | Routes   (collapsible, Ctrl+J; Formation: Problems only) |
+----------------+-----------------------------------------------------------------------------------------------+
```

- Splitter sizes, folded panels and open sections are remembered between sessions (`editorLayout` in `launcher.json`, decision 3).
  Default widths: left panel 300 at 1920 and 240 at 1366 (a 28 px rail when folded); editor 46% and simulator 54% of the rest; the
  editor never goes under 480 px and the simulator under 440 px (the left panel folds first). The window's minimum is 1000 x 660.
- **Context bar** (replaces the old top bar, file label and banner): the unit (picture, file name, in-game name, origin; *From the map
  editor* or *From the open world* when opened from there); the **AI picker** (the AIs that fit: its own, made for the unit, generic;
  then *Other AIs* by folder, behavior files, *A file on this computer...*; *Back to the unit's AI*; *Set as the default AI for this
  unit*); a status chip (one word and a color, the sentence in the tooltip: *Unit's own AI*, *Loaded to test*, *Copy of a generic AI*,
  *Behavior file*, *Missing file*, *No AI*); the file chip (path, a rename pencil, a right-click menu: Copy id, Rename, Duplicate, Move to
  folder, Save as, Revert, Export, Open folder, Delete); *Unsaved*; the problems chip; and **Save**, the one primary button. The notice
  strip under it says what needs saying now: a formation turned off by a pick, edits of a generic AI going to a new AI, an unreadable file.
- **Left panel:** *Units* (the unit browser: filter, size, Kind with *Any armed unit*, folder, list, details footer; the color legend
  behind a **?**) and *Enemy types* (the types of `enemies.json`: a list and a form with Id, Name, Template, AI, Death unit, Boss, and
  Save, New, Delete; picking one puts it in the simulator).
- **Editor, two pages** (a segmented switch): *States*, with the states pane (List or Graph, Ctrl+G, and the list toolbar) over the
  selected state's collapsible sections, each with a one-line summary when closed: *Behavior*, *Movement*, *Weapons*, *Transitions*,
  *Summons*, then *Shield*, *Look* and *Name and events* (the order since 0.17.0). When a state uses a behavior of this AI, Movement and
  Weapons edit that behavior; for a behavior file they edit the file (it becomes unsaved and Save writes it, with *Also used by*),
  unless a generic AI uses it (read-only, *Open the file*). *Whole AI*: *About* (author, description, made for, first state, the AI's
  `formation`), *The unit* (delay of the first shot, lives only, does not count to clear the room) and *When it dies* (units left on the
  spot, kill all summons when the leader dies, summons die after). A behavior file opened alone has the pages *Behavior* and *About*.
  An AI with no states shows "This AI has no states yet" and *Add the first state*.
- **Bottom panel** (Ctrl+J; spans the editor and the simulator; remembers its height): *Problems (n)*, *Log* and *Routes*. A problem is
  a row with a severity icon, the place and the text; a double-click, Enter or F8 selects the state and opens the section it is about
  (`AiProblemLocator` reads `AiProblem.Where` / `Text`, so `Shared\EnemyAi` does not change).
- **Simulator toolbar** (`SimToolbar`, one component for both tabs). Row 1: transport (Play / Pause, Restart, speed), unit actions (Hit
  -25%, Heal, Destroy summons; each tab shows the ones it supports), layers (*Ways out*, *Range*; Enemy AI only), *Edit points on the
  canvas* (Formation only) and a **?** with the mouse legend. Row 2: the panels *Player* (moves, speed, circle, plane, player in sight;
  Enemy AI only), *Tested unit* (health lost %/s, right click takes %, comes back after dying; *Group leader* in Enemy AI, *Leader moves*
  in Formation) and *Unit type values* (speed x, turn x, fire x, aim lead, free aim: used only in this test, the AI file does not store
  them). The panels open inline under the bar. The canvas keeps its HUD (state and time, shield / summons / effect / homing, group
  leader, guns), the "ways out" legend and the status strip.
- **Formation tab:** the same skeleton: context bar (formation id with the pencil, folder, leader unit and AI, *Unsaved*, problems,
  **Save**), the file tree on the left, the editor tabs (*Leader*, *Members*, *Links*, *Points*, *States*, *Summons*), the shared simulator
  and a bottom panel with Problems only. The lists use the shared list toolbar (Add, *Repeat...*, Delete in red at the right end). Member
  fields are in sections (*Piece*, *Born and place*, *Position*, *On the points*); fields a place does not read are hidden or gray
  (decision 6). *Make a polygon* is a collapsible section of *Points*.

## 3. Keyboard shortcuts

Shown in the menus and in the tooltips of their buttons ("Restart (Ctrl+R)").

| Action | Enemy AI | Formation |
|---|---|---|
| Save the open file | Ctrl+S | Ctrl+S |
| Save all | Ctrl+Shift+S | |
| New AI / new formation | Ctrl+N | Ctrl+N |
| New state | Ctrl+Shift+N; Insert in the states list | |
| Duplicate the selected state | Ctrl+D in the states list | |
| Delete the selected state / member / link / point / line | Delete in its list | Delete in its list |
| Move the selected state up / down | Alt+Up / Alt+Down in the states list | |
| Rename the selected state | F2 with the states list or the graph focused | |
| Rename the file | F2 anywhere else | F2 |
| Copy id | Ctrl+Shift+C | |
| Play / Pause the simulation | F5; Space with the canvas focused | F5; Space with the canvas focused |
| Restart the simulation | Ctrl+R | Ctrl+R |
| List / Graph | Ctrl+G | |
| Show or hide the left panel | Ctrl+B | Ctrl+B |
| Show or hide the bottom panel | Ctrl+J | Ctrl+J |
| Next problem | F8 (Shift+F8 the previous one) | F8 |
| Help | F1 | F1 |

F5 is also *Play test* in the map editor (a menu shortcut of that tab). Each editor handles its keys in its own
`ProcessCmdKey`, and F5 on the Enemy AI or Formation tab never starts a map test.

## 4. One name per thing

| Concept | Enemy AI before | Formation before | Both tabs after |
|---|---|---|---|
| Start the test again | Restart | Reset | **Restart** |
| Click mode of the moving test piece | Follows my clicks (player) | Goes where I click (leader) | **Goes where I click** |
| The right column | simulator | preview, canvas | **simulator** (its drawing area: *canvas*) |
| Point editing toggle | | Edit points on the canvas (help: *on the preview*) | **Edit points on the canvas** |
| Rename | Rename... | Rename | **Rename...** |
| Summon line: how many | Amount each time | Count | **Amount each time** (members keep *Count*: another concept) |
| Summon line: distance / angle | Summon distance / Summon angle | Distance / Angle | **Summon distance / Summon angle** |
| The open-world leader of the tested unit | Leader | | **Group leader** |
| The leader of a formation | | Leader | **Leader** |
| Test plane | Player, Plane | | **Player** (drop-down), *Plane* its picture |
| Unit type values in the test | Speed x ... Free aim (no title) | | **Unit type values** |
| Conditions of a transition | Conditions (all must be true) | | **When all of these are true** |

## 5. Visual rules

- **Spacing**: 4 / 8 / 12 / 16 px (scaled with `Dpi`). 4 between a label and its field, 8 between fields and toolbar buttons,
  12 between sections, 16 around a page.
- **Type**: section titles `SectionHeader` (Segoe UI Semibold 10 pt, a thin rule to the right); sub-headings inside a section
  Semibold 9 pt; fields 9 pt; summaries and hints 8.5 pt in the muted color.
- **Grid**: one label column per form, 168 px at 96 dpi, the same in both tabs (`JsonForm` and the Formation grid get the
  same width); numbers 96 px; drop-downs and text fill the column up to 360 px; check boxes aligned with the fields, not with
  the labels.
- **Buttons**: one primary (yellow) per area: *Save* in the context bar, *New AI for <unit>* in the empty state, *Save* in
  *Enemy types*. Secondary buttons normal or quiet. *Delete* red and at the right end of each list toolbar. Rare actions only
  in menus.
- **Icons** (Segoe MDL2 Assets, as `Icons.cs` already does; nothing from the game): Add `E710`, Delete `E74D`, Copy `E8C8`,
  Up `E74A`, Down `E74B`, Rename `E8AC`, Save `E74E`, Play `E768`, Pause `E769`, Restart `E72C`, Help `E897`, Warning `E7BA`,
  More `E712`, chevrons `E70D` / `E76C`. Icon buttons always have a tooltip with the name and the shortcut.
- **Colors**: only `Theme.P` roles (Good, Warn, Bad, Muted, accent); the status chip and the problems chip use `StatusPill`
  colors. The colored "ways out" texts on the light canvas (labels, legend, the marks over the unit) are mixed with the text
  color, so the orange of the first way out reads (`AiSimOverlay.TextColor`; the dark canvas keeps the bright colors).

## 6. Controls and files, as built

**Added on 09/12/2026 (0.14.1), the options of the Rhino, the Bomb Kitten, the Catipede and the Pufferfish.** Movement: *Turns to* (`move.facing`, hold), *Curve* (`move.curve`, arc), *Sway* and *Sway period* (`move.waveAngle`, `move.wavePeriod`, the moves that fly toward a point); *Spin* also reads for arc. State section: *Becomes another unit* (`becomes`, `becomesAi`, `becomesState`). Transitions: the conditions *Pointing where it wanted* and *Summoner is in state* (with the field *Summoner's state*). Formation Links: the rule *Kill the pieces behind the one that died*, and `any` in *Piece that dies*. Each follows the rule of the tabs: a field the chosen mode does not read is hidden or gray.

New reusable controls in `Launcher\UI\Controls\` (themed, light and dark):

| Control | Used for |
|---|---|
| `StackPanel` | controls stacked from the top, each as wide as the panel and as tall as it asks at that width (a wrapping row of buttons or a wrapping note gets its real height) |
| `CollapsibleSection` | a titled section with a chevron, a gray summary when closed and optional controls at the right of the title; remembers open or closed by a key |
| `SectionStack` | a scrolling page of sections; the page scrolls as one, no section has a scroll bar of its own |
| `SegmentedSwitch` | *States / Whole AI*, *List / Graph*, *Behavior / About*, *Units / Enemy types* |
| `ContextBar` | the context bar: texts and chips on the left (they wrap on a narrow window), the main action on the right |
| `NoticeStrip` | the line under the context bar for something that needs saying now, with a link and a close button |
| `IssueList` | a list of problems with a severity; a double-click or Enter goes to the place |
| `ListToolbar` | Add, Duplicate, Up, Down, extra buttons, Delete (red, right); used by `ListEditor` and the Formation lists |
| `BottomPanel` | the bottom panel with its row of tabs (*Problems*, *Log*, *Routes*); resizable, remembered |
| `SideRail` | a left panel folded to a narrow strip (Ctrl+B) |
| `SimToolbar` | the bar over both simulators: transport, unit actions, layers, an edit group, panels that open under the bar, *?* |
| `LayoutMemory`, `EditorPrefs` | splitter sizes, folded panels, open sections and chosen pages (`editorLayout` in `launcher.json`); the *Hide the fields a choice does not read* setting (decisions 3 and 6). A split whose fixed panel no longer fits after the window shrinks is set again, so the panel stays inside it |
| `IThemeDrawn` | a control drawn from the palette, redrawn when the theme changes |

`IconButton` and `DropPanelButton` were not needed: the icon buttons are `ThemedButton`s with an `Icons` glyph and a tooltip,
and the simulator's panels open inline under the bar (section 7).

`Launcher\EnemyAi\` (one topic per file):

| File | Contents |
|---|---|
| `AiTab.cs` | fields, constructor, layout, the entry points (`OpenType`, `OpenBrain`, `OpenState`) |
| `AiTab.Header.cs` | the context bar and the notice strip |
| `AiTab.Picker.cs` | the AI picker and what loading an AI does |
| `AiTab.Units.cs` | the left panel (*Units*, *Enemy types*, the rail) and the unit in the simulator |
| `AiTab.Empty.cs` | the empty states: no unit, a unit with no AI, a file that cannot be read |
| `AiTab.Actions.cs` | the file actions (new, save, save as, revert, rename, move, duplicate, delete, import, export) |
| `AiTab.Bottom.cs` | the bottom panel (*Problems*, *Log*, *Routes*) and the test of what is open |
| `AiTab.Keys.cs` | menus and shortcuts |
| `AiBrainEditor.cs` | the two pages and their switch |
| `AiBrainEditor.States.cs` | the *States* page: the states pane (list or graph) and the sections of the selected state |
| `AiBrainEditor.Behavior.cs` | the *Behavior*, *Movement* and *Weapons* sections (the state's own values, a behavior of the AI or a behavior file) |
| `AiBrainEditor.Summons.cs` | the *Summons* section: the summon lines of a state (decision 1) |
| `AiBrainEditor.Transitions.cs` | the *Transitions* section and the card of the selected way out |
| `AiBrainEditor.WholeAi.cs` | the *Whole AI* page: *About* (with the AI's `formation`), *The unit*, *When it dies* |
| `AiBehaviorEditor.cs` | a behavior file open in the editor (pages *Behavior* and *About*) |
| `AiProblemLocator.cs` | which state and section a problem of the AI check points to |
| `AiEditorBridge.cs` | what the map editor uses to reach the Enemy AI tab |
| `EnemyTypesPanel.cs` | the *Enemy types* tab (replaces `EnemyTypesForm.cs`) |
| `FormationTab.cs` | fields, constructor, layout, `ShowId` |
| `FormationTab.Header.cs`, `FormationTab.Files.cs`, `FormationTab.Keys.cs` | the context bar; the formation list and the file actions; menus and shortcuts |
| `FormationTab.Pages.cs`, `FormationTab.Lists.cs`, `MemberEditor.cs` | the five tabs; the members, links and points lists; the four sections of a member |
| `FormationTab.Summons.cs` | *Summons* (*Phase summons* until 0.17.0): the summon lines of the leader's AI, read-only, with *Edit in Enemy AI* |
| `FormationTab.Simulator.cs` | what the formation simulator shows: since 0.17.0 it is `AiSimView` in formation mode (section 8) |
| `FormationTab.Problems.cs`, `FormationChecks.cs` | the bottom panel's *Problems* and the checks of a formation |

Removed: `AiBehaviorWindow.cs`, `EnemyTypesForm.cs`. `JsonForm` (shared with the map editor) gained an opt-in to hide the fields
a choice does not read; the map editor keeps its behavior. `AssetBrowser` (the picture lists of the unit panel and of the map
editor) lets the line under the pictures grow to a third line when a translation needs it.

## 7. Decisions (answered 07/12/2026)

The redesign was approved on 07/12/2026 with these answers:

1. **Summons of a state: one editor.** Yes. The Enemy AI *Summons* section edits the state's summon **lines**: a state with the
   single `summon*` fields shows them as one line and keeps writing those same fields while it has one line (the file does not
   change); adding a second line moves them into the `summons` list, as Formation already does. A state can so summon several
   unit types (one line per type). The place list offers `member:<id>` when the AI names a formation, and picking one fills unit,
   AI and role from the piece. Formation's *Phase summons* becomes an overview per state with *Edit in Enemy AI* and loses its own
   Save, which removes the old tab's conversion-on-view bug.
2. **Behavior files.** Editable and reopenable: the Movement and Weapons sections of a state that uses a behavior file edit that
   file (it becomes unsaved, Save writes it, *Also used by: ...* is shown), and *Open the file* / the AI picker's behaviors entry
   open a behavior file in the editor. A protected behavior file (used by a generic AI) stays read-only, as today.
3. **Layout memory.** Yes: new keys in `launcher.json` (`editorLayout`) keep the panel and splitter positions, the collapsed
   panels and the open sections.
4. **Enemy types.** Yes: the second tab of the left panel (5.4).
5. **The AI's `formation` field.** Yes: a field of *Whole AI > About*.
6. **Fields a choice does not read.** Both ways stay, and a setting chooses: *Hide the fields a choice does not read* (View menu
   of both tabs, and Settings > General > Editors; on by default). When it is on, those fields are hidden in *Movement* and in the
   Formation member's *Position* / *On the points*; when it is off they are gray, as today. Everywhere else they stay gray.
7. **F2.** F2 renames what has the focus: the selected state (states list or graph), a Formation member or point (their lists),
   and the open file anywhere else.

One change of design while building: the simulator's *Player*, *Tested unit* and *Unit type values* panels open inline under the
toolbar (a panel that pushes the canvas down) instead of a floating drop-down, because a floating drop-down closes when its own
combo box or picker opens.

## 8. Revision of 14/12/2026 (0.17.0)

The tabs kept growing after the redesign. What the update notes added to them:

| Release | Added to the Enemy AI and Formation tabs |
|---|---|
| 0.14.1 | *Facing* and *Turn* on summon lines; *Turns to*, *Curve*, *Sway*; *Becomes another unit*; the conditions *Pointing where it wanted* and *Summoner is in state*; *Kill the pieces behind*; the facing cone of *Ways out*; the unit's speed beside the fields; the Formation preview zooms and moves |
| 0.15.0 | F1 help; *Engine trail*; *Dash on a locked heading* and *Hit since this state started*; *Keep the timer* |
| 0.16.0 | Formation *States* (tab, *Starts in state*, *Change the state*, *Only in states*); *Tell pieces a signal* and *Formation signals*; *Sweep*, *One gun at a time*, *Longest turn of a gun*; *Thrown to a spot* and *Lands at*; *Leaves its formation place* for every place; *Summoner died*; shots drawn as in the game |

The review of 14/12 found:

1. Nothing showed at a glance what a state does: the list was names with a text summary, and the sections were one long page.
2. The Formation tab still had its own preview, which only moved the pieces: a formation could not be tested there, and the
   Time Ghost's lasers, signals and states did not show at all.
3. The rows of members, links and states were plain text, hard to read in a formation of 14 pieces, 28 links and 32 states.
4. Long tab names (*Leader and settings*, *Phase summons*), tabs that did not say how much they hold, and blank empty tabs.

The limits of the redesign hold (no function disappears, no file format changes). One was relaxed: `Shared\EnemyAi\` gained
what the formation preview needs from the simulator (`AiSim.Formation.cs`) and the AI of a piece that names none
(`FormationFile.DefaultMemberAi`, now read by the server too); the game plays the same.

What changed:

- **A state at a glance** (`AiStateStyle.cs`, `AiStateOverview.cs`, `AiStateRows.cs`): one icon and color for each thing a state
  does, in the list rows, the card over the sections and the graph. The card's chips and ways out open their sections; it
  holds *Rename* and *Set as first*. Sections in the order of use: Behavior, Movement, Weapons, Transitions, Summons, then
  Shield, Look and *Name and events* (the old *State*), closed until opened.
- **One simulator for both tabs**: the Formation tab uses `AiSimView` in formation mode (`AiSimView.Formation.cs`), with
  *Follow*, *Edit points*, piece selection, unborn pieces, the formation state and a *Leader and pieces* panel.
  `FormationCanvas.cs` is gone.
- **Formation lists and states** (`FormationRows.cs`, `FormationStateGraph.cs`, `FormationTab.Rows.cs`,
  `UI\Controls\RowPaint.cs`, `UI\Controls\EmptyState.cs`): rows with chips and words (a link is a sentence), the states as a
  list or a graph (Ctrl+G), a count in each tab title, empty tabs that say what to do, the leader's real AI in the header.
- **Names**: *Leader* and *Summons*.

Done in the same round, outside these two tabs: the map editor's grouped palette, option bar, sections and drawn lists, and the
Room editor's header over the selected room (`Launcher\Editor\README.md`, `docs/notes/update-notes-0.17.0.md`).

Checked in the launcher window on a scratch copy, dark and light themes, English and Portuguese.
