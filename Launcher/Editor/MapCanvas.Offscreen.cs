using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// What another view can ask the canvas to draw of its document (the pictures of the rooms in the Room editor).
[Flags]
internal enum MapLayers
{
    None = 0,
    Art = 1,        // the floor and the walls with the game's pictures
    Gates = 2,      // the gates, destroyable and shielded walls among them
    Units = 4,      // the enemies, turned the way they face
    Effects = 8,    // how the others are drawn: with the contrast, shadow, outline and edge light of View > Floor and wall look
    Plan = 16       // the floor and the walls in two plain colors (instead of Art)
}

// The canvas as a painter for another view: it draws the layers asked into that view's Graphics, at that view's zoom and position, and nothing else
// (no background, grid or editor marks). The canvas is never shown.
internal sealed partial class MapCanvas
{
    // The two colors of a plain floor plan.
    internal static readonly Color PlanFloor = Color.FromArgb(104, 116, 136);
    internal static readonly Color PlanWall = Color.FromArgb(62, 66, 84);

    // The rings around the units (collision size in the color of the role). Off, only the units of a wave keep theirs (dotted).
    public bool ShowUnitRings { get; set; } = true;

    // The smallest a unit is drawn, in pixels across (0 = its real size): in a small picture most units would be specks.
    public float MinUnitPixels { get; set; }

    // "pixelsPerUnit" is the zoom and "origin" is where the point u = 0, v = 0 of the map falls; "view" is the size of the target.
    public void PaintLayers(Graphics g, Size view, double pixelsPerUnit, PointF origin, MapLayers layers)
    {
        Size = view;
        scale = pixelsPerUnit;
        centerU = (view.Width / 2.0 - origin.X) / pixelsPerUnit;
        centerV = (origin.Y - view.Height / 2.0) / pixelsPerUnit;

        GraphicsState state = g.Save();
        looks.Clear();
        EnsureStyle();
        if ((layers & (MapLayers.Art | MapLayers.Plan)) != 0)
        {
            double u0 = MapU(0), u1 = MapU(view.Width), v1 = MapV(0), v0 = MapV(view.Height);
            bool gates = (layers & MapLayers.Gates) != 0;
            g.SmoothingMode = SmoothingMode.None;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.InterpolationMode = InterpolationMode.Bilinear;
            if ((layers & MapLayers.Art) != 0)
            {
                DrawFloor(g, style!, u0, u1, v0, v1);
                DrawWalls(g, style!, u0, u1, v0, v1, gates);
            }
            else
            {
                DrawPlan(g, u0, u1, v0, v1, gates);
            }
        }

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.InterpolationMode = InterpolationMode.Bilinear;
        foreach (MapObject item in Objects())
        {
            bool wanted = item.Kind == ObjectKind.Gate ? (layers & MapLayers.Gates) != 0 :
                item.Kind == ObjectKind.Unit && (layers & MapLayers.Units) != 0;
            if (wanted) DrawObject(g, Theme.P, item);
        }
        g.Restore(state);
    }

    // The floor and the walls in the two colors of a plan, with what the look adds to them (the game's pictures are left out).
    private void DrawPlan(Graphics g, double u0, double u1, double v0, double v1, bool gates)
    {
        ColorMatrix floorMatrix = FloorMatrix(null);
        var plain = new FloorStyle
        {
            FloorColor = Recolor(PlanFloor, floorMatrix),
            WallColor = Look.WallContrast > 0 ? Recolor(PlanWall, WallMatrix()) : PlanWall
        };
        bool pictures = UsePictures;
        UsePictures = false;
        DrawFloor(g, plain, u0, u1, v0, v1);
        DrawWalls(g, plain, u0, u1, v0, v1, gates);
        UsePictures = pictures;
    }
}
