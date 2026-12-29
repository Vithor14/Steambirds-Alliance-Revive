using System.Drawing.Drawing2D;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// The rulers along the top and the left of the map, the guide lines the user drags out of them, the crosshair and the
// Measure tool. The rulers are two child controls: the cursor mark moves on them without the map being drawn again.
internal sealed partial class MapCanvas
{
    private static readonly Color GuideColor = Color.FromArgb(0, 209, 255);

    private MapRuler? topRuler;
    private MapRuler? leftRuler;

    private MapGuides guides = new MapGuides();
    private MapDocument? guidesDocument;
    private string? guidesKey;

    // The guide being dragged, and the one under the cursor (Select tool).
    private bool guideVertical;
    private int guideIndex = -1;
    private bool guideDrop;
    private (bool Vertical, int Index)? hotGuide;

    private (double U, double V) measureFrom;
    private (double U, double V) measureTo;
    private bool hasMeasure;

    // Where the cursor of a placing tool would put the object (DrawToolPreview), for the crosshair.
    private (double U, double V)? aimed;

    private int RulerSize => Aids?.Rulers == true && ShowOverlay ? Dpi.Px(this, 22) : 0;

    // The number of guides of the map, for the panel and the bar.
    public int GuideCount
    {
        get
        {
            SyncGuides();
            return guides.Count;
        }
    }

    public void ClearGuides()
    {
        SyncGuides();
        if (guides.Count == 0) return;
        guides.U.Clear();
        guides.V.Clear();
        hotGuide = null;
        guides.Save(guidesKey);
        Say(L.T("All guides removed."));
        Invalidate();
    }

    // The guides follow the map that is open: another map has its own, and a new map keeps its own once it is saved.
    private void SyncGuides()
    {
        if (Aids == null) return;
        string? key = MapGuides.KeyOf(Doc);
        if (!ReferenceEquals(Doc, guidesDocument))
        {
            guidesDocument = Doc;
            guidesKey = key;
            guides = MapGuides.Load(key);
            hotGuide = null;
        }
        else if (key != guidesKey)
        {
            guidesKey = key;
            if (guides.Count > 0) guides.Save(key);
        }
    }

    // ------------------------------------------------------------------ rulers

    // How much of the top and of the left the rulers cover (what floats over the map keeps clear of it).
    public int RulerInset => RulerSize;

    // The settings changed: the rulers come or go and the map is drawn again.
    public void ApplyAids()
    {
        LayoutRulers();
        Invalidate();
    }

    public void LayoutRulers()
    {
        int size = RulerSize;
        if (topRuler == null)
        {
            if (size == 0) return;
            topRuler = new MapRuler(this, vertical: false);
            leftRuler = new MapRuler(this, vertical: true);
            Controls.Add(topRuler);
            Controls.Add(leftRuler);
        }
        topRuler.Visible = size > 0;
        leftRuler!.Visible = size > 0;
        if (size == 0) return;
        topRuler.Bounds = new Rectangle(0, 0, Width, size);
        leftRuler.Bounds = new Rectangle(0, size, size, Math.Max(0, Height - size));
        InvalidateRulers();
    }

    private void InvalidateRulers()
    {
        topRuler?.Invalidate();
        leftRuler?.Invalidate();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        LayoutRulers();
    }

    // A drag out of a ruler makes a guide: a vertical one from the left ruler, a horizontal one from the top ruler.
    private void BeginRulerGuide(bool vertical, Point at)
    {
        if (Aids == null) return;
        Focus();
        SyncGuides();
        if (!Aids.UserGuides)
        {
            Aids.UserGuides = true;
            Aids.Commit();
        }
        List<double> lines = guides.Lines(vertical);
        lines.Add(GuideValue(vertical, at));
        guideVertical = vertical;
        guideIndex = lines.Count - 1;
        guideDrop = true;
        drag = DragMode.Guide;
        lastMouse = at;
        Capture = true;
        Invalidate();
    }

    private double GuideValue(bool vertical, Point at)
    {
        double raw = vertical ? MapU(at.X) : MapV(at.Y);
        if (Snapping && Aids?.SnapToWalls == true)
        {
            double along = vertical ? MapV(at.Y) : MapU(at.X);
            if (WallEdgeNear(vertical, raw, along, Math.Min(7.0 / scale, 1.5)) is double edge) return edge;
        }
        // Without a step a guide still lands on a quarter of a unit: a number that can be read.
        return Snapping && SnapStep > 0 ? Snap(raw) : Math.Round(raw * 4) / 4;
    }

    private void DragGuide(Point at)
    {
        List<double> lines = guides.Lines(guideVertical);
        if (guideIndex < 0 || guideIndex >= lines.Count) return;
        lines[guideIndex] = GuideValue(guideVertical, at);
        // Back on the ruler it came from, or outside the map: it is taken away.
        int size = RulerSize;
        guideDrop = !ClientRectangle.Contains(at) || (guideVertical ? at.X < size : at.Y < size);
    }

    private void FinishGuide()
    {
        List<double> lines = guides.Lines(guideVertical);
        if (guideIndex >= 0 && guideIndex < lines.Count)
        {
            if (guideDrop)
            {
                lines.RemoveAt(guideIndex);
                Say(L.T("Guide removed."));
            }
            else Say(L.F(guideVertical ? "Guide at u = {0}" : "Guide at v = {0}", Short(lines[guideIndex])));
        }
        guideIndex = -1;
        hotGuide = null;
        guides.Save(guidesKey);
    }

    private bool HitGuide(Point at, out bool vertical, out int index)
    {
        vertical = false;
        index = -1;
        if (Aids?.UserGuides != true) return false;
        float best = Dpi.Px(this, 5);
        for (int i = 0; i < guides.U.Count; i++)
        {
            float distance = Math.Abs(ScreenX(guides.U[i]) - at.X);
            if (distance > best) continue;
            best = distance;
            vertical = true;
            index = i;
        }
        for (int i = 0; i < guides.V.Count; i++)
        {
            float distance = Math.Abs(ScreenY(guides.V[i]) - at.Y);
            if (distance > best) continue;
            best = distance;
            vertical = false;
            index = i;
        }
        return index >= 0;
    }

    // Select tool, left button on a guide with nothing over it: the guide is dragged.
    private bool BeginGuideDrag(Point at)
    {
        if (Aids?.LockGuides != false || !HitGuide(at, out bool vertical, out int index)) return false;
        guideVertical = vertical;
        guideIndex = index;
        guideDrop = false;
        drag = DragMode.Guide;
        return true;
    }

    private bool RemoveGuideAt(Point at)
    {
        SyncGuides();
        if (Aids?.LockGuides != false || !HitGuide(at, out bool vertical, out int index)) return false;
        guides.Lines(vertical).RemoveAt(index);
        hotGuide = null;
        guides.Save(guidesKey);
        Say(L.T("Guide removed."));
        Invalidate();
        return true;
    }

    // The cursor over a guide that can be dragged shows which way it goes.
    private void UpdateCursor(Point at)
    {
        if (spaceDown || drag != DragMode.None && drag != DragMode.Guide) return;
        if (movingTracing)
        {
            Cursor = Cursors.SizeAll;
            return;
        }
        (bool Vertical, int Index)? hot = null;
        if (drag == DragMode.Guide) hot = (guideVertical, guideIndex);
        else if (tool == EditorTool.Select && Aids?.LockGuides == false && HitGuide(at, out bool vertical, out int index) && HitTest(at, null) == null)
        {
            hot = (vertical, index);
        }
        Cursor = hot is { } line ? (line.Vertical ? Cursors.VSplit : Cursors.HSplit) : tool == EditorTool.Select ? Cursors.Default : Cursors.Cross;
        if (hot == hotGuide) return;
        hotGuide = hot;
        Invalidate();
    }

    private void DrawUserGuides(Graphics g, Theme.Palette p)
    {
        if (Aids?.UserGuides != true) return;
        SyncGuides();
        GraphicsState state = g.Save();
        g.SmoothingMode = SmoothingMode.None;
        foreach (bool vertical in new[] { true, false })
        {
            List<double> lines = guides.Lines(vertical);
            for (int i = 0; i < lines.Count; i++)
            {
                bool dragged = drag == DragMode.Guide && guideVertical == vertical && guideIndex == i;
                bool hot = dragged || hotGuide == (vertical, i);
                using var brush = new SolidBrush(dragged && guideDrop ? Color.FromArgb(120, 230, 80, 80) : Color.FromArgb(hot ? 255 : 190, GuideColor));
                int thick = hot ? 2 : 1;
                if (vertical) g.FillRectangle(brush, (int)Math.Floor(ScreenX(lines[i])), 0, thick, Height);
                else g.FillRectangle(brush, 0, (int)Math.Floor(ScreenY(lines[i])), Width, thick);
                if (!hot) continue;
                string text = dragged && guideDrop ? L.T("Release to remove") : (vertical ? "u " : "v ") + Short(lines[i]);
                if (vertical) DrawBadge(g, p, text, ScreenX(lines[i]) + 6, Math.Max(lastMouse.Y + 14, RulerSize + 4));
                else DrawBadge(g, p, text, lastMouse.X + 14, ScreenY(lines[i]) + 6);
            }
        }
        g.Restore(state);
    }

    // ------------------------------------------------------------------ crosshair and measure

    private void DrawCrosshair(Graphics g)
    {
        if (Aids?.Crosshair != true || !hoverValid || drag is DragMode.Pan or DragMode.Band) return;
        (double u, double v) = drag == DragMode.None && aimed is { } point ? point : (hoverU, hoverV);
        using var pen = new Pen(Color.FromArgb(120, Theme.P.Accent), 1f) { DashPattern = new[] { 6f, 3f } };
        float x = (float)Math.Floor(ScreenX(u)), y = (float)Math.Floor(ScreenY(v));
        SmoothingMode before = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.None;
        g.DrawLine(pen, x, 0, x, Height);
        g.DrawLine(pen, 0, y, Width, y);
        g.SmoothingMode = before;
    }

    private void ClearMeasure()
    {
        if (!hasMeasure) return;
        hasMeasure = false;
        Invalidate();
    }

    private void BeginMeasure(double u, double v)
    {
        measureFrom = measureTo = SnapPoint(u, v);
        hasMeasure = true;
        drag = DragMode.Measure;
    }

    private void DragMeasure(double u, double v)
    {
        (double su, double sv) = SnapPoint(u, v);
        // Shift keeps the line straight along u or v.
        if ((ModifierKeys & Keys.Shift) != 0)
        {
            if (Math.Abs(su - measureFrom.U) >= Math.Abs(sv - measureFrom.V)) sv = measureFrom.V;
            else su = measureFrom.U;
        }
        measureTo = (su, sv);
    }

    private void DrawMeasure(Graphics g, Theme.Palette p)
    {
        if (tool != EditorTool.Measure || !hasMeasure) return;
        float x0 = ScreenX(measureFrom.U), y0 = ScreenY(measureFrom.V);
        float x1 = ScreenX(measureTo.U), y1 = ScreenY(measureTo.V);
        SmoothingMode before = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        double du = measureTo.U - measureFrom.U, dv = measureTo.V - measureFrom.V;
        double distance = Math.Sqrt(du * du + dv * dv);
        if (Math.Abs(du) > 0.01 && Math.Abs(dv) > 0.01)
        {
            // The two legs: how much of it is along u and how much along v.
            using var leg = new Pen(Color.FromArgb(170, p.Accent), 1f) { DashPattern = new[] { 4f, 3f } };
            g.DrawLine(leg, x0, y0, x1, y0);
            g.DrawLine(leg, x1, y0, x1, y1);
        }
        using (var under = new Pen(Color.FromArgb(210, 20, 16, 27), 4.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(under, x0, y0, x1, y1);
        using (var over = new Pen(p.Accent, 2f))
            g.DrawLine(over, x0, y0, x1, y1);
        foreach ((float x, float y) in new[] { (x0, y0), (x1, y1) })
        {
            using var fill = new SolidBrush(p.Accent);
            using var ring = new Pen(Color.FromArgb(20, 16, 27), 1.5f);
            g.FillEllipse(fill, x - 4, y - 4, 8, 8);
            g.DrawEllipse(ring, x - 4, y - 4, 8, 8);
        }
        g.SmoothingMode = before;

        string text = L.F("{0} u ({1} tiles)", Short(distance), Short(distance / MapCoords.Tile)) + "\n" +
                      "\u0394u " + Signed(du) + "   \u0394v " + Signed(dv);
        DrawBadge(g, p, text, x1 + 12, y1 + 12);
    }

    // ------------------------------------------------------------------ the ruler control

    // One ruler: the values of the map along its side, the guides and where the cursor is. The top one also holds the corner.
    private sealed class MapRuler : Control, IThemeDrawn
    {
        private static readonly double[] Steps = { 0.5, 1, 3, 6, 12, 24, 48, 96, 192, 384 };

        private readonly MapCanvas canvas;
        private readonly bool vertical;
        private Font? font;

        public MapRuler(MapCanvas canvas, bool vertical)
        {
            this.canvas = canvas;
            this.vertical = vertical;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Cursor = vertical ? Cursors.VSplit : Cursors.HSplit;
        }

        private Font RulerFont => font ??= new Font(Font.FontFamily, 7f);

        protected override void Dispose(bool disposing)
        {
            if (disposing) font?.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            // The corner belongs to neither ruler.
            if (!vertical && e.X < Height) return;
            canvas.BeginRulerGuide(vertical, new Point(e.X + Left, e.Y + Top));
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            canvas.OnMouseWheel(new MouseEventArgs(e.Button, e.Clicks, e.X + Left, e.Y + Top, e.Delta));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.Palette p = Theme.P;
            Graphics g = e.Graphics;
            g.Clear(p.Surface);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int size = vertical ? Width : Height;
            double scale = canvas.scale;

            double step = Steps.FirstOrDefault(s => s * scale >= Dpi.Px(this, 48), Steps[^1]);
            double minor = step / 4;
            if (minor * scale < 5) minor = step / 2;

            using var tick = new Pen(p.BorderStrong);
            using var soft = new Pen(p.Border);
            using var text = new SolidBrush(p.Muted);

            double from = vertical ? canvas.MapV(canvas.Height) : canvas.MapU(0);
            double to = vertical ? canvas.MapV(0) : canvas.MapU(canvas.Width);
            for (double value = Math.Floor(from / minor) * minor; value <= to; value += minor)
            {
                bool major = Math.Abs(value / step - Math.Round(value / step)) < 1e-6;
                int length = major ? size * 3 / 5 : size / 4;
                string label = major ? (Math.Abs(value) < 1e-6 ? "0" : value.ToString("0.#")) : "";
                if (vertical)
                {
                    float y = canvas.ScreenY(value) - Top;
                    g.DrawLine(major ? tick : soft, size - length, y, size, y);
                    if (label.Length == 0) continue;
                    GraphicsState state = g.Save();
                    g.TranslateTransform(1, y - 2);
                    g.RotateTransform(-90);
                    g.DrawString(label, RulerFont, text, 0, 0);
                    g.Restore(state);
                }
                else
                {
                    float x = canvas.ScreenX(value) - Left;
                    if (x < size) continue;
                    g.DrawLine(major ? tick : soft, x, size - length, x, size);
                    if (label.Length > 0) g.DrawString(label, RulerFont, text, x + 2, 1);
                }
            }

            DrawMarks(g, p, size);

            if (vertical)
            {
                g.DrawLine(tick, Width - 1, 0, Width - 1, Height);
                return;
            }
            // The corner where the two rulers meet.
            using (var corner = new SolidBrush(p.SurfaceAlt)) g.FillRectangle(corner, 0, 0, size, size);
            using (var cross = new Pen(p.Muted))
            {
                int middle = size / 2;
                g.DrawLine(cross, middle - 4, middle, middle + 4, middle);
                g.DrawLine(cross, middle, middle - 4, middle, middle + 4);
            }
            g.DrawLine(tick, size - 1, 0, size - 1, size);
            g.DrawLine(tick, 0, Height - 1, Width, Height - 1);
        }

        // Where the guides are, and the cursor.
        private void DrawMarks(Graphics g, Theme.Palette p, int size)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (canvas.Aids?.UserGuides == true)
            {
                using var mark = new SolidBrush(GuideColor);
                // A ruler marks the guides that cross it: the horizontal ones on the left, the vertical ones on the top.
                foreach (double value in canvas.guides.Lines(!vertical))
                {
                    if (vertical)
                    {
                        float y = canvas.ScreenY(value) - Top;
                        g.FillPolygon(mark, new[] { new PointF(size, y), new PointF(size - 7, y - 4), new PointF(size - 7, y + 4) });
                    }
                    else
                    {
                        float x = canvas.ScreenX(value) - Left;
                        if (x >= size) g.FillPolygon(mark, new[] { new PointF(x, size), new PointF(x - 4, size - 7), new PointF(x + 4, size - 7) });
                    }
                }
            }
            if (canvas.hoverValid)
            {
                using var cursor = new Pen(p.AccentText, 1.5f);
                Point at = canvas.hoverPoint;
                if (vertical) g.DrawLine(cursor, 0, at.Y - Top, size, at.Y - Top);
                else if (at.X >= size) g.DrawLine(cursor, at.X - Left, 0, at.X - Left, size);
            }
            g.SmoothingMode = SmoothingMode.Default;
        }
    }
}
