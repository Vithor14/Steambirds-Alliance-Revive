using System.Drawing.Drawing2D;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.EnemyAi;

namespace SteambirdsLauncher.UI;

// How "who made it" looks: one color and one short word per kind, the same in the filters, in the list and in the details.
internal static class CreditLook
{
    public static Color ColorOf(CreditKind kind) => kind switch
    {
        CreditKind.Hand => Theme.P.Good,
        CreditKind.Assisted => Theme.Dark ? Color.FromArgb(112, 178, 255) : Color.FromArgb(34, 98, 172),
        CreditKind.Original => Theme.P.AccentText,
        CreditKind.Unsaid => Theme.Dark ? Color.FromArgb(190, 164, 255) : Color.FromArgb(104, 76, 166),
        CreditKind.Batch => Theme.P.Bad,
        _ => Theme.P.Muted
    };

    public static string Label(CreditKind kind) => kind switch
    {
        CreditKind.Hand => L.T("By hand"),
        CreditKind.Assisted => L.T("AI assistant"),
        CreditKind.Original => L.T("Original game"),
        CreditKind.Unsaid => L.T("Not said"),
        CreditKind.Batch => L.T("In batch"),
        _ => L.T("No AI of its own")
    };

    public static string Explanation(CreditKind kind) => kind switch
    {
        CreditKind.Hand => L.T("Made by a person, in the editors or by hand."),
        CreditKind.Assisted => L.T("Made by an AI assistant from a person's description."),
        CreditKind.Original => L.T("Converted from the files of the original game."),
        CreditKind.Unsaid => L.T("The file does not say how it was made (a contributor's file, for example)."),
        CreditKind.Batch => L.T("Made by an AI assistant in batch and not reviewed yet."),
        _ => L.T("Nothing was made for the unit: it runs a generic AI.")
    };

    // A rounded plate with a dot and the word, as tall as the room allows.
    public static int DrawBadge(Graphics g, Control scale, Rectangle room, CreditKind kind, Font font, Color backdrop, string? text = null)
    {
        text ??= Label(kind);
        Color tone = ColorOf(kind);
        int height = Math.Min(room.Height - 2, Dpi.Px(scale, 22));
        int width = Math.Min(room.Width, TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + Dpi.Px(scale, 30));
        if (width < Dpi.Px(scale, 24)) return 0;
        var plate = new Rectangle(room.X, room.Y + (room.Height - height) / 2, width - 1, height - 1);
        SmoothingMode smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (GraphicsPath path = Dpi.Rounded(plate, plate.Height / 2))
        using (var fill = new SolidBrush(Theme.Blend(backdrop, tone, 0.16f)))
        using (var border = new Pen(Theme.Blend(backdrop, tone, 0.45f)))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }
        int dot = Dpi.Px(scale, 7);
        using (var brush = new SolidBrush(tone)) g.FillEllipse(brush, plate.X + Dpi.Px(scale, 9), plate.Y + (plate.Height - dot) / 2, dot, dot);
        g.SmoothingMode = smoothing;
        TextRenderer.DrawText(g, text, font, new Rectangle(plate.X + Dpi.Px(scale, 21), plate.Y, plate.Width - Dpi.Px(scale, 24), plate.Height), Theme.P.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        return width;
    }
}

// The badge as a control, for the details panel.
internal sealed class CreditBadge : Control, IThemeDrawn
{
    private readonly CreditKind kind;

    public CreditBadge(CreditKind kind)
    {
        this.kind = kind;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        TabStop = false;
        Margin = new Padding(3, 2, 3, 2);
        Size = GetPreferredSize(Size.Empty);
    }

    public override Size GetPreferredSize(Size proposedSize) =>
        new Size(TextRenderer.MeasureText(CreditLook.Label(kind), Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + Dpi.Px(this, 30), Dpi.Px(this, 24));

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        Size = GetPreferredSize(Size.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Color backdrop = Dpi.BackdropOf(this);
        e.Graphics.Clear(backdrop);
        CreditLook.DrawBadge(e.Graphics, this, new Rectangle(0, 0, Width, Height), kind, Font, backdrop);
    }
}
