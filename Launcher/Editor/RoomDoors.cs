using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;
using SteambirdsProcedural;

namespace SteambirdsLauncher.Editor;

// What a click with the Door tool does at a point: it takes the marker `Door` away, or puts one when `Door` is null. `Tile` is the tile along the side (as the
// file stores it), (A, B) the tile the opening is on (the outermost one of that line) and `Thickness` the cells of wall it opens through.
internal readonly record struct DoorTarget(JsonObject? Door, Side Side, int Tile, int A, int B, int Thickness);

// The door markers of a room (`doors` of the room file) as the Map editor works on them in room mode: a click on the outer wall of the floor puts a marker there
// or takes it away, and the marker is drawn where the wall may open. A marker is `{ id, side, tile, thickness, gate }`: the side of the room it is on, the
// tile along that side (b for a door on a +u / -u side, a for a +v / -v side), how many cells of wall it opens through and how the gate in it works
// (Shared\Procedural\RoomFile.cs reads and checks them). Positions are in tiles of the document (the room is moved to the origin when it is saved).
internal static class RoomDoors
{
    private static readonly Side[] AllSides = { Side.PlusU, Side.PlusV, Side.MinusU, Side.MinusV };

    // The tile of the room a marker is on: the outermost tile of its line (the way RoomFile finds it). False when the line has no tile.
    public static bool BoundaryOf(FloorGrid floor, Side side, int tile, out int a, out int b) => RoomFile.ResolveBoundary(floor.Tiles, side, tile, out a, out b);

    // The exposed tile edge nearest to the point, as a side and a tile of it. Null when the point is not on the outer wall of a tile nor just outside it
    // (4 units outwards; inwards 4 units, or as deep as the wall of that edge is).
    public static (Side Side, int Tile)? PickEdge(FloorGrid floor, double u, double v)
    {
        (Side, int)? best = null;
        double bestDistance = double.MaxValue;
        int ca = (int)Math.Floor(u / 12), cb = (int)Math.Floor(v / 12);
        for (int a = ca - 1; a <= ca + 1; a++)
        {
            for (int b = cb - 1; b <= cb + 1; b++)
            {
                if (!floor.HasTile(a, b)) continue;
                foreach (Side side in AllSides)
                {
                    (int da, int db) = Sides.Dir(side);
                    if (floor.HasTile(a + da, b + db)) continue;
                    bool along = Sides.AlongU(side) ? v >= 12.0 * b && v <= 12.0 * (b + 1) : u >= 12.0 * a && u <= 12.0 * (a + 1);
                    if (!along) continue;
                    // how far the point is from the edge towards the inside of the tile (negative: outside of the room)
                    double inward = side switch
                    {
                        Side.PlusU => 12.0 * (a + 1) - u,
                        Side.MinusU => u - 12.0 * a,
                        Side.PlusV => 12.0 * (b + 1) - v,
                        _ => v - 12.0 * b
                    };
                    double reach = Math.Max(4.0, MapCoords.Sub * WallThickness(floor, side, a, b));
                    if (inward <= -4.0 || inward >= reach || Math.Abs(inward) >= bestDistance) continue;
                    bestDistance = Math.Abs(inward);
                    best = (side, Sides.AlongU(side) ? b : a);
                }
            }
        }
        return best;
    }

    // The cells of wall a marker opens through (1 when the file gives none).
    public static int Thickness(JsonObject door) => Math.Max(1, Json.Int(door, "thickness", 1));

    // The rectangle of an opening, in u and v: cells 1 and 2 along the side of the tile, `thickness` cells deep from the outer edge.
    public static (double U0, double V0, double U1, double V1) Opening(Side side, int a, int b, int thickness)
    {
        double u = a * MapCoords.Tile, v = b * MapCoords.Tile, size = MapCoords.Tile;
        double from = ProceduralRules.DoorFirstCell * MapCoords.Sub, to = from + ProceduralRules.DoorCells * MapCoords.Sub;
        double depth = thickness * MapCoords.Sub;
        return side switch
        {
            Side.PlusU => (u + size - depth, v + from, u + size, v + to),
            Side.MinusU => (u, v + from, u + depth, v + to),
            Side.PlusV => (u + from, v + size - depth, u + to, v + size),
            _ => (u + from, v, u + to, v + depth)
        };
    }

    // What a click at the point would do: on a marker, or on the wall of the tile side it belongs to, it takes the marker away; on another stretch of the
    // outer wall it puts one. Null: nothing happens there. The click (Toggle) and the preview under the cursor both ask this.
    public static DoorTarget? TargetAt(FloorGrid floor, JsonArray? doors, double u, double v)
    {
        // on the opening of a marker, however deep it goes
        foreach (JsonObject door in Json.Objects(doors))
        {
            if (!Sides.TryParse(Json.Str(door, "side"), out Side s)) continue;
            int t = Json.Int(door, "tile", int.MinValue);
            if (!BoundaryOf(floor, s, t, out int da, out int db)) continue;
            (double u0, double v0, double u1, double v1) = Opening(s, da, db, Thickness(door));
            if (u >= u0 && u <= u1 && v >= v0 && v <= v1) return new DoorTarget(door, s, t, da, db, Thickness(door));
        }

        if (PickEdge(floor, u, v) is not (Side side, int tile)) return null;
        // the marker goes on the outermost tile of the line, which is not always the tile under the point
        if (!BoundaryOf(floor, side, tile, out int a, out int b)) return null;
        string name = Sides.Name(side);
        JsonObject? there = Json.Objects(doors).FirstOrDefault(d => Json.Str(d, "side") == name && Json.Int(d, "tile", int.MinValue) == tile);
        return new DoorTarget(there, side, tile, a, b, there != null ? Thickness(there) : WallThickness(floor, side, a, b));
    }

    // Why the door a click would put at the target would leave the room out of the draw (None: it would not). The doors the room has take their cells
    // first, as the server reads them.
    public static DoorFault FaultOf(FloorGrid floor, JsonArray? doors, DoorTarget target)
    {
        var used = new HashSet<(int, int)>();
        foreach (JsonObject door in Json.Objects(doors))
        {
            if (!Sides.TryParse(Json.Str(door, "side"), out Side side) || !BoundaryOf(floor, side, Json.Int(door, "tile", int.MinValue), out int a, out int b)) continue;
            new RoomDoor { Side = side, BoundaryA = a, BoundaryB = b, Thickness = Thickness(door) }.Check(floor.IsWall, floor.IsFreeSub, used);
        }
        var put = new RoomDoor { Side = target.Side, BoundaryA = target.A, BoundaryB = target.B, Thickness = target.Thickness };
        return put.Check(floor.IsWall, floor.IsFreeSub, used).Fault;
    }

    // How many cells of wall the opening has to go through at this tile: the wall the floor already has there (1 to 3).
    public static int WallThickness(FloorGrid floor, Side side, int a, int b)
    {
        int count = 0;
        // from the outside in, as long as every cell of the opening is wall: at a corner, one of its two columns runs into the wall of the other side
        while (count < ProceduralRules.MaxDoorThickness &&
               new RoomDoor { Side = side, BoundaryA = a, BoundaryB = b, Thickness = count + 1 }.OpeningCells().All(c => floor.IsWall(c.Si, c.Sj)))
        {
            count++;
        }
        return Math.Max(1, count);
    }

    // Puts a door at the point, or takes the one that is there away. Returns what happened (null: nothing near enough; a text for the status bar otherwise)
    // and whether the markers changed.
    public static bool Toggle(FloorGrid floor, JsonArray doors, double u, double v, Action beforeChange, out string message)
    {
        if (TargetAt(floor, doors, u, v) is not DoorTarget target)
        {
            message = L.T("Click the outer wall of the room to put a door there or take it away.");
            return false;
        }
        beforeChange();
        if (target.Door != null)
        {
            doors.Remove(target.Door);
            message = L.T("Door taken away.");
            return true;
        }
        int n = 1;
        var ids = new HashSet<string>(Json.Objects(doors).Select(d => Json.Str(d, "id")));
        while (ids.Contains("d" + n)) n++;
        doors.Add(new JsonObject { ["id"] = "d" + n, ["side"] = Sides.Name(target.Side), ["tile"] = target.Tile, ["thickness"] = target.Thickness });
        message = L.T("Door put on the wall.");
        return true;
    }

    // The markers whose line has no tile left (the floor changed under them).
    public static List<JsonObject> Orphans(FloorGrid floor, JsonArray? doors)
    {
        var list = new List<JsonObject>();
        foreach (JsonObject door in Json.Objects(doors))
        {
            if (!Sides.TryParse(Json.Str(door, "side"), out Side side) || !BoundaryOf(floor, side, Json.Int(door, "tile"), out _, out _)) list.Add(door);
        }
        return list;
    }
}
