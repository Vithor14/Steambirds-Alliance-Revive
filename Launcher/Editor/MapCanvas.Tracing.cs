using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.Editor;

// The tracing image (TracingImage.cs): drawn over the floor and under the walls, moved with the mouse or the arrows while
// MovingTracing is on, and, for an outline of the Release Tools, painted into the map as floor and walls.
internal sealed partial class MapCanvas
{
    private TracingImage? tracing;
    private Bitmap? tracingBitmap;
    private string tracingLoaded = "";
    private bool movingTracing;
    private (double U, double V) tracingFrom;

    // The picture was moved or changed here: a good moment to save it. And the move mode was switched.
    public event Action? TracingChanged;
    public event Action? TracingModeChanged;

    public TracingImage? Tracing
    {
        get => tracing;
        set
        {
            MovingTracing = false;
            tracing = value;
            LoadTracing();
            Invalidate();
        }
    }

    public bool HasTracingPicture => tracingBitmap != null;
    public Size TracingPixels => tracingBitmap?.Size ?? Size.Empty;

    // Left drag and the arrows move the picture instead of using the tool, until Esc or another tool.
    public bool MovingTracing
    {
        get => movingTracing;
        set
        {
            value = value && tracingBitmap != null && tracing is { Shown: true };
            if (movingTracing == value) return;
            movingTracing = value;
            if (drag == DragMode.Tracing) drag = DragMode.None;
            Cursor = value ? Cursors.SizeAll : tool == EditorTool.Select ? Cursors.Default : Cursors.Cross;
            Say(value ? L.T("Moving the tracing image: drag, or use the arrows (Shift = a tile, Ctrl while dragging = free). Esc ends.") : "");
            TracingModeChanged?.Invoke();
            Invalidate();
        }
    }

    // The bitmap of the picture, read again when its file changed (an outline made again).
    public void LoadTracing()
    {
        string file = tracing?.File ?? "";
        string key = file.Length > 0 && File.Exists(file) ? file + "|" + File.GetLastWriteTimeUtc(file).Ticks : "";
        if (key == tracingLoaded) return;
        tracingBitmap?.Dispose();
        tracingBitmap = null;
        tracingLoaded = key;
        if (key.Length == 0) return;
        try
        {
            using var stream = new MemoryStream(File.ReadAllBytes(file));
            using var source = new Bitmap(stream);
            var copy = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(copy)) g.DrawImage(source, new Rectangle(0, 0, source.Width, source.Height));
            tracingBitmap = copy;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException or ExternalException or OutOfMemoryException)
        {
            tracingLoaded = "";
        }
    }

    // A picture just chosen: over the middle of the view, at the scale its file tells, else covering most of the view.
    public void PlaceTracing(TracingImage image, double? unitsPerPixel)
    {
        Tracing = image;
        if (tracingBitmap == null) return;
        image.UnitsPerPixel = unitsPerPixel ?? Math.Min(Height * 0.8 / tracingBitmap.Height, Width * 0.8 / tracingBitmap.Width) / scale;
        CenterTracing();
    }

    public void CenterTracing()
    {
        MoveTracing(centerU, centerV, free: false);
        TracingChanged?.Invoke();
    }

    // Its corner falls on the wall cells (3 u), so an outline read from a radar lines up with them.
    private void MoveTracing(double u, double v, bool free)
    {
        if (tracing == null || tracingBitmap == null) return;
        if (!free)
        {
            double w = tracingBitmap.Width * tracing.UnitsPerPixel, h = tracingBitmap.Height * tracing.UnitsPerPixel;
            u = Math.Round((u - w / 2) / MapCoords.Sub) * MapCoords.Sub + w / 2;
            v = Math.Round((v + h / 2) / MapCoords.Sub) * MapCoords.Sub - h / 2;
        }
        tracing.U = u;
        tracing.V = v;
        Invalidate();
    }

    private bool BeginTracingDrag(MouseButtons button)
    {
        if (!movingTracing || button != MouseButtons.Left || tracing == null) return false;
        drag = DragMode.Tracing;
        tracingFrom = (tracing.U, tracing.V);
        return true;
    }

    private void DragTracing(double u, double v) =>
        MoveTracing(tracingFrom.U + u - dragStartU, tracingFrom.V + v - dragStartV, (ModifierKeys & Keys.Control) != 0);

    private void EndTracingDrag() => TracingChanged?.Invoke();

    private bool TracingKey(KeyEventArgs e)
    {
        if (!movingTracing || tracing == null) return false;
        double step = e.Shift ? MapCoords.Tile : MapCoords.Sub;
        switch (e.KeyCode)
        {
            case Keys.Left: MoveTracing(tracing.U - step, tracing.V, free: false); break;
            case Keys.Right: MoveTracing(tracing.U + step, tracing.V, free: false); break;
            case Keys.Up: MoveTracing(tracing.U, tracing.V + step, free: false); break;
            case Keys.Down: MoveTracing(tracing.U, tracing.V - step, free: false); break;
            case Keys.Escape: MovingTracing = false; return true;
            default: return false;
        }
        TracingChanged?.Invoke();
        return true;
    }

    private void DrawTracing(Graphics g)
    {
        if (tracing is not { Shown: true } t || tracingBitmap is not { } picture) return;
        float zoom = (float)(t.UnitsPerPixel * scale);                  // screen pixels per picture pixel
        float x = ScreenX(t.U - picture.Width * t.UnitsPerPixel / 2), y = ScreenY(t.V + picture.Height * t.UnitsPerPixel / 2);

        // Only the part on screen: a picture can be much larger than the view when zoomed in.
        int left = Math.Max(0, (int)Math.Floor(-x / zoom)), top = Math.Max(0, (int)Math.Floor(-y / zoom));
        int right = Math.Min(picture.Width, (int)Math.Ceiling((Width - x) / zoom)), bottom = Math.Min(picture.Height, (int)Math.Ceiling((Height - y) / zoom));
        if (right > left && bottom > top)
        {
            using var attributes = new ImageAttributes();
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = Math.Clamp(t.Opacity, 5, 100) / 100f });
            attributes.SetWrapMode(WrapMode.TileFlipXY);               // no faded rim from the sampling
            InterpolationMode was = g.InterpolationMode;
            g.InterpolationMode = zoom >= 1 ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
            g.DrawImage(picture,
                new[] { new PointF(x + left * zoom, y + top * zoom), new PointF(x + right * zoom, y + top * zoom), new PointF(x + left * zoom, y + bottom * zoom) },
                new RectangleF(left, top, right - left, bottom - top), GraphicsUnit.Pixel, attributes);
            g.InterpolationMode = was;
        }
        if (movingTracing)
        {
            using var frame = new Pen(Color.Orange, 1.5f) { DashStyle = DashStyle.Dash };
            g.DrawRectangle(frame, x, y, picture.Width * zoom, picture.Height * zoom);
        }
    }

    // The floor and walls of an outline, put where its picture is. A wall only stands on a tile with floor, so every tile with
    // drawn floor or wall gets floor. The picture first moves by up to two wall cells each way, to where the fewest tiles hold
    // the drawing (a tile is 4 cells). Nothing is removed.
    public (int Tiles, int Walls) PaintOutline(TracingOutline outline)
    {
        if (tracing is not { } t || Math.Abs(t.UnitsPerPixel - outline.UnitsPerPixel) > 1e-6) return (0, 0);
        int columns = outline.Lines[0].Length, rows = outline.Lines.Count;
        // The map's wall cell of the drawing's first column, and the one above its first line.
        int left = (int)Math.Round((t.U - columns * MapCoords.Sub / 2) / MapCoords.Sub);
        int top = (int)Math.Round((t.V + rows * MapCoords.Sub / 2) / MapCoords.Sub);

        var shifts = new[] { 0, -1, 1, -2, 2 };
        var best = (Dx: 0, Dy: 0, Tiles: int.MaxValue);
        foreach ((int dx, int dy) in shifts.SelectMany(a => shifts.Select(b => (a, b))).OrderBy(s => Math.Abs(s.a) + Math.Abs(s.b)))
        {
            int held = Cells(outline, left + dx, top + dy).Floor.Count;
            if (held < best.Tiles) best = (dx, dy, held);
        }

        var (tiles, walls) = Cells(outline, left + best.Dx, top + best.Dy);
        session.Checkpoint();
        FloorGrid grid = Doc.Floor;
        int addedTiles = 0, addedWalls = 0;
        foreach ((int a, int b) in tiles)
            if (MapCoords.InsideTileRange(a, b) && grid.SetTile(a, b, true)) addedTiles++;
        // The edges that get a wall by themselves are left to the server.
        foreach ((int si, int sj) in walls)
            if (!grid.IsAutoBorder(si, sj) && grid.SetWall(si, sj, true)) addedWalls++;

        t.U = (left + best.Dx) * MapCoords.Sub + columns * MapCoords.Sub / 2;
        t.V = (top + best.Dy) * MapCoords.Sub - rows * MapCoords.Sub / 2;
        TracingChanged?.Invoke();
        if (addedTiles > 0 || addedWalls > 0)
        {
            session.Touch();
            StructureChanged?.Invoke();
        }
        Invalidate();
        return (addedTiles, addedWalls);
    }

    // The drawing put with its first column at wall cell "left" and its first line under wall cell "top": the tiles it needs
    // and its walls.
    private static (HashSet<(int A, int B)> Floor, List<(int Si, int Sj)> Walls) Cells(TracingOutline outline, int left, int top)
    {
        var floor = new HashSet<(int, int)>();
        var walls = new List<(int, int)>();
        for (int row = 0; row < outline.Lines.Count; row++)
        {
            for (int column = 0; column < outline.Lines[row].Length; column++)
            {
                char c = outline.Lines[row][column];
                if (c == '-') continue;
                (int si, int sj) = (left + column, top - 1 - row);
                floor.Add((MapCoords.TileOfSub(si), MapCoords.TileOfSub(sj)));
                if (c == '#') walls.Add((si, sj));
            }
        }
        return (floor, walls);
    }
}
