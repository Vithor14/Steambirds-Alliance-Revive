using System.Reflection;

namespace SteambirdsLauncher.UI;

// One column of a RecordGrid: its text (also what is copied and, without Order, what it sorts by) and how it looks.
internal sealed class RecordColumn<T>
{
    public string Header { get; init; } = "";
    public string Tip { get; init; } = "";
    // Width at 96 DPI; with Fill it is the least width and the column takes what is left.
    public int Width { get; init; } = 100;
    public bool Fill { get; init; }
    public bool Right { get; init; }
    public bool Bold { get; init; }
    // Numbers read better from the largest: the first click sorts that way.
    public bool DescendingFirst { get; init; }
    public Func<T, string> Text { get; init; } = _ => "";
    public Comparison<T>? Order { get; init; }
    public Func<T, bool>? Muted { get; init; }
    public Func<T, string>? CellTip { get; init; }
    // The cell works like a drop-down: a chevron at its right, and Pick is called (with the screen point under the cell) by a
    // click on the chevron or a double click on the cell.
    public Action<T, Point>? Pick { get; init; }
    // Draws the cell itself (the background is already there).
    public Action<Graphics, Rectangle, T, Color>? Paint { get; init; }
}

// A read-only table of records, fast with thousands of lines (virtual mode): click a header to sort, the selection and the
// scroll position stay when the lines are filtered or read again, and the sort is remembered between sessions.
internal sealed class RecordGrid<T> where T : class
{
    private readonly List<RecordColumn<T>> columns;
    private readonly Func<T, string> keyOf;
    private readonly string layoutKey;
    private List<T> rows = new List<T>();
    private List<T> source = new List<T>();
    private int sortColumn;
    private bool descending;
    private bool binding;
    private bool queued;
    private int hotRow = -1;
    private Font? boldFont;

    public DataGridView View { get; }

    public event Action? SelectionChanged;
    public event Action<T>? Activated;
    public event Action<Point>? MenuRequested;

    public RecordGrid(string layoutKey, Func<T, string> keyOf, params RecordColumn<T>[] definitions)
    {
        this.layoutKey = layoutKey;
        this.keyOf = keyOf;
        columns = definitions.ToList();
        View = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            MultiSelect = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            VirtualMode = true,
            ShowCellToolTips = true,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
        };
        View.ColumnHeadersHeight = View.LogicalToDeviceUnits(32);
        View.RowTemplate.Height = View.LogicalToDeviceUnits(30);
        typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(View, true);

        for (int i = 0; i < columns.Count; i++)
        {
            RecordColumn<T> column = columns[i];
            var view = new DataGridViewTextBoxColumn
            {
                Name = "c" + i,
                HeaderText = column.Header,
                ToolTipText = column.Tip,
                SortMode = DataGridViewColumnSortMode.Programmatic,
                Width = View.LogicalToDeviceUnits(column.Width),
                MinimumWidth = View.LogicalToDeviceUnits(Math.Min(column.Width, column.Fill ? column.Width : 40))
            };
            if (column.Fill) view.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            View.Columns.Add(view);
        }

        sortColumn = Math.Clamp(LayoutMemory.Get(layoutKey + ".sort", 0), 0, columns.Count - 1);
        descending = LayoutMemory.Flag(layoutKey + ".desc", false);

        View.Paint += (_, e) => PaintCorner(e.Graphics);
        View.CellValueNeeded += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.RowIndex < rows.Count) e.Value = columns[e.ColumnIndex].Text(rows[e.RowIndex]);
        };
        View.CellToolTipTextNeeded += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= rows.Count || e.ColumnIndex < 0) return;
            e.ToolTipText = columns[e.ColumnIndex].CellTip?.Invoke(rows[e.RowIndex]) ?? "";
        };
        View.CellPainting += Paint;
        View.ColumnHeaderMouseClick += (_, e) => SortBy(e.ColumnIndex);
        View.SelectionChanged += (_, _) => QueueSelectionChanged();
        View.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= rows.Count || e.ColumnIndex < 0) return;
            if (columns[e.ColumnIndex].Pick != null) OpenPick(e.RowIndex, e.ColumnIndex);
            else Activated?.Invoke(rows[e.RowIndex]);
        };
        View.CellMouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && OnChevron(e.RowIndex, e.ColumnIndex, e.X)) OpenPick(e.RowIndex, e.ColumnIndex);
        };
        View.CellMouseMove += (_, e) => View.Cursor = OnChevron(e.RowIndex, e.ColumnIndex, e.X) ? Cursors.Hand : Cursors.Default;
        View.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || Current is not { } current) return;
            e.Handled = e.SuppressKeyPress = true;
            Activated?.Invoke(current);
        };
        View.CellMouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0) return;
            // A right click on a line that is not selected selects it alone; on a selected one the selection stays.
            if (!View.Rows[e.RowIndex].Selected) View.CurrentCell = View.Rows[e.RowIndex].Cells[0];
            MenuRequested?.Invoke(Cursor.Position);
        };
        View.CellMouseEnter += (_, e) => Hover(e.RowIndex);
        View.MouseLeave += (_, _) => Hover(-1);
    }

    public IReadOnlyList<T> Rows => rows;

    private int ChevronWidth => View.LogicalToDeviceUnits(24);

    private bool OnChevron(int row, int column, int x) =>
        row >= 0 && row < rows.Count && column >= 0 && columns[column].Pick != null && x >= View.Columns[column].Width - ChevronWidth;

    private void OpenPick(int row, int column)
    {
        Rectangle cell = View.GetCellDisplayRectangle(column, row, true);
        columns[column].Pick?.Invoke(rows[row], View.PointToScreen(new Point(cell.Left, cell.Bottom)));
    }

    public T? Current => View.CurrentCell is { RowIndex: int row } && row >= 0 && row < rows.Count ? rows[row] : null;

    // The selected records, in the order of the list.
    public List<T> Selected()
    {
        var picked = new List<int>();
        foreach (DataGridViewRow row in View.SelectedRows) picked.Add(row.Index);
        picked.Sort();
        return picked.Where(i => i >= 0 && i < rows.Count).Select(i => rows[i]).ToList();
    }

    // Shows these records, sorted. The ones that were selected stay selected; when none of them is left (a filter took them out),
    // the line now at the same place is selected, so going through a list one line after the other works.
    public void Show(IEnumerable<T> records)
    {
        var keys = new HashSet<string>(Selected().Select(keyOf), StringComparer.OrdinalIgnoreCase);
        string currentKey = Current is { } current ? keyOf(current) : "";
        int currentRow = View.CurrentCell?.RowIndex ?? 0;
        int firstShown = View.FirstDisplayedScrollingRowIndex;

        source = records.ToList();
        rows = Sorted(source);
        binding = true;
        try
        {
            View.RowCount = 0;
            View.RowCount = rows.Count;
            View.ClearSelection();
            ShowGlyph();
            if (rows.Count == 0) return;

            int at = rows.FindIndex(r => keyOf(r).Equals(currentKey, StringComparison.OrdinalIgnoreCase));
            if (at < 0) at = rows.FindIndex(r => keys.Contains(keyOf(r)));
            if (at < 0) at = Math.Clamp(currentRow, 0, rows.Count - 1);
            if (firstShown >= 0 && firstShown < rows.Count && View.DisplayedRowCount(false) > 0) View.FirstDisplayedScrollingRowIndex = firstShown;
            View.CurrentCell = View.Rows[at].Cells[0];
            View.Rows[at].Selected = true;
            if (keys.Count > 1)
            {
                for (int i = 0; i < rows.Count; i++)
                    if (keys.Contains(keyOf(rows[i]))) View.Rows[i].Selected = true;
            }
        }
        finally
        {
            binding = false;
        }
    }

    // Selects the first record that matches and scrolls to it. False = none does.
    public bool Select(Func<T, bool> match)
    {
        int at = rows.FindIndex(r => match(r));
        if (at < 0) return false;
        View.CurrentCell = View.Rows[at].Cells[0];
        View.ClearSelection();
        View.Rows[at].Selected = true;
        return true;
    }

    // Header and every record shown, tabs between the cells: pastes into a spreadsheet.
    public string AsText()
    {
        var text = new System.Text.StringBuilder();
        text.AppendLine(string.Join("\t", columns.Select(c => c.Header)));
        foreach (T row in rows) text.AppendLine(string.Join("\t", columns.Select(c => c.Text(row).Replace('\t', ' ').Replace('\n', ' ').Replace("\r", ""))));
        return text.ToString();
    }

    private void PaintCorner(Graphics g)
    {
        VScrollBar? down = View.Controls.OfType<VScrollBar>().FirstOrDefault(b => b.Visible);
        HScrollBar? across = View.Controls.OfType<HScrollBar>().FirstOrDefault(b => b.Visible);
        if (down == null || across == null) return;
        using var brush = new SolidBrush(Theme.P.Input);
        g.FillRectangle(brush, down.Left, across.Top, down.Width, across.Height);
    }

    private void SortBy(int column)
    {
        if (column < 0 || column >= columns.Count) return;
        if (column == sortColumn) descending = !descending;
        else
        {
            sortColumn = column;
            descending = columns[column].DescendingFirst;
        }
        LayoutMemory.Set(layoutKey + ".sort", sortColumn);
        LayoutMemory.SetFlag(layoutKey + ".desc", descending);
        Show(source);
        View.Invalidate();
        QueueSelectionChanged();
    }

    private List<T> Sorted(List<T> records)
    {
        RecordColumn<T> column = columns[sortColumn];
        Comparison<T> order = column.Order ?? ((a, b) =>
        {
            string left = column.Text(a), right = column.Text(b);
            // Empty cells go last whichever way the column is sorted: they are what there is nothing to say about.
            if (left.Length == 0 || right.Length == 0)
                return left.Length == right.Length ? 0 : (left.Length == 0) == descending ? -1 : 1;
            return StringComparer.CurrentCultureIgnoreCase.Compare(left, right);
        });
        var sorted = new List<T>(records);
        int sign = descending ? -1 : 1;
        sorted.Sort((a, b) =>
        {
            int result = order(a, b) * sign;
            return result != 0 ? result : StringComparer.OrdinalIgnoreCase.Compare(keyOf(a), keyOf(b));
        });
        return sorted;
    }

    private void ShowGlyph()
    {
        for (int i = 0; i < View.Columns.Count; i++)
            View.Columns[i].HeaderCell.SortGlyphDirection = i != sortColumn ? SortOrder.None : descending ? SortOrder.Descending : SortOrder.Ascending;
    }

    private void QueueSelectionChanged()
    {
        if (binding || queued) return;
        if (!View.IsHandleCreated)
        {
            SelectionChanged?.Invoke();
            return;
        }
        // One call for a change of many lines (Ctrl+A, Shift+click).
        queued = true;
        View.BeginInvoke(new Action(() =>
        {
            queued = false;
            SelectionChanged?.Invoke();
        }));
    }

    private void Hover(int row)
    {
        if (row == hotRow) return;
        int old = hotRow;
        hotRow = row;
        if (old >= 0 && old < View.RowCount) View.InvalidateRow(old);
        if (row >= 0 && row < View.RowCount) View.InvalidateRow(row);
    }

    private void Paint(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.ColumnIndex < 0 || e.Graphics == null) return;
        Graphics g = e.Graphics;
        Theme.Palette p = Theme.P;
        RecordColumn<T> column = columns[e.ColumnIndex];
        Rectangle bounds = e.CellBounds;
        int pad = View.LogicalToDeviceUnits(8);
        var inner = new Rectangle(bounds.X + pad, bounds.Y, Math.Max(0, bounds.Width - pad * 2), bounds.Height - 1);
        TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | (column.Right ? TextFormatFlags.Right : TextFormatFlags.Left);

        if (e.RowIndex < 0)
        {
            using (var back = new SolidBrush(p.Header)) g.FillRectangle(back, bounds);
            using (var line = new Pen(p.Border)) g.DrawLine(line, bounds.X, bounds.Bottom - 1, bounds.Right, bounds.Bottom - 1);
            bool sorted = e.ColumnIndex == sortColumn;
            int arrow = sorted ? View.LogicalToDeviceUnits(14) : 0;
            var room = new Rectangle(inner.X, inner.Y, Math.Max(0, inner.Width - arrow), inner.Height);
            TextRenderer.DrawText(g, column.Header, View.Font, room, sorted ? p.AccentText : p.Muted, flags);
            if (sorted)
            {
                int width = Math.Min(room.Width, TextRenderer.MeasureText(g, column.Header, View.Font, Size.Empty, TextFormatFlags.NoPadding).Width);
                float x = (column.Right ? room.Right : room.X + width) + View.LogicalToDeviceUnits(8);
                float y = bounds.Y + bounds.Height / 2f;
                float side = View.LogicalToDeviceUnits(4);
                float tip = descending ? side / 2 : -side / 2;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var pen = new Pen(p.AccentText, 1.6f);
                g.DrawLines(pen, new[] { new PointF(x - side, y - tip), new PointF(x, y + tip), new PointF(x + side, y - tip) });
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.Default;
            }
            e.Handled = true;
            return;
        }

        if (e.RowIndex >= rows.Count) return;
        T record = rows[e.RowIndex];
        bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
        Color backdrop = selected ? p.Selection : e.RowIndex == hotRow ? Theme.Blend(p.Input, p.SurfaceAlt, 0.8f) : p.Input;
        using (var back = new SolidBrush(backdrop)) g.FillRectangle(back, bounds);
        using (var line = new Pen(Theme.Blend(p.Input, p.Border, 0.7f))) g.DrawLine(line, bounds.X, bounds.Bottom - 1, bounds.Right, bounds.Bottom - 1);

        if (column.Paint != null) column.Paint(g, inner, record, backdrop);
        else
        {
            Color color = selected ? p.SelectionText : column.Muted?.Invoke(record) == true ? p.Muted : p.Text;
            Font font = column.Bold ? boldFont ??= new Font(View.Font, FontStyle.Bold) : View.Font;
            var room = column.Pick == null ? inner : new Rectangle(inner.X, inner.Y, Math.Max(0, inner.Width - View.LogicalToDeviceUnits(16)), inner.Height);
            TextRenderer.DrawText(g, column.Text(record), font, room, color, flags);
            if (column.Pick != null)
            {
                float x = bounds.Right - View.LogicalToDeviceUnits(12), y = bounds.Y + bounds.Height / 2f, side = View.LogicalToDeviceUnits(4);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var chevron = new Pen(selected ? p.SelectionText : p.Muted, 1.4f);
                g.DrawLines(chevron, new[] { new PointF(x - side, y - side / 2), new PointF(x, y + side / 2), new PointF(x + side, y - side / 2) });
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.Default;
            }
        }
        e.Handled = true;
    }
}
