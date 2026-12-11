using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// The height each list of the map editor was given, remembered between sessions (map-editor-lists.json in the launcher's data folder).
internal static class ListSizes
{
    public const int Min = 40;
    public const int Max = 1200;

    private static Dictionary<string, int>? sizes;

    private static string FilePath => Path.Combine(LauncherPaths.DataFolder, "map-editor-lists.json");

    private static Dictionary<string, int> Load()
    {
        if (sizes != null) return sizes;
        sizes = new Dictionary<string, int>(StringComparer.Ordinal);
        try
        {
            if (File.Exists(FilePath) && JsonNode.Parse(File.ReadAllText(FilePath)) is JsonObject root)
            {
                foreach (KeyValuePair<string, JsonNode?> pair in root)
                {
                    if (pair.Value is JsonValue value && value.TryGetValue(out int height)) sizes[pair.Key] = Math.Clamp(height, Min, Max);
                }
            }
        }
        catch (Exception)
        {
            // A file nobody can read is a file with no heights: the lists start at their usual height.
        }
        return sizes;
    }

    public static int? Get(string key) => Load().TryGetValue(key, out int height) ? height : null;

    public static void Set(string key, int? height)
    {
        Dictionary<string, int> all = Load();
        if (height == null) all.Remove(key);
        else all[key] = Math.Clamp(height.Value, Min, Max);
        try
        {
            var root = new JsonObject();
            foreach (KeyValuePair<string, int> pair in all.OrderBy(p => p.Key, StringComparer.Ordinal)) root[pair.Key] = pair.Value;
            TextFiles.WriteAtomic(FilePath, root.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }), withBom: false);
        }
        catch (Exception)
        {
            // The heights are a convenience: a folder that cannot be written only means they are not remembered.
        }
    }
}

// The bar under a list that is dragged up or down to give the list more or fewer rows. A double click gives the list its usual height back.
internal sealed class ListGrip : Control, IThemeDrawn
{
    private int startScreenY;
    private bool dragging;
    private bool hover;

    public ListGrip()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.SizeNS;
        Height = Dpi.Px(this, 9);
        Margin = new Padding(3, 0, 3, 0);
    }

    // The drag began: the panel notes the height the list has now.
    public event Action? DragStarted;

    // How far the pointer is from where the drag began, in pixels (negative = up). It is counted on the screen, so it does not change
    // when the bar moves because the list got taller.
    public event Action<int>? Dragged;

    // The drag ended.
    public event Action? Released;

    // Double click: the usual height.
    public event Action? Reset;

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        dragging = true;
        startScreenY = MousePosition.Y;
        Capture = true;
        DragStarted?.Invoke();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (dragging) Dragged?.Invoke(MousePosition.Y - startScreenY);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!dragging) return;
        dragging = false;
        Capture = false;
        Invalidate();
        Released?.Invoke();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button == MouseButtons.Left) Reset?.Invoke();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Palette p = Theme.P;
        e.Graphics.Clear(Parent?.BackColor ?? p.Back);
        // Two short lines in the middle, the sign of an edge that can be dragged.
        int length = Dpi.Px(this, 24);
        int apart = Dpi.Px(this, 2);
        int x = (Width - length) / 2;
        int y = Height / 2;
        using var pen = new Pen(hover || dragging ? p.AccentText : p.BorderStrong, 1f);
        e.Graphics.DrawLine(pen, x, y - apart, x + length, y - apart);
        e.Graphics.DrawLine(pen, x, y + apart, x + length, y + apart);
    }
}
