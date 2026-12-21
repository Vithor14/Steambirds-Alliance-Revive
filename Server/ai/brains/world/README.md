# AIs of the open world

Last reviewed: 20/12/2026.

Put here the AI files made for units of the open world (`Server\world.json`). A unit nobody picked an AI for runs the one AI of this
folder whose `units` list names it; with none, the default AI of Settings > Units (`generic\generic_chase.json` until the host picks
another). A host can choose another AI for any unit in Server > Open world. See `Server\ai\README.md`.

Every file here is a reconstruction (the original AI is not in the game files), and its `description` says what a watcher sees.
Since 0.13.0 the folder holds the AIs of 20 world bosses (`<unit>_ai.json`: crawler, gargantua, hypnotist, jester, kaiju, kaiju3B,
kraken, notra, pharaoh, phoenix5, raceboss, raijin, raijin3B, solarissun, spiderboss, sprinkles, tank, teslahq, thunderboss and
thunderboss3B). Each one goes through the gun groups its unit data names, one state per group, and fires everything, faster, near the end
of the boss's health.

Two of them have a fight made for them:

- **Kai** (`kaiju`, since 0.18.0): `kaiju_ai` and the `kaiju*_ai` units it summons (the Hydrosphere, the Timed Bombs, the Tidal
  Cannons and Destroyers, the bubbles of the Breathing Vortex, the grenade hands, the orbs and the spear missiles).
- **The Time Ghost** (`clockboss`, since 0.16.0): `time_ghost_ai` with the `time_ghost` formation (`..\..\formations\world\time_ghost.json`),
  `time_ghost_number_ai` for its twelve numbers and `time_ghost_hour_ai` / `time_ghost_minute_ai` for its hands.
