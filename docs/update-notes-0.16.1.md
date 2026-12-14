# Steambirds Alliance Revive 0.16.1

**Status: not released.** Changes for 0.16.1 go here until the release.

Base: 0.16.0 (14/12/2026). Client **201219.1413**. Steambirds Quieter **1.36.0**.

The editors of CREATE were redone to be easier to read and use. No feature was removed: some moved or are shown another way. Checked in the launcher window in the dark and light themes, in English and Portuguese. In the game, The Dig was fixed (below); not played yet.

## Dungeons

**No more silent unit limit.**
An instance could keep 140 units alive and the ones past it were simply not created. A dungeon now takes everything its map places, plus 200 for missiles and summons, so big maps and procedural dungeons do not lose enemies. A map's `values.maxEnemies` still sets another number.

## The Dig

**Enemies and turrets that never appeared.**
The walls of the drill's gates and the stone towers are units too, and they took most of the 140 an instance may have, so whole rooms came up empty. An instance of The Dig now takes every unit its map places.

**Enemies are placed like in any dungeon.**
They wait where the map puts them and wake when the drill gets into their room. Grunts, spotters and mines no longer fly or pop in (a unit type can still ask for it with `arrive`).

**Mines.**
No effect on the floor before them. When the drill is within 3.5 a mine shows the game's double red ring; within 3 it flies at the drill and blows up on touching it (new map values `drillMineRingDistance`, `drillMineChaseDistance`, `drillMineChaseSpeed`; `drillMineExplosionDistance` is now 1.5).

**Turret missiles.**
They trail fire again instead of looking like a fireball.

**Healing.**
The drill and the repair drones show the health cross while the drones heal.

**Buried Guardian.**
It now backs down the last tunnel, turned toward the drill, with a laser to each side that closes the passage, and stops just before the reward room; the drill follows it instead of stopping for the fight. Its guns are no longer slowed by the host's bullet limit.

**Towers.**
Their square tops are upright on the screen.

**Names.**
The map values with "Ball" say "Missile" now (`drillTurretMissileSpeed`, `drillSecondsBetweenTurretMissiles`). The older names still load.

**Map editor.**
The unit type page has the new mine fields, "Shows its harmless guns", "Ignores the bullet limit", "Stops at the route's end" and "Drill follows at", and the route help texts now say that units follow routes.

## Enemy AI

**Fix: a lone Disinfector minion keeps the AI of the Disinfector fight.**
0.16.0 also shipped `sweeperminion_ai`, an older template for the same unit, so a minion on its own had two AIs and fell back to the generic chase. The older file was removed. Installs that already received it can delete `server\ai\brains\world\sweeperminion_ai.json`.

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
A bar over the map shows the chosen tool, its options (enemy type, room, room of the selected enemies, gate type, wall, group name, snap, rectangle, walls by tile) and one line on how to use it. In room mode it also has **Back to the Room editor**.

**The side panel is shorter to scan.**
The Map page is split into sections that open and close, each with a summary in its title: Map, Appearance, Floor pieces, Spawn, Floor edge, Dungeon, Exit and ending, Next dungeon, Notes.
The tabs count what the map has ("Rooms (9)", "Gates (6)").
The lists draw their rows with what matters: a gate shows its direction, shielded, breakable or locked, and what opens it; a room its enemies, waves and what wakes it; unit types boss, mini-boss and invulnerable; the other lists their places, points, area size or condition in words.
An empty list says what to do instead of showing an empty box, and the first item of a list is selected.
The fields a choice does not read are hidden or gray here too, and a condition with no value uses the whole width.
**Play test (F5)** is a button of its own at the right of the menu.
The "(nascimento)" word left in the Entrance help is gone.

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
