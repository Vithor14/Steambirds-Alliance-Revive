using System.Drawing.Drawing2D;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// The grids over the floor, and the guides that come from the floor itself: the outline of the walls, the margin kept
// clear of them, the center lines and the tile numbers. What is drawn is chosen in ViewAids.
internal sealed partial class MapCanvas
{
    private static readonly Color OutlineColor = Color.FromArgb(64, 224, 208);
    private static readonly Color MarginColor = Color.FromArgb(255, 146, 52);
    private static readonly Color CenterColor = Color.FromArgb(186, 140, 255);

    private Font? numberFont;
    private Font NumberFont => numberFont ??= new Font(Font.FontFamily, 7f);

    private Color GridInk(double share)
    {
        ViewAids aids = Aids ?? defaultAids;
        Color ink = aids.Color switch
        {
            GridColor.White => Color.White,
            GridColor.Black => Color.Black,
            GridColor.Cyan => Color.FromArgb(0, 200, 255),
            GridColor.Amber => Color.FromArgb(248, 186, 36),
            GridColor.Magenta => Color.FromArgb(232, 72, 190),
            _ => Theme.Dark ? Color.White : Color.Black
        };
        return Color.FromArgb((int)Math.Clamp(aids.Strength * 1.15 * share, 4, 255), ink);
    }

    private static readonly ViewAids defaultAids = new ViewAids();

    private void DrawGrid(Graphics g, Theme.Palette p, double u0, double u1, double v0, double v1)
    {
        ViewAids aids = Aids ?? defaultAids;
        GraphicsState state = g.Save();
        g.SmoothingMode = SmoothingMode.None;

        using (GraphicsPath? cover = aids.Coverage == GridCoverage.Everywhere ? null : CoverPath(aids.Coverage == GridCoverage.OpenFloor, u0, u1, v0, v1))
        {
            if (cover != null) g.SetClip(cover, CombineMode.Intersect);
            double tilePx = MapCoords.Tile * scale;
            bool wallTool = tool == EditorTool.Walls || tool == EditorTool.Gate || tool == EditorTool.ShieldedGate || IsBlockTool(tool);

            // The finest first, so the coarser lines are the ones on top.
            if (aids.SnapLines && SnapStep > 0)
            {
                double offset = aids.SnapToMiddle ? SnapStep / 2 : 0;
                DrawGridLayer(g, aids.Style, SnapStep, offset, GridInk(0.5), 1, 7, u0, u1, v0, v1);
            }
            if (aids.CellLines || (wallTool && tilePx >= 56)) DrawGridLayer(g, aids.Style, MapCoords.Sub, 0, GridInk(0.65), 1, 7, u0, u1, v0, v1);
            if (aids.HalfLines) DrawGridLayer(g, aids.Style, MapCoords.Slot, 0, GridInk(0.8), 1, 8, u0, u1, v0, v1);
            if (aids.TileLines) DrawGridLayer(g, aids.Style, MapCoords.Tile, 0, GridInk(1), 1, 9, u0, u1, v0, v1);
            if (aids.Heavy > 0) DrawGridLayer(g, aids.Style, MapCoords.Tile * aids.Heavy, 0, GridInk(2.4), 2, 9, u0, u1, v0, v1);
        }
        g.Restore(state);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var axis = new Pen(Color.FromArgb(120, 90, 160, 240), 1f))
        {
            g.DrawLine(axis, ScreenX(0), 0, ScreenX(0), Height);
            g.DrawLine(axis, 0, ScreenY(0), Width, ScreenY(0));
        }

        // The edge of the game grid: floor outside it is not accepted.
        using (var limit = new Pen(Color.FromArgb(150, 230, 90, 90), 1.5f) { DashStyle = DashStyle.Dash })
        {
            float x0 = ScreenX(MapCoords.MinTile * MapCoords.Tile), x1 = ScreenX((MapCoords.MaxTile + 1) * MapCoords.Tile);
            float y0 = ScreenY((MapCoords.MaxTile + 1) * MapCoords.Tile), y1 = ScreenY(MapCoords.MinTile * MapCoords.Tile);
            g.DrawRectangle(limit, x0, y0, x1 - x0, y1 - y0);
        }

        if (aids.TileNumbers) DrawTileNumbers(g, u0, u1, v0, v1);
    }

    // Lines every "step" units (shifted by "offset"). Left out when they would be closer than "minPixels".
    private void DrawGridLayer(Graphics g, GridLineStyle style, double step, double offset, Color color, int width, double minPixels,
        double u0, double u1, double v0, double v1)
    {
        if (step * scale < minPixels) return;
        double firstU = Math.Ceiling((u0 - offset) / step) * step + offset;
        double firstV = Math.Ceiling((v0 - offset) / step) * step + offset;

        if (style == GridLineStyle.Dots)
        {
            // Dots need more room than lines and more ink to be seen.
            if (step * scale < minPixels + 3) return;
            int size = width + 1;
            var dots = new List<Rectangle>();
            for (double u = firstU; u <= u1; u += step)
            {
                int x = (int)Math.Floor(ScreenX(u));
                for (double v = firstV; v <= v1; v += step) dots.Add(new Rectangle(x - size / 2, (int)Math.Floor(ScreenY(v)) - size / 2, size, size));
            }
            using var dot = new SolidBrush(Color.FromArgb(Math.Min(255, color.A * 4), color));
            if (dots.Count > 0) g.FillRectangles(dot, dots.ToArray());
            return;
        }

        if (style == GridLineStyle.Dashes)
        {
            using var dashed = new Pen(Color.FromArgb(Math.Min(255, color.A * 5 / 4), color), width) { DashPattern = new[] { 4f, 4f } };
            for (double u = firstU; u <= u1; u += step) g.DrawLine(dashed, (float)Math.Floor(ScreenX(u)), 0, (float)Math.Floor(ScreenX(u)), Height);
            for (double v = firstV; v <= v1; v += step) g.DrawLine(dashed, 0, (float)Math.Floor(ScreenY(v)), Width, (float)Math.Floor(ScreenY(v)));
            return;
        }

        using var brush = new SolidBrush(color);
        for (double u = firstU; u <= u1; u += step) g.FillRectangle(brush, (int)Math.Floor(ScreenX(u)), 0, width, Height);
        for (double v = firstV; v <= v1; v += step) g.FillRectangle(brush, 0, (int)Math.Floor(ScreenY(v)), Width, width);
    }

    // The floor tiles in view.
    private IEnumerable<(int A, int B)> TilesInView(double u0, double u1, double v0, double v1)
    {
        int a0 = MapCoords.TileOf(u0) - 1, a1 = MapCoords.TileOf(u1) + 1;
        int b0 = MapCoords.TileOf(v0) - 1, b1 = MapCoords.TileOf(v1) + 1;
        return Doc.Floor.Tiles.Where(t => t.A >= a0 && t.A <= a1 && t.B >= b0 && t.B <= b1);
    }

    // The area of the floor, or of the floor without its walls. Each rectangle is a pixel bigger to the right and down,
    // so the grid line on its far edge is drawn too.
    private GraphicsPath CoverPath(bool open, double u0, double u1, double v0, double v1)
    {
        var path = new GraphicsPath(FillMode.Winding);
        FloorGrid floor = Doc.Floor;
        int per = MapCoords.SubsPerTile;
        foreach ((int a, int b) in TilesInView(u0, u1, v0, v1))
        {
            if (!open)
            {
                Add(CellRect(a * MapCoords.Tile, b * MapCoords.Tile, MapCoords.Tile));
                continue;
            }
            for (int j = 0; j < per; j++)
            {
                int sj = b * per + j;
                int from = -1;
                for (int i = 0; i <= per; i++)
                {
                    bool free = i < per && !floor.IsWall(a * per + i, sj);
                    if (free && from < 0) from = i;
                    if (free || from < 0) continue;
                    Rectangle first = CellRect((a * per + from) * MapCoords.Sub, sj * MapCoords.Sub, MapCoords.Sub);
                    Rectangle last = CellRect((a * per + i - 1) * MapCoords.Sub, sj * MapCoords.Sub, MapCoords.Sub);
                    Add(Rectangle.Union(first, last));
                    from = -1;
                }
            }
        }
        // Nothing to cover: an empty path would cover everything.
        if (path.PointCount == 0) path.AddRectangle(new Rectangle(-10, -10, 1, 1));
        return path;

        void Add(Rectangle cell)
        {
            cell.Width++;
            cell.Height++;
            path.AddRectangle(cell);
        }
    }

    private void DrawTileNumbers(Graphics g, double u0, double u1, double v0, double v1)
    {
        if (MapCoords.Tile * scale < 52) return;
        using var brush = new SolidBrush(Color.FromArgb(150, Theme.Dark ? Color.White : Color.Black));
        int a0 = Math.Max(MapCoords.TileOf(u0), MapCoords.MinTile), a1 = Math.Min(MapCoords.TileOf(u1), MapCoords.MaxTile);
        int b0 = Math.Max(MapCoords.TileOf(v0), MapCoords.MinTile), b1 = Math.Min(MapCoords.TileOf(v1), MapCoords.MaxTile);
        for (int a = a0; a <= a1; a++)
        {
            for (int b = b0; b <= b1; b++)
            {
                g.DrawString(a + ", " + b, NumberFont, brush, ScreenX(a * MapCoords.Tile) + 2, ScreenY(b * MapCoords.Tile) - NumberFont.Height - 1);
            }
        }
    }

    // ------------------------------------------------------------------ guides that come from the floor

    private void DrawWallGuides(Graphics g, double u0, double u1, double v0, double v1)
    {
        if (Aids == null || (!Aids.WallOutline && Aids.WallMargin <= 0)) return;
        // Too small to tell the cells apart.
        if (MapCoords.Sub * scale < 3) return;

        FloorGrid floor = Doc.Floor;
        int per = MapCoords.SubsPerTile;
        double margin = Aids.WallMargin;
        float band = (float)(margin * scale);
        var edges = new List<(Point From, Point To)>();
        using var fill = new GraphicsPath(FillMode.Winding);

        foreach ((int a, int b) in TilesInView(u0, u1, v0, v1))
        {
            for (int i = 0; i < per; i++)
            {
                for (int j = 0; j < per; j++)
                {
                    int si = a * per + i, sj = b * per + j;
                    if (floor.IsWall(si, sj)) continue;
                    bool left = !floor.IsFreeSub(si - 1, sj), right = !floor.IsFreeSub(si + 1, sj);
                    bool down = !floor.IsFreeSub(si, sj - 1), up = !floor.IsFreeSub(si, sj + 1);
                    Rectangle cell = CellRect(si * MapCoords.Sub, sj * MapCoords.Sub, MapCoords.Sub);
                    if (left) edges.Add((new Point(cell.Left, cell.Top), new Point(cell.Left, cell.Bottom)));
                    if (right) edges.Add((new Point(cell.Right, cell.Top), new Point(cell.Right, cell.Bottom)));
                    if (up) edges.Add((new Point(cell.Left, cell.Top), new Point(cell.Right, cell.Top)));
                    if (down) edges.Add((new Point(cell.Left, cell.Bottom), new Point(cell.Right, cell.Bottom)));

                    if (margin <= 0) continue;
                    if (left) fill.AddRectangle(new RectangleF(cell.Left, cell.Top, band, cell.Height));
                    if (right) fill.AddRectangle(new RectangleF(cell.Right - band, cell.Top, band, cell.Height));
                    if (up) fill.AddRectangle(new RectangleF(cell.Left, cell.Top, cell.Width, band));
                    if (down) fill.AddRectangle(new RectangleF(cell.Left, cell.Bottom - band, cell.Width, band));
                    // An outer corner: the wall is only across the corner of the cell.
                    if (!left && !up && !floor.IsFreeSub(si - 1, sj + 1)) fill.AddRectangle(new RectangleF(cell.Left, cell.Top, band, band));
                    if (!right && !up && !floor.IsFreeSub(si + 1, sj + 1)) fill.AddRectangle(new RectangleF(cell.Right - band, cell.Top, band, band));
                    if (!left && !down && !floor.IsFreeSub(si - 1, sj - 1)) fill.AddRectangle(new RectangleF(cell.Left, cell.Bottom - band, band, band));
                    if (!right && !down && !floor.IsFreeSub(si + 1, sj - 1)) fill.AddRectangle(new RectangleF(cell.Right - band, cell.Bottom - band, band, band));
                }
            }
        }

        GraphicsState state = g.Save();
        g.SmoothingMode = SmoothingMode.None;
        if (margin > 0 && fill.PointCount > 0)
        {
            // The band of a wide margin reaches past its cell: it is kept on the open floor.
            using GraphicsPath open = CoverPath(true, u0, u1, v0, v1);
            GraphicsState clipped = g.Save();
            g.SetClip(open, CombineMode.Intersect);
            // Stripes, not a flat tint: a tint disappears on an orange floor.
            using var stripes = new HatchBrush(HatchStyle.WideUpwardDiagonal, Color.FromArgb(175, 255, 236, 214), Color.FromArgb(85, MarginColor.R, 40, 20));
            g.FillPath(stripes, fill);
            g.Restore(clipped);
        }
        if (Aids.WallOutline)
        {
            using var pen = new Pen(Color.FromArgb(235, OutlineColor), MapCoords.Sub * scale >= 12 ? 2f : 1f);
            foreach ((Point from, Point to) in edges) g.DrawLine(pen, from, to);
        }
        g.Restore(state);
    }

    // The two lines through the middle of the floor: what a symmetric room is built around.
    private void DrawCenterLines(Graphics g, Theme.Palette p)
    {
        if (Aids?.CenterLines != true || !Doc.Floor.GetBounds(out int minA, out int maxA, out int minB, out int maxB)) return;
        double u = (minA + maxA + 1) * MapCoords.Tile / 2, v = (minB + maxB + 1) * MapCoords.Tile / 2;
        float x = ScreenX(u), y = ScreenY(v);
        using var pen = new Pen(Color.FromArgb(215, CenterColor), 1.4f) { DashPattern = new[] { 9f, 4f, 2f, 4f } };
        float top = ScreenY((maxB + 1) * MapCoords.Tile + MapCoords.Slot), bottom = ScreenY(minB * MapCoords.Tile - MapCoords.Slot);
        float left = ScreenX(minA * MapCoords.Tile - MapCoords.Slot), right = ScreenX((maxA + 1) * MapCoords.Tile + MapCoords.Slot);
        g.DrawLine(pen, x, top, x, bottom);
        g.DrawLine(pen, left, y, right, y);
        DrawLabel(g, p, L.F("center u {0}", Short(u)), x + 4, top, CenterColor);
        DrawLabel(g, p, L.F("center v {0}", Short(v)), right + 4, y - 7, CenterColor);
    }
}
