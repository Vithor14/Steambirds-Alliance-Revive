using System.Drawing.Drawing2D;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// The categories of a page of the right panel as a row of chips that wraps onto more rows: an icon in the color of the group
// of tools that makes them, the name and how many the map has (an empty one is dimmed). One click shows a category, so what
// a page holds is seen at a glance instead of being hidden in a drop-down.
internal sealed class CategoryBar : Control, IThemeDrawn
{
    internal sealed class Category
    {
        public Category(string id, string title, ToolGroup group, Action<Graphics, Rectangle, Color> icon, string tip = "")
        {
            Id = id;
            Title = title;
            Group = group;
            Icon = icon;
            Tip = tip;
        }

        public string Id { get; }
        public string Title { get; }
        public ToolGroup Group { get; }
        public Action<Graphics, Rectangle, Color> Icon { get; }
        public string Tip { get; }
        // How many the map has; -1 = no number (a form of settings).
        public int Count { get; set; } = -1;
        public bool Shown { get; set; } = true;
    }

    private readonly List<Category> categories = new List<Category>();
    private readonly ToolTip tip = Ui.StyledTip(new ToolTip { ShowAlways = true });
    private string selected = "";
    private Category? hot;

    public CategoryBar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        AccessibleRole = AccessibleRole.PageTabList;
        Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
        Margin = new Padding(3, 4, 3, 2);
        Height = LogicalToDeviceUnits(28);
    }

    public event Action? SelectionChanged;

    // The id of the category shown. A hidden or unknown id is ignored.
    public string Selected
    {
        get => selected;
        set
        {
            Category? next = categories.FirstOrDefault(c => c.Id == value && c.Shown);
            if (next == null || next.Id == selected) return;
            selected = next.Id;
            AccessibleName = next.Title;
            Invalidate();
            SelectionChanged?.Invoke();
        }
    }

    public void Add(Category category)
    {
        categories.Add(category);
        if (selected.Length == 0 && category.Shown) Selected = category.Id;
        Relayout();
    }

    public void SetCount(string id, int count)
    {
        Category? category = categories.FirstOrDefault(c => c.Id == id);
        if (category == null || category.Count == count) return;
        category.Count = count;
        Relayout();
    }

    // Shows only the categories "which" picks (room mode); the first of them is selected when the chosen one goes away.
    public void ShowOnly(Func<string, bool> which)
    {
        foreach (Category category in categories) category.Shown = which(category.Id);
        if (!categories.Any(c => c.Shown && c.Id == selected))
        {
            selected = "";
            Category? first = categories.FirstOrDefault(c => c.Shown);
            if (first != null) Selected = first.Id;
        }
        Relayout();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) tip.Dispose();
        base.Dispose(disposing);
    }

    // ------------------------------------------------------------------ layout

    private int ChipHeight => Dpi.Px(this, 26);
    private int Gap => Dpi.Px(this, 4);

    private static string Number(Category category) => category.Count > 0 ? category.Count.ToString() : "";

    private int WidthOf(Category category)
    {
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        int width = Dpi.Px(this, 8 + 14 + 6 + 10) + TextRenderer.MeasureText(category.Title, Font, Size.Empty, flags).Width;
        string number = Number(category);
        if (number.Length > 0) width += Dpi.Px(this, 6) + TextRenderer.MeasureText(number, Font, Size.Empty, flags).Width;
        return width;
    }

    private List<(Category Category, Rectangle Box)> Place(int width)
    {
        var boxes = new List<(Category, Rectangle)>();
        int x = 0, y = 0;
        foreach (Category category in categories)
        {
            if (!category.Shown) continue;
            int w = WidthOf(category);
            if (x > 0 && x + w > width)
            {
                x = 0;
                y += ChipHeight + Gap;
            }
            boxes.Add((category, new Rectangle(x, y, w, ChipHeight)));
            x += w + Gap;
        }
        return boxes;
    }

    private int HeightFor(int width)
    {
        List<(Category Category, Rectangle Box)> boxes = Place(Math.Max(Dpi.Px(this, 80), width));
        return boxes.Count == 0 ? ChipHeight : boxes[^1].Box.Bottom + 1;
    }

    // Before the first layout there is no width yet: one row, so a narrow width is never measured.
    private void Relayout()
    {
        int height = Width > 0 ? HeightFor(Width) : ChipHeight;
        if (Height != height) Height = height;
        FitRow();
        Invalidate();
    }

    protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
    {
        base.SetBoundsCore(x, y, width, categories.Count == 0 || width <= 0 ? height : HeightFor(width), specified);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        FitRow();
    }

    // In a table, its row is given the height of the chips: the table cannot measure a control that wraps by itself.
    private void FitRow()
    {
        if (Parent is not TableLayoutPanel table) return;
        int row = table.GetRow(this);
        if (row < 0 || row >= table.RowStyles.Count) return;
        float need = Height + Margin.Vertical;
        if (table.RowStyles[row].SizeType != SizeType.Absolute || Math.Abs(table.RowStyles[row].Height - need) > 0.5f)
            table.RowStyles[row] = new RowStyle(SizeType.Absolute, need);
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        Relayout();
    }

    // ------------------------------------------------------------------ input

    private Category? At(Point point) => Place(Width).FirstOrDefault(x => x.Box.Contains(point)).Category;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Category? under = At(e.Location);
        if (!ReferenceEquals(under, hot))
        {
            hot = under;
            Cursor = under != null ? Cursors.Hand : Cursors.Default;
            tip.SetToolTip(this, under?.Tip ?? "");
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hot = null;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Category? under = At(e.Location);
        if (e.Button == MouseButtons.Left && under != null)
        {
            Focus();
            Selected = under.Id;
        }
        base.OnMouseDown(e);
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    // The arrows move to the next or the previous category, like tabs.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        int step = e.KeyCode is Keys.Left or Keys.Up ? -1 : e.KeyCode is Keys.Right or Keys.Down ? 1 : 0;
        if (step != 0)
        {
            List<Category> shown = categories.Where(c => c.Shown).ToList();
            int at = shown.FindIndex(c => c.Id == selected);
            if (shown.Count > 0) Selected = shown[Math.Clamp(at + step, 0, shown.Count - 1)].Id;
            e.Handled = true;
        }
        base.OnKeyDown(e);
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

    // ------------------------------------------------------------------ painting

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Palette p = Theme.P;
        Graphics g = e.Graphics;
        Color backdrop = Dpi.BackdropOf(this);
        g.Clear(backdrop);
        Dpi.Smooth(g);

        const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                      TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        foreach ((Category category, Rectangle box) in Place(Width))
        {
            var rect = new Rectangle(box.X, box.Y, box.Width - 1, box.Height - 1);
            bool on = category.Id == selected;
            bool empty = category.Count == 0;
            Color tone = ToolIcons.Tone(category.Group);
            Color fill = on ? Theme.Blend(backdrop, tone, Theme.Dark ? 0.22f : 0.20f) : p.Input;
            Color border = on ? Theme.Blend(backdrop, tone, 0.80f) : ReferenceEquals(category, hot) ? p.BorderStrong : p.Border;
            using (GraphicsPath path = Dpi.Rounded(rect, Dpi.Px(this, 6)))
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(border))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            int icon = Dpi.Px(this, 14);
            category.Icon(g, new Rectangle(rect.X + Dpi.Px(this, 8), rect.Y + (rect.Height - icon) / 2 + 1, icon, icon),
                on || !empty ? tone : Theme.Blend(backdrop, tone, 0.50f));

            int x = rect.X + Dpi.Px(this, 8 + 14 + 6);
            int textWidth = TextRenderer.MeasureText(category.Title, Font, Size.Empty, flags).Width;
            TextRenderer.DrawText(g, category.Title, Font, new Rectangle(x, rect.Y, textWidth + 2, rect.Height),
                on ? p.Text : empty ? p.Muted : p.Text, flags);
            string number = Number(category);
            if (number.Length > 0)
            {
                int numberWidth = TextRenderer.MeasureText(number, Font, Size.Empty, flags).Width;
                TextRenderer.DrawText(g, number, Font, new Rectangle(x + textWidth + Dpi.Px(this, 6), rect.Y, numberWidth + 2, rect.Height),
                    on ? p.Text : p.Muted, flags);
            }

            if (Focused && ShowFocusCues && on)
            {
                using var ring = new Pen(p.AccentText) { DashStyle = DashStyle.Dot };
                using GraphicsPath path = Dpi.Rounded(Rectangle.Inflate(rect, -2, -2), Dpi.Px(this, 4));
                g.DrawPath(ring, path);
            }
        }
    }
}
