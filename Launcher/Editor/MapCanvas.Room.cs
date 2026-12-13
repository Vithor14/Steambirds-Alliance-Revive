using System.Drawing.Drawing2D;
using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;
using SteambirdsProcedural;

namespace SteambirdsLauncher.Editor;

// Room mode of the canvas (the document is a room of a procedural dungeon, RoomDocument.cs): the door markers drawn where the outer wall may open, and the neighbor
// the generator could hang on a door (RoomGhosts), drawn translucent next to the room. The Door tool is in MapCanvas.cs (PlaceWithTool).
internal sealed partial class MapCanvas
{
    private static readonly Color DoorColor = Color.FromArgb(76, 175, 80);
    private static readonly Color DoorRemoveColor = Color.FromArgb(230, 70, 70);
    private static readonly Color DoorFaultColor = Color.FromArgb(255, 152, 0);
    private RoomGhost? ghost;

    // A neighbor to show next to the room (null: none). Its tiles are in the frame the room has when it is saved (its lowest tile at 0, 0).
    public RoomGhost? Ghost
    {
        get => ghost;
        set
        {
            ghost = value;
            Invalidate();
        }
    }

    // The ghost is drawn in the frame of the saved room: the document may have its floor anywhere.
    private (int A, int B) GhostOrigin() => Doc.Floor.GetBounds(out int minA, out _, out int minB, out _) ? (minA, minB) : (0, 0);

    private RectangleF TileScreenRect(int a, int b)
    {
        float left = ScreenX(12.0 * a), right = ScreenX(12.0 * (a + 1));
        float top = ScreenY(12.0 * (b + 1)), bottom = ScreenY(12.0 * b);
        return new RectangleF(left, top, right - left, bottom - top);
    }

    private void DrawGhost(Graphics g)
    {
        if (ghost == null || Doc.Room == null || Doc.Floor.TileCount == 0) return;
        (int offA, int offB) = GhostOrigin();
        using var fill = new SolidBrush(Color.FromArgb(70, 120, 170, 255));
        using var corridor = new SolidBrush(Color.FromArgb(70, 255, 200, 90));
        using var outline = new Pen(Color.FromArgb(150, 120, 170, 255), 1.2f);
        foreach ((int a, int b) in ghost.Corridor)
        {
            RectangleF r = TileScreenRect(a + offA, b + offB);
            g.FillRectangle(corridor, r);
            g.DrawRectangle(outline, r.X, r.Y, r.Width, r.Height);
        }
        foreach ((int a, int b) in ghost.NeighborTiles)
        {
            RectangleF r = TileScreenRect(a + offA, b + offB);
            g.FillRectangle(fill, r);
            g.DrawRectangle(outline, r.X, r.Y, r.Width, r.Height);
        }
    }

    // An opening on the screen (RoomDoors.Opening: v goes up in the map and down on the screen).
    private RectangleF OpeningScreenRect(Side side, int a, int b, int thickness)
    {
        (double u0, double v0, double u1, double v1) = RoomDoors.Opening(side, a, b, thickness);
        return RectangleF.FromLTRB(ScreenX(u0), ScreenY(v1), ScreenX(u1), ScreenY(v0));
    }

    // The Door tool's preview of what a click would do here: a see-through door on the stretch of wall that would open (orange, with the reason, when that
    // door would leave the room out of the draw), or a cross on the door that would be taken away.
    private void DrawDoorPreview(Graphics g, Theme.Palette p)
    {
        if (Doc.Room == null) return;
        JsonArray? doors = Json.ArrOrNull(Doc.Root, "doors");
        if (RoomDoors.TargetAt(Doc.Floor, doors, hoverU, hoverV) is not DoorTarget target) return;
        RectangleF r = OpeningScreenRect(target.Side, target.A, target.B, target.Thickness);
        SmoothingMode before = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (target.Door == null)
        {
            DoorFault fault = RoomDoors.FaultOf(Doc.Floor, doors, target);
            bool fine = fault == DoorFault.None;
            using var fill = new SolidBrush(Color.FromArgb(fine ? 120 : 150, fine ? DoorColor : DoorFaultColor));
            using var outline = new Pen(fine ? Color.White : DoorFaultColor, fine ? 1.5f : 2.5f) { DashStyle = DashStyle.Dash };
            g.FillRectangle(fill, r);
            g.DrawRectangle(outline, r.X, r.Y, r.Width, r.Height);
            if (!fine)
            {
                string why = L.T(fault switch
                {
                    DoorFault.OpeningNotWall => "Left out of the draw: no wall here",
                    DoorFault.SharedCells => "Left out of the draw: it shares wall with another door",
                    _ => "Left out of the draw: no free floor behind the wall"
                });
                // under the door, and inside the view
                float wide = g.MeasureString(why, LabelFont).Width;
                DrawLabel(g, p, why, Math.Max(2f, Math.Min(r.X, Width - wide - 2)), Math.Min(r.Bottom + 6, Height - 20), DoorFaultColor, always: true);
            }
        }
        else
        {
            using var fill = new SolidBrush(Color.FromArgb(140, DoorRemoveColor));
            using var outline = new Pen(DoorRemoveColor, 2f);
            g.FillRectangle(fill, r);
            g.DrawRectangle(outline, r.X, r.Y, r.Width, r.Height);
            // the cross stays big enough to be seen on a thin door, zoomed out
            float half = Math.Max(8f, Math.Min(r.Width, r.Height) * 0.55f), x = r.X + r.Width / 2f, y = r.Y + r.Height / 2f;
            using var under = new Pen(Color.White, 6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var over = new Pen(DoorRemoveColor, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            foreach (Pen pen in new[] { under, over })
            {
                g.DrawLine(pen, x - half, y - half, x + half, y + half);
                g.DrawLine(pen, x - half, y + half, x + half, y - half);
            }
        }
        g.SmoothingMode = before;
    }

    private void DrawDoors(Graphics g)
    {
        if (Doc.Room == null) return;
        using var fill = new SolidBrush(Color.FromArgb(220, DoorColor));
        using var outline = new Pen(Color.White, 1.5f);
        foreach (JsonObject door in Json.Objects(Json.ArrOrNull(Doc.Root, "doors")))
        {
            bool known = Sides.TryParse(Json.Str(door, "side"), out Side side);
            if (!known) continue;
            bool onFloor = RoomDoors.BoundaryOf(Doc.Floor, side, Json.Int(door, "tile"), out int a, out int b);
            if (!onFloor) continue;
            RectangleF r = OpeningScreenRect(side, a, b, RoomDoors.Thickness(door));
            g.FillRectangle(fill, r);
            g.DrawRectangle(outline, r.X, r.Y, r.Width, r.Height);
            if (ShowLabels && scale >= 4) g.DrawString(Json.Str(door, "id"), Font, Brushes.White, r.Right + 2, r.Y);
        }
    }
}
