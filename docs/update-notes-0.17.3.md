# Steambirds Alliance Revive 0.17.3

**Status: not released.** Changes for 0.17.3 go here until the release.

Base: 0.17.2 (16/12/2026). Client **201219.1413**. Steambirds Quieter **1.39.0** (was 1.38.0).

## Fixes

- **Alpha Dog shield.** The Star Dog leader's formation shielded him while a piece named `m1` was alive. A counted member has no piece of that name (the dogs are `m1#1` through `m1#8`), so the link never fired and the leader had no shield. The shield now holds while any dog of that role is alive.
- **Spanish and French Mission Transport sign.** The game's own translation wrote a text tag as `<size = 100%>`, which the game cannot read, so the sign over the carrier showed the tag itself. Steambirds Quieter 1.38.0 puts such tags right as the game reads its texts (`TextTagFix.cs`). Every player needs the new plugin.
- **Settings pages cut off without a scroll bar.** With the launcher opened maximized, Server > Network and multiplayer showed no scroll bar and cut off its last part (*Other*). The settings pages now work the scroll bar out again when they come on screen.

## Client

- **Chat filter can be turned off.** The game replaces words from its own lists (`banned_words_en-US`, `banned_words_es` and `banned_words_fr` in the configBinary) in chat lines of a pilot whose rank is above 0, and in the bubbles over other planes. Letter case does not matter, and a listed word also matches inside a longer word. One message is swapped for one substitute, picked from the message: squawk or quack, and in English also squawking, quacking, squawked or quacked. The same switch is already in the game, Options > Interface > Chat Profanity Filter, and it starts on. Client > Quieter > Chat > **Filter chat** (Steambirds Quieter 1.39.0, on) leaves that as it is. Off, nothing is replaced while the game is open, and the Options switch reads off. Chinese has the Options switch and no word list, so nothing is replaced in that language. The launcher switch needs the new plugin.

## Map editor

- **Flying-in time on Selection.** Under Delay after that, the Selection tab says how many seconds a unit that flies in takes to reach its point. The time uses its flying-in speed and its own speed: full speed for the first 70 units, then it slows down over the last 30, the same way the server flies it (`Shared\Maps\ArriveDirections.cs`). A unit that does not fly in says it appears at its point.

- **Test loadout can max the pilot, level by level.** Tools > Test loadout has **God items** (on when nothing was saved: `engine_god` and `armor_god`; the game marks them obsolete and the list offers them anyway) and a **Plane upgrades** card. Each plane upgrade has a level, from 0 up to the plane's cap, and the line under the name is the percent that level adds to each stat (a multiplier above 1 stacks in a straight line, so ×1.01 fifty times is +50%; a multiplier of 1 or less compounds; a flat bonus is points, not a percent). Upgrades that change the same stat share the cap, and `upgrade_god` keeps it when every level is at the cap. **All at the cap** and **Clear levels** set the whole list. The guns stay tier 10, or whatever the loadout picked. The choice is `maptest\loadout.json` `upgrades` (id to level). A missing file still means god items and every upgrade at the cap.

## Enemy AI

- **Visual effects and engine trails in the simulator.** The simulator draws the visual effect a state turns on, and the shield look while the shield is up, with the picture of that effect at the size the export measured (half the side of the picture, in world units, centered on the unit and turned with it). A shield with no look draws no bubble. The engine trail of the state (`darkSmoke` or `darkSmokeSlow`) leaves puffs from the unit's smoke mounts (`particlePositions`), at the size, life, speed and rate of the game's particle systems. `darkSmoke` leaves a puff every 0.1 units; `darkSmokeSlow` leaves 12 a second. A unit with no mount of that plume leaves them from one point behind it, as the plugin does. The puffs stay where they were left and shrink away, at the width of the smoke mesh. The smoke material adds a gray emission, so the trail stays visible on the dark grid. Restarting the test clears the puffs.

- **Route is finished.** A transition can wait until a route flown once has reached its last point (`routeDone`). The Buried Guardian uses it for the stop at the end of the tunnel. The simulator never finishes a route.

## The Dig

- **Repair drones shoot the drill.** A repair drone no longer restores health by standing in the drill's circle, and it no longer circles into the hull. After a pilot flies into the drone's green circle, it goes to a point just inside its gun's reach (about 6.5, the `main` mount reaches 8; never closer than `drillGreenCircleOnTheDrill`) and holds there, aimed at the drill. It fires its own green gun (`leisurelyBullet`). Those shots are the heal: `drillHealthRestoredEachSecond` while they are hitting (50 on the shipped map). The drone still spends its own health for each point (`drillDroneHealthSpentPerHealPoint`, 0.3 on the shipped map) and is destroyed when that runs out. When the drill is at full health, the drone flies straight to the start of the route and vanishes. It does not turn back if the drill is hurt again. The mount named `healgun` sits off the map and is not fired.
- **After the drill is destroyed.** The players stay in the map for 18 seconds (was 8) before they go back to the Nexus.
- **Spawns clear of a pilot.** A grunt or a spotter that would appear within 24 units of a living pilot is moved up the tunnel, so it appears 36 units ahead of that pilot. Mines stay on the map point. Turrets stay on their towers and bosses stay where the map puts them.

- **Buried Guardian shields, then bombs and turret shots.** While it backs down the tunnel it raises the shield paint for 15 seconds at 90, 80, 70, 60 and 50 percent of its health, once each, and does not shoot during that. The times are the old config's `toggle_safety`. At the end of its route it stops, and the drill stops behind it. From then on it launches the turrets' missile at the drill every 7 seconds (at most two) and a magnet bomb 8 units behind it, toward the drill, every 10 seconds (at most two).
- **Spawn times follow the drill.** In a room that wakes when the drill enters it, the clock starts at the room's `minV`. The drill moves at 1 unit a second straight up +v, so the seconds until it reaches a point are that point's v minus the room's start. Grunts appear 14 seconds before that, spotters 2 seconds before the drill draws level with them, and mines and turrets 20 seconds before. A wait that would be negative is left off, so the unit appears when the room wakes. Grunts, spotters and mines that were listed on the Entrance (that room wakes when a pilot comes in) and stood in a later cave now belong to the cave they stand in, so their clock is the drill. The time the drill spends chewing a wall is not part of the wait.

## Open world

- **Generated island names.** The original islands were named on the server (Albatross Island, Cassin's Guyot, Graham Peninsula). The client never stored that list, and the portal drew the server's name with the players and the limit, as in "Graham Peninsula (6/60)". Server > Open world > World settings > **Generated island name** (`world.json` `generatedName`, off by default) builds a name in that style from the world seed (`Shared\Maps\IslandNames.cs`). The same seed always gives the same name; a new seed gives a new one. Players see it on the Nexus portal, in the island mission ("Free <name> from Imperial control") and on the friend list. Off, the written World name is used, as before. The line under the map shows the name of the current seed. An older `world.json` gains the switch, off, the next time the server or the Open world page starts.
