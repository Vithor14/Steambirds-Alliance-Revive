# Steambirds Alliance Revive 0.20.0

**Status: not released.** English notes for GitHub. Full log: `docs/notes/update-notes-0.20.0.md`.

On top of 0.19.0. Client **201219.1413**. Plugin **Steambirds Quieter 1.44.0**: PLAY installs it.

## Play

- **Enemies use the game's own rules:** slow, confuse, burn and the other status effects now work on them, units that cannot be confused are no longer stunned, new enemies take no damage for a second or two (they glow) and some regenerate.
- **Enemies can change size, opacity and tint** when a map's AI asks for it (needs the updated Steambirds Quieter plugin, which PLAY installs).
- **Open world:** no group spawns beside your plane, enemies the game leashes turn back when you pull them too far, enemies far from every pilot stand still until someone comes near (the game's own rule), and hosts get a home leash distance, an island timer (it warns you in the chat first) and a difficulty option, both off.
- **Portals:** live player counts on the Rebel City and world portals; a dungeon run takes no more pilots than its limit; the carrier of an item stays 30 seconds.
- **Bosses:** every boss, miniboss and boss part takes less damage the more pilots fly near it (the game's own ladder), and a host can change it unit by unit in Settings > Units. The Meowza fights go for the pilot with the best equipment, as the old Meowza did.
- **Mines:** the blast of the engineer's and the raptor's mines slows the enemies it reaches, more at a higher mine level.
- **Social:** each flockmate near you gives your plane up to 10% more XP (50% at most), trades in the open world cost a token, the chat has a speed limit that tells a spammer their lines are being dropped, and a friend can join you with Join Server even in a full open world, dungeon run or Rebel City.

## Editors

- **Enemy AI:** a long list of new things an AI can do, taken from the game's own scripts (damage taken per state, health changes, markers, variables, words between units that a map script can hear, which pilot to go for, random ways out, bullet speed and reach, the look of a state), and a strip with the game's rules for the unit you edit.
- **Unit types:** the fields the server already read now have a place in the editors, in the map editor's Unit types page and in a *More settings* part of the Enemy types list: passes through walls, boss minion, aim lead, how close it comes and when it starts attacking, the status paint, the wreck of a death with its effects, and the game's own rules for the unit (regeneration, seen by the AI, never freezes, counts as a kill, immune to effects), each with the game's value beside it.
- **Weapons:** the weapon list is now a card for each mount, with its color in the simulator, its element (Burn, Slow, Lightning...) and, when you open it, its strength, scatter, turn, piercing and the rest of what the game does with the bullets; buttons pick all, none, the inverse or one element, and a wide view gives the editor the whole window. The simulator scatters, turns and pierces its shots the same way.
- **Map editor:** a *Hints* tab to add the game's own hints, bubbles, conversations and fireworks to a map, and a script action to start the auto-teleport.

## Launcher and server

- **New settings pages:** Server > Quests, *Home leash*, *Freeze*, *Difficulty*, *Hints and events* in Open world, *Difficulty*, *Joining* and *Freeze at* in Maps and dungeons, and *Currency packages* in Store (off by default).
- **Settings > Units:** a *Role* column (boss, miniboss, boss part, spawn, common) and a *Crowd resistance* column, so a host can give any unit the game's ladder, none, or a formula of their own, without touching a dungeon or the world.
- **Portuguese** texts for everything new.
- **A lighter server tick** in a busy open world: about 40% faster and about fifty times less memory allocated per tick.
- **The Enemy AI tab opens about half a second faster**, and the checks of the AI and formation files are in Portuguese too.

## Updating from 0.19.0

The update brings the release's maps, enemy AI, formations, rooms and loot tables. If you changed one of them, your copy goes to `server\_backup\update-<date>`. Your settings stay, and your older settings files get the new keys with their comments.
