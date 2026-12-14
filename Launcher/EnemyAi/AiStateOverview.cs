using System.Drawing.Drawing2D;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.EnemyAi;

// The selected state at a glance, over its sections: its name, what it does as colored chips (movement, weapons, summons,
// shield, look...) and its ways out in the order they are checked. Clicking a chip or a way out opens the section that edits it,
// so the card is also the table of contents of the sections under it.
internal sealed class AiStateOverview : Control, IThemeDrawn
{
    // One chip: the section it opens, its icon, its short name, what the state does there, its color and whether it is used.
    internal sealed record Chip(string Section, string Glyph, string Title, string Text, Color Color, bool Active);

    // One way out: the state it goes to and the conditions, in words.
    internal sealed record Way(string Target, string When);

    private sealed record Hit(Rectangle Bounds, Action Click, string Tip);

    private readonly List<Hit> hits = new List<Hit>();
    private readonly ToolTip tip = Ui.StyledTip(new ToolTip { AutoPopDelay = 14000, InitialDelay = 450 });
    private string title = "";
    private bool first;
    private bool running;
    private IReadOnlyList<Chip> chips = Array.Empty<Chip>();
    private IReadOnlyList<Way> ways = Array.Empty<Way>();
    private int hover = -1;

    public event Action<string>? SectionRequested;
    public event Action<int>? WayRequested;
    public event Action? RenameRequested;
    public event Action? SetFirstRequested;

    public AiStateOverview()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AutoSize = true;
        Margin = new Padding(0, LogicalToDeviceUnits(2), 0, LogicalToDeviceUnits(6));
    }

    public void Show(string stateName, bool isFirst, bool isRunning, IReadOnlyList<Chip> stateChips, IReadOnlyList<Way> waysOut)
    {
        title = stateName;
        first = isFirst;
        running = isRunning;
        chips = stateChips;
        ways = waysOut;
        hover = -1;
        tip.SetToolTip(this, null);
        Size = GetPreferredSize(new Size(Width, 0));
        Parent?.PerformLayout(this, nameof(Size));
        Invalidate();
    }

    public void SetRunning(bool isRunning)
    {
        if (running == isRunning) return;
        running = isRunning;
        Invalidate();
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        int width = proposedSize.Width > 1 && proposedSize.Width < int.MaxValue / 2 ? proposedSize.Width : Width;
        return new Size(width, Arrange(null, Math.Max(Dpi.Px(this, 200), width)));
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        // The chips wrap: a narrower card is a taller one.
        int height = Arrange(null, Math.Max(Dpi.Px(this, 200), Width));
        if (height != Height) Height = height;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Palette p = Theme.P;
        e.Graphics.Clear(Dpi.BackdropOf(this));
        Dpi.Smooth(e.Graphics);
        var card = new Rectangle(0, 0, Width - 1, Height - 1);
        using (GraphicsPath path = Dpi.Rounded(card, Dpi.Px(this, 8)))
        using (var back = new SolidBrush(p.Surface))
        using (var line = new Pen(p.Border))
        {
            e.Graphics.FillPath(back, path);
            e.Graphics.DrawPath(line, path);
        }
        Arrange(e.Graphics, Width);
    }

    // Lays out the card, collecting what can be clicked, and draws it when g is not null. Returns its height.
    private int Arrange(Graphics? g, int width)
    {
        Theme.Palette p = Theme.P;
        hits.Clear();
        int pad = Dpi.Px(this, 10);
        int inner = Math.Max(1, width - pad * 2);
        int y = Dpi.Px(this, 8);
        const TextFormatFlags line = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                     TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;

        // ---- the name, its badges, and the quick commands at the right
        int titleHeight = Dpi.Px(this, 26);
        Font heading = Theme.Heading(11.5f);
        int right = width - pad;
        right = DrawLink(g, L.T("Rename"), AiStateStyle.RenameGlyph, right, y, titleHeight, () => RenameRequested?.Invoke(), L.T("Rename this state (F2 in the list of states)."));
        if (!first)
            right = DrawLink(g, L.T("Set as first"), AiStateStyle.FirstGlyph, right - Dpi.Px(this, 4), y, titleHeight, () => SetFirstRequested?.Invoke(), L.T("The AI starts in this state."));

        int x = pad;
        int badgeWidths = (first ? BadgeWidth(L.T("first state")) + Dpi.Px(this, 6) : 0) + (running ? BadgeWidth(L.T("running")) + Dpi.Px(this, 6) : 0);
        int nameRoom = Math.Max(Dpi.Px(this, 40), right - x - badgeWidths - Dpi.Px(this, 8));
        int nameWidth = Math.Min(nameRoom, TextRenderer.MeasureText(title, heading, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 2);
        if (g != null) TextRenderer.DrawText(g, title, heading, new Rectangle(x, y, nameWidth, titleHeight), p.Text, line);
        x += nameWidth + Dpi.Px(this, 8);
        if (first) x = DrawBadge(g, L.T("first state"), p.AccentText, x, y, titleHeight) + Dpi.Px(this, 6);
        if (running) DrawBadge(g, L.T("running"), AiStateStyle.Running, x, y, titleHeight);
        y += titleHeight + Dpi.Px(this, 6);

        // ---- the chips, wrapping
        int chipHeight = Dpi.Px(this, 28);
        int gap = Dpi.Px(this, 6);
        int cx = pad;
        for (int i = 0; i < chips.Count; i++)
        {
            Chip chip = chips[i];
            string label = chip.Title + "  ";
            int labelWidth = TextRenderer.MeasureText(label, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            int textWidth = TextRenderer.MeasureText(chip.Text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            int chipWidth = Math.Min(Math.Min(inner, Dpi.Px(this, 360)), Dpi.Px(this, 34) + labelWidth + textWidth + Dpi.Px(this, 4));
            if (cx > pad && cx + chipWidth > width - pad)
            {
                cx = pad;
                y += chipHeight + gap;
            }
            var bounds = new Rectangle(cx, y, chipWidth, chipHeight);
            int index = hits.Count;
            hits.Add(new Hit(bounds, () => SectionRequested?.Invoke(chip.Section), chip.Title + ": " + chip.Text));
            if (g != null)
            {
                bool hot = hover == index;
                Color tint = chip.Active ? chip.Color : p.Muted;
                Color fill = chip.Active ? Theme.Blend(p.Surface, chip.Color, hot ? 0.26f : 0.15f) : hot ? p.ButtonHover : p.Surface;
                Color border = chip.Active ? Theme.Blend(p.Surface, chip.Color, hot ? 0.9f : 0.55f) : p.Border;
                using (GraphicsPath path = Dpi.Rounded(bounds, Dpi.Px(this, 7)))
                using (var back = new SolidBrush(fill))
                using (var pen = new Pen(border))
                {
                    g.FillPath(back, path);
                    g.DrawPath(pen, path);
                }
                Icons.Draw(g, chip.Glyph, new Rectangle(bounds.X + Dpi.Px(this, 6), bounds.Y, Dpi.Px(this, 20), bounds.Height), tint, 11f);
                int tx = bounds.X + Dpi.Px(this, 30);
                TextRenderer.DrawText(g, label, Font, new Rectangle(tx, bounds.Y, labelWidth + 1, bounds.Height), p.Muted, line);
                TextRenderer.DrawText(g, chip.Text, Font, new Rectangle(tx + labelWidth, bounds.Y, bounds.Right - tx - labelWidth - Dpi.Px(this, 6), bounds.Height),
                    chip.Active ? p.Text : p.Muted, line);
            }
            cx += chipWidth + gap;
        }
        if (chips.Count > 0) y += chipHeight;

        // ---- the ways out
        y += Dpi.Px(this, 8);
        int rowHeight = Dpi.Px(this, 24);
        if (ways.Count == 0)
        {
            var bounds = new Rectangle(pad, y, inner, rowHeight);
            int index = hits.Count;
            hits.Add(new Hit(bounds, () => SectionRequested?.Invoke("transitions"), L.T("Add a way out in the Transitions section.")));
            if (g != null)
            {
                Icons.Draw(g, "", new Rectangle(bounds.X, bounds.Y, Dpi.Px(this, 20), bounds.Height), p.Warn, 11f);
                TextRenderer.DrawText(g, L.T("No way out: the unit stays in this state."), Font,
                    new Rectangle(bounds.X + Dpi.Px(this, 24), bounds.Y, bounds.Width - Dpi.Px(this, 24), bounds.Height), hover == index ? p.AccentText : p.Warn, line);
            }
            y += rowHeight;
        }
        else
        {
            if (g != null)
                TextRenderer.DrawText(g, L.T("Ways out, checked in this order"), Font, new Rectangle(pad, y, inner, Dpi.Px(this, 18)), p.Muted, line);
            y += Dpi.Px(this, 20);
            int targetWidth = 0;
            foreach (Way way in ways)
                targetWidth = Math.Max(targetWidth, TextRenderer.MeasureText(way.Target, Ui.BoldFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width);
            targetWidth = Math.Min(targetWidth + Dpi.Px(this, 8), Math.Max(Dpi.Px(this, 60), inner / 3));
            for (int i = 0; i < ways.Count; i++)
            {
                Way way = ways[i];
                var bounds = new Rectangle(pad, y, inner, rowHeight);
                int number = i;
                int index = hits.Count;
                hits.Add(new Hit(bounds, () => WayRequested?.Invoke(number), "→ " + way.Target + "\n" + way.When));
                if (g != null)
                {
                    if (hover == index)
                    {
                        using GraphicsPath path = Dpi.Rounded(bounds, Dpi.Px(this, 5));
                        using var back = new SolidBrush(p.ButtonHover);
                        g.FillPath(back, path);
                    }
                    var circle = new Rectangle(bounds.X + Dpi.Px(this, 2), bounds.Y + Dpi.Px(this, 3), Dpi.Px(this, 18), Dpi.Px(this, 18));
                    using (var pen = new Pen(p.BorderStrong)) g.DrawEllipse(pen, circle);
                    TextRenderer.DrawText(g, (i + 1).ToString(), Font, circle, p.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    int tx = circle.Right + Dpi.Px(this, 6);
                    Icons.Draw(g, AiStateStyle.WaysGlyph, new Rectangle(tx, bounds.Y, Dpi.Px(this, 14), bounds.Height), p.AccentText, 9f);
                    tx += Dpi.Px(this, 18);
                    TextRenderer.DrawText(g, way.Target, Ui.BoldFont, new Rectangle(tx, bounds.Y, targetWidth, bounds.Height), p.Text, line);
                    tx += targetWidth + Dpi.Px(this, 6);
                    TextRenderer.DrawText(g, way.When, Font, new Rectangle(tx, bounds.Y, Math.Max(0, bounds.Right - tx - Dpi.Px(this, 4)), bounds.Height), p.Muted, line);
                }
                y += rowHeight;
            }
        }
        return y + Dpi.Px(this, 8);
    }

    private int BadgeWidth(string text) =>
        TextRenderer.MeasureText(text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + Dpi.Px(this, 14);

    private int DrawBadge(Graphics? g, string text, Color color, int x, int top, int height)
    {
        int width = BadgeWidth(text);
        if (g != null)
        {
            var bounds = new Rectangle(x, top + Dpi.Px(this, 4), width, height - Dpi.Px(this, 8));
            using (GraphicsPath path = Dpi.Rounded(bounds, bounds.Height / 2))
            using (var back = new SolidBrush(Theme.Blend(Theme.P.Surface, color, 0.2f)))
            using (var pen = new Pen(Theme.Blend(Theme.P.Surface, color, 0.6f)))
            {
                g.FillPath(back, path);
                g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, text, Font, bounds, Theme.P.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
        return x + width;
    }

    // A small command at the right of the title, drawn from `right` leftward. Returns where it starts.
    private int DrawLink(Graphics? g, string text, string glyph, int right, int top, int height, Action click, string help)
    {
        int width = TextRenderer.MeasureText(text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + Dpi.Px(this, 30);
        var bounds = new Rectangle(right - width, top, width, height);
        int index = hits.Count;
        hits.Add(new Hit(bounds, click, help));
        if (g != null)
        {
            Theme.Palette p = Theme.P;
            if (hover == index)
            {
                using GraphicsPath path = Dpi.Rounded(bounds, Dpi.Px(this, 6));
                using var back = new SolidBrush(p.ButtonHover);
                g.FillPath(back, path);
            }
            Icons.Draw(g, glyph, new Rectangle(bounds.X + Dpi.Px(this, 4), bounds.Y, Dpi.Px(this, 16), bounds.Height), hover == index ? p.AccentText : p.Muted, 9f);
            TextRenderer.DrawText(g, text, Font, new Rectangle(bounds.X + Dpi.Px(this, 24), bounds.Y, width - Dpi.Px(this, 26), bounds.Height),
                hover == index ? p.Text : p.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
        return bounds.X;
    }

    private int HitAt(Point point)
    {
        for (int i = 0; i < hits.Count; i++)
            if (hits[i].Bounds.Contains(point)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int at = HitAt(e.Location);
        if (at == hover) return;
        hover = at;
        Cursor = at >= 0 ? Cursors.Hand : Cursors.Default;
        tip.SetToolTip(this, at >= 0 ? hits[at].Tip : null);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (hover < 0) return;
        hover = -1;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        int at = HitAt(e.Location);
        if (at >= 0) hits[at].Click();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) tip.Dispose();
        base.Dispose(disposing);
    }
}
