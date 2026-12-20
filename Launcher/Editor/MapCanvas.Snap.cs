using System.Drawing.Drawing2D;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// Where a placed or moved position lands. Each axis takes the nearest thing within a few pixels, in this order: one of
// the user's guides, another object's position (alignment), a wall edge; with none near, the snap step (its corners or
// the middle of its cells). Ctrl held, or snapping switched off, leaves the position where the cursor is.
// What the position caught on is kept as "marks" and drawn, so it is clear why it landed there.
internal sealed partial class MapCanvas
{
    private enum SnapKind { Guide, Object, Wall }

    // A line that explains a snap: at u (vertical) or v; "from" and "to" say how far it is drawn along the other axis.
    private readonly record struct SnapMark(SnapKind Kind, bool Vertical, double At, double From, double To);

    private readonly List<SnapMark> marks = new List<SnapMark>();
    private PointF dragOrigin;     // where the dragged object was when the drag started (Shift keeps one axis)
    private SizeF areaSize;        // the size of the area being dragged, as it will be made (DrawToolPreview)

    private static readonly Color AlignColor = Color.FromArgb(255, 84, 196);

    // The grids, guides and snapping chosen in the editor. Null for the canvases that only make pictures.
    public ViewAids? Aids { get; set; }

    // Step objects snap to when they are placed or moved (0 = free).
    public double SnapStep => Aids?.SnapStep ?? 0.5;

    private bool Snapping => (Aids?.SnapOn ?? true) && (ModifierKeys & Keys.Control) == 0;

    // The snap step alone, on one value.
    private double Snap(double value)
    {
        double step = SnapStep;
        if (step <= 0 || !Snapping) return value;
        double offset = Aids?.SnapToMiddle == true ? step / 2 : 0;
        return Math.Round((value - offset) / step, MidpointRounding.AwayFromZero) * step + offset;
    }

    // The same with guides, alignment and walls. "moving" are the objects being placed or moved: they are not aligned to.
    private (double U, double V) SnapPoint(double u, double v, IReadOnlyList<MapObject>? moving = null)
    {
        marks.Clear();
        if (!Snapping) return (u, v);
        double su = Snap(u), sv = Snap(v);
        if (Aids == null) return (su, sv);

        // A few pixels, and never so much of the map that a zoomed-out view pulls things around.
        double reach = Math.Min(7.0 / scale, 1.5);
        SnapMark? markU = null, markV = null;

        if (Aids.SnapToGuides && Aids.UserGuides)
        {
            if (Nearest(guides.U, u, reach) is double gu)
            {
                su = gu;
                markU = new SnapMark(SnapKind.Guide, true, gu, double.NaN, double.NaN);
            }
            if (Nearest(guides.V, v, reach) is double gv)
            {
                sv = gv;
                markV = new SnapMark(SnapKind.Guide, false, gv, double.NaN, double.NaN);
            }
        }

        if (Aids.SnapToObjects && (markU == null || markV == null))
        {
            double bestU = reach, bestV = reach;
            double nearU = double.NaN, nearV = double.NaN, otherU = 0, otherV = 0;
            foreach ((double au, double av) in AlignPoints(moving))
            {
                if (markU == null && Math.Abs(au - u) <= bestU && (Math.Abs(au - u) < bestU || Math.Abs(av - v) < Math.Abs(otherU - v)))
                {
                    bestU = Math.Abs(au - u);
                    nearU = au;
                    otherU = av;
                }
                if (markV == null && Math.Abs(av - v) <= bestV && (Math.Abs(av - v) < bestV || Math.Abs(au - u) < Math.Abs(otherV - u)))
                {
                    bestV = Math.Abs(av - v);
                    nearV = av;
                    otherV = au;
                }
            }
            if (!double.IsNaN(nearU)) su = nearU;
            if (!double.IsNaN(nearV)) sv = nearV;
            if (!double.IsNaN(nearU)) markU = new SnapMark(SnapKind.Object, true, nearU, otherU, sv);
            if (!double.IsNaN(nearV)) markV = new SnapMark(SnapKind.Object, false, nearV, otherV, su);
        }

        if (Aids.SnapToWalls)
        {
            if (markU == null && WallEdgeNear(true, u, v, reach) is double wu)
            {
                su = wu;
                markU = new SnapMark(SnapKind.Wall, true, wu, sv - 3, sv + 3);
            }
            if (markV == null && WallEdgeNear(false, v, u, reach) is double wv)
            {
                sv = wv;
                markV = new SnapMark(SnapKind.Wall, false, wv, su - 3, su + 3);
            }
        }

        if (markU is SnapMark a) marks.Add(a);
        if (markV is SnapMark b) marks.Add(b);
        return (su, sv);
    }

    private static double? Nearest(List<double> values, double value, double reach)
    {
        double? best = null;
        foreach (double candidate in values)
        {
            double distance = Math.Abs(candidate - value);
            if (distance > reach) continue;
            reach = distance;
            best = candidate;
        }
        return best;
    }

    // The positions on screen something can be aligned with: the other objects, and the edges of the rectangles.
    private IEnumerable<(double U, double V)> AlignPoints(IReadOnlyList<MapObject>? moving)
    {
        foreach (MapObject item in Objects())
        {
            if (!IsKindVisible(item.Kind)) continue;
            if (item.Kind is ObjectKind.Line or ObjectKind.Gate) continue;
            if (moving != null && moving.Any(m => ReferenceEquals(m.Data, item.Data) && m.Name == item.Name)) continue;
            if (item.IsRectangle)
            {
                double minU = Json.Num(item.Data, "minU"), maxU = Json.Num(item.Data, "maxU");
                double minV = Json.Num(item.Data, "minV"), maxV = Json.Num(item.Data, "maxV");
                if (ScreenX(maxU) < 0 || ScreenX(minU) > Width || ScreenY(minV) < 0 || ScreenY(maxV) > Height) continue;
                yield return (minU, minV);
                yield return (maxU, maxV);
                continue;
            }
            item.GetPosition(out double u, out double v);
            float x = ScreenX(u), y = ScreenY(v);
            if (x < 0 || y < 0 || x > Width || y > Height) continue;
            yield return (u, v);
        }
    }

    // The wall edge along the sub-cell grid near "value" (a u when vertical), at "along" on the other axis.
    private double? WallEdgeNear(bool vertical, double value, double along, double reach)
    {
        int line = (int)Math.Round(value / MapCoords.Sub);
        double at = line * MapCoords.Sub;
        if (Math.Abs(at - value) > reach) return null;
        FloorGrid floor = Doc.Floor;
        // A point exactly on a cell corner belongs to both rows beside it.
        for (int row = MapCoords.SubOf(along - 0.01); row <= MapCoords.SubOf(along + 0.01); row++)
        {
            bool before = vertical ? floor.IsFreeSub(line - 1, row) : floor.IsFreeSub(row, line - 1);
            bool after = vertical ? floor.IsFreeSub(line, row) : floor.IsFreeSub(row, line);
            if (before != after) return at;
        }
        return null;
    }

    // ------------------------------------------------------------------ drawing

    private void DrawSnapMarks(Graphics g)
    {
        if (marks.Count == 0) return;
        bool active = drag is DragMode.Move or DragMode.Resize or DragMode.Area or DragMode.Measure ||
                      (drag == DragMode.None && hoverValid && tool != EditorTool.Select);
        if (!active) return;

        SmoothingMode before = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        foreach (SnapMark mark in marks)
        {
            Color color = mark.Kind == SnapKind.Guide ? GuideColor : mark.Kind == SnapKind.Wall ? OutlineColor : AlignColor;
            using var pen = new Pen(color, mark.Kind == SnapKind.Object ? 1.4f : 2.5f);
            if (mark.Kind == SnapKind.Object) pen.DashPattern = new[] { 5f, 3f };
            bool endless = double.IsNaN(mark.From);
            if (mark.Vertical)
            {
                float x = ScreenX(mark.At);
                float y0 = endless ? 0 : ScreenY(mark.From), y1 = endless ? Height : ScreenY(mark.To);
                g.DrawLine(pen, x, y0, x, y1);
                if (mark.Kind == SnapKind.Object) DrawCross(g, pen.Color, x, y0);
            }
            else
            {
                float y = ScreenY(mark.At);
                float x0 = endless ? 0 : ScreenX(mark.From), x1 = endless ? Width : ScreenX(mark.To);
                g.DrawLine(pen, x0, y, x1, y);
                if (mark.Kind == SnapKind.Object) DrawCross(g, pen.Color, x0, y);
            }
        }
        g.SmoothingMode = before;
    }

    private static void DrawCross(Graphics g, Color color, float x, float y)
    {
        using var pen = new Pen(color, 1.6f);
        g.DrawLine(pen, x - 4, y - 4, x + 4, y + 4);
        g.DrawLine(pen, x - 4, y + 4, x + 4, y - 4);
    }

    // While something is dragged: where it is and how far it went, or how big the rectangle is.
    private void DrawDragReadout(Graphics g, Theme.Palette p)
    {
        if (Aids == null || !hoverValid) return;
        string? text = null;
        if (drag == DragMode.Move && dragChecked && selected is { } moved && moved.Kind != ObjectKind.Gate && !moved.IsRectangle)
        {
            moved.GetPosition(out double u, out double v);
            text = L.F("u {0}, v {1}", Short(u), Short(v)) + "   \u0394 " + Signed(u - dragOrigin.X) + ", " + Signed(v - dragOrigin.Y);
        }
        else if (drag == DragMode.Resize && selected is { IsRectangle: true } area)
        {
            text = L.F("{0} \u00d7 {1} u", Short(Math.Abs(Json.Num(area.Data, "maxU") - Json.Num(area.Data, "minU"))),
                Short(Math.Abs(Json.Num(area.Data, "maxV") - Json.Num(area.Data, "minV"))));
        }
        else if (drag == DragMode.Area && tool == EditorTool.Area)
        {
            text = L.F("{0} \u00d7 {1} u", Short(areaSize.Width), Short(areaSize.Height));
        }
        else if (drag == DragMode.Rect)
        {
            int across = Math.Abs(rectEnd.X - rectStart.X) + 1, up = Math.Abs(rectEnd.Y - rectStart.Y) + 1;
            text = tool == EditorTool.Floor || WallTileSized ? L.F("{0} \u00d7 {1} tiles", across, up) : L.F("{0} \u00d7 {1} cells", across, up);
        }
        if (text != null) DrawBadge(g, p, text, hoverPoint.X + 18, hoverPoint.Y + 18);
    }

    // A number as the status bar writes it (the decimal mark of the computer).
    private static string Short(double value) => value.ToString("0.##");

    private static string Signed(double value)
    {
        double rounded = Math.Round(value, 2);
        return (rounded > 0 ? "+" : "") + Short(rounded);
    }

    // A small rounded label that stays inside the view.
    private void DrawBadge(Graphics g, Theme.Palette p, string text, float x, float y)
    {
        SizeF size = g.MeasureString(text, LabelFont);
        float width = size.Width + 10, height = size.Height + 4;
        x = Math.Max(RulerSize + 2, Math.Min(x, Width - width - 4));
        y = Math.Max(RulerSize + 2, Math.Min(y, Height - height - 4));
        SmoothingMode before = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (GraphicsPath path = Dpi.Rounded(Rectangle.Round(new RectangleF(x, y, width, height)), 5))
        {
            using var back = new SolidBrush(Color.FromArgb(232, p.Input));
            using var edge = new Pen(p.BorderStrong);
            g.FillPath(back, path);
            g.DrawPath(edge, path);
        }
        using var fore = new SolidBrush(p.Text);
        g.DrawString(text, LabelFont, fore, x + 5, y + 2);
        g.SmoothingMode = before;
    }
}
