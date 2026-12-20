using System.Drawing.Drawing2D;

namespace SteambirdsLauncher.UI;

// One choice out of a few filters, each a pill with how many lines it keeps and, when it stands for a color of the list, a dot of
// that color (so the filters are the legend too). The pills wrap onto as many rows as the width needs. Left and Right move the pick.
internal sealed class FilterPills : Control, IThemeDrawn
{
    internal sealed record Pill(string Id, string Text, int Count, Func<Color>? Dot = null, string Tip = "");

    private readonly ToolTip tip = Ui.StyledTip(new ToolTip { AutoPopDelay = 12000, InitialDelay = 400 });
    private List<Pill> pills = new List<Pill>();
    private string selected = "";
    private int hot = -1;

    public event Action? SelectedChanged;

    public FilterPills()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Margin = new Padding(3, 2, 3, 6);
        Height = LogicalToDeviceUnits(30);
    }

    public string SelectedId => selected;

    // The pick stays when the pill is still there, else it goes to the first one.
    public void Set(IEnumerable<Pill> items)
    {
        pills = items.ToList();
        if (pills.All(p => p.Id != selected)) selected = pills.Count > 0 ? pills[0].Id : "";
        Relayout();
    }

    public void Select(string id)
    {
        if (id == selected || pills.All(p => p.Id != id)) return;
        selected = id;
        Invalidate();
        SelectedChanged?.Invoke();
    }

    private int PillHeight => Dpi.Px(this, 28);
    private int Gap => Dpi.Px(this, 6);

    private int TextWidth(string text) => TextRenderer.MeasureText(text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;

    private Rectangle[] Place(int width)
    {
        var rects = new Rectangle[pills.Count];
        int x = 0, y = 0;
        for (int i = 0; i < pills.Count; i++)
        {
            int w = TextWidth(pills[i].Text) + TextWidth(Number(pills[i])) + Dpi.Px(this, pills[i].Dot != null ? 46 : 32);
            if (x > 0 && x + w > width)
            {
                x = 0;
                y += PillHeight + Gap;
            }
            rects[i] = new Rectangle(x, y, w, PillHeight);
            x += w + Gap;
        }
        return rects;
    }

    private static string Number(Pill pill) => pill.Count.ToString("N0");

    private int HeightFor(int width)
    {
        if (pills.Count == 0) return PillHeight;
        Rectangle[] rects = Place(Math.Max(Dpi.Px(this, 80), width));
        return rects[^1].Bottom + 1;
    }

    private void Relayout()
    {
        int height = HeightFor(Width);
        if (Height != height) Height = height;
        Invalidate();
    }

    protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
    {
        base.SetBoundsCore(x, y, width, pills == null || pills.Count == 0 ? height : HeightFor(width), specified);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        int width = proposedSize.Width > 0 ? proposedSize.Width : Width;
        return new Size(width, HeightFor(width));
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        Relayout();
    }

    private int PillAt(Point point)
    {
        Rectangle[] rects = Place(Width);
        for (int i = 0; i < rects.Length; i++)
            if (rects[i].Contains(point)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int at = PillAt(e.Location);
        if (at == hot) return;
        hot = at;
        Cursor = at >= 0 ? Cursors.Hand : Cursors.Default;
        tip.SetToolTip(this, at >= 0 ? pills[at].Tip : "");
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
        int at = PillAt(e.Location);
        if (e.Button != MouseButtons.Left || at < 0) return;
        Focus();
        Select(pills[at].Id);
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is not (Keys.Left or Keys.Right) || pills.Count == 0) return;
        int at = pills.FindIndex(p => p.Id == selected) + (e.KeyCode == Keys.Left ? -1 : 1);
        Select(pills[Math.Clamp(at, 0, pills.Count - 1)].Id);
        e.Handled = true;
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Palette p = Theme.P;
        Graphics g = e.Graphics;
        Color backdrop = Dpi.BackdropOf(this);
        g.Clear(backdrop);
        Dpi.Smooth(g);

        const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        Rectangle[] rects = Place(Width);
        for (int i = 0; i < pills.Count; i++)
        {
            Pill pill = pills[i];
            bool on = pill.Id == selected;
            var rect = new Rectangle(rects[i].X, rects[i].Y, rects[i].Width - 1, rects[i].Height - 1);
            Color fill = on ? Theme.Blend(backdrop, p.Accent, Theme.Dark ? 0.18f : 0.34f) : i == hot ? p.SurfaceAlt : p.Input;
            using (GraphicsPath path = Dpi.Rounded(rect, rect.Height / 2))
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(on ? p.Accent : i == hot ? p.BorderStrong : p.Border))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            int x = rect.X + Dpi.Px(this, 12);
            if (pill.Dot != null)
            {
                int d = Dpi.Px(this, 9);
                using var brush = new SolidBrush(pill.Dot());
                g.FillEllipse(brush, x, rect.Y + (rect.Height - d) / 2, d, d);
                x += d + Dpi.Px(this, 7);
            }
            int text = TextWidth(pill.Text);
            TextRenderer.DrawText(g, pill.Text, Font, new Rectangle(x, rect.Y, text + 2, rect.Height), on || i == hot ? p.Text : p.Muted, flags);
            x += text + Dpi.Px(this, 8);
            TextRenderer.DrawText(g, Number(pill), Font, new Rectangle(x, rect.Y, TextWidth(Number(pill)) + 2, rect.Height), on ? p.AccentText : p.Muted, flags);

            if (Focused && ShowFocusCues && on)
            {
                using var ring = new Pen(p.AccentText) { DashStyle = DashStyle.Dot };
                using GraphicsPath path = Dpi.Rounded(Rectangle.Inflate(rect, -3, -3), rect.Height / 2);
                g.DrawPath(ring, path);
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) tip.Dispose();
        base.Dispose(disposing);
    }
}
