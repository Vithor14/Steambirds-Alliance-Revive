using System.Drawing.Drawing2D;

namespace SteambirdsLauncher.UI;

// The drawn pieces of the setup window: the black header, the three-step bar, the round numbers of the instructions, the
// box with the console command, the keyboard keys and the progress bar. All drawn from the palette, no picture of the game.

// Black plate with the project's emblem, like the header of the main window.
internal sealed class SetupHeader : Control, IThemeDrawn
{
    private readonly Image? emblem;
    private readonly string title;
    private readonly string subtitle;

    public SetupHeader(string title, string subtitle)
    {
        this.title = title;
        this.subtitle = subtitle;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        try
        {
            using Stream? stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("brand-emblem.png");
            if (stream != null) emblem = new Bitmap(stream);
        }
        catch
        {
            emblem = null;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Palette p = Theme.P;
        Graphics g = e.Graphics;
        g.Clear(p.NavBack);
        int left = Dpi.Px(this, 24);
        int size = Dpi.Px(this, 44);
        if (emblem != null)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(emblem, new Rectangle(left, (Height - size) / 2, size, size));
            left += size + Dpi.Px(this, 14);
        }
        Font big = Theme.Heading(14f);
        int bigHeight = TextRenderer.MeasureText("Ag", big).Height;
        int smallHeight = TextRenderer.MeasureText("Ag", Font).Height;
        int top = (Height - bigHeight - smallHeight) / 2;
        TextRenderer.DrawText(g, title, big, new Point(left, top), p.NavText, TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, subtitle, Font, new Point(left + Dpi.Px(this, 2), top + bigHeight), p.NavMuted, TextFormatFlags.NoPrefix);
        using var line = new SolidBrush(p.Accent);
        g.FillRectangle(line, 0, Height - Dpi.Px(this, 3), Width, Dpi.Px(this, 3));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) emblem?.Dispose();
        base.Dispose(disposing);
    }
}

// "1 Download the game — 2 Set up — 3 Play": done steps get a check, the current one is yellow.
internal sealed class SetupStepper : Control, IThemeDrawn
{
    private readonly string[] labels;
    private int current;

    public SetupStepper(params string[] labels)
    {
        this.labels = labels;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public int Current
    {
        get => current;
        set
        {
            current = value;
            AccessibleName = labels[Math.Clamp(value, 0, labels.Length - 1)];
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Palette p = Theme.P;
        Graphics g = e.Graphics;
        g.Clear(Dpi.BackdropOf(this));
        Dpi.Smooth(g);

        int circle = Dpi.Px(this, 26);
        int gap = Dpi.Px(this, 8);
        Font font = Theme.Heading(10f);
        var widths = new int[labels.Length];
        int total = 0;
        for (int i = 0; i < labels.Length; i++)
        {
            widths[i] = circle + gap + TextRenderer.MeasureText(g, labels[i], font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            total += widths[i];
        }
        int side = Dpi.Px(this, 28);
        int joint = labels.Length > 1 ? Math.Max(Dpi.Px(this, 20), (Width - side * 2 - total) / (labels.Length - 1)) : 0;
        int x = side;
        int y = (Height - circle) / 2;
        for (int i = 0; i < labels.Length; i++)
        {
            bool done = i < current;
            bool now = i == current;
            var bounds = new Rectangle(x, y, circle, circle);
            Color fill = now ? p.Accent : done ? Theme.Blend(p.Back, p.Good, 0.85f) : p.SurfaceAlt;
            using (var brush = new SolidBrush(fill)) g.FillEllipse(brush, bounds);
            if (done)
            {
                using var pen = new Pen(p.Back, Dpi.Px(this, 2.4f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLines(pen, new[]
                {
                    new PointF(x + circle * 0.28f, y + circle * 0.52f),
                    new PointF(x + circle * 0.44f, y + circle * 0.68f),
                    new PointF(x + circle * 0.73f, y + circle * 0.34f)
                });
            }
            else
            {
                TextRenderer.DrawText(g, (i + 1).ToString(), font, bounds, now ? p.AccentInk : p.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            var text = new Rectangle(x + circle + gap, y, widths[i] - circle - gap + Dpi.Px(this, 4), circle);
            TextRenderer.DrawText(g, labels[i], font, text, now ? p.Text : p.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            x += widths[i];
            if (i < labels.Length - 1)
            {
                using var line = new Pen(done ? p.Good : p.Border, Dpi.Px(this, 2f));
                g.DrawLine(line, x + Dpi.Px(this, 12), Height / 2, x + joint - Dpi.Px(this, 12), Height / 2);
                x += joint;
            }
        }
    }
}

// The big green check of the last step.
internal sealed class SuccessMark : Control, IThemeDrawn
{
    public SuccessMark()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = Dpi.Px(this, 96);
        TabStop = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Palette p = Theme.P;
        Graphics g = e.Graphics;
        g.Clear(Dpi.BackdropOf(this));
        Dpi.Smooth(g);
        float side = Height - 2;
        float x = (Width - side) / 2f;
        using (var halo = new SolidBrush(Theme.Blend(p.Back, p.Good, 0.18f))) g.FillEllipse(halo, x, 1, side, side);
        float inner = side * 0.72f;
        using (var disc = new SolidBrush(p.Good)) g.FillEllipse(disc, x + (side - inner) / 2, 1 + (side - inner) / 2, inner, inner);
        using var pen = new Pen(p.Back, Dpi.Px(this, 6f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, new[]
        {
            new PointF(x + side * 0.34f, side * 0.52f),
            new PointF(x + side * 0.45f, side * 0.63f),
            new PointF(x + side * 0.67f, side * 0.39f)
        });
    }
}

// The round number in front of an instruction.
internal sealed class NumberBadge : Control, IThemeDrawn
{
    public NumberBadge(int number)
    {
        Text = number.ToString();
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(Dpi.Px(this, 26), Dpi.Px(this, 26));
        Margin = new Padding(0, Dpi.Px(this, 2), Dpi.Px(this, 12), 0);
        TabStop = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Palette p = Theme.P;
        Graphics g = e.Graphics;
        g.Clear(Dpi.BackdropOf(this));
        Dpi.Smooth(g);
        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var brush = new SolidBrush(Theme.Blend(p.Back, p.Accent, 0.28f))) g.FillEllipse(brush, bounds);
        using (var pen = new Pen(p.Accent)) g.DrawEllipse(pen, bounds);
        TextRenderer.DrawText(g, Text, Theme.Heading(10f), bounds, p.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

// The command to paste, drawn like the line of a console (dark in both themes), with its Copy button.
internal sealed class CommandBox : Control, IThemeDrawn
{
    private static readonly Color Plate = Color.FromArgb(14, 10, 19);
    private static readonly Color Ink = Color.FromArgb(238, 232, 221);
    private static readonly Color Prompt = Color.FromArgb(248, 186, 36);

    private readonly string command;
    private readonly ThemedButton copy;
    private readonly Font mono = new Font(FontFamily.GenericMonospace, 9.5f);

    public CommandBox(string command, string copyText, Action onCopy)
    {
        this.command = command;
        AccessibleName = command;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        copy = new ThemedButton { Text = copyText, Compact = true };
        copy.Click += (_, _) => onCopy();
        Controls.Add(copy);
        // After the button exists: a new height lays the box out right away.
        Height = Dpi.Px(this, 42);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        Size size = copy.GetPreferredSize(Size.Empty);
        copy.SetBounds(Width - size.Width - Dpi.Px(this, 8), (Height - size.Height) / 2, size.Width, size.Height);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Dpi.BackdropOf(this));
        Dpi.Smooth(g);
        using (GraphicsPath path = Dpi.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), Dpi.Px(this, 7)))
        using (var fill = new SolidBrush(Plate))
            g.FillPath(fill, path);
        int left = Dpi.Px(this, 14);
        const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(g, "]", mono, new Rectangle(left, 0, Dpi.Px(this, 16), Height), Prompt, Plate, flags);
        int start = left + Dpi.Px(this, 16);
        TextRenderer.DrawText(g, command, mono, new Rectangle(start, 0, Math.Max(0, copy.Left - start - Dpi.Px(this, 8)), Height), Ink, Plate,
            flags | TextFormatFlags.EndEllipsis);
    }

    // The button sits on the dark plate, not on the window.
    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
    }

    public override Color BackColor
    {
        get => Plate;
        set { }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) mono.Dispose();
        base.Dispose(disposing);
    }
}

// Keys to press, drawn as keycaps: "Ctrl + V  then  Enter".
internal sealed class KeyHint : Control, IThemeDrawn
{
    private readonly (string Text, bool Key)[] parts;

    public KeyHint(params (string Text, bool Key)[] parts)
    {
        this.parts = parts;
        AccessibleName = string.Join(" ", parts.Select(part => part.Text));
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = Dpi.Px(this, 30);
        TabStop = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Palette p = Theme.P;
        Graphics g = e.Graphics;
        g.Clear(Dpi.BackdropOf(this));
        Dpi.Smooth(g);
        int x = 0;
        int height = Dpi.Px(this, 24);
        int y = (Height - height) / 2;
        Font keyFont = Theme.Heading(9.5f);
        foreach ((string text, bool key) in parts)
        {
            Font font = key ? keyFont : Font;
            int width = TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            if (key) width = Math.Max(Dpi.Px(this, 28), width + Dpi.Px(this, 18));
            var bounds = new Rectangle(x, y, width, height);
            if (key)
            {
                using GraphicsPath path = Dpi.Rounded(bounds, Dpi.Px(this, 5));
                using var fill = new SolidBrush(p.Surface);
                using var border = new Pen(p.BorderStrong);
                g.FillPath(fill, path);
                g.DrawPath(border, path);
                g.DrawLine(border, bounds.X + Dpi.Px(this, 4), bounds.Bottom + 1, bounds.Right - Dpi.Px(this, 4), bounds.Bottom + 1);
            }
            TextRenderer.DrawText(g, text, font, bounds, key ? p.Text : p.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            x += width + Dpi.Px(this, 7);
        }
    }
}

// A thin rounded bar: a fraction from 0 to 1, or a block that travels while the total is unknown.
internal sealed class SetupProgressBar : Control, IThemeDrawn
{
    private readonly System.Windows.Forms.Timer animation = new System.Windows.Forms.Timer { Interval = 30 };
    private double value;
    private float travel;
    private bool marquee;

    public SetupProgressBar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = Dpi.Px(this, 8);
        TabStop = false;
        animation.Tick += (_, _) =>
        {
            travel = (travel + 0.012f) % 1f;
            Invalidate();
        };
    }

    public bool Marquee
    {
        get => marquee;
        set
        {
            if (marquee == value) return;
            marquee = value;
            animation.Enabled = value;
            Invalidate();
        }
    }

    public double Value
    {
        get => value;
        set
        {
            this.value = Math.Clamp(value, 0, 1);
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Palette p = Theme.P;
        Graphics g = e.Graphics;
        g.Clear(Dpi.BackdropOf(this));
        Dpi.Smooth(g);
        var track = new Rectangle(0, 0, Width - 1, Height - 1);
        int radius = Height / 2;
        using GraphicsPath back = Dpi.Rounded(track, radius);
        using (var brush = new SolidBrush(p.SurfaceAlt)) g.FillPath(brush, back);

        Rectangle filled;
        if (marquee)
        {
            int width = track.Width / 4;
            filled = new Rectangle((int)((track.Width + width) * travel) - width, 0, width, track.Height);
        }
        else
        {
            filled = new Rectangle(0, 0, (int)Math.Round(track.Width * value), track.Height);
        }
        if (filled.Width <= 0) return;
        g.SetClip(back);
        using GraphicsPath front = Dpi.Rounded(filled, radius);
        using var accent = new SolidBrush(p.Accent);
        g.FillPath(accent, front);
        g.ResetClip();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) animation.Dispose();
        base.Dispose(disposing);
    }
}
