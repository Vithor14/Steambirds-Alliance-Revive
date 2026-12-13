using System;

namespace SteambirdsShared;

// Which way a gate piece or a destroyable wall of a dungeon faces when nothing says otherwise.
//
// They face 0 (world +y). Their art sits diamond-wise at the spin of the cave floor tile (315, the map's +v), and 0 squares it with the
// cells of the row: the client's floor tile is turned 45 degrees, and so is the map editor's grid. A "rot" of the gate or of the
// position replaces this.
// A laser gate is the exception: it fires out of its sides, so it keeps the tile's spin and its beam runs along its row.
// The server spawns with these and the map editor draws and places with them.
public static class GateFacing
{
    public const float Walls = 0f;
    public const float LaserGates = 315f;

    // How a piece of a gate faces. "unit" = the game unit (the "template" of the gate's type).
    public static float Of(string? unit) => Has(unit, "lasergate") ? LaserGates : Walls;

    // The unit is a destroyable wall, so it faces like a gate piece also when it is placed on its own (the Enemy tool of the editor).
    public static bool IsWallUnit(string? unit) => DungeonWalls.IsWall(unit) || Has(unit, "destroyablewall") || Has(unit, "destructiblewall");

    private static bool Has(string? unit, string part) => unit != null && unit.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
}
