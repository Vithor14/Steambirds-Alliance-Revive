using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;
using SteambirdsLauncher.EnemyAi;

namespace SteambirdsLauncher.UI;

// Settings > Units: where each unit of the game comes from (server\unit-origins.json, UnitOriginsFile), the leftover category of
// units that belong to no dungeon and no biome, and the default AI used in dungeons and in places that have no AI of their own.
// The unit pickers of the launcher (Enemy AI, Formation, the map editor, the enemies of a biome, the units table of a procedural
// dungeon) list under "Dungeons > <dungeon>", "World > <biome>", "Generic" and the leftover categories exactly the units assigned here.
//
// The table lists every unit of the game (and any name the file already has). A change is saved at once. Without the file the pickers list
// what the maps and the world lists use, so the first change builds the file from them (Fill from maps and world lists) before it
// applies the change: nothing disappears from a picker just because one unit was assigned.
internal sealed class UnitOriginsPage : UserControl
{
    private const int ShowAll = 0;
    private const int ShowNoOrigin = 1;
    private const int ShowGeneric = 2;
    private const int ShowFirstPlace = 3;

    private readonly DataGridView grid;
    private readonly ThemedTextBox filterBox;
    private readonly ThemedComboBox showBox;
    private readonly ThemedComboBox defaultAiBox;
    private readonly ThemedCheckBox armedOnly;
    private readonly ThemedCheckBox optionAll;
    private readonly ThemedCheckBox optionGeneric;
    private readonly ThemedCheckBox optionUnassigned;
    private readonly Label status;
    private readonly Label fileNote;
    private readonly ThemedButton addButton;
    private readonly ThemedButton removeButton;
    private readonly ThemedButton editButton;
    private readonly ThemedButton genericOn;
    private readonly ThemedButton genericOff;

    private UnitOriginsFile? file;
    private string fileError = "";
    private List<UnitPlace> dungeons = new List<UnitPlace>();
    private List<UnitPlace> biomes = new List<UnitPlace>();
    private bool loading;

    public UnitOriginsPage()
    {
        Dock = DockStyle.Fill;

        defaultAiBox = new ThemedComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, Margin = new Padding(3, 4, 3, 3) };
        defaultAiBox.SelectedIndexChanged += (_, _) => SaveDefaultAi();
        FlowLayoutPanel defaultAiRow = Ui.WrapFlow(Ui.Text(L.T("Default AI:")), defaultAiBox,
            Ui.Help(L.T("The AI a unit runs when nothing more specific names one. A dungeon type with an empty AI, a summon with no AI, the Combat Sim and a unit spawned by name use it. A map, a biome row, a formation or an AI made for the unit still wins. The open world keeps its own picks in Server > Open world > Enemies of each biome; this AI is only the last fallback there, after the formation and the AI made for the unit."),
                L.T("Default AI")));

        filterBox = new ThemedTextBox { Width = 200, Margin = new Padding(3, 4, 3, 3) };
        filterBox.TextChanged += (_, _) => Fill();
        showBox = new ThemedComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280, Margin = new Padding(3, 4, 3, 3) };
        showBox.SelectedIndexChanged += (_, _) => Fill();
        armedOnly = new ThemedCheckBox { Text = L.T("Armed units only") };
        armedOnly.CheckedChanged += (_, _) => Fill();
        ThemedButton reload = Ui.Button(L.T("Reload"), (_, _) => Reload());
        ThemedButton help = Ui.Button(L.T("Help"), (_, _) => ShowHelp());
        help.Tip = L.T("Opens the help of this page (F1).");
        FlowLayoutPanel filters = Ui.WrapFlow(Ui.Text(L.T("Find:")), filterBox, Ui.Text(L.T("Show:")), showBox, armedOnly, reload, help,
            Ui.Help(L.T("Every unit of the game, and where it comes from. The unit pickers of the launcher (Enemy AI, Formation, the map editor, the enemies of a biome, the units of a procedural dungeon) list under each dungeon, each biome and Generic exactly the units assigned here. Units that belong to no dungeon and no biome are listed in leftover categories, so they are easy to find. A unit may belong to several places."),
                L.T("Units and where they come from")));

        grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = false,
            RowHeadersVisible = false,
            MultiSelect = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            EditMode = DataGridViewEditMode.EditOnEnter
        };
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "unit", HeaderText = L.T("Unit"), Width = 200, ReadOnly = true });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "armed", HeaderText = L.T("Armed"), Width = 60, ReadOnly = true });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "dungeons", HeaderText = L.T("Dungeons"), Width = 180, ReadOnly = true });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "world", HeaderText = L.T("World"), Width = 140, ReadOnly = true });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "generic", HeaderText = L.T("Generic"), Width = 70, ReadOnly = true });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "category", HeaderText = L.T("Category"), Width = 150, ReadOnly = true });
        grid.Columns.Add(new DataGridViewComboBoxColumn { Name = "ai", HeaderText = L.T("AI"), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 180, FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton });
        grid.SelectionChanged += (_, _) => UpdateButtons();
        grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && grid.Columns[e.ColumnIndex].Name != "ai") EditSelected(); };
        grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewComboBoxCell) grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        grid.CellValueChanged += (_, e) => { if (e.RowIndex >= 0 && grid.Columns[e.ColumnIndex].Name == "ai") SaveRowAi(grid.Rows[e.RowIndex]); };
        grid.DataError += (_, e) => e.ThrowException = false;

        addButton = Ui.Primary(L.T("Add to..."), (_, _) => Apply(UnitOriginsMode.Add));
        removeButton = Ui.Button(L.T("Take out of..."), (_, _) => Apply(UnitOriginsMode.Remove));
        editButton = Ui.Button(L.T("Edit..."), (_, _) => EditSelected());
        genericOn = Ui.Button(L.T("Mark generic"), (_, _) => SetGeneric(true));
        genericOff = Ui.Button(L.T("Unmark generic"), (_, _) => SetGeneric(false));
        ThemedButton fill = Ui.Button(L.T("Fill from maps and world lists"), (_, _) => FillFromProject());
        FlowLayoutPanel buttons = Ui.WrapFlow(addButton, removeButton, editButton, genericOn, genericOff, fill,
            Ui.Help(L.T("Fill from maps and world lists adds what the project already uses: the units of the types of every dungeon map (and of the tutorial), the controllers those maps name, the types of enemies.json that are in no dungeon (Generic), the enemies of each biome and the event bosses. It also gives a leftover category to every unit that is in no dungeon and no biome. It never takes anything away, and running it again changes nothing. Select several units (Ctrl or Shift) to add them to a dungeon or a biome in one go; double-click a unit to set exactly where it comes from."),
                L.T("Fill from maps and world lists")));

        optionAll = new ThemedCheckBox { Text = L.T("Show the \"All game units\" folder in the pickers") };
        optionGeneric = new ThemedCheckBox { Text = L.T("Show the \"Generic\" folder in the pickers") };
        optionUnassigned = new ThemedCheckBox { Text = L.T("Show the leftover category folders in the pickers") };
        optionAll.CheckedChanged += (_, _) => SaveOption(f => f.ShowAllGameUnits = optionAll.Checked);
        optionGeneric.CheckedChanged += (_, _) => SaveOption(f => f.ShowGeneric = optionGeneric.Checked);
        optionUnassigned.CheckedChanged += (_, _) => SaveOption(f => f.ShowUnassigned = optionUnassigned.Checked);
        FlowLayoutPanel options = Ui.WrapFlow(optionAll, optionGeneric, optionUnassigned);

        status = Ui.Note("");
        fileNote = Ui.Wrapping("", 900, gray: true);

        var top = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        foreach (Control c in new Control[] { fileNote, defaultAiRow, filters, buttons, options })
        {
            c.Dock = DockStyle.Top;
            top.Controls.Add(c);
        }
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 28 };
        bottom.Controls.Add(status);

        Controls.Add(Ui.Framed(grid));
        Controls.Add(bottom);
        Controls.Add(top);

        VisibleChanged += (_, _) => { if (Visible) Reload(); };
        Reload();
    }

    // The help of this page (the Help button, and F1 while the page or Settings has the focus and this page is showing).
    public void ShowHelp()
    {
        HelpWindow.ShowFor(FindForm() ?? (IWin32Window)this, "units", L.T("Help: Units"), UnitOriginsHelp.Topics, 0);
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        if (keyData == Keys.F1)
        {
            ShowHelp();
            return true;
        }
        return base.ProcessCmdKey(ref message, keyData);
    }

    // ------------------------------------------------------------------ load and show

    private void Reload()
    {
        loading = true;
        try
        {
            file = UnitOriginsFile.TryLoad(out fileError);
            dungeons = UnitOriginsFile.DungeonPlaces();
            biomes = UnitOriginsFile.BiomePlaces();

            int keep = showBox.SelectedIndex;
            showBox.Items.Clear();
            showBox.Items.Add(L.T("All units"));
            showBox.Items.Add(L.T("Units with no origin"));
            showBox.Items.Add(L.T("Generic units"));
            foreach (UnitPlace d in dungeons) showBox.Items.Add(L.T("Dungeon:") + " " + d.Label);
            foreach (UnitPlace b in biomes) showBox.Items.Add(L.T("World:") + " " + b.Label);
            foreach (SteambirdsShared.UnitLeftoverCategories.Category category in SteambirdsShared.UnitLeftoverCategories.All)
                showBox.Items.Add(L.T("Category:") + " " + L.T(category.Label));
            showBox.SelectedIndex = keep >= 0 && keep < showBox.Items.Count ? keep : ShowAll;

            FillDefaultAiBox();
            optionAll.Checked = file?.ShowAllGameUnits ?? true;
            optionGeneric.Checked = file?.ShowGeneric ?? true;
            optionUnassigned.Checked = file?.ShowUnassigned ?? true;
            fileNote.Text = fileError.Length > 0
                ? L.F("{0} cannot be read ({1}): the unit pickers list what the maps and the world lists use. Fix the file, or make a new one with Fill from maps and world lists.", UnitOriginsFile.FileName, fileError)
                : file == null
                    ? L.F("{0} does not exist yet: the unit pickers list what the maps and the world lists use. The first change here (or Fill from maps and world lists) makes it.", UnitOriginsFile.FileName)
                    : L.F("{0}: the unit pickers list the units assigned here. The default AI is used in dungeons and wherever no other AI is named.", UnitOriginsFile.FileName);
        }
        finally
        {
            loading = false;
        }
        Fill();
    }

    private void FillDefaultAiBox()
    {
        string current = file?.DefaultAi ?? SteambirdsShared.DefaultUnitAi.Current;
        defaultAiBox.Items.Clear();
        foreach (string id in UnitLists.BrainIds().Where(id => id.StartsWith("generic_", StringComparison.OrdinalIgnoreCase)))
            defaultAiBox.Items.Add(id);
        if (current.Length > 0 && !defaultAiBox.Items.Contains(current)) defaultAiBox.Items.Insert(0, current);
        int index = defaultAiBox.Items.IndexOf(current);
        defaultAiBox.SelectedIndex = index >= 0 ? index : (defaultAiBox.Items.Count > 0 ? 0 : -1);
    }

    private List<string> AllUnitNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (GameUnit unit in EditorAssets.Current.ListedUnits) names.Add(unit.Name);
        if (file != null)
        {
            foreach (string name in file.Units.Keys) names.Add(name);
        }
        return names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private void Fill()
    {
        if (loading) return;
        loading = true;
        try
        {
        string keepUnit = (grid.CurrentRow?.Tag as string) ?? "";
        string find = filterBox.Text.Trim();
        int show = showBox.SelectedIndex < 0 ? ShowAll : showBox.SelectedIndex;
        List<string> names = AllUnitNames();

        grid.Rows.Clear();
        int shown = 0;
        foreach (string name in names)
        {
            UnitOrigin? o = null;
            file?.Units.TryGetValue(name, out o);
            EditorAssets.Current.Units.TryGetValue(name, out GameUnit? game);
            if (find.Length > 0 && name.IndexOf(find, StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (armedOnly.Checked && (game == null || !game.Armed)) continue;
            if (!Matches(show, name, o, game)) continue;

            string category = "";
            if (o == null || !o.Any)
            {
                string id = file != null
                    ? file.CategoryOf(name, game?.Wall ?? false, game?.Player ?? false, game?.Boss ?? false, game?.Armed ?? false)
                    : SteambirdsShared.UnitLeftoverCategories.Classify(name, game?.Wall ?? false, game?.Player ?? false, game?.Boss ?? false, game?.Armed ?? false);
                category = L.T(SteambirdsShared.UnitLeftoverCategories.LabelOf(id));
            }

            int index = grid.Rows.Add(name, game == null ? "" : game.Armed ? L.T("yes") : "",
                o == null ? "" : string.Join(", ", o.Dungeons.OrderBy(d => d, StringComparer.OrdinalIgnoreCase)),
                o == null ? "" : string.Join(", ", o.World.OrderBy(w => w, StringComparer.OrdinalIgnoreCase)),
                o != null && o.Generic ? L.T("yes") : "",
                category,
                "");
            grid.Rows[index].Tag = name;
            FillAiCell(grid.Rows[index], name, o?.Ai ?? "");
            shown++;
        }
        foreach (DataGridViewRow row in grid.Rows)
        {
            if ((row.Tag as string)?.Equals(keepUnit, StringComparison.OrdinalIgnoreCase) == true)
            {
                grid.CurrentCell = row.Cells[0];
                break;
            }
        }
        int assigned = file == null ? 0 : names.Count(n => file.IsAssigned(n));
        status.Text = L.F("{0} of {1} units shown; {2} have an origin.", shown, names.Count, assigned);
        UpdateButtons();
        }
        finally
        {
            loading = false;
        }
    }

    private bool Matches(int show, string name, UnitOrigin? origin, GameUnit? game)
    {
        if (show == ShowAll) return true;
        if (show == ShowNoOrigin) return origin == null || !origin.Any;
        if (show == ShowGeneric) return origin != null && origin.Generic;
        int place = show - ShowFirstPlace;
        if (place < dungeons.Count) return origin != null && origin.Dungeons.Contains(dungeons[place].Id);
        place -= dungeons.Count;
        if (place < biomes.Count) return origin != null && origin.World.Contains(biomes[place].Id);
        place -= biomes.Count;
        if (place < 0 || place >= SteambirdsShared.UnitLeftoverCategories.All.Length) return false;
        if (origin != null && origin.Any) return false;
        string id = file != null
            ? file.CategoryOf(name, game?.Wall ?? false, game?.Player ?? false, game?.Boss ?? false, game?.Armed ?? false)
            : SteambirdsShared.UnitLeftoverCategories.Classify(name, game?.Wall ?? false, game?.Player ?? false, game?.Boss ?? false, game?.Armed ?? false);
        return id.Equals(SteambirdsShared.UnitLeftoverCategories.All[place].Id, StringComparison.OrdinalIgnoreCase);
    }

    private List<string> SelectedUnits()
    {
        var names = new List<string>();
        foreach (DataGridViewRow row in grid.SelectedRows)
        {
            if (row.Tag is string name) names.Add(name);
        }
        return names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private void UpdateButtons()
    {
        int count = grid.SelectedRows.Count;
        addButton.Enabled = count > 0;
        removeButton.Enabled = count > 0 && file != null;
        editButton.Enabled = count == 1;
        genericOn.Enabled = count > 0;
        genericOff.Enabled = count > 0 && file != null;
    }

    // ------------------------------------------------------------------ changes

    // The file to change: the one on disk, or, when there is none, one that starts as what the pickers list today.
    private UnitOriginsFile EnsureFile()
    {
        if (file != null) return file;
        file = new UnitOriginsFile();
        file.FillFromProject();
        return file;
    }

    private bool Save(UnitOriginsFile f)
    {
        try
        {
            f.Save();
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Ui.ShowError(FindForm(), L.F("Could not save {0}: {1}", UnitOriginsFile.FileName, e.Message));
            return false;
        }
    }

    private void SaveOption(Action<UnitOriginsFile> change)
    {
        if (loading) return;
        UnitOriginsFile f = EnsureFile();
        change(f);
        Save(f);
        Reload();
    }

    private void SaveDefaultAi()
    {
        if (loading) return;
        string id = defaultAiBox.SelectedItem as string ?? "";
        if (id.Length == 0) return;
        UnitOriginsFile f = EnsureFile();
        if (f.DefaultAi.Equals(id, StringComparison.OrdinalIgnoreCase)) return;
        f.DefaultAi = id;
        Save(f);
        Reload();
    }

    // The AI list of a row: the page default first, then the AIs made for that unit, then the generic ones.
    private void FillAiCell(DataGridViewRow row, string unit, string stored)
    {
        string pageDefault = file?.DefaultAi ?? SteambirdsShared.DefaultUnitAi.Current;
        var cell = new DataGridViewComboBoxCell { FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton };
        cell.Items.Add("");
        var fit = UnitLists.Applicable(unit);
        foreach ((string id, bool _) in fit) cell.Items.Add(id);
        string shown = stored.Length > 0 ? stored : "";
        if (shown.Length > 0 && !cell.Items.Contains(shown)) cell.Items.Add(shown);
        row.Cells["ai"] = cell;
        cell.Value = shown;
        cell.ToolTipText = stored.Length > 0
            ? stored
            : L.F("Uses the default AI of the page ({0}).", pageDefault);
    }

    private void SaveRowAi(DataGridViewRow row)
    {
        if (loading || row.Tag is not string unit) return;
        string id = (Convert.ToString(row.Cells["ai"].Value) ?? "").Trim();
        UnitOriginsFile f = EnsureFile();
        UnitOrigin origin = f.Origin(unit);
        if (origin.Ai.Equals(id, StringComparison.OrdinalIgnoreCase)) return;
        origin.Ai = id;
        Save(f);
        file = f;
    }

    private void Apply(UnitOriginsMode mode)
    {
        List<string> units = SelectedUnits();
        if (units.Count == 0) return;
        string text = units.Count == 1 ? units[0] : L.F("{0} units", units.Count);
        using var form = new UnitOriginsPickForm(mode, text, dungeons, biomes);
        if (form.ShowDialog(FindForm()) != DialogResult.OK) return;
        if (form.Dungeons.Count == 0 && form.Biomes.Count == 0 && !form.Generic) return;

        UnitOriginsFile f = EnsureFile();
        foreach (string unit in units)
        {
            UnitOrigin origin = f.Origin(unit);
            if (mode == UnitOriginsMode.Add)
            {
                foreach (string d in form.Dungeons) origin.Dungeons.Add(d);
                foreach (string b in form.Biomes) origin.World.Add(b);
                if (form.Generic) origin.Generic = true;
            }
            else
            {
                foreach (string d in form.Dungeons) origin.Dungeons.Remove(d);
                foreach (string b in form.Biomes) origin.World.Remove(b);
                if (form.Generic) origin.Generic = false;
            }
        }
        Save(f);
        Reload();
    }

    private void EditSelected()
    {
        List<string> units = SelectedUnits();
        if (units.Count != 1) return;
        string unit = units[0];
        UnitOrigin? current = null;
        file?.Units.TryGetValue(unit, out current);
        EditorAssets.Current.Units.TryGetValue(unit, out GameUnit? game);
        string category = current?.Category ?? "";
        if (category.Length == 0 && (current == null || !current.Any))
            category = SteambirdsShared.UnitLeftoverCategories.Classify(unit, game?.Wall ?? false, game?.Player ?? false, game?.Boss ?? false, game?.Armed ?? false);
        using var form = new UnitOriginsPickForm(UnitOriginsMode.Set, unit, dungeons, biomes, current?.Dungeons, current?.World, current?.Generic ?? false, category);
        if (form.ShowDialog(FindForm()) != DialogResult.OK) return;

        UnitOriginsFile f = EnsureFile();
        UnitOrigin origin = f.Origin(unit);
        // Places the file has that the lists above do not (a dungeon without a map here) stay as they are.
        origin.Dungeons.RemoveWhere(d => dungeons.Any(p => p.Id.Equals(d, StringComparison.OrdinalIgnoreCase)));
        origin.World.RemoveWhere(w => biomes.Any(p => p.Id.Equals(w, StringComparison.OrdinalIgnoreCase)));
        foreach (string d in form.Dungeons) origin.Dungeons.Add(d);
        foreach (string b in form.Biomes) origin.World.Add(b);
        origin.Generic = form.Generic;
        origin.Category = origin.Any ? "" : form.Category;
        Save(f);
        Reload();
    }

    private void SetGeneric(bool on)
    {
        List<string> units = SelectedUnits();
        if (units.Count == 0) return;
        UnitOriginsFile f = EnsureFile();
        foreach (string unit in units) f.Origin(unit).Generic = on;
        Save(f);
        Reload();
    }

    private void FillFromProject()
    {
        UnitOriginsFile f = file ?? new UnitOriginsFile();
        int added = f.FillFromProject();
        if (!Save(f)) return;
        file = f;
        Reload();
        Ui.ShowInfo(FindForm(), added == 0
            ? L.T("Nothing to add: every unit the maps and the world lists use already has its origin.")
            : L.F("{0} origins added from the maps and the world lists.", added));
    }
}
