namespace SteambirdsShared;

// Which way a gate piece of a dungeon faces (the stone walls of The Dig, the pink boxes of Meowza).
//
// The client's floor tile is turned 45 degrees counter-clockwise (GroundPlacementEntry), which is 315 in the map's
// clockwise angles, so the cave rocks drawn on that tile point along the corridor. A gate piece is an ordinary unit:
// rotation 0 points at world +y, 45 degrees off those rocks, and the barricade sits diamond-wise across the tunnel.
// 315 points along +v, the same spin as the tile, so the piece lines up with the walls beside it.
// The map editor draws the piece at this angle too (MapCoords.CanvasAngle of it is 0: picture-up is +v).
public static class GateFacing
{
    public const float Degrees = 315f;
}
