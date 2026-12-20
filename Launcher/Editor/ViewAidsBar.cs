using System.Drawing.Drawing2D;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// The small bar over the top right corner of the map: one click for the grid, the rulers, the guides and snapping, and a
// button that opens the panel with everything else. Each button is lit while its aid is on.
internal sealed class ViewAidsBar : Control, IThemeDrawn
{
    private enum Item { Grid, Rulers, Guides, Snap, Options }

    private static readonly Item[] Items = { Item.Grid, Item.Rulers, Item.Guides, Item.Snap, Item.Options };

    private readonly ViewAids aids;
    private readonly ToolTip tips;
    private int hot = -1;
    private bool open;

    public ViewAidsBar(ViewAids aids, ToolTip tips)
    {
        this.aids = aids;
        this.tips = tips;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
        Cursor = Cursors.Hand;
        Size = new Size(ButtonLeft(Items.Length - 1) + Side + Pad, Side + Pad * 2);
        AccessibleName = L.T("Grids and guides");
        AccessibleRole = AccessibleRole.ToolBar;
    }

    // The options button was clicked: the editor opens the panel under it.
    public event Action? OptionsClicked;

    // The panel is open: its button stays lit.
    public bool PanelOpen
    {
        get => open;
        set
        {
            open = value;
            Invalidate();
        }
    }

    private int Side => Dpi.Px(this, 30);
    private int Pad => Dpi.Px(this, 4);
    private int SeparatorWidth => Dpi.Px(this, 9);

    private int ButtonLeft(int index) => Pad + index * (Side + Dpi.Px(this, 2)) + (Items[index] == Item.Options ? SeparatorWidth : 0);

    private Rectangle ButtonBounds(int index) => new Rectangle(ButtonLeft(index), Pad, Side, Side);

    private int At(Point point)
    {
        for (int i = 0; i < Items.Length; i++)
        {
            if (ButtonBounds(i).Contains(point)) return i;
        }
        return -1;
    }

    private bool On(Item item) => item switch
    {
        Item.Grid => aids.GridOn,
        Item.Rulers => aids.Rulers,
        Item.Guides => aids.UserGuides,
        Item.Snap => aids.SnapOn,
        _ => open
    };

    private string TipOf(Item item) => item switch
    {
        Item.Grid => L.T("Grid") + " (G)",
        Item.Rulers => L.T("Rulers") + " (R)",
        Item.Guides => L.T("My guides") + " (H)\n" + L.T("Drag one out of a ruler. Right-click removes it."),
        Item.Snap => L.T("Snapping") + "\n" + L.T("While dragging: Shift keeps one axis, Ctrl does not snap."),
        _ => L.T("Grids and guides: all the settings")
    };

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        // A rounded bar: the corners belong to the map behind it.
        using GraphicsPath path = Dpi.Rounded(new Rectangle(0, 0, Width, Height), Dpi.Px(this, 9));
        Region = new Region(path);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int index = At(e.Location);
        if (index == hot) return;
        hot = index;
        tips.SetToolTip(this, index >= 0 ? TipOf(Items[index]) : null);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hot = -1;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int index = At(e.Location);
        if (e.Button != MouseButtons.Left || index < 0) return;
        switch (Items[index])
        {
            case Item.Grid: aids.GridOn = !aids.GridOn; break;
            case Item.Rulers: aids.Rulers = !aids.Rulers; break;
            case Item.Guides: aids.UserGuides = !aids.UserGuides; break;
            case Item.Snap: aids.SnapOn = !aids.SnapOn; break;
            default:
                OptionsClicked?.Invoke();
                return;
        }
        aids.Commit();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Palette p = Theme.P;
        Graphics g = e.Graphics;
        g.Clear(p.Surface);
        Dpi.Smooth(g);
        using (GraphicsPath frame = Dpi.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), Dpi.Px(this, 9)))
        using (var line = new Pen(p.BorderStrong))
            g.DrawPath(line, frame);

        for (int i = 0; i < Items.Length; i++)
        {
            Rectangle box = ButtonBounds(i);
            bool on = On(Items[i]);
            if (on || i == hot)
            {
                using GraphicsPath path = Dpi.Rounded(box, Dpi.Px(this, 6));
                using var fill = new SolidBrush(on ? Theme.Blend(p.Surface, p.Accent, i == hot ? 0.36f : 0.26f) : p.ButtonHover);
                g.FillPath(fill, path);
                if (on)
                {
                    using var edge = new Pen(Theme.Blend(p.Surface, p.Accent, 0.62f));
                    g.DrawPath(edge, path);
                }
            }
            int icon = Dpi.Px(this, 16);
            DrawIcon(g, Items[i], new Rectangle(box.X + (box.Width - icon) / 2, box.Y + (box.Height - icon) / 2, icon, icon), on ? p.Text : p.Muted);
        }

        int x = ButtonLeft(Items.Length - 1) - SeparatorWidth / 2 - 1;
        using var separator = new Pen(p.Border);
        g.DrawLine(separator, x, Pad + 3, x, Height - Pad - 3);
    }

    // The icons, drawn on a 16 x 16 grid.
    private static void DrawIcon(Graphics g, Item item, Rectangle box, Color color)
    {
        GraphicsState state = g.Save();
        g.TranslateTransform(box.X, box.Y);
        g.ScaleTransform(box.Width / 16f, box.Height / 16f);
        using var pen = new Pen(color, 1.4f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var fill = new SolidBrush(color);
        switch (item)
        {
            case Item.Grid:
                foreach (float at in new[] { 5.5f, 10.5f })
                {
                    g.DrawLine(pen, at, 1.5f, at, 14.5f);
                    g.DrawLine(pen, 1.5f, at, 14.5f, at);
                }
                break;
            case Item.Rulers:
                g.DrawLines(pen, new[] { new PointF(1.5f, 1.5f), new PointF(14.5f, 1.5f), new PointF(14.5f, 6), new PointF(6, 6), new PointF(6, 14.5f), new PointF(1.5f, 14.5f), new PointF(1.5f, 1.5f) });
                foreach (float at in new[] { 8.5f, 11.5f })
                {
                    g.DrawLine(pen, at, 2, at, 3.8f);
                    g.DrawLine(pen, 2, at, 3.8f, at);
                }
                break;
            case Item.Guides:
                g.DrawLine(pen, 5.5f, 1, 5.5f, 15);
                g.DrawLine(pen, 1, 10.5f, 15, 10.5f);
                g.FillEllipse(fill, 3.6f, 8.6f, 3.8f, 3.8f);
                break;
            case Item.Snap:                                             // a magnet
                using (var thick = new Pen(color, 3.6f))
                {
                    g.DrawArc(thick, 3.2f, 2.4f, 9.6f, 10.4f, 0, 180);
                    g.DrawLine(thick, 3.2f, 7.8f, 3.2f, 2);
                    g.DrawLine(thick, 12.8f, 7.8f, 12.8f, 2);
                }
                using (var gap = new Pen(Theme.P.Surface, 1.2f))
                {
                    g.DrawLine(gap, 1, 4.6f, 6, 4.6f);
                    g.DrawLine(gap, 10, 4.6f, 15, 4.6f);
                }
                break;
            default:                                                    // three sliders
                foreach ((float y, float knob) in new[] { (3.5f, 10.5f), (8f, 5f), (12.5f, 9f) })
                {
                    g.DrawLine(pen, 1.5f, y, 14.5f, y);
                    g.FillEllipse(fill, knob - 2.2f, y - 2.2f, 4.4f, 4.4f);
                }
                break;
        }
        g.Restore(state);
    }
}
