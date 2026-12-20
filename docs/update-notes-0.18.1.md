# Steambirds Alliance Revive 0.18.1

**Status: not released.** Changes for 0.18.1 go here until the release.

Base: 0.18.0 (20/12/2026). Client **201219.1413**. Steambirds Quieter **1.42.1**.

## Enemy AI: the original boss scripts

- **The boss scripts the game shipped with until May 2019 are in the project as AIs** (`Server\ai\brains\original\`, ids
  `orig_190510_<unit>`): shields at health marks, their summons and their gun switches, for SN-Z, the Ice Boss, Sprinkles, High
  Priestess Tiffany, Dr. Notra, the Hypnotist, the eye, the spider boss, the two phoenixes, The Grinder, the Turbine King, the Bomb Maker,
  the three Solaris units, both banshee leaders, the Buried Guardian, the noble of the tutorial missions and the two dragon snake heads,
  plus the node master, the moon and the goliath missile they use. Movement and attacks are not in the scripts and are borrowed; each
  file's description says from where. Reconstructed from the scripts, not played.
- **Where they run:** the fire dungeon's two phoenixes, The Grinder and the big poison head of the snake dungeon now run theirs (they had
  a generic AI). Bosses that already have an AI of ours keep it; the original one is in the AI lists as another choice. In the open world an
  original AI runs by itself only for a unit with no AI in `brains\world`.
- **Summon lines** can be a ring measured from the unit's nose (`relative`) and can wait until the player is on a side and close enough
  (`arcFrom`, `arcTo`, `within`), in the server, the simulator and the Enemy AI tab (Summons), in English and Portuguese.
