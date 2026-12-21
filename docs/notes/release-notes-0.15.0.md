# Steambirds Alliance Revive 0.15.0

**Status: released (11/12/2026).** English notes for GitHub. Full log: `docs/notes/update-notes-0.15.0.md`.

On top of 0.14.1 (10/12/2026). Client **201219.1413** is unchanged. Plugin **Steambirds Quieter 1.35.0** draws an engine trail while an enemy is dashing. PLAY installs it on a PC that still has 1.34.0.

## Tutorial

- **The first mission is in the open world.** Leaving the walker tutorial opens the City Ruins with the quest to destroy 3 Scavenger Convoys. The third kill sends the pilot to Rebel City. Logging into the Nexus before that sends the pilot back to the world. An account that already finished the walker is left as it was.

## Open world

- **Two forms of the train.** City Ruins keeps one long convoy and one short convoy. Killing one brings that form back. Both count for the first mission.
- **Enemy density.** Server > Open world > Enemies has a number (default 2) that places more spawn sites and lets each player keep more enemies nearby. An older `world.json` gains it at 2. The sites change the next time the world is built.
- **Biome size.** World settings has a slider for the world and one for each biome. A bigger biome takes room from the others. The ground follows the next time the world is built.
- **The map is one screen.** Legend, how enemies spawn, and the world settings sit in tabs beside the picture. The circles (safe zone, sites, reach, world edge, carrier distance) are checkboxes in one row.

## The Dig

- **The drill chews the wall one rock at a time.** Every rock inside the drill's reach takes the same damage, so the one in front breaks first. Breaking one no longer drops the whole wall. The next wall is left alone.
- **Turrets stay on the wall** and shoot a fireball every 3.2 seconds. The ball flies slowly (1 unit a second) and hits the drill for 20. A pilot can shoot it down.
- **The drill's settings have plain names** (`drillSecondsToBreakOneRock`, `drillHeadReach` and the rest) and are values of the map, in Points > Values, so only a map that has a drill lists them. Selecting one says what it does. A map saved with the older names still works.
- **A gate can turn its pieces** without turning the row. Piece rotation is on the Gates tab. Empty stays lined up with the cave tiles.

## Enemy AI

- **Dash, and a hit that counts only after the state started.** A dash flies straight on a heading chosen once. The Great Pooper bolts and drops bombs.
- **A summon line can keep its timer**, so leaving the state and coming back early does not summon again.
- **Engine trail.** A state can show the purple plume while it lasts. The Rhino's dash uses it. Needs Steambirds Quieter 1.35.0.

## Launcher

- **Drop a JSON file on the window.** A map, a room, an AI or a formation opens in the editor that owns it.
- **Help in the editors.** F1 opens the help of that tab, with a search box.
