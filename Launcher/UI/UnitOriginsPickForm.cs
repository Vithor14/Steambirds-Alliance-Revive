using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.UI;

// What the Units page does with the places that are ticked: add the selected units to them, take them out of them, or (one unit) set exactly them.
internal enum UnitOriginsMode
{
    Add,
    Remove,
    Set
}

// The places a unit can come from, as two lists of check boxes (the dungeons and the biomes of the open world) and "Generic",
// with a box that filters them. What the current places mean depends on the mode:
//   Add     the places every selected unit already has: ticked and locked.
//   Remove  the places any selected unit has: the only ones listed.
//   Set     the places of the one unit, ticked.
internal sealed class UnitOriginsPickForm : Form
{
    private readonly List<(UnitPlace Place, ThemedCheckBox Box)> dungeonBoxes = new List<(UnitPlace, ThemedCheckBox)>();
    private readonly List<(UnitPlace Place, ThemedCheckBox Box)> biomeBoxes = new List<(UnitPlace, ThemedCheckBox)>();
    private readonly ThemedCheckBox genericBox;
    private readonly ThemedComboBox? categoryBox;
    private readonly ThemedButton accept;
    private readonly UnitOriginsMode mode;

    public HashSet<string> Dungeons { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> Biomes { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public bool Generic => genericBox.Checked;
    public string Category => categoryBox?.SelectedItem is CategoryChoice choice ? choice.Id : "";

    public UnitOriginsPickForm(UnitOriginsMode mode, string unitsText, List<UnitPlace> dungeons, List<UnitPlace> biomes,
        ISet<string>? currentDungeons = null, ISet<string>? currentBiomes = null, bool currentGeneric = false, string currentCategory = "")
    {
        this.mode = mode;
        Text = mode switch
        {
            UnitOriginsMode.Add => L.F("Add {0} to...", unitsText),
            UnitOriginsMode.Remove => L.F("Take {0} out of...", unitsText),
            _ => L.F("Where {0} comes from", unitsText)
        };
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        ClientSize = new Size(780, 600);
        Padding = new Padding(10);

        string hint = mode switch
        {
            UnitOriginsMode.Add => L.T("Tick the places the units are added to. The ones they already have stay."),
            UnitOriginsMode.Remove => L.T("Tick the places the units are taken out of. Nothing else changes."),
            _ => L.T("The unit belongs to exactly the places that are ticked.")
        };

        Label note = Ui.Wrapping(hint, 740, gray: true);
        note.Dock = DockStyle.Top;

        FlowLayoutPanel dungeonList = ListOf(dungeons, dungeonBoxes, currentDungeons, mode);
        FlowLayoutPanel biomeList = ListOf(biomes, biomeBoxes, currentBiomes, mode);
        if (mode == UnitOriginsMode.Remove)
        {
            if (dungeonBoxes.Count == 0) dungeonList.Controls.Add(Ui.Wrapping(L.T("No dungeon to take out of."), 300, gray: true));
            if (biomeBoxes.Count == 0) biomeList.Controls.Add(Ui.Wrapping(L.T("No biome to take out of."), 300, gray: true));
        }
        else if (biomes.Count == 0)
            biomeList.Controls.Add(Ui.Wrapping(L.T("The biomes appear once the server has built the open world (start it once)."), 300, gray: true));

        var columns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        columns.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        columns.Controls.Add(Section(L.T("Dungeons"), dungeonList), 0, 0);
        columns.Controls.Add(Section(L.T("World (biomes)"), biomeList), 1, 0);

        genericBox = new ThemedCheckBox
        {
            Text = L.T("Generic (tests and commands)"),
            Checked = currentGeneric
        };
        if (mode == UnitOriginsMode.Add && currentGeneric) genericBox.Enabled = false;
        if (mode == UnitOriginsMode.Remove) genericBox.Visible = currentGeneric;
        if (mode == UnitOriginsMode.Remove && currentGeneric) genericBox.Checked = false;

        var find = new ThemedTextBox { Width = 260, Margin = new Padding(3, 4, 3, 3) };
        find.TextChanged += (_, _) => Filter(find.Text.Trim());
        FlowLayoutPanel findRow = Ui.Flow(Ui.Note(L.T("Find:")), find);
        findRow.Dock = DockStyle.Top;
        findRow.Padding = new Padding(0, 0, 0, 6);

        // The button says what it does, with how many places; nothing ticked = nothing to do.
        accept = Ui.Primary(ActionText(0), (_, _) => Accept());
        foreach ((UnitPlace _, ThemedCheckBox box) in dungeonBoxes.Concat(biomeBoxes)) box.CheckedChanged += (_, _) => Count();
        genericBox.CheckedChanged += (_, _) => Count();
        ThemedButton cancel = Ui.Button(L.T("Cancel"), (_, _) => DialogResult = DialogResult.Cancel);
        var buttons = Ui.Flow(accept, cancel);
        buttons.Dock = DockStyle.Bottom;
        buttons.FlowDirection = FlowDirection.RightToLeft;
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = mode == UnitOriginsMode.Set ? 104 : 70 };
        genericBox.Dock = DockStyle.Top;
        bottom.Controls.Add(buttons);
        bottom.Controls.Add(genericBox);
        if (mode == UnitOriginsMode.Set)
        {
            categoryBox = new ThemedComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280, Dock = DockStyle.Top };
            foreach (SteambirdsShared.UnitLeftoverCategories.Category category in SteambirdsShared.UnitLeftoverCategories.All)
                categoryBox.Items.Add(new CategoryChoice(category.Id, L.T(category.Label)));
            int pick = 0;
            for (int i = 0; i < categoryBox.Items.Count; i++)
            {
                if (categoryBox.Items[i] is CategoryChoice choice && choice.Id.Equals(currentCategory, StringComparison.OrdinalIgnoreCase))
                    pick = i;
            }
            if (categoryBox.Items.Count > 0) categoryBox.SelectedIndex = pick;
            var categoryRow = Ui.WrapFlow(Ui.Text(L.T("Leftover category:")), categoryBox);
            categoryRow.Dock = DockStyle.Top;
            bottom.Controls.Add(categoryRow);
        }

        Controls.Add(columns);
        Controls.Add(bottom);
        Controls.Add(findRow);
        Controls.Add(note);
        AcceptButton = accept;
        CancelButton = cancel;
        Count();
        Theme.AttachWindow(this);
        ActiveControl = find;
    }

    private string ActionText(int places)
    {
        string verb = mode switch
        {
            UnitOriginsMode.Add => L.T("Add"),
            UnitOriginsMode.Remove => L.T("Take out"),
            _ => L.T("Save")
        };
        return mode == UnitOriginsMode.Set || places == 0 ? verb : L.F("{0} ({1})", verb, places);
    }

    private void Count()
    {
        int places = dungeonBoxes.Concat(biomeBoxes).Count(b => b.Box.Checked && b.Box.Enabled) + (genericBox.Checked && genericBox.Enabled ? 1 : 0);
        accept.Text = ActionText(places);
        accept.Enabled = mode == UnitOriginsMode.Set || places > 0;
    }

    private void Filter(string text)
    {
        foreach ((UnitPlace place, ThemedCheckBox box) in dungeonBoxes.Concat(biomeBoxes))
            box.Visible = text.Length == 0 || place.Label.Contains(text, StringComparison.OrdinalIgnoreCase) || place.Id.Contains(text, StringComparison.OrdinalIgnoreCase);
    }

    // A titled plate whose list takes all the height (Ui.Group sizes its content to itself).
    private static Card Section(string title, Control list)
    {
        var card = new Card { Title = title, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0) };
        list.Dock = DockStyle.Fill;
        card.Controls.Add(list);
        return card;
    }

    private static FlowLayoutPanel ListOf(List<UnitPlace> places, List<(UnitPlace, ThemedCheckBox)> boxes, ISet<string>? current, UnitOriginsMode mode)
    {
        var list = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true
        };
        list.HorizontalScroll.Enabled = false;
        list.HorizontalScroll.Visible = false;
        foreach (UnitPlace place in places)
        {
            bool has = current != null && current.Contains(place.Id);
            if (mode == UnitOriginsMode.Remove && !has) continue;
            var box = new ThemedCheckBox
            {
                Text = mode == UnitOriginsMode.Add && has ? L.F("{0}  (already there)", place.Label) : place.Label,
                Checked = has && mode != UnitOriginsMode.Remove,
                Enabled = !(has && mode == UnitOriginsMode.Add)
            };
            boxes.Add((place, box));
            list.Controls.Add(box);
        }
        return list;
    }

    private void Accept()
    {
        foreach ((UnitPlace place, ThemedCheckBox box) in dungeonBoxes)
        {
            if (box.Checked) Dungeons.Add(place.Id);
        }
        foreach ((UnitPlace place, ThemedCheckBox box) in biomeBoxes)
        {
            if (box.Checked) Biomes.Add(place.Id);
        }
        DialogResult = DialogResult.OK;
    }

    private sealed record CategoryChoice(string Id, string Label)
    {
        public override string ToString() => Label;
    }
}
