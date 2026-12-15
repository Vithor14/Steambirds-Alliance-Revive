using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// A list of things of the map (rooms, unit types, gates, points...) with Add / Duplicate / Delete buttons and, below,
// the form of the selected one. What the list holds comes from an ItemSource.
internal sealed class CollectionPanel : Panel
{
    private readonly MapSession session;
    private readonly ItemSource source;
    private readonly string newName;
    private readonly Action<string, string>? fieldRenamed;
    private readonly ListBox list;
    private readonly Button addButton;
    private readonly Button duplicateButton;
    private readonly Button deleteButton;
    private readonly Button upButton;
    private readonly Button downButton;
    private readonly Button sortButton;
    private readonly FlowLayoutPanel buttonRow;
    private readonly TableLayoutPanel table;
    private readonly TextBox? nameBox;
    private readonly Button? renameButton;
    private readonly Func<ListItem, AssetPicture?>? picture;
    private bool loading;
    private bool programmatic;
    private readonly Label emptyNote;
    private Control? nameRow;
    private readonly Control? extraPart;

    // The height of the list: the one the page gave it, the one the user dragged it to (wantedHeight) and the room the rows under it
    // need at least (belowMin).
    private readonly float defaultHeight;
    private readonly float belowMin;
    private float wantedHeight;
    private float dragStartHeight;
    private string? sizeKey;

    public CollectionPanel(MapSession session, ItemSource source, IEnumerable<FieldSpec> fields, string newName,
        int listHeight = 100, Action<string, string>? fieldRenamed = null, Control? extra = null, int formHeight = 0,
        Func<ListItem, AssetPicture?>? picture = null)
    {
        this.session = session;
        this.picture = picture;
        this.source = source;
        this.newName = newName;
        this.fieldRenamed = fieldRenamed;
        defaultHeight = listHeight;
        wantedHeight = listHeight;
        belowMin = extra != null ? (formHeight > 0 ? formHeight + 110 : 220) : 150;
        Dock = DockStyle.Fill;

        table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Margin = new Padding(0), Padding = new Padding(0) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.SizeChanged += (_, _) => ApplyListHeight();
        Controls.Add(table);

        list = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false,
            Margin = new Padding(3, 3, 3, 0),
            HorizontalScrollbar = true,
            DrawMode = DrawMode.OwnerDrawFixed
        };
        // The picture of the unit / floor piece comes before its name; the selection wears the theme's color.
        list.ItemHeight = list.LogicalToDeviceUnits(picture != null ? 30 : 22);
        list.DrawItem += DrawListItem;
        list.Resize += (_, _) => list.Invalidate();
        list.SelectedIndexChanged += (_, _) =>
        {
            if (loading) return;
            OnSelectionChanged();
            if (!programmatic) UserSelected?.Invoke(Current);
        };
        // While the list is empty it says what goes in it, over the empty box.
        emptyNote = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = new Padding(3, 3, 3, 0),
            Padding = new Padding(8, 4, 8, 4),
            BorderStyle = BorderStyle.FixedSingle,
            UseMnemonic = false,
            Visible = false
        };
        Ui.SetRole(emptyNote, TextRole.Muted);
        var listHost = new Panel { Margin = new Padding(3, 3, 3, 0) };
        list.Margin = emptyNote.Margin = new Padding(0);
        listHost.Controls.Add(list);
        listHost.Controls.Add(emptyNote);
        AddRow(table, listHost, SizeType.Absolute, listHeight);

        // The bar under the list: drag it to show more rows (double click: the usual height).
        var grip = new ListGrip();
        grip.DragStarted += () => dragStartHeight = table.RowStyles[0].Height;
        grip.Dragged += delta =>
        {
            wantedHeight = dragStartHeight + delta;
            ApplyListHeight();
        };
        grip.Released += SaveListHeight;
        grip.Reset += () =>
        {
            wantedHeight = defaultHeight;
            ApplyListHeight();
            SaveListHeight();
        };
        ThemedButton.SharedTip.SetToolTip(grip, L.T("Drag to show more or fewer rows of the list. Double click: the usual height."));
        AddRow(table, grip, SizeType.Absolute, grip.Height);

        addButton = Ui.Button(L.T("Add"), (_, _) => AddItem());
        duplicateButton = Ui.Button(L.T("Duplicate"), (_, _) => DuplicateItem());
        deleteButton = Ui.Button(L.T("Delete"), (_, _) => DeleteItem());
        duplicateButton.Visible = source.CanDuplicate;
        upButton = OrderButton("", "Up", L.T("Move up"), (_, _) => MoveSelected(-1));
        downButton = OrderButton("", "Down", L.T("Move down"), (_, _) => MoveSelected(1));
        sortButton = OrderButton("", "A-Z", L.T("Sort by name"), (_, _) => SortByName());
        upButton.Margin = new Padding(12, 3, 3, 3);
        buttonRow = Ui.Flow(addButton, duplicateButton, deleteButton, upButton, downButton, sortButton);
        // A list whose order means something is moved one entry at a time and is never sorted.
        upButton.Visible = downButton.Visible = source.CanReorder;
        sortButton.Visible = source.CanReorder && !source.OrderMatters;
        AddRow(table, buttonRow, SizeType.AutoSize, 0);

        if (source.NamedByKey)
        {
            nameBox = new ThemedTextBox { Width = 150, Margin = new Padding(3, 4, 3, 3) };
            nameBox.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                e.Handled = true;
                RenameItem();
            };
            renameButton = Ui.Button(L.T("Rename"), (_, _) => RenameItem());
            nameRow = Ui.Flow(Ui.Text(L.T("Name")), nameBox, renameButton);
            AddRow(table, nameRow, SizeType.AutoSize, 0);
        }
        extraPart = extra;

        PropertyForm = new JsonForm(fields, session.Checkpoint, FormChanged);
        // fields the chosen option does not read are hidden or gray, as in the AI and formation editors (Settings > General > Editors)
        EditorPrefs.HideUnreadFieldsChanged += ApplyHideUnread;
        ApplyHideUnread();
        if (extra != null)
        {
            AddRow(table, PropertyForm, formHeight > 0 ? SizeType.Absolute : SizeType.Percent, formHeight > 0 ? formHeight : 45);
            AddRow(table, extra, SizeType.Percent, 55);
        }
        else
        {
            AddRow(table, PropertyForm, SizeType.Percent, 100);
        }
        UpdateButtons();
    }

    public JsonForm PropertyForm { get; }

    private Action<RowPaint, ListItem>? rows;

    // The entries are drawn by the page: each name with what matters about it at a glance (MapRows).
    public void UseRows(Action<RowPaint, ListItem> paint)
    {
        rows = paint;
        list.HorizontalScrollbar = false;
        list.ItemHeight = list.LogicalToDeviceUnits(picture != null ? 30 : 26);
        list.Invalidate();
    }

    // Draws the list again: what the rows show changed somewhere else.
    public void Repaint() => list.Invalidate();

    // How many entries the list has (the chips of the right panel show it).
    public int Count => list.Items.Count;

    // Shown over the list while it has no entry (the fields of an entry are hidden then).
    public string EmptyText
    {
        get => emptyNote.Text;
        set
        {
            emptyNote.Text = value;
            ShowEmpty();
        }
    }

    private void ShowEmpty()
    {
        bool none = list.Items.Count == 0 && emptyNote.Text.Length > 0;
        emptyNote.Visible = none;
        if (none) emptyNote.BringToFront();
        list.Visible = !none;
        PropertyForm.Visible = !none;
        if (nameRow != null) nameRow.Visible = !none;
        if (extraPart != null) extraPart.Visible = !none;
    }

    // The name the height of this list is remembered under (null: it is not remembered). Set it right after the panel is made.
    public string? SizeKey
    {
        get => sizeKey;
        set
        {
            sizeKey = value;
            int? saved = value != null ? ListSizes.Get(value) : null;
            if (saved == null) return;
            wantedHeight = saved.Value;
            ApplyListHeight();
        }
    }

    // The selected entry (null when nothing is selected).
    public ListItem? Current => list.SelectedItem as ListItem;

    // The selected entry changed, for any reason (the form is bound to it, the pages that depend on it update).
    public event Action<ListItem?>? ItemSelected;

    // The user clicked another entry in the list (not a selection made by the program).
    public event Action<ListItem?>? UserSelected;

    // The user changed a field of the selected entry (after the map was marked as changed).
    public event Action<FieldSpec, ListItem>? FieldChanged;

    // An entry was added or deleted.
    public event Action? ListChanged;

    private static void AddRow(TableLayoutPanel table, Control control, SizeType type, float size)
    {
        int row = table.RowCount;
        table.RowCount = row + 1;
        table.RowStyles.Add(new RowStyle(type, size));
        control.Dock = control is FlowLayoutPanel ? DockStyle.None : DockStyle.Fill;
        table.Controls.Add(control, 0, row);
    }

    // Gives the list the height the user wants, as far as the panel leaves room for the rows under it.
    private void ApplyListHeight()
    {
        float height = wantedHeight;
        if (height != defaultHeight && table.ClientSize.Height > 0)
            height = Math.Min(height, Math.Max(ListSizes.Min, table.ClientSize.Height - belowMin));
        height = Math.Clamp(height, ListSizes.Min, ListSizes.Max);
        if (table.RowStyles[0].Height == height) return;
        table.RowStyles[0].Height = height;
    }

    private void SaveListHeight()
    {
        if (sizeKey == null) return;
        ListSizes.Set(sizeKey, wantedHeight == defaultHeight ? null : (int)Math.Round(wantedHeight));
    }

    // ------------------------------------------------------------------ list

    private void DrawListItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= list.Items.Count) return;
        Theme.Palette p = Theme.P;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using (var back = new SolidBrush(selected ? p.Selection : list.BackColor)) e.Graphics.FillRectangle(back, e.Bounds);

        var item = (ListItem)list.Items[e.Index]!;
        int size = list.LogicalToDeviceUnits(24);
        int left = e.Bounds.X + list.LogicalToDeviceUnits(4);
        if (picture != null && EditorAssets.Current.HasPictures)
        {
            Bitmap image = picture(item)?.Thumb(size) ?? AssetPicture.Placeholder(size);
            e.Graphics.DrawImage(image, left, e.Bounds.Y + (e.Bounds.Height - size) / 2, size, size);
            left += size + list.LogicalToDeviceUnits(6);
        }
        if (rows != null)
        {
            float scale = Math.Max(1f, e.Graphics.DpiX / 96f);
            rows(new RowPaint(e.Graphics, e.Bounds, selected, list.Font, (int)Math.Round((left - e.Bounds.X) / scale) + 4), item);
            return;
        }
        var textBounds = new Rectangle(left, e.Bounds.Y, Math.Max(0, e.Bounds.Right - left), e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, item.Text, list.Font, textBounds, selected ? p.SelectionText : list.ForeColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    // Reads the list again from the map and keeps the selection when the entry is still there.
    public void Reload(JsonObject? keepData = null, string? keepKey = null)
    {
        ListItem? before = Current;
        JsonObject? wantData = keepData ?? before?.Data;
        string? wantKey = keepKey ?? (before != null && before.Key.Length > 0 ? before.Key : null);
        int wantIndex = list.SelectedIndex;

        loading = true;
        try
        {
            list.BeginUpdate();
            list.Items.Clear();
            foreach (ListItem item in source.Load()) list.Items.Add(item);
            list.EndUpdate();
            // An owner-drawn list does not measure its own rows: the bar at the bottom needs the widest one.
            if (rows == null)
            {
                int widest = 0;
                foreach (ListItem item in list.Items) widest = Math.Max(widest, TextRenderer.MeasureText(item.Text, list.Font).Width);
                list.HorizontalExtent = widest + list.LogicalToDeviceUnits(picture != null ? 40 : 12);
            }

            int found = -1;
            for (int i = 0; i < list.Items.Count && found < 0; i++)
            {
                var item = (ListItem)list.Items[i]!;
                if (wantKey != null && item.Key == wantKey) found = i;
                else if (wantKey == null && wantData != null && ReferenceEquals(item.Data, wantData)) found = i;
            }
            // The neighbor of a deleted entry, or the first: its fields show without a click.
            if (found < 0 && list.Items.Count > 0) found = Math.Clamp(wantIndex, 0, list.Items.Count - 1);
            if (found >= 0) list.SelectedIndex = found;
        }
        finally
        {
            loading = false;
        }
        OnSelectionChanged();
    }

    public bool SelectData(JsonObject? data)
    {
        if (data == null) return false;
        for (int i = 0; i < list.Items.Count; i++)
        {
            if (ReferenceEquals(((ListItem)list.Items[i]!).Data, data))
            {
                SelectIndex(i);
                return true;
            }
        }
        return false;
    }

    public bool SelectKey(string key)
    {
        for (int i = 0; i < list.Items.Count; i++)
        {
            if (((ListItem)list.Items[i]!).Key == key)
            {
                SelectIndex(i);
                return true;
            }
        }
        return false;
    }

    public bool SelectText(string text)
    {
        for (int i = 0; i < list.Items.Count; i++)
        {
            if (((ListItem)list.Items[i]!).Text == text)
            {
                SelectIndex(i);
                return true;
            }
        }
        return false;
    }

    private void SelectIndex(int index)
    {
        programmatic = true;
        try
        {
            list.SelectedIndex = index;
        }
        finally
        {
            programmatic = false;
        }
    }

    private void OnSelectionChanged()
    {
        ListItem? item = Current;
        PropertyForm.Bind(item?.Data);
        if (nameBox != null) nameBox.Text = item?.Key ?? "";
        ShowEmpty();
        UpdateButtons();
        ItemSelected?.Invoke(item);
    }

    private bool listLocked;

    // Room mode: the entries are the dungeon's, so nothing is added, copied, deleted or renamed here (the fields of an entry can still change).
    public bool ListLocked
    {
        get => listLocked;
        set
        {
            listLocked = value;
            UpdateButtons();
        }
    }

    private void UpdateButtons()
    {
        bool has = Current != null;
        addButton.Enabled = !listLocked;
        duplicateButton.Enabled = has && !listLocked;
        deleteButton.Enabled = has && !listLocked;
        if (nameBox != null) nameBox.Enabled = has && !listLocked;
        if (renameButton != null) renameButton.Enabled = has && !listLocked;
        int at = list.SelectedIndex;
        upButton.Enabled = !listLocked && has && CanMove(at, -1);
        downButton.Enabled = !listLocked && has && CanMove(at, 1);
        sortButton.Enabled = !listLocked && list.Items.Count > 1;
    }

    private void ApplyHideUnread() => PropertyForm.HideUnread = EditorPrefs.HideUnreadFields;

    protected override void Dispose(bool disposing)
    {
        if (disposing) EditorPrefs.HideUnreadFieldsChanged -= ApplyHideUnread;
        base.Dispose(disposing);
    }

    // ------------------------------------------------------------------ buttons

    private void AddItem()
    {
        session.Checkpoint();
        ListItem? item = source.Add(newName);
        if (item == null) return;
        session.Touch();
        Reload(item.Data, item.Key.Length > 0 ? item.Key : null);
        ListChanged?.Invoke();
    }

    private void DuplicateItem()
    {
        ListItem? current = Current;
        if (current == null) return;
        session.Checkpoint();
        ListItem? item = source.Duplicate(current);
        if (item == null) return;
        session.Touch();
        Reload(item.Data, item.Key.Length > 0 ? item.Key : null);
        ListChanged?.Invoke();
    }

    private void DeleteItem()
    {
        ListItem? current = Current;
        if (current == null) return;
        session.Checkpoint();
        source.Remove(current);
        session.Touch();
        Reload();
        ListChanged?.Invoke();
    }

    // ------------------------------------------------------------------ order

    private static ThemedButton OrderButton(string glyph, string fallbackText, string tip, EventHandler onClick)
    {
        ThemedButton button = Ui.Button(Icons.Available ? "" : fallbackText, onClick);
        button.Glyph = glyph;
        button.Tip = tip;
        button.AccessibleName = tip;
        return button;
    }

    // The entry at this place may trade places with the one next to it: both have to be entries of the same array (the two kinds of gates
    // are two arrays in one list).
    private bool CanMove(int at, int step)
    {
        int to = at + step;
        if (!source.CanReorder || at < 0 || to < 0 || to >= list.Items.Count) return false;
        return ReferenceEquals(((ListItem)list.Items[at]!).Container, ((ListItem)list.Items[to]!).Container);
    }

    private void MoveSelected(int step)
    {
        int at = list.SelectedIndex;
        if (listLocked || !CanMove(at, step)) return;
        List<ListItem> order = list.Items.Cast<ListItem>().ToList();
        ListItem moved = order[at];
        order.RemoveAt(at);
        order.Insert(at + step, moved);
        ApplyOrder(order);
    }

    private void SortByName()
    {
        if (listLocked || !source.CanReorder || source.OrderMatters) return;
        List<ListItem> before = list.Items.Cast<ListItem>().ToList();
        List<ListItem> order = before.OrderBy(i => i.Key.Length > 0 ? i.Key : i.Text, NameOrder.Instance).ToList();
        if (order.SequenceEqual(before)) return;
        ApplyOrder(order);
    }

    // The list in this order, in the map too (one undo step).
    private void ApplyOrder(IReadOnlyList<ListItem> order)
    {
        session.Checkpoint();
        source.Reorder(order);
        session.Touch();
        Reload();
        ListChanged?.Invoke();
    }

    private void RenameItem()
    {
        ListItem? current = Current;
        if (current == null || nameBox == null) return;
        string wanted = nameBox.Text.Trim();
        if (wanted.Length == 0 || wanted == current.Key) return;
        session.Checkpoint();
        if (!source.Rename(current, wanted))
        {
            Ui.ShowError(this, L.F("The name \"{0}\" is already used or is not valid.", wanted));
            nameBox.Text = current.Key;
            return;
        }
        session.Touch();
        Reload(null, wanted);
        ListChanged?.Invoke();
    }

    // Renames the entry that holds this object (the program renaming it, not the Rename button). False when it is not in the list or the name is taken.
    public bool RenameData(JsonObject data, string wanted)
    {
        ListItem? target = list.Items.Cast<ListItem>().FirstOrDefault(i => ReferenceEquals(i.Data, data));
        if (target == null || wanted.Length == 0 || wanted == target.Key) return false;
        if (!source.Rename(target, wanted)) return false;
        session.Touch();
        Reload(null, wanted);
        ListChanged?.Invoke();
        return true;
    }

    // ------------------------------------------------------------------ form

    private void FormChanged(FieldSpec spec)
    {
        ListItem? item = Current;
        if (item == null) return;

        source.Commit(item);
        string oldText = item.Text;
        string newText = source.TextOf(item);
        if (newText != oldText)
        {
            item.Text = newText;
            int index = list.SelectedIndex;
            if (index >= 0)
            {
                loading = true;
                try
                {
                    list.Items[index] = item;
                    list.SelectedIndex = index;
                }
                finally
                {
                    loading = false;
                }
            }
            if (!source.NamedByKey && fieldRenamed != null && oldText.Length > 0 && !oldText.StartsWith("(", StringComparison.Ordinal))
                fieldRenamed(oldText, newText);
        }
        session.Touch();
        list.Invalidate();
        FieldChanged?.Invoke(spec, item);
    }
}
