# Steambirds Alliance Revive 0.18.1

**Status: not released.** Changes for 0.18.1 go here until the release.

Base: 0.18.0 (20/12/2026). Client **201219.1413**. Steambirds Quieter **1.42.1**.

## Map editor: grids, guides and snapping

- **A bar over the top right corner of the map** switches the grid, the rulers, your guides and snapping, and opens a panel with
  every setting (also View > Grids and guides). Everything is drawn by the editor only: nothing goes into the map file.
- **Grid:** lines at tiles, half tiles, wall cells or the snap step; over the whole view, the floor or only the open floor (it stops
  at the walls); solid, dashed or dots, in six colors, with a strength, a heavier line every few tiles and tile numbers.
- **Guides:** rulers, guide lines dragged out of them (kept per map and per room), wall outline, a striped margin beside the walls,
  center lines of the floor and a crosshair.
- **Snapping:** steps of 0.25 to 12 u, the middle of the cells, and catching on guides, on the u or v of other objects (on by
  default) and on wall edges. Shift keeps one axis while dragging, Ctrl does not snap. A readout follows the cursor while dragging.
- **Measure tool** (M): the distance between two points in u and tiles.
- Presets (Default, Wall work, Precise placement, Clean view), keys G, R, H and X, a help topic and Portuguese texts.
- **Fixed:** dragging an object or a gate slowly when zoomed in barely moved it.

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
