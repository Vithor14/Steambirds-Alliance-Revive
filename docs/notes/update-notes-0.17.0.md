# Steambirds Alliance Revive 0.17.0

**Status: released (14/12/2026).**

Base: 0.16.0 (14/12/2026). Client **201219.1413**. Steambirds Quieter **1.37.0**.

A one-window first-time setup, updates that bring the release's maps and enemies, formations born whole, The Dig fixed, and the editors of CREATE redone to be easier to read and use (no feature was removed: some moved or are shown another way). The editors were checked in the launcher window in the dark and light themes, in English and Portuguese. The game changes were not played yet.

## First-time setup

**One window, three steps.**
The first-run window, the download window and the window that ran `SteambirdsGameFiles.exe` are one window now: **Download the game**, **Set up**, **Play the game**, with one main button on each step.
The download command appears once, with the keys to press in the Steam console drawn under it, and the window follows the download and moves on by itself.
Before it opens the game to prepare the files, it says that the game opens and closes by itself, that it runs very slowly meanwhile and what to do if it asks something. A progress bar replaces the log, which is under **Show details**, and a failure shows its reason and **Try again**.
The language is picked at the top of the window. It also opens when the game is there and its files were never prepared (also after picking a folder by hand, which did not prepare them before).

**RecompLauncher no longer asks for the game folder.**
A new player does not have the game yet when they install, so Easy Setup asked for a folder that did not exist. `recomplauncher.json` only names the launcher now: **Play** opens it and its setup window does the download and the preparation. A new release there does not prepare the files by itself any more (PLAY still updates the plugin). Not tried in RecompLauncher yet.

## Updates bring the game's content

**Maps, enemy AI, formations, rooms and loot tables follow the release.**
An update used to add new files and never touch the ones already there, so a fixed map or enemy did not reach whoever already played. Now what a release adds, changes or removes in `maps`, `ai`, `procedural_dungeons` and `loot_tables` is applied the first time the new version opens, whether the update came from the launcher's button or from RecompLauncher.
Your own files are not touched, and neither is a file you changed while the release does not change it. A copy of a replaced file that differed from the release, and of every removed one, goes to `server\_backup\update-<date>`, and the launcher says where. The first update to 0.17.0 cannot tell your changes from old release files, so every release file that differs is replaced, with its copy there.
Accounts and settings are kept as before.

## Preparing the game files (first run)

**It no longer looks like a broken game.**
`SteambirdsGameFiles.exe` opened the game straight into play (the tutorial or Rebel City) while the plugin drew the pictures, which makes the game run very slowly, so a new player could take it for the game itself. Now the game's chat says that the tool is reading the game's art, that it will be very slow until it is done, that this is normal and only happens while the files are prepared, and that it closes by itself; then it shows the progress (percent and step) every few seconds. When it finishes, the game stays 10 seconds on the last line before closing.

**It does not touch your save.**
The tool starts the server in the same mode as the map editor's Play test: one map (the terrain catalog, `map_maker_terrain.json`, with no enemies, to fly around while you wait), a test pilot in `server\maptest`, ports of its own and this PC only. The normal server is not started and no account of yours is read or written. A normal server that is running can stay on.

**The pictures do not depend on where you fly.**
Each terrain has its own light and fog, so the pictures have a fixed light of their own (they come out as before). The game's idle warning, which would cover the chat and send a pilot who only watches back to Rebel City, is held off during this run, and the GIF recorder is off.

(Steambirds Quieter **1.37.0**. Because the plugin changed, `--prepare` opens the game once again.)

## Dungeons

**No more silent unit limit.**
An instance could keep 140 units alive and the ones past it were simply not created. A dungeon now takes everything its map places, plus 200 for missiles and summons, so big maps and procedural dungeons do not lose enemies. A map's `values.maxEnemies` still sets another number.

## Formations

**A unit with a formation always comes with it, whatever its AI.**
It used to depend on the AI and on who created the unit: an AI of the unit's own could leave the formation behind, and map scripts, the arena and summons never asked for it. The server now adds the formation the moment a unit is first shown, so every way of creating an enemy gets it: the open world, dungeons, map scripts, waves, summons and chat commands. Only these leave it out:

- on a unit type (map editor, procedural dungeons), **Formation** set to `none`;
- on *Server > Open world > Enemies of each biome*, the new **No formation** of the Formation column (it keeps the AI), or picking another AI for the enemy.

In a dungeon or on a map, choosing an AI no longer takes the formation away.

**Open-world groups no longer send pieces out loose.**
What a formation of the group is born with is not picked as an escort as well (the robot snake's segments, the small Disinfectors). A group may hold several units with a formation, each with all of its pieces. A group with no leader that holds a train's cars is that train. The Ghost Ship and the Advancer now have their formations in their groups, and the Wraith of the Skull group has its summoned Skulls.

**Formations and bosses are no longer born with units missing.**
A full world refused new units one at a time, so a Time Ghost could come with three of its twelve numbers, or none. The unit limit is now soft: a unit is made only while there is room, and then everything that belongs to it is made too, past the limit: the pieces of its formation (the ones summoned later included), the parts of a boss and the wreck it leaves when it dies. Nothing new is made until the count is under the limit again. A dungeon's limit also makes room for the pieces of what its map places. A pilot's turrets and mines are outside the limit: a full world does not stop them, and they take no enemy's place.

**Removed: "In the open world it replaces a group of its own pieces"** (Formation tab, `wholeGroup`), which the rule above replaces.

**Robo Bomber.**
Its five bombs land on an arc that curves to one side, instead of a straight line in front of it.

## Open world

**Safe zone around the boss arenas.**
Ordinary groups could spawn 12 units from the side of a boss arena and join the fight. No group now spawns closer than 60 units to the sides of an arena. The host sets the distance in Server > Open world > World settings, **Safe zone around boss arenas** (`world.json` `bossArenaSafeZone`, 12 to 300; an older file gets the key). It covers a live event boss too, with or without a painted arena: groups nobody has woken yet leave when it appears. New event bosses and tutorial targets are not placed inside the zone. Enemies already awake can still chase a pilot in, and a boss spawned by the host goes where the host puts it.

**The Ghost Train has its cars.**
The head flew alone, with cars sometimes loose around it, on every PC: its own AI (`trainb01_ai`) did not bring the formation, and its open-world group has no leader, so units were picked one by one. It now spawns as the train of 0.16.0, a head and five cars. An install that already has the AI files gets the fix with the new server: no file changes. The third unit of that group (`trainB03`, a car without guns that is not in the formation) no longer flies alone.

**The Ghost Train's track is straight.**
The bars of the track came out at different angles. The server swung the gun 30 degrees to each side; the game's gun, with no firing arc, stays on its mount. The track is also laid with any AI and at any distance from a pilot. The same fix applies to the second gun of the Convoy Base, and the Enemy AI simulator shows both as the server does.

**Formations no longer stay behind.**
The pieces of an ordinary group's formation stayed in the world when the players flew away, and counted toward the enemy limit.

## Units placed on a map

**Each unit of a map has its own settings.**
Select enemies on the map and a **Selection** tab appears at the end of the side panel (violet, with how many are selected); it goes away with the selection and gives the panel back to the tab that was there. It changes those enemies only, each on its own:

- the unit type (**Edit type** opens it in Units), the **room**, and a button that selects every unit of the type;
- **Position**: u and v, the heading with 15 degree turns, and arrows laid out as a cross with their step;
- **When it appears**: what its room, wave or group waits for, in words, and a delay after that;
- **Bullet limit**: inherited (from its type or the map), none, or a number of its own;
- **Second unit on the same spot**: there from the start of the dungeon, or together with the unit.

With several enemies one change applies to all, and a field where they differ says so. The room of the selected enemies is chosen here now, no longer in the bar over the map. With the Enemy tool the panel stays on the tab you are using.

**A unit type can attack another unit.**
**Attacks another unit** (Units tab) names a type of the map that takes the players' place while it is alive: the AI chases it, aims at it and blows up on it. The damage fields appear once a unit is chosen, as points or as a percentage of its health. A pilot can still shoot the attacker down.

**The unit type's combat fields are in a clearer order.**
Role, Health and speed, Shooting (with the same three-way bullet limit), Attacks another unit. **Escort missions** and **Built-in behaviors (escort and patrol)** are closed sections, open only when the type uses them.

**A bullet limit in each map.**
Dungeon maps carry the variable `maxBulletsPerSecond` (10 in every map of the release and in new ones). A unit type or one placed unit may set its own (-1 = no limit). The host's *Max bullets per second* now applies only to maps without the variable.

## The Dig

**Enemies and turrets that never appeared.**
The walls of the drill's gates and the stone towers are units too, and they took most of the 140 an instance may have, so whole rooms came up empty. An instance of The Dig now takes every unit its map places.

**Enemies appear when the drill gets to their room.**
A room the drill wakes stays empty until the drill is inside it, then its enemies appear where the map puts them. Grunts, spotters and mines no longer fly or pop in (a unit type can still ask for it with `arrive`).

**Its special rules are in the map and in AI files now.**
The towers, the mines, the turret missiles and the green circle were rules of the server's code, tied to unit names. They are settings of the map and AI files (`server\ai\brains\dungeons\rescue`), so they can be changed and used on other maps. Still in code: the drill (start, stops at gates and bosses, digging), the drones' healing and the lost mission, the chat messages, the rooms that wake when the drill arrives and the block on a procedural version.

**Towers.**
Every turret position creates a stone tower on the same spot, there from the start, its square top upright.

**Turret missiles.**
A turret launches one every 7 seconds. They fly at the drill through walls at speed 4, trail fire again instead of looking like a fireball and can be shot down.

**Mines.**
No effect on the floor before them. When the drill is within 3.5 a mine shows the game's double red ring; within 3 it flies at the drill and blows up on touching it, for 5 percent of its health. A pilot right on top of one sets it off too.

**Healing.**
The drill and the repair drones show the health cross while the drones heal.

**Buried Guardian.**
It now backs down the last tunnel, turned toward the drill, with a laser to each side that closes the passage, and stops just before the reward room; the drill follows it instead of stopping for the fight. Its guns are not slowed by the bullet limit.

**A map of The Dig made with 0.16.0.**
The update replaces `maps\dungeon_rescue.json`. In a copy saved under another name the turrets, mines and missiles do not work any more (the chat says so when the dungeon starts), and the old map values of the mines and missiles are no longer read.

## Enemy AI

**New in the AI files.**
The transition condition **Healed in the last (s)** (`recentlyHealed`); **Also near a pilot** (`contact.pilotRadius`) for a unit that attacks another unit; the state effect `none`, which takes off the effect the unit wears. The effect of an AI's first state now shows from the moment the unit appears, also while it sleeps.

**Fix: a lone Disinfector minion keeps the AI of the Disinfector fight.**
0.16.0 also shipped `sweeperminion_ai`, an older template for the same unit, so a minion on its own had two AIs and fell back to the generic chase. The older file was removed, and the update removes it from the installs that received it.

## Enemy AI editor

**A state at a glance.**
A card over the sections of the selected state shows its name, the badges **first state** and **running**, what it does as colored chips (the behavior it acts like, how it moves, its weapons, summons, shield, look and what happens when it starts) and its ways out in the order they are checked.
A click on a chip or a way out opens the section that edits it. The card also has **Rename** and **Set as first**.
The sections under it now go from what is changed most to what is rarely set: Behavior, Movement, Weapons, Transitions, Summons, then Shield, Look and **Name and events** (the old State section), these three closed until opened.

**The list of states shows what each state does.**
A row has a star on the first state (a violet play mark on the one the simulator runs), the name, how the state moves or the behavior it acts like, small icons for weapons, summons, shield, look and events, and its number of ways out, in the warning color when it has none.

**The simulator says how close each way out is.**
In the ways out drawn over the arena, a condition that holds is marked ✓ and one that does not shows its value now ("now 14", "now 45%").
A shield with the `tankShield` look is drawn gold.
**Reset view** puts the zoom and the position of the grid back.

## Formation editor

**The Formation simulator is the Enemy AI simulator.**
The old preview only moved the pieces. The tab now runs the real AIs of the leader and of every piece against a player, with everything the Enemy AI tab has: play, pause, restart and speed, hit and heal, player motion, ways out, range, game art and the unit type values.
For formations it adds **Follow** (the view follows the leader), **Edit points** (click to add, drag to move, right click to remove), a click on a piece that selects its member, the pieces that are not born yet drawn faded, the signals of the links over the pieces, the formation state and the pieces alive written over the arena, and a **Leader and pieces** panel: the leader flies as its AI flies it, in a circle, stands still or goes where you Ctrl+click.
A piece whose member names no AI runs `world_formation_turret` in the simulator, as on the server; the Enemy AI tab ran the unit's own AI for it.

**States as a graph.**
The States tab has a **List | Graph** switch (also Ctrl+G and the View menu). The graph draws a box for each state, a solid arrow to the state that follows it and a dashed one for each link that changes it, with what triggers it. The state the simulator is in is violet with its progress, and a click selects a state.
Drag to move, wheel to zoom, double click to show all or to follow the current state again.

**Rows that read at a glance.**
Members, links and states are drawn with colored chips and words: a member shows where it sits (chain, slot, ring...), its unit and AI; a link is a sentence ("when n12 dies, every piece dies", "n01 takes no damage while a number lives"); a state shows how long it lasts, what follows it, how the ring turns and what its links do while it lasts.

**Tabs, empty pages and the header.**
"Leader and settings" is now **Leader** and "Phase summons" is **Summons**. Each tab title counts its rows ("Members (14)", "Links (28)").
A tab with nothing in it says what its items are for and has its Add button.
The header shows the AI the leader really runs, also when it is the unit's own.
The fields a link rule does not read are now hidden, or gray (Settings > General > Editors), as in the member editor.

## Map editor

**The tools are in groups.**
The palette on the left has the groups **Terrain**, **Start and end**, **Gates**, **Enemies and objects** and **Markers**, each with its color, and every tool has its own icon.

**The gate tools are in pairs, with names that say what they put on the map.**
**Destroyable box** and **Shielded box** (one box per click) come first, then **Gate** and **Shielded gate** (drag to draw a whole gate).
They were *Destroyable gate*, *Shielded gate* (the one-box tool) and *Shielded boxes* (the drag tool). What each one does and how maps are saved did not change; only the name a new entry gets in the Gates list follows the tool.

**The options of a tool are over the map.**
A bar over the map shows the chosen tool, its options (enemy type, room, gate type, wall, group name, snap, rectangle, walls by tile) and one line on how to use it. In room mode it also has **Back to the Room editor**.

**Selected enemies have their own tab** (see *Units placed on a map* above). In a narrow panel the tabs drop their counts instead of hiding behind scroll arrows.

**The side panel is shorter to scan.**
The Map page is split into sections that open and close, each with a summary in its title: Map, Appearance, Floor pieces, Floor edge, Dungeon, Entrance, Exit and ending, Next dungeon, Notes. A map with no entrance says so in the title of its Entrance section.
The tabs count what the map has ("Rooms (9)", "Gates (6)").

**The tabs on the right follow one idea each.**
*Points* is now **Objects**, everything placed on the map, and its *Show* drop-down is a row of buttons with icons, the colors of the tool groups and the count of each kind (an empty kind is dimmed).
The map's values left that tab: they are **Variables** in **Script**, next to Rules, Spawns, General and Steps (the same kind of buttons), with a note on what each known one does (the tier, `maxEnemies`, the drill of The Dig). The exported fields call them *Variables* too.
Check boxes that go together sit side by side (the room's flags, a unit type's role and shooting, a gate's options), and in a narrow panel the kind of a condition and what it points to stack instead of being cut off.
The lists draw their rows with what matters: a gate shows its direction, shielded, breakable or locked, and what opens it; a room its enemies, waves and what wakes it; unit types boss, mini-boss and invulnerable; the other lists their places, points, area size or condition in words.
An empty list says what to do instead of showing an empty box, and the first item of a list is selected.
The fields a choice does not read are hidden or gray here too, and a condition with no value uses the whole width.
**Play test (F5)** is a button of its own at the right of the menu.
The "(nascimento)" word left in the Entrance help is gone.
In Portuguese, the words left as "terrain" in the Map tab, its help and the terrain picker are "terreno", and the tool palette of a short window keeps the tool names whole, with no sideways scroll bar.

## Room editor

**The selected room has its own header.**
Over its preview: the name, its type, size, doors, enemies, weight and "at most once per dungeon", whether it is **In the draw** (or why it is left out, or a warning), and **Edit**, **Duplicate** and **Delete**, which were in the toolbar.
**+ New dungeon** is the last tab; the second "New dungeon" button at the top is gone.
The **Check** page explains what the check does, with its **Check** button in the middle, until a check has run.
The Dungeon settings form stays readable on wide screens.

## Launcher

Drop-down cells of the tables follow the dark theme (they showed white squares).
Tooltips are drawn in the theme and wrap long texts.
The unit and asset pickers say "Searching every folder." while the search box filters all of them.
In Portuguese, the paragraphs of the map editor's help that showed in English are translated, and the tips of greyed-out tools name the tools and tabs in Portuguese.
