# Steambirds Alliance Revive 0.16.0

**Status: released (14/12/2026).** English notes for GitHub. Full log: `docs/notes/update-notes-0.16.0.md`.

On top of 0.15.1 (11/12/2026). Client **201219.1413** is unchanged. Plugin **Steambirds Quieter 1.36.0**: PLAY installs it.

## Tutorial

- **Missions 2 to 5** follow the First Mission, with two new dungeons: the **Forward Base** and the **Catipede Nest** (both can be procedural).
- **The other three Training Grounds** are in: the second walker training and the two plane trainings.

## Open world

- **Dungeon carriers can drop from enemies** players shoot down. The host sets it in Server > Maps and dungeons > Open world carriers; the timer stays the default.
- Summoned units whose summoner is gone no longer pile up, and a dungeon never has two carriers.

## Enemies

Every fight below is a reconstruction.

**New:** Alpha Dog, Base Commander, Beta Dog, Brother Bomber, Bureaucat, Catipede Guard, Com Grenadier, Com Platform, Depot Guardian, Disciple of Bast, Disinfector, Estate Guard, Firefly, Ghost Train, Greyhound, Guard Cat, Hunter Crawler, Hyena, Laser Cannon, Laser Eye, Laser Turret, Max-Terrier, Mini-Terrier, Nefarious Lobber, Noble Crawler, Robo Bomber, Robot Snake, Slave Driver, Slave Worker, Terrier Carrier, Wraith, Zombie, Zombie Herder.

**Changed:** Bomb Kitten, Dark Squid, Ghost Ship, Guard Turret, Irish Setter, Pufferfish, Setter Master, Skull, Time Ghost, Zookeeper.

## Enemy AI and Formation

- Formations can have states and send signals to their pieces, and a follower can leave its place.
- New: thrown units, wandering around another place, "summoner died", guns that take turns, sending summons away, healing, and units that come alone.
- The simulator draws the shots as the game does.

## Map and room editors

- Destroyable gate and shielded gate blocks.
- Change the room of several enemies at once, Auto rooms, and free enemies.
- The room list shows the game's art, and the Door tool shows what a click will do.

## Launcher

- Save all lists the unsaved files, also when closing. The Server tab's side menu scrolls.

## Updating from 0.15.1

An update never replaces your files. To get the new behavior of the changed units, delete these files and `server\defaults-delivered.txt`, then start the launcher:

- in `server\ai\brains\world\`: `gridboss_ai`, `gridleader`, `ninjaa_ai`, `pufferfish_ai`, `squid_ai`, `lasership_ai`, `lasershipleader_ai`, `world_formation_turret`, `formation_ghostship_m8` (all `.json`);
- `server\ai\formations\world\ghostship.json`.
