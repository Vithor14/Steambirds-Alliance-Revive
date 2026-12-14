using System.Drawing.Drawing2D;

namespace SteambirdsLauncher.UI;

// One row of an owner-drawn list: drawn from the left (a color bar, a name, chips, words), with what stays at the right end
// drawn first. Used by the lists of the Formation tab and of the map editor, so they read the same way.
internal sealed class RowPaint
{
    private const TextFormatFlags Line = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                         TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;

    private readonly Graphics g;
    private readonly Rectangle bounds;
    private readonly bool selected;
    private readonly Font font;
    private readonly float scale;
    private int x;
    private int right;

    public RowPaint(Graphics g, Rectangle bounds, bool selected, Font font, int left = 10)
    {
        this.g = g;
        this.bounds = bounds;
        this.selected = selected;
        this.font = font;
        scale = Math.Max(1f, g.DpiX / 96f);
        x = bounds.X + S(left);
        right = bounds.Right - S(8);
    }

    public Color Ink => selected ? Theme.P.SelectionText : Theme.P.Text;
    public Color Muted => selected ? Theme.P.SelectionText : Theme.P.Muted;

    // Draws the rows of a list itself: the selection, then whatever "paint" puts on it.
    public static void Attach(ListBox list, Action<Graphics, Rectangle, int, bool> paint)
    {
        list.DrawMode = DrawMode.OwnerDrawFixed;
        list.ItemHeight = list.LogicalToDeviceUnits(28);
        list.HorizontalScrollbar = false;
        list.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= list.Items.Count) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var brush = new SolidBrush(selected ? Theme.P.Selection : list.BackColor)) e.Graphics.FillRectangle(brush, e.Bounds);
            paint(e.Graphics, e.Bounds, e.Index, selected);
        };
        list.Resize += (_, _) => list.Invalidate();
    }

    private int S(int v) => (int)Math.Round(v * scale);

    private int WidthOf(string text, Font with) => TextRenderer.MeasureText(g, text, with, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;

    public void Bar(Color color)
    {
        using var brush = new SolidBrush(color);
        g.FillRectangle(brush, bounds.X, bounds.Y + S(4), S(3), bounds.Height - S(8));
    }

    public void Glyph(string glyph, Color color)
    {
        if (glyph.Length > 0) Icons.Draw(g, glyph, new Rectangle(x - S(4), bounds.Y, S(18), bounds.Height), color, 9f);
        x += S(18);
    }

    // A small picture drawn by the caller in a square of "size" pixels (at 96 DPI).
    public void Mark(int size, Action<Graphics, Rectangle> draw)
    {
        int side = S(size);
        draw(g, new Rectangle(x, bounds.Y + (bounds.Height - side) / 2, side, side));
        x += side + S(8);
    }

    // A word at the left; "column" keeps the next ones aligned (0 = as wide as it is).
    public void Text(string text, Font with, Color color, int column = 0)
    {
        if (text.Length == 0 || x >= right) return;
        int width = WidthOf(text, with) + S(1);
        int room = Math.Max(0, right - x);
        if (column > 0) width = Math.Min(width, S(column));
        TextRenderer.DrawText(g, text, with, new Rectangle(x, bounds.Y, Math.Min(width, room), bounds.Height), color, Line);
        x += (column > 0 ? Math.Max(width, S(column)) : width) + S(10);
    }

    public void RightText(string text, Color color, float share)
    {
        if (text.Length == 0) return;
        int width = Math.Min(WidthOf(text, font) + S(2), (int)(bounds.Width * share));
        right -= width;
        TextRenderer.DrawText(g, text, font, new Rectangle(right, bounds.Y, width, bounds.Height), color, Line);
        right -= S(10);
    }

    public void Chip(string text, Color color, int minWidth = 0)
    {
        if (x >= right) return;
        int width = Math.Max(S(minWidth), WidthOf(text, font) + S(14));
        width = Math.Min(width, right - x);
        DrawChip(new Rectangle(x, bounds.Y + S(4), width, bounds.Height - S(8)), text, color);
        x += width + S(10);
    }

    public void RightChip(string text, Color color)
    {
        int width = Math.Min(WidthOf(text, font) + S(14), bounds.Width / 3);
        right -= width;
        DrawChip(new Rectangle(right, bounds.Y + S(4), width, bounds.Height - S(8)), text, color);
        right -= S(8);
    }

    private void DrawChip(Rectangle chip, string text, Color color)
    {
        Color under = selected ? Theme.P.Selection : Theme.P.Input;
        SmoothingMode smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (GraphicsPath path = Dpi.Rounded(chip, S(5)))
        using (var back = new SolidBrush(Theme.Blend(under, color, 0.18f)))
        using (var pen = new Pen(Theme.Blend(under, color, 0.55f)))
        {
            g.FillPath(back, path);
            g.DrawPath(pen, path);
        }
        g.SmoothingMode = smoothing;
        TextRenderer.DrawText(g, text, font, chip, Ink, Line | TextFormatFlags.HorizontalCenter);
    }
}
