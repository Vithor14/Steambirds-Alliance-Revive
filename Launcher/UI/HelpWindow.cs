using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.UI;

// One page of a help window: a title and its paragraphs (English texts; the window translates each one with L.T, so every
// paragraph is a line of the language file). A paragraph that starts with "## " is a sub-heading; one that starts with
// "- " is an item of a list; the others are plain text.
internal sealed class HelpTopic
{
    public HelpTopic(string title, params string[] paragraphs)
    {
        Title = title;
        Paragraphs = paragraphs;
    }

    public string Title { get; }
    public IReadOnlyList<string> Paragraphs { get; }
}

// The help of an editor: a search box, the topics it matches on the left, the text of the chosen one on the right.
// One window per editor (the "key"): asking again brings the same window to the front on the topic asked.
internal sealed class HelpWindow : Form
{
    private static readonly Dictionary<string, HelpWindow> Open = new Dictionary<string, HelpWindow>(StringComparer.Ordinal);

    private readonly string key;
    private readonly IReadOnlyList<HelpTopic> topics;
    private readonly SearchBar header;
    private readonly ThemedTextBox search;
    private readonly ThemedButton previous;
    private readonly ThemedButton next;
    private readonly ThemedButton clear;
    private readonly Label matchLabel;
    private readonly FlowLayoutPanel trail;
    private readonly Card topicsCard;
    private readonly ListBox list;
    private readonly Panel reading;
    private readonly RichTextBox text;
    private readonly Panel empty;
    private readonly Label emptyTitle;
    private readonly Label emptyBody;
    private readonly List<int> shown = new List<int>();
    private readonly List<int> hitCounts = new List<int>();
    private readonly List<(int Start, int Length)> ranges = new List<(int Start, int Length)>();

    private Font? titleFont;
    private Font? sectionFont;
    private Font? bodyFont;
    private bool suppress;
    private bool filling;
    private int? prefer;
    private bool landOnLastMatch;
    private int hover = -1;
    private int matchIndex = -1;

    private HelpWindow(string key, string title, IReadOnlyList<HelpTopic> topics)
    {
        this.key = key;
        this.topics = topics;
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        ClientSize = new Size(980, 660);
        MinimumSize = new Size(860, 520);
        KeyPreview = true;

        search = new ThemedTextBox { PlaceholderText = L.T("Search topics and text..."), TabIndex = 0 };
        search.HandleCreated += (_, _) => ShowSearchCue();
        search.TextChanged += (_, _) => { if (!suppress) ApplyFilter(); };
        previous = new ThemedButton { Text = "‹", Compact = true, Kind = ButtonKind.Quiet, Margin = new Padding(0, 0, 2, 0), TabIndex = 3 };
        next = new ThemedButton { Text = "›", Compact = true, Kind = ButtonKind.Quiet, Margin = new Padding(2, 0, 0, 0), TabIndex = 4 };
        clear = Ui.Button(L.T("Clear"), (_, _) => ClearSearch());
        clear.Margin = new Padding(10, 0, 0, 0);
        clear.TabIndex = 5;
        matchLabel = new Label { AutoSize = true, Margin = new Padding(8, 6, 8, 0), TextAlign = ContentAlignment.MiddleCenter };
        previous.Tip = L.T("Previous match (Shift+F3)");
        next.Tip = L.T("Next match (F3)");
        clear.Tip = L.T("Clears the search and shows every topic.");
        previous.AccessibleName = L.T("Previous match");
        next.AccessibleName = L.T("Next match");
        previous.Click += (_, _) => Step(-1);
        next.Click += (_, _) => Step(1);

        trail = new FlowLayoutPanel
        {
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        trail.Controls.Add(previous);
        trail.Controls.Add(matchLabel);
        trail.Controls.Add(next);
        trail.Controls.Add(clear);
        header = new SearchBar(search, trail) { Dock = DockStyle.Top, Height = 56 };

        list = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false,
            BorderStyle = BorderStyle.None,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 32,
            HorizontalScrollbar = false,
            TabIndex = 1
        };
        list.DrawItem += DrawTopic;
        list.SelectedIndexChanged += (_, _) => { if (!filling) ShowCurrent(); };
        list.MouseMove += (_, e) =>
        {
            int at = list.IndexFromPoint(e.Location);
            if (at == hover) return;
            hover = at;
            list.Invalidate();
        };
        list.MouseLeave += (_, _) =>
        {
            if (hover < 0) return;
            hover = -1;
            list.Invalidate();
        };

        topicsCard = new Card { Title = L.T("Topics"), Dock = DockStyle.Left, Width = 340, Margin = Padding.Empty };
        topicsCard.Controls.Add(list);

        text = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            DetectUrls = false,
            TabIndex = 2,
            ScrollBars = RichTextBoxScrollBars.Vertical
        };
        emptyTitle = new Label { AutoSize = true, Text = L.T("No matches") };
        emptyBody = new Label { AutoSize = true };
        ThemedButton clearEmpty = Ui.Primary(L.T("Clear search"), (_, _) => ClearSearch());
        empty = new Panel { Dock = DockStyle.Fill, Visible = false };
        empty.Controls.Add(emptyTitle);
        empty.Controls.Add(emptyBody);
        empty.Controls.Add(clearEmpty);
        empty.Resize += (_, _) => CenterEmpty(clearEmpty);
        reading = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 12, 8) };
        reading.Controls.Add(text);
        reading.Controls.Add(empty);

        var article = Ui.Framed(reading);
        article.Margin = Padding.Empty;
        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 10, 12, 0) };
        body.Controls.Add(article);
        body.Controls.Add(new Panel { Dock = DockStyle.Left, Width = 10 });
        body.Controls.Add(topicsCard);

        var hint = new Label
        {
            AutoSize = false,
            Text = L.T("Up and down move through the topics. Ctrl+F goes to the search. F3 and Shift+F3 move through the matches. Esc clears the search, and the next Esc closes.")
        };
        var close = Ui.Button(L.T("Close"), (_, _) => Close());
        close.TabIndex = 6;
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 58 };
        footer.Controls.Add(hint);
        footer.Controls.Add(close);
        footer.Resize += (_, _) =>
        {
            int y = Math.Max(8, (footer.ClientSize.Height - close.Height) / 2);
            close.Location = new Point(Math.Max(8, footer.ClientSize.Width - close.Width - 12), y);
            hint.SetBounds(14, 6, Math.Max(40, close.Left - 26), Math.Max(20, footer.ClientSize.Height - 12));
        };

        Controls.Add(body);
        Controls.Add(footer);
        Controls.Add(header);
        Theme.AttachWindow(this);
        Ui.SetRole(matchLabel, TextRole.Muted);
        Ui.SetRole(emptyBody, TextRole.Muted);
        Ui.SetRole(hint, TextRole.Muted);
        emptyTitle.Font = new Font(Font.FontFamily, 14f, FontStyle.Bold);
        ApplyReadingColors();
        AcceptButton = null;
        CancelButton = close;
        FormClosed += (_, _) =>
        {
            Open.Remove(this.key);
            titleFont?.Dispose();
            sectionFont?.Dispose();
            bodyFont?.Dispose();
        };
    }

    // Opens the help (or brings the open one to the front) on the topic with this index.
    // Topic 0 puts the caret in the search box, so F1 and then typing finds a page.
    public static void ShowFor(IWin32Window owner, string key, string title, IReadOnlyList<HelpTopic> topics, int topic = 0)
    {
        bool find = topic <= 0;
        if (Open.TryGetValue(key, out HelpWindow? existing) && !existing.IsDisposed)
        {
            existing.Select(topic);
            if (existing.WindowState == FormWindowState.Minimized) existing.WindowState = FormWindowState.Normal;
            existing.Activate();
            existing.BeginInvoke(find ? existing.FocusSearch : existing.FocusList);
            return;
        }
        var window = new HelpWindow(key, title, topics);
        Open[key] = window;
        window.Select(topic);
        window.Show(owner);
        window.BeginInvoke(find ? window.FocusSearch : window.FocusList);
    }

    private void FocusSearch()
    {
        search.Focus();
        search.SelectAll();
    }

    private void FocusList()
    {
        if (list.Items.Count > 0) list.Focus();
        else search.Focus();
    }

    private void ClearSearch()
    {
        search.Clear();
        FocusSearch();
    }

    private void Select(int index)
    {
        prefer = topics.Count == 0 ? 0 : Math.Clamp(index, 0, topics.Count - 1);
        if (search.TextLength > 0)
        {
            suppress = true;
            search.Text = "";
            suppress = false;
        }
        ApplyFilter();
    }

    private string[] QueryTokens() =>
        search.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private void ApplyFilter()
    {
        string[] tokens = QueryTokens();
        int keep = prefer ?? (list.SelectedIndex >= 0 && list.SelectedIndex < shown.Count ? shown[list.SelectedIndex] : -1);
        prefer = null;

        var nextShown = new List<int>();
        var nextCounts = new List<int>();
        var titles = new List<string>();
        for (int i = 0; i < topics.Count; i++)
        {
            if (!Matches(topics[i], tokens)) continue;
            nextShown.Add(i);
            nextCounts.Add(tokens.Length == 0 ? 0 : FindRanges(Plain(topics[i]), tokens).Count);
            titles.Add(L.T(topics[i].Title));
        }

        filling = true;
        list.BeginUpdate();
        list.Items.Clear();
        shown.Clear();
        hitCounts.Clear();
        shown.AddRange(nextShown);
        hitCounts.AddRange(nextCounts);
        foreach (string item in titles) list.Items.Add(item);
        list.EndUpdate();
        filling = false;

        if (shown.Count == 0)
        {
            ranges.Clear();
            matchIndex = -1;
            text.Visible = false;
            empty.Visible = true;
            emptyBody.Text = L.T("Nothing in this help contains every word you typed.") + "\n\n" +
                             L.T("Try fewer words, or a word from a menu, a tool or a field.");
            topicsCard.Title = L.T("Topics");
            CenterEmpty();
            UpdateNavigator();
            return;
        }

        empty.Visible = false;
        text.Visible = true;
        int at = keep >= 0 ? shown.IndexOf(keep) : 0;
        if (at < 0) at = 0;
        if (list.SelectedIndex == at) ShowCurrent();
        else list.SelectedIndex = at;
    }

    private void ShowCurrent()
    {
        if (list.SelectedIndex < 0 || list.SelectedIndex >= shown.Count) return;
        empty.Visible = false;
        text.Visible = true;
        HelpTopic topic = topics[shown[list.SelectedIndex]];
        Render(topic);
        ranges.Clear();
        ranges.AddRange(FindRanges(text.Text, QueryTokens()));
        if (list.SelectedIndex < hitCounts.Count) hitCounts[list.SelectedIndex] = ranges.Count;
        matchIndex = ranges.Count == 0 ? -1 : landOnLastMatch ? ranges.Count - 1 : 0;
        landOnLastMatch = false;
        PaintRanges(scroll: true);
        topicsCard.Title = QueryTokens().Length == 0 ? L.T("Topics") : TopicCount(shown.Count);
        list.Invalidate(list.GetItemRectangle(list.SelectedIndex));
        UpdateNavigator();
    }

    private void UpdateNavigator()
    {
        bool searching = QueryTokens().Length > 0;
        trail.Visible = searching;
        if (!searching)
        {
            topicsCard.Title = L.T("Topics");
            header.PerformLayout();
            return;
        }
        if (shown.Count == 0)
        {
            matchLabel.Text = L.T("No matches");
            previous.Enabled = false;
            next.Enabled = false;
            header.PerformLayout();
            return;
        }
        int total = 0;
        int before = 0;
        for (int i = 0; i < shown.Count && i < hitCounts.Count; i++)
        {
            int count = i == list.SelectedIndex ? ranges.Count : hitCounts[i];
            if (i < list.SelectedIndex) before += count;
            total += count;
        }
        matchLabel.Text = total == 0
            ? TopicCount(shown.Count)
            : L.F("Match {0} of {1}", before + Math.Max(0, matchIndex) + 1, total);
        bool canStep = shown.Count > 1 || ranges.Count > 1;
        previous.Enabled = canStep;
        next.Enabled = canStep;
        header.PerformLayout();
    }

    private void Step(int direction)
    {
        if (shown.Count == 0) return;
        if (ranges.Count > 0)
        {
            int nextMatch = matchIndex + direction;
            if (nextMatch >= 0 && nextMatch < ranges.Count)
            {
                matchIndex = nextMatch;
                PaintRanges(scroll: true);
                UpdateNavigator();
                return;
            }
        }
        if (shown.Count == 1)
        {
            if (ranges.Count == 0) return;
            matchIndex = direction > 0 ? 0 : ranges.Count - 1;
            PaintRanges(scroll: true);
            UpdateNavigator();
            return;
        }
        int at = list.SelectedIndex + direction;
        if (at < 0) at = shown.Count - 1;
        else if (at >= shown.Count) at = 0;
        landOnLastMatch = direction < 0;
        list.SelectedIndex = at;
    }

    private void Render(HelpTopic topic)
    {
        ApplyReadingColors();
        Theme.Palette p = Theme.P;
        text.SuspendLayout();
        text.Clear();
        Append(L.T(topic.Title) + "\n", TitleFontOf(), p.Text, 0);
        for (int i = 0; i < topic.Paragraphs.Count; i++)
        {
            string source = topic.Paragraphs[i];
            string line = L.T(source);
            bool nextIsItem = i + 1 < topic.Paragraphs.Count && topic.Paragraphs[i + 1].StartsWith("- ", StringComparison.Ordinal);
            if (line.StartsWith("## ", StringComparison.Ordinal))
                Append(line.Substring(3) + "\n", SectionFontOf(), p.AccentText, 0, before: true);
            else if (line.StartsWith("- ", StringComparison.Ordinal))
                Append("•  " + line.Substring(2) + (nextIsItem ? "\n" : "\n\n"), BodyFontOf(), p.Text, 16);
            else
                Append(line + "\n\n", BodyFontOf(), p.Text, 0);
        }
        text.ResumeLayout();
    }

    private void PaintRanges(bool scroll)
    {
        Theme.Palette p = Theme.P;
        Color soft = Theme.Blend(p.Input, p.Accent, 0.42f);
        text.SuspendLayout();
        for (int i = 0; i < ranges.Count; i++)
        {
            (int start, int length) = ranges[i];
            if (start < 0 || length <= 0 || start + length > text.TextLength) continue;
            text.Select(start, length);
            bool current = i == matchIndex;
            text.SelectionBackColor = current ? p.Accent : soft;
            text.SelectionColor = current ? p.AccentInk : p.Text;
        }
        if (scroll)
        {
            if (matchIndex >= 0 && matchIndex < ranges.Count)
            {
                text.Select(ranges[matchIndex].Start, 0);
                text.ScrollToCaret();
            }
            else
            {
                text.Select(0, 0);
                text.ScrollToCaret();
            }
        }
        else text.Select(0, 0);
        text.ResumeLayout();
    }

    private void ApplyReadingColors()
    {
        Theme.Palette p = Theme.P;
        reading.BackColor = p.Input;
        text.BackColor = p.Input;
        text.ForeColor = p.Text;
        empty.BackColor = p.Input;
        emptyTitle.BackColor = p.Input;
        emptyBody.BackColor = p.Input;
    }

    // The system hides a box's hint while it has the focus. This search is focused on F1, so the hint stays until there is text.
    private void ShowSearchCue()
    {
        if (search.IsHandleCreated)
            SendMessage(search.Handle, 0x1501, (IntPtr)1, search.PlaceholderText ?? "");
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, string text);

    private void Append(string line, Font font, Color color, int indent, bool before = false)
    {
        text.SelectionStart = text.TextLength;
        text.SelectionLength = 0;
        text.SelectionIndent = indent;
        text.SelectionHangingIndent = indent > 0 ? 14 : 0;
        text.SelectionFont = font;
        text.SelectionColor = color;
        text.SelectionBackColor = text.BackColor;
        text.AppendText((before && text.TextLength > 0 ? "\n" : "") + line);
    }

    private void DrawTopic(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= list.Items.Count) return;
        Theme.Palette p = Theme.P;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        bool hot = e.Index == hover && !selected;
        Color back = selected ? p.Selection : hot ? p.SurfaceAlt : p.Input;
        Color fore = selected ? p.SelectionText : p.Text;
        using (var fill = new SolidBrush(back)) e.Graphics.FillRectangle(fill, e.Bounds);
        int bar = Math.Max(3, list.LogicalToDeviceUnits(3));
        if (selected)
        {
            using var mark = new SolidBrush(p.Accent);
            e.Graphics.FillRectangle(mark, e.Bounds.Left, e.Bounds.Top, bar, e.Bounds.Height);
        }

        int count = e.Index < hitCounts.Count ? hitCounts[e.Index] : 0;
        int rightPad = list.LogicalToDeviceUnits(10);
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
        Font font = e.Font ?? list.Font;
        if (count > 0 && QueryTokens().Length > 0)
        {
            string badge = count.ToString();
            Size size = TextRenderer.MeasureText(e.Graphics, badge, font, Size.Empty, TextFormatFlags.NoPadding);
            int badgeWidth = size.Width + list.LogicalToDeviceUnits(8);
            var badgeRect = new Rectangle(e.Bounds.Right - badgeWidth - list.LogicalToDeviceUnits(8), e.Bounds.Top, badgeWidth, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, badge, font, badgeRect, selected ? fore : p.AccentText,
                flags | TextFormatFlags.HorizontalCenter);
            rightPad = badgeWidth + list.LogicalToDeviceUnits(14);
        }
        int left = e.Bounds.Left + list.LogicalToDeviceUnits(12);
        var textRect = new Rectangle(left, e.Bounds.Top, Math.Max(10, e.Bounds.Width - (left - e.Bounds.Left) - rightPad), e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, list.Items[e.Index]?.ToString() ?? "", font, textRect, fore, flags | TextFormatFlags.Left);
    }

    private void CenterEmpty()
    {
        if (empty.Controls.Count < 3) return;
        CenterEmpty(empty.Controls[2]);
    }

    private void CenterEmpty(Control clearEmpty)
    {
        int width = Math.Min(empty.LogicalToDeviceUnits(440), Math.Max(empty.LogicalToDeviceUnits(180), empty.ClientSize.Width - empty.LogicalToDeviceUnits(48)));
        emptyTitle.MaximumSize = new Size(width, 0);
        emptyBody.MaximumSize = new Size(width, 0);
        int blockWidth = Math.Max(emptyTitle.PreferredSize.Width, Math.Max(emptyBody.PreferredSize.Width, clearEmpty.Width));
        int blockHeight = emptyTitle.PreferredSize.Height + empty.LogicalToDeviceUnits(8) + emptyBody.PreferredSize.Height + empty.LogicalToDeviceUnits(16) + clearEmpty.Height;
        int x = Math.Max(0, (empty.ClientSize.Width - blockWidth) / 2);
        int y = Math.Max(empty.LogicalToDeviceUnits(12), (empty.ClientSize.Height - blockHeight) / 2);
        emptyTitle.Location = new Point(x, y);
        emptyBody.Location = new Point(x, emptyTitle.Bottom + empty.LogicalToDeviceUnits(8));
        clearEmpty.Location = new Point(x, emptyBody.Bottom + empty.LogicalToDeviceUnits(16));
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyListMetrics();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplyListMetrics();
    }

    private void ApplyListMetrics()
    {
        int height = Math.Max(list.Font.Height + list.LogicalToDeviceUnits(14), list.LogicalToDeviceUnits(32));
        if (list.ItemHeight != height) list.ItemHeight = height;
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.F:
                FocusSearch();
                return true;
            case Keys.F3:
                Step(1);
                return true;
            case Keys.Shift | Keys.F3:
                Step(-1);
                return true;
            case Keys.Escape:
                if (search.TextLength > 0) ClearSearch();
                else Close();
                return true;
            case Keys.Down when search.Focused && list.Items.Count > 0:
                if (list.SelectedIndex < 0) list.SelectedIndex = 0;
                list.Focus();
                return true;
            case Keys.Up when list.Focused && list.SelectedIndex <= 0:
                FocusSearch();
                return true;
            case Keys.Enter when search.Focused:
                if (text.Visible) text.Focus();
                else if (list.Items.Count > 0) list.Focus();
                return true;
        }
        return base.ProcessCmdKey(ref message, keyData);
    }

    private static string TopicCount(int count) => count == 1 ? L.T("1 topic") : L.F("{0} topics", count);

    private Font TitleFontOf() => titleFont ??= new Font(Font.FontFamily, 16f, FontStyle.Bold, GraphicsUnit.Point);
    private Font SectionFontOf() => sectionFont ??= new Font(Font.FontFamily, 11.5f, FontStyle.Bold, GraphicsUnit.Point);
    private Font BodyFontOf() => bodyFont ??= new Font(Font.FontFamily, 10f, FontStyle.Regular, GraphicsUnit.Point);

    private static bool Matches(HelpTopic topic, string[] tokens)
    {
        if (tokens.Length == 0) return true;
        string hay = Fold(Haystack(topic));
        foreach (string token in tokens)
        {
            string folded = Fold(token);
            if (folded.Length == 0) continue;
            if (hay.IndexOf(folded, StringComparison.Ordinal) < 0) return false;
        }
        return true;
    }

    private static string Haystack(HelpTopic topic)
    {
        var sb = new StringBuilder();
        sb.AppendLine(topic.Title);
        sb.AppendLine(L.T(topic.Title));
        foreach (string paragraph in topic.Paragraphs)
        {
            sb.AppendLine(paragraph);
            sb.AppendLine(L.T(paragraph));
        }
        return sb.ToString();
    }

    // The words a reader sees, without the "## " and "- " marks, so a count of matches agrees with the page.
    private static string Plain(HelpTopic topic)
    {
        var sb = new StringBuilder();
        sb.AppendLine(L.T(topic.Title));
        foreach (string paragraph in topic.Paragraphs)
        {
            string line = L.T(paragraph);
            if (line.StartsWith("## ", StringComparison.Ordinal)) sb.AppendLine(line.Substring(3));
            else if (line.StartsWith("- ", StringComparison.Ordinal)) sb.AppendLine(line.Substring(2));
            else sb.AppendLine(line);
        }
        return sb.ToString();
    }

    private static List<(int Start, int Length)> FindRanges(string text, string[] tokens)
    {
        var raw = new List<(int Start, int Length)>();
        foreach (string token in tokens) raw.AddRange(FindToken(text, token));
        raw.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : b.Length.CompareTo(a.Length));
        var merged = new List<(int Start, int Length)>();
        foreach ((int start, int length) in raw)
        {
            if (merged.Count == 0)
            {
                merged.Add((start, length));
                continue;
            }
            (int lastStart, int lastLength) = merged[merged.Count - 1];
            int lastEnd = lastStart + lastLength;
            int end = start + length;
            if (start <= lastEnd) merged[merged.Count - 1] = (lastStart, Math.Max(lastEnd, end) - lastStart);
            else merged.Add((start, length));
        }
        return merged;
    }

    // Marks of length 1 are not painted: a single letter would color half the page. They still filter the list.
    private static List<(int Start, int Length)> FindToken(string text, string token)
    {
        var hits = new List<(int Start, int Length)>();
        if (token.Length == 0 || text.Length == 0) return hits;
        string foldedToken = Fold(token);
        if (foldedToken.Length < 2) return hits;
        string folded = Fold(text);
        if (folded.Length != text.Length)
        {
            int at = 0;
            while (at <= text.Length - token.Length)
            {
                int found = text.IndexOf(token, at, StringComparison.OrdinalIgnoreCase);
                if (found < 0) break;
                hits.Add((found, token.Length));
                at = found + token.Length;
            }
            return hits;
        }
        int from = 0;
        while (from <= folded.Length - foldedToken.Length)
        {
            int found = folded.IndexOf(foldedToken, from, StringComparison.Ordinal);
            if (found < 0) break;
            hits.Add((found, foldedToken.Length));
            from = found + foldedToken.Length;
        }
        return hits;
    }

    // Lower case, and without accents, so "formacao" finds "formação". One Latin letter stays one letter.
    private static string Fold(string text)
    {
        if (text.Length == 0) return text;
        string form = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(form.Length);
        foreach (char c in form)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    // The bar at the top: the search field, and the match buttons on its right. A steam-yellow line sits under it.
    private sealed class SearchBar : Panel
    {
        private readonly TextBox searchBox;
        private readonly Control trail;

        public SearchBar(TextBox searchBox, Control trail)
        {
            this.searchBox = searchBox;
            this.trail = trail;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            Padding = new Padding(14, 10, 14, 12);
            Controls.Add(searchBox);
            Controls.Add(trail);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            Rectangle area = DisplayRectangle;
            int right = area.Right;
            if (trail.Visible)
            {
                Size size = trail.GetPreferredSize(new Size(area.Width / 2, area.Height));
                int y = area.Top + Math.Max(0, (area.Height - size.Height) / 2);
                trail.SetBounds(right - size.Width, y, size.Width, size.Height);
                right = trail.Left - 8;
            }
            int height = Math.Max(searchBox.PreferredHeight, searchBox.Height);
            int top = area.Top + Math.Max(0, (area.Height - height) / 2);
            searchBox.SetBounds(area.Left, top, Math.Max(40, right - area.Left), height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.Palette p = Theme.P;
            e.Graphics.Clear(p.Back);
            using var bar = new SolidBrush(p.Accent);
            int thickness = Math.Max(2, LogicalToDeviceUnits(2));
            e.Graphics.FillRectangle(bar, 0, Height - thickness, Width, thickness);
        }
    }
}
