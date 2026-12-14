using System.Drawing.Drawing2D;
using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.EnemyAi;

// One row of the list of states: a mark for the first state (star) or for the one the simulator runs (play, in violet), the
// name, how it moves or the behavior it acts like, small icons for what else it does (shoots or not, summons, shield, look,
// events) and how many ways out it has (in the warning color when it has none).
internal static class AiStateRows
{
    public static void Paint(Graphics g, Rectangle bounds, JsonObject state, JsonObject? values, bool first, bool running, bool selected, string what, Font font)
    {
        Theme.Palette p = Theme.P;
        float scale = Math.Max(1f, g.DpiX / 96f);
        int S(int v) => (int)Math.Round(v * scale);
        Color text = selected ? p.SelectionText : p.Text;
        Color muted = selected ? p.SelectionText : p.Muted;
        const TextFormatFlags line = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                     TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;

        if (running)
        {
            using var bar = new SolidBrush(AiStateStyle.Running);
            g.FillRectangle(bar, bounds.X, bounds.Y + S(3), S(3), bounds.Height - S(6));
        }

        int x = bounds.X + S(6);
        if (running) Icons.Draw(g, AiStateStyle.RunningGlyph, new Rectangle(x, bounds.Y, S(18), bounds.Height), AiStateStyle.Running, 9f);
        else if (first) Icons.Draw(g, AiStateStyle.FirstGlyph, new Rectangle(x, bounds.Y, S(18), bounds.Height), p.Accent, 9f);
        x += S(22);

        // ---- the ways out, at the right
        int ways = Json.ArrOrNull(state, "transitions")?.Count ?? 0;
        string waysText = ways == 0 ? L.T("no way out") : ways == 1 ? L.T("1 way out") : L.F("{0} ways out", ways);
        int waysWidth = TextRenderer.MeasureText(g, waysText, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
        int right = bounds.Right - S(8);
        TextRenderer.DrawText(g, waysText, font, new Rectangle(right - waysWidth, bounds.Y, waysWidth + 2, bounds.Height),
            ways == 0 ? p.Warn : muted, line);
        right -= waysWidth + S(10);

        // ---- the icons of what it does, left of the ways out
        var extras = new List<(string Glyph, Color Color)>();
        if (AiStateStyle.HasEvents(state)) extras.Add((AiStateStyle.EventGlyph, p.Muted));
        if (AiStateStyle.HasLook(state)) extras.Add((AiStateStyle.LookGlyph, AiStateStyle.Look));
        if (Json.Bool(state, "shield")) extras.Add((AiStateStyle.ShieldGlyph, AiStateStyle.Shield));
        if (AiStateStyle.HasSummons(state)) extras.Add((AiStateStyle.SummonGlyph, AiStateStyle.Summon));
        if (AiStateStyle.Shoots(values)) extras.Add((AiStateStyle.WeaponGlyph, AiStateStyle.Weapon));
        foreach ((string glyph, Color color) in extras)
        {
            right -= S(20);
            Icons.Draw(g, glyph, new Rectangle(right, bounds.Y, S(20), bounds.Height), color, 10f);
        }
        right -= S(8);

        // ---- the name and what it acts like
        Font bold = Ui.BoldFont;
        string id = Json.Str(state, "id", "?");
        int room = Math.Max(0, right - x);
        int nameWidth = Math.Min(TextRenderer.MeasureText(g, id, running || first ? bold : font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + S(2),
            Math.Max(0, room - S(40)));
        TextRenderer.DrawText(g, id, running || first ? bold : font, new Rectangle(x, bounds.Y, nameWidth, bounds.Height), text, line);
        x += nameWidth + S(8);

        if (what.Length > 0 && x + S(30) < right)
        {
            int chipWidth = Math.Min(TextRenderer.MeasureText(g, what, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + S(12), right - x);
            var chip = new Rectangle(x, bounds.Y + S(4), chipWidth, bounds.Height - S(8));
            SmoothingMode smoothing = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Dpi.Rounded(chip, S(5)))
            using (var back = new SolidBrush(Theme.Blend(selected ? p.Selection : p.Input, AiStateStyle.Move, 0.16f)))
            using (var pen = new Pen(Theme.Blend(selected ? p.Selection : p.Input, AiStateStyle.Move, 0.45f)))
            {
                g.FillPath(back, path);
                g.DrawPath(pen, path);
            }
            g.SmoothingMode = smoothing;
            TextRenderer.DrawText(g, what, font, Rectangle.Inflate(chip, -S(6), 0), text, line);
        }
    }
}
