using System.Drawing.Drawing2D;
using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.EnemyAi;

// The states of a formation drawn as a graph, like the AI's: a box per state in the order of the list (how long it lasts and what
// it does), a solid arrow to the state that follows, and a dashed one for each link that sends the formation to a state, with what
// causes it. The state the simulator is in is violet with a bar of the time gone. A click picks a state in the list.
internal sealed class FormationStateGraph : Control
{
    private const float NodeWidth = 190f;
    private const float NodeHeight = 64f;
    private const float ColumnGap = 56f;
    private const float RowGap = 70f;
    // Below this zoom the text of a box is too small: a longer graph is shown at it and moved instead.
    private const float Readable = 0.8f;
    // Room over the first row for the arrows and labels of the links that come from any state.
    private const float Headroom = 56f;

    private FormationFile? file;
    private string selected = "";
    private string running = "";
    private double runningSeconds;

    private float zoom = 1f;
    private float panX;
    private float panY;
    // How many boxes in a row, chosen so they show as large as they can.
    private int columns = 4;
    private bool autoFit = true;
    // Everything at once, however small (a double click).
    private bool showAll;
    // The graph is bigger than the room at the readable zoom.
    private bool overflows;
    private bool panning;
    private Point lastMouse;

    public FormationStateGraph()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        MinimumSize = new Size(160, 120);
    }

    // A state was clicked (its id).
    public event Action<string>? StateChosen;

    // The formation changed or another one was opened (the object is read as it is now on every paint).
    public void Bind(FormationFile? next)
    {
        if (!ReferenceEquals(file, next))
        {
            file = next;
            autoFit = true;
            showAll = false;
        }
        if (autoFit) Fit();
        Invalidate();
    }

    public void Select(string id)
    {
        if (selected == id) return;
        selected = id;
        if (autoFit) Reveal(id);
        Invalidate();
    }

    public void SetRunning(string id, double seconds)
    {
        if (running == id && Math.Abs(runningSeconds - seconds) < 0.05) return;
        bool moved = running != id;
        running = id;
        runningSeconds = seconds;
        // A long graph follows the state the simulator goes to, until it is moved by hand.
        if (moved && autoFit) Reveal(id);
        if (Visible) Invalidate();
    }

    private List<FormationStateDef> States() =>
        file?.States?.Where(s => s != null && !string.IsNullOrWhiteSpace(s.Id)).ToList() ?? new List<FormationStateDef>();

    private RectangleF NodeAt(int index) =>
        new RectangleF(index % columns * (NodeWidth + ColumnGap), index / columns * (NodeHeight + RowGap), NodeWidth, NodeHeight);

    // ------------------------------------------------------------------ view

    public void Fit()
    {
        autoFit = true;
        int count = States().Count;
        overflows = false;
        if (count == 0 || Width < 40 || Height < 40) return;
        float best = 0f, width = 0f, height = 0f;
        for (int c = 1; c <= count; c++)
        {
            float w = c * (NodeWidth + ColumnGap) - ColumnGap;
            float h = (float)Math.Ceiling(count / (double)c) * (NodeHeight + RowGap) - RowGap;
            // Room around for the arrows that go over and under the boxes; a tie goes to the fewer rows.
            float z = Math.Min(1.2f, Math.Min(Width / (w + 60f), Height / (h + 110f)));
            if (z < best - 0.001f) continue;
            best = z;
            columns = c;
            width = w;
            height = h;
        }
        overflows = best < Readable;
        if (overflows && !showAll)
        {
            // As wide as the room, moved up and down.
            zoom = Readable;
            columns = Math.Clamp((int)((Width / zoom - 40f + ColumnGap) / (NodeWidth + ColumnGap)), 1, count);
            width = columns * (NodeWidth + ColumnGap) - ColumnGap;
            panX = Math.Max(10f, (Width - width * zoom) / 2f);
            panY = Headroom * zoom;
            Reveal(running.Length > 0 ? running : selected);
        }
        else
        {
            zoom = Math.Max(0.25f, best);
            panX = Math.Max(10f, (Width - width * zoom) / 2f);
            panY = Math.Max(Headroom * zoom, (Height - height * zoom) / 2f);
        }
        Invalidate();
    }

    // Moves a graph that does not fit so that this state is in view.
    private void Reveal(string id)
    {
        if (!overflows || showAll || id.Length == 0) return;
        List<FormationStateDef> states = States();
        int at = states.FindIndex(s => s.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (at < 0) return;
        RectangleF node = NodeAt(at);
        float top = node.Y * zoom + panY;
        float bottom = node.Bottom * zoom + panY;
        if (top >= 24f * zoom && bottom <= Height - 24f) return;
        float height = (float)Math.Ceiling(states.Count / (double)columns) * (NodeHeight + RowGap) - RowGap;
        float wanted = Height / 2f - (node.Y + node.Height / 2f) * zoom;
        panY = Math.Clamp(wanted, Math.Min(Headroom * zoom, Height - (height + 30f) * zoom), Headroom * zoom);
        Invalidate();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (autoFit) Fit();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible && autoFit) Fit();
    }

    private PointF ToGraph(Point p) => new PointF((p.X - panX) / zoom, (p.Y - panY) / zoom);

    private FormationStateDef? Under(Point p)
    {
        PointF at = ToGraph(p);
        List<FormationStateDef> states = States();
        for (int i = states.Count - 1; i >= 0; i--)
            if (NodeAt(i).Contains(at)) return states[i];
        return null;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        lastMouse = e.Location;
        FormationStateDef? hit = e.Button == MouseButtons.Left ? Under(e.Location) : null;
        if (hit != null)
        {
            selected = hit.Id;
            StateChosen?.Invoke(hit.Id);
            Invalidate();
        }
        else panning = true;
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (panning)
        {
            autoFit = false;
            panX += e.X - lastMouse.X;
            panY += e.Y - lastMouse.Y;
            Invalidate();
        }
        else Cursor = Under(e.Location) != null ? Cursors.Hand : Cursors.Default;
        lastMouse = e.Location;
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        panning = false;
        base.OnMouseUp(e);
    }

    // A double click on the background: everything at once, or back to the readable view that follows the states.
    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button != MouseButtons.Left || Under(e.Location) != null) return;
        showAll = autoFit && !showAll;
        Fit();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        float before = zoom;
        autoFit = false;
        zoom = Math.Clamp(zoom * (e.Delta > 0 ? 1.12f : 1f / 1.12f), 0.25f, 2.5f);
        float k = zoom / before;
        panX = e.X - (e.X - panX) * k;
        panY = e.Y - (e.Y - panY) * k;
        Invalidate();
        base.OnMouseWheel(e);
    }

    // ------------------------------------------------------------------ drawing

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Palette p = Theme.P;
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(p.Input);
        List<FormationStateDef> states = States();
        if (file == null || states.Count == 0)
        {
            TextRenderer.DrawText(g, L.T("This formation has no states."), Font, ClientRectangle, p.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        g.TranslateTransform(panX, panY);
        g.ScaleTransform(zoom, zoom);

        // The state that follows each one that has an end of its own.
        for (int i = 0; i < states.Count; i++)
        {
            if (states[i].Duration <= 0f) continue;
            FormationStateDef next = FormationClock.Find(file, states[i].Next) ?? states[(i + 1) % states.Count];
            int to = states.IndexOf(next);
            if (to < 0) continue;
            Color color = states[i].Id == selected ? p.Good : Color.FromArgb(180, p.Muted);
            Arrow(g, i, to, color, states[i].Id == selected ? 2.4f : 1.6f, false, false);
        }
        DrawJumps(g, p, states);
        for (int i = 0; i < states.Count; i++) DrawNode(g, p, states, i);

        if (!overflows && !showAll) return;
        g.ResetTransform();
        string hint = showAll && autoFit ? L.T("Double click: follow the current state")
            : autoFit ? L.T("Drag to move, wheel to zoom, double click to show all")
            : L.T("Double click: follow the current state");
        Size size = TextRenderer.MeasureText(g, hint, Font);
        var box = new Rectangle(Width - size.Width - 8, Height - size.Height - 6, size.Width + 4, size.Height + 2);
        using (var back = new SolidBrush(Color.FromArgb(225, p.Input))) g.FillRectangle(back, box);
        TextRenderer.DrawText(g, hint, Font, box, p.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    // The links that send the formation to a state: from the states they are limited to, else into the state from above.
    private void DrawJumps(Graphics g, Theme.Palette p, List<FormationStateDef> states)
    {
        if (file == null) return;
        Color color = AiStateStyle.Running;
        var fromAny = new Dictionary<int, int>();
        using var font = new Font(FontFamily.GenericSansSerif, 8f);
        foreach (FormationLink link in file.Links)
        {
            if (link.Do?.Kind != "state") continue;
            int to = states.FindIndex(s => s.Id.Equals(link.Do.Target, StringComparison.OrdinalIgnoreCase));
            if (to < 0) continue;
            string cause = Cause(link);
            List<int> from = link.InState == null
                ? new List<int>()
                : link.InState.Select(id => states.FindIndex(s => s.Id.Equals(id, StringComparison.OrdinalIgnoreCase))).Where(i => i >= 0).ToList();
            if (from.Count > 0)
            {
                foreach (int i in from)
                {
                    PointF label = Arrow(g, i, to, color, 1.6f, true, true);
                    Label(g, p, font, cause, label, color);
                }
                continue;
            }
            fromAny.TryGetValue(to, out int count);
            fromAny[to] = count + 1;
            RectangleF node = NodeAt(to);
            float x = node.X + node.Width * (0.3f + 0.2f * (count % 3));
            var start = new PointF(x - 24f, node.Y - 34f - count % 2 * 16f);
            var end = new PointF(x, node.Y);
            using (var pen = DashPen(color, 1.6f))
            {
                pen.CustomEndCap = new AdjustableArrowCap(4f, 5f);
                g.DrawLine(pen, start, end);
            }
            Label(g, p, font, cause, new PointF(start.X, start.Y - 7f), color);
        }
    }

    private static Pen DashPen(Color color, float width) => new Pen(color, width) { DashStyle = DashStyle.Dash };

    // An arrow between two states; the point where its label goes is given back.
    private PointF Arrow(Graphics g, int from, int to, Color color, float width, bool jump, bool above)
    {
        RectangleF a = NodeAt(from);
        RectangleF b = NodeAt(to);
        PointF start, c1, c2, end, label;
        if (from == to)
        {
            start = new PointF(a.X + a.Width * 0.65f, a.Y);
            end = new PointF(a.X + a.Width * 0.35f, a.Y);
            c1 = new PointF(start.X + 14f, a.Y - 36f);
            c2 = new PointF(end.X - 14f, a.Y - 36f);
            label = new PointF(a.X + a.Width / 2f, a.Y - 34f);
        }
        else if (!jump && a.Y == b.Y && to == from + 1)
        {
            start = new PointF(a.Right, a.Y + a.Height / 2f);
            end = new PointF(b.X, b.Y + b.Height / 2f);
            c1 = start;
            c2 = end;
            label = new PointF((start.X + end.X) / 2f, start.Y - 9f);
        }
        else if (a.Y != b.Y)
        {
            // To another row: through the gap between the rows.
            bool down = b.Y > a.Y;
            start = new PointF(a.X + a.Width / 2f, down ? a.Bottom : a.Y);
            end = new PointF(b.X + b.Width / 2f, down ? b.Y : b.Bottom);
            float bend = RowGap * (down ? 0.6f : -0.6f);
            c1 = new PointF(start.X, start.Y + bend);
            c2 = new PointF(end.X, end.Y - bend);
            label = new PointF((start.X + end.X) / 2f, (start.Y + end.Y) / 2f);
        }
        else
        {
            // Back (or far) arrows run under the boxes, jumps over them.
            float side = above ? -1f : 1f;
            start = new PointF(a.X + a.Width / 2f + (above ? 20f : -20f), above ? a.Y : a.Bottom);
            end = new PointF(b.X + b.Width / 2f - (above ? 20f : -20f), above ? b.Y : b.Bottom);
            float lift = 30f + Math.Abs(to - from) * 6f;
            float level = above ? Math.Min(start.Y, end.Y) : Math.Max(start.Y, end.Y);
            c1 = new PointF(start.X, level + side * lift);
            c2 = new PointF(end.X, level + side * lift);
            label = new PointF((start.X + end.X) / 2f, level + side * (lift * 0.75f + 7f));
        }
        using (Pen pen = jump ? DashPen(color, width) : new Pen(color, width))
        {
            pen.CustomEndCap = new AdjustableArrowCap(4f, 5f);
            g.DrawBezier(pen, start, c1, c2, end);
        }
        return label;
    }

    private static void Label(Graphics g, Theme.Palette p, Font font, string text, PointF center, Color color)
    {
        SizeF size = g.MeasureString(text, font);
        var box = new RectangleF(center.X - size.Width / 2f - 2f, center.Y - size.Height / 2f, size.Width + 4f, size.Height);
        using (var back = new SolidBrush(Color.FromArgb(225, p.Input))) g.FillRectangle(back, box);
        using var ink = new SolidBrush(Theme.Dark ? Theme.Blend(color, Color.White, 0.3f) : color);
        g.DrawString(text, font, ink, box.X + 2f, box.Y);
    }

    private static string Cause(FormationLink link)
    {
        FormationWhen when = link.When ?? new FormationWhen();
        if (!string.IsNullOrWhiteSpace(when.Died)) return L.F("{0} dies", when.Died!);
        if (!string.IsNullOrWhiteSpace(when.LeaderState)) return L.F("leader AI: {0}", when.LeaderState!);
        float line = when.HealthBelow ?? 33f;
        return L.F("{0} under {1}%", when.Role ?? when.Member ?? "leader", (int)MathF.Round(line <= 1f ? line * 100f : line));
    }

    private void DrawNode(Graphics g, Theme.Palette p, List<FormationStateDef> states, int index)
    {
        FormationStateDef state = states[index];
        RectangleF rect = NodeAt(index);
        bool isRunning = state.Id.Equals(running, StringComparison.OrdinalIgnoreCase);
        bool isSelected = state.Id == selected;
        string start = file!.Start?.Length > 0 ? file.Start : states[0].Id;
        bool isFirst = state.Id.Equals(start, StringComparison.OrdinalIgnoreCase);

        using GraphicsPath path = Rounded(rect, 9f);
        Color fill = isRunning ? Color.FromArgb(118, 84, 200) : isSelected ? p.Selection : p.Surface;
        using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
        Color border = isSelected ? p.AccentText : isRunning ? Color.FromArgb(70, 40, 150) : isFirst ? p.Accent : p.BorderStrong;
        using (var pen = new Pen(border, isSelected || isRunning || isFirst ? 2.4f : 1.4f)) g.DrawPath(pen, path);

        // How much of the state is gone, while the simulator is in it.
        if (isRunning && state.Duration > 0f)
        {
            float share = (float)Math.Clamp(runningSeconds / state.Duration, 0.0, 1.0);
            using var bar = new SolidBrush(Color.FromArgb(230, 214, 196, 255));
            g.FillRectangle(bar, rect.X + 8f, rect.Bottom - 7f, (rect.Width - 16f) * share, 3f);
        }

        Color ink = isRunning ? Color.White : isSelected ? p.SelectionText : p.Text;
        using var bold = new Font(FontFamily.GenericSansSerif, 9.5f, FontStyle.Bold);
        using var small = new Font(FontFamily.GenericSansSerif, 8f);
        using var inkBrush = new SolidBrush(ink);
        using var mutedBrush = new SolidBrush(isRunning ? Color.FromArgb(225, 215, 250) : isSelected ? p.SelectionText : p.Muted);
        var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString((isFirst ? "▶ " : "") + state.Id, bold, inkBrush, new RectangleF(rect.X + 8f, rect.Y + 6f, rect.Width - 14f, 18f), format);
        string lasts = state.Duration > 0f ? state.Duration.ToString("0.##") + " s" : L.T("until a link");
        if (isRunning) lasts = runningSeconds.ToString("0.0") + " / " + lasts;
        g.DrawString(lasts, small, mutedBrush, new RectangleF(rect.X + 8f, rect.Y + 25f, rect.Width - 14f, 14f), format);
        var does = new List<string>();
        if (state.Turn != 0f) does.Add(L.F("turns {0}°", state.Turn.ToString("0")));
        if (state.Spin != 0f) does.Add(L.F("spins {0}°", state.Spin.ToString("0")));
        if (state.Push is { Count: > 0 }) does.Add(L.F("moves out {0}", StateEditor.PushText(state.Push)));
        string links = FormationRows.StateLinks(file, state);
        if (links.Length > 0) does.Add(links);
        if (does.Count > 0)
            g.DrawString(string.Join(", ", does), small, mutedBrush, new RectangleF(rect.X + 8f, rect.Y + 39f, rect.Width - 14f, 14f), format);
    }

    private static GraphicsPath Rounded(RectangleF r, float radius)
    {
        float d = radius * 2f;
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
