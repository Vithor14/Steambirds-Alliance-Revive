using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.EnemyAi;

// The editor tabs of the Formation tab: Leader (sections Leader, Formation, About), Members, Links, Points, States and
// Summons; each tab's title says how many rows it has. Members, Links, Points and States are a list with the shared list toolbar over the fields of the selected row; the
// split between them is kept between sessions. What each tab is for is in its "?" button.
internal sealed partial class FormationTab
{
    private ThemedTabControl tabs = null!;
    private readonly ThemedTextBox descriptionBox = new ThemedTextBox();
    private readonly ThemedTextBox authorBox = new ThemedTextBox();
    private readonly ThemedTextBox basedOnBox = new ThemedTextBox();
    private readonly ThemedComboBox madeByBox = new ThemedComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ThemedCheckBox readyBox = new ThemedCheckBox { AutoSize = true };
    private readonly UnitTreeBox leaderUnit = new UnitTreeBox(UnitPickKind.GameUnit);
    private readonly ThemedComboBox leaderAi = new ThemedComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    private readonly NumberBox spacing = FormationFields.Number(1.7m, 0.4m, 20m, 0.1m);
    private readonly ThemedCheckBox bindToUnit = new ThemedCheckBox { AutoSize = true };
    private ThemedButton openLeaderButton = null!;
    private CollapsibleSection leaderSection = null!;
    private CollapsibleSection settingsSection = null!;
    private CollapsibleSection aboutSection = null!;
    private readonly ListBox members = new ListBox();
    private readonly ListBox links = new ListBox();
    private readonly ListBox pointList = new ListBox();
    private readonly ListBox stateList = new ListBox();
    private readonly ThemedComboBox startState = new ThemedComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private ListToolbar stateTools = null!;
    private StateEditor stateEditor = null!;
    private readonly FormationStateGraph stateGraph = new FormationStateGraph { Dock = DockStyle.Fill };
    private SegmentedSwitch stateViewSwitch = null!;
    private SplitContainer stateSplit = null!;
    private EmptyState memberEmpty = null!;
    private EmptyState linkEmpty = null!;
    private EmptyState pointEmpty = null!;
    private EmptyState stateEmpty = null!;
    private ListToolbar memberTools = null!;
    private ListToolbar linkTools = null!;
    private ListToolbar pointTools = null!;
    private ThemedButton repeatButton = null!;
    private ThemedButton createAiButton = null!;
    private MemberEditor memberEditor = null!;
    private LinkEditor linkEditor = null!;
    private PointEditor pointEditor = null!;
    private readonly NumberBox polygonCount = FormationFields.Number(5, 3, 16, 1);
    private readonly NumberBox polygonRadius = FormationFields.Number(6, 1, 40, 0.5m);

    private Control BuildPages()
    {
        memberEditor = new MemberEditor(context.ToolTip, id => context.OpenAiTab?.Invoke(id));
        linkEditor = new LinkEditor(context.ToolTip);
        pointEditor = new PointEditor(context.ToolTip);
        stateEditor = new StateEditor(context.ToolTip);

        // Six tabs share the middle column: less than half the usual room beside each name keeps all of them in view at 1366 x 768,
        // also in a longer translation.
        tabs = new ThemedTabControl { Dock = DockStyle.Fill, Padding = new Point(5, 8) };
        tabs.TabPages.Add(BuildLeaderPage());
        tabs.TabPages.Add(BuildMembersPage());
        tabs.TabPages.Add(BuildLinksPage());
        tabs.TabPages.Add(BuildPointsPage());
        tabs.TabPages.Add(BuildStatesPage());
        tabs.TabPages.Add(BuildSummonsPage());
        tabs.SelectedIndex = Math.Clamp(LayoutMemory.Get("formation.page", 0), 0, tabs.TabCount - 1);
        tabs.SelectedIndexChanged += (_, _) =>
        {
            LayoutMemory.Set("formation.page", tabs.SelectedIndex);
            if (tabs.SelectedTab == summonsPage) FillSummons();
            UpdateSimSelection();
        };

        memberEditor.Changed += () =>
        {
            UpdateSpacing();
            if (current == null || members.SelectedIndex < 0 || members.SelectedIndex >= current.Members.Count) return;
            OnPieceEdited(members, members.SelectedIndex, MemberText(current.Members[members.SelectedIndex]));
        };
        linkEditor.Changed += () =>
        {
            RefreshLinks(LinkOf(links));
            Touch();
            stateGraph.Invalidate();
        };
        pointEditor.Changed += () =>
        {
            if (current == null || pointList.SelectedIndex < 0 || pointList.SelectedIndex >= current.Points.Count) return;
            OnPieceEdited(pointList, pointList.SelectedIndex, PointText(current.Points[pointList.SelectedIndex]));
        };
        stateEditor.Changed += () =>
        {
            FormationStateDef? shown = SelectedState();
            if (shown == null) return;
            OnPieceEdited(stateList, stateList.SelectedIndex, StateText(shown));
            stateList.Invalidate();
            stateGraph.Bind(current);
            stateGraph.Select(shown.Id);
        };
        stateEditor.Renamed += OnStateRenamed;
        AttachRows();
        return tabs;
    }

    // ------------------------------------------------------------------ Leader

    private TabPage BuildLeaderPage()
    {
        var page = new TabPage(L.T("Leader"));
        var stack = new SectionStack();
        page.Controls.Add(stack);
        var tip = context.ToolTip;

        leaderSection = new CollapsibleSection(L.T("Leader")) { MemoryKey = "formation.section.leader" };
        leaderSection.Tools.Controls.Add(Ui.Help(L.T("The leader is the only unit a map, a biome or a dungeon places; the members are born with it. The leader AI is the file that leader runs, including its phase summons. Spacing is the default gap of a chain when a member's Distance is 0, and it stays gray until a member uses place chain."),
            L.T("Leader")));
        TableLayoutPanel leaderGrid = SectionGrid(leaderSection);
        openLeaderButton = Ui.Button(L.T("Open in Enemy AI"), (_, _) => OpenLeader());
        FormationFields.Add(leaderGrid, L.T("Leader unit"), leaderUnit);
        FormationFields.Add(leaderGrid, L.T("Leader AI"), FormationFields.Beside(leaderAi, openLeaderButton));
        stack.Add(leaderSection);

        settingsSection = new CollapsibleSection(L.T("Formation")) { MemoryKey = "formation.section.settings" };
        TableLayoutPanel settingsGrid = SectionGrid(settingsSection);
        FormationFields.Add(settingsGrid, L.T("Spacing"), spacing, false);
        FormationFields.Add(settingsGrid, L.T("Starts in state"), startState);
        bindToUnit.Text = L.T("The leader unit always comes with this formation");
        bindToUnit.Margin = new Padding(0, 4, 0, 6);
        settingsSection.Add(bindToUnit);
        stack.Add(settingsSection);

        aboutSection = new CollapsibleSection(L.T("About")) { MemoryKey = "formation.section.about" };
        TableLayoutPanel aboutGrid = SectionGrid(aboutSection);
        descriptionBox.Multiline = true;
        descriptionBox.Height = 52;
        descriptionBox.MinimumSize = new Size(160, 52);
        descriptionBox.ScrollBars = ScrollBars.Vertical;
        FormationFields.Add(aboutGrid, L.T("Author"), authorBox);
        FormationFields.Add(aboutGrid, L.T("Description"), descriptionBox);
        foreach ((string _, string label) in AiCredits.MadeBy) madeByBox.Items.Add(L.T(label));
        FormationFields.Add(aboutGrid, L.T("How it was made"), madeByBox);
        FormationFields.Add(aboutGrid, L.T("Based on"), basedOnBox);
        readyBox.Text = L.T("Finished");
        readyBox.Margin = new Padding(0, 4, 0, 6);
        aboutSection.Add(readyBox);
        stack.Add(aboutSection);

        tip.SetToolTip(startState, L.T("The state the formation is born in (States tab). Gray while there are no states."));
        tip.SetToolTip(descriptionBox, L.T("What this formation is, in a few words. Shown to whoever you share the file with."));
        tip.SetToolTip(authorBox, L.T("Who made it (shown to whoever you share the file with)."));
        tip.SetToolTip(basedOnBox, L.T("What it was made from: a video, the wiki, your memory of the game."));
        tip.SetToolTip(readyBox, L.T("On: the open world may spawn it when it only spawns finished units (Server > Open world)."));
        tip.SetToolTip(spacing, L.T("Default gap of a chain, in map units, when a member's Distance is 0. Gray until a member uses place chain. A ring and a slot use their own radius and offsets."));
        tip.SetToolTip(leaderUnit, L.T("The game unit of the leader, the only one a map places. The list is the same as the Enemy AI unit picker."));
        tip.SetToolTip(leaderAi, L.T("The AI file the leader runs. The list is the AIs made for this unit, then the generic ones. What it summons is stored on this AI."));
        tip.SetToolTip(openLeaderButton, L.T("Opens the leader's AI in the Enemy AI tab. What it summons is stored on this AI, not in the formation file."));
        tip.SetToolTip(bindToUnit, L.T("On: the leader unit is born with this formation wherever it appears, whatever its AI is. A biome of the open world or a unit type can still turn it off. Off: it waits until an AI names it, or a map or a biome picks it."));

        authorBox.TextChanged += (_, _) =>
        {
            if (filling || current == null) return;
            current.Author = authorBox.Text;
            Touch();
        };
        basedOnBox.TextChanged += (_, _) =>
        {
            if (filling || current == null) return;
            current.BasedOn = basedOnBox.Text.Length > 0 ? basedOnBox.Text : null;
            Touch();
        };
        madeByBox.SelectedIndexChanged += (_, _) =>
        {
            if (filling || current == null || madeByBox.SelectedIndex < 0) return;
            current.MadeBy = AiCredits.MadeBy[madeByBox.SelectedIndex].Id;
            Touch();
        };
        readyBox.CheckedChanged += (_, _) =>
        {
            if (filling || current == null) return;
            current.Ready = readyBox.Checked;
            Touch();
        };
        descriptionBox.TextChanged += (_, _) =>
        {
            if (filling || current == null) return;
            current.Description = descriptionBox.Text;
            UpdateLeaderSummaries();
            Touch();
        };
        leaderUnit.ValueChanged += () =>
        {
            if (filling || current == null) return;
            current.Leader ??= new FormationWho();
            current.Leader.Unit = leaderUnit.Value;
            filling = true;
            AiFill.Apply(leaderAi, current.Leader.Unit, current.Leader.Ai);
            filling = false;
            current.Leader.Ai = AiFill.Id(leaderAi);
            OnLeaderChanged();
            NameAfterLeader();
        };
        leaderAi.SelectedIndexChanged += (_, _) =>
        {
            if (filling || current == null) return;
            current.Leader ??= new FormationWho();
            current.Leader.Ai = AiFill.Id(leaderAi);
            OnLeaderChanged();
        };
        spacing.ValueChanged += (_, _) =>
        {
            if (filling || current == null) return;
            current.Spacing = (float)spacing.Value;
            memberEditor.ApplyChainSpacing(current.Spacing);
            UpdateLeaderSummaries();
            Touch();
            RefreshCanvas();
        };
        bindToUnit.CheckedChanged += (_, _) =>
        {
            if (filling || current == null) return;
            current.BindToUnit = bindToUnit.Checked;
            UpdateLeaderSummaries();
            Touch();
        };
        startState.SelectedIndexChanged += (_, _) =>
        {
            if (filling || current == null) return;
            current.Start = startState.SelectedIndex > 0 ? (string)startState.SelectedItem! : null;
            UpdateLeaderSummaries();
            Touch();
            simView.RestartFormationStates();
        };
        return page;
    }

    // The start state list follows the states of the open formation.
    private void FillStartState()
    {
        bool was = filling;
        filling = true;
        startState.Items.Clear();
        startState.Items.Add(L.T("(the first state)"));
        if (current?.States != null)
            foreach (FormationStateDef state in current.States) startState.Items.Add(state.Id);
        string wanted = current?.Start ?? "";
        int at = 0;
        for (int i = 1; i < startState.Items.Count; i++)
            if (wanted.Equals((string)startState.Items[i]!, StringComparison.OrdinalIgnoreCase)) at = i;
        startState.SelectedIndex = at;
        startState.Enabled = current?.HasStates == true;
        filling = was;
    }

    // ------------------------------------------------------------------ States

    private TabPage BuildStatesPage()
    {
        var page = new TabPage(L.T("States"));
        stateTools = new ListToolbar("Add") { ShowDuplicate = false };
        stateTools.AddButton.Tip = L.T("Adds a state (Insert in the list).");
        stateTools.AddButton.Click += (_, _) => AddState();
        stateTools.DeleteButton.Tip = L.T("Deletes the selected state (Delete in the list).");
        stateTools.DeleteButton.Click += (_, _) => RemoveState();
        stateTools.UpButton.Click += (_, _) => MoveState(-1);
        stateTools.DownButton.Click += (_, _) => MoveState(1);
        stateViewSwitch = new SegmentedSwitch(L.T("List"), L.T("Graph"))
        {
            SelectedIndex = Math.Clamp(LayoutMemory.Get("formation.states.view", 0), 0, 1),
            Margin = new Padding(LogicalToDeviceUnits(8), 0, 0, 0),
            Tips = new[] { L.T("The states as a list (Ctrl+G)"), L.T("The states as a graph, with the links that change them (Ctrl+G)") }
        };
        stateViewSwitch.SelectedIndexChanged += OnStatesViewPicked;
        stateTools.AddExtra(stateViewSwitch);
        stateTools.AddExtra(PageHelp(L.T("A state is a phase of the whole formation: how long it lasts, what follows it, and how far the ring pieces turn around the leader (Turn) and on themselves (Spin) while it lasts. Without states the formation behaves the same all the time. A link with the rule Change the state sends the formation to a state, and Only in states limits a link to some of them. The order of the list is the order they follow when Then is the next in the list.\n\nGraph: a solid arrow is what follows a state, a dashed one a link that changes it. The violet box is the state the simulator is in."),
            L.T("States")));
        stateList.SelectedIndexChanged += (_, _) =>
        {
            if (!filling) ShowState();
            UpdateListButtons();
        };
        ListKeys(stateList, AddState, RemoveState);
        stateList.KeyDown += (_, e) =>
        {
            if (e.KeyData == (Keys.Alt | Keys.Up)) MoveState(-1);
            else if (e.KeyData == (Keys.Alt | Keys.Down)) MoveState(1);
            else return;
            e.Handled = true;
            e.SuppressKeyPress = true;
        };
        stateSplit = (SplitContainer)ListPage(stateList, stateTools, stateEditor, null);
        // The graph takes the place of the list, under the same buttons.
        Control top = stateSplit.Panel1.Controls[0];
        top.Controls.Add(stateGraph);
        stateGraph.BringToFront();
        stateGraph.StateChosen += SelectStateById;
        page.Controls.Add(stateSplit);
        stateEmpty = AddEmptyState(stateSplit, "\uE916", L.T("No states"),
            L.T("The formation behaves the same all the time. States are phases of the whole formation: how long each one lasts, what follows it and how far the ring turns. Links can be limited to some of them, or change them."),
            L.T("Add state"), AddState);
        // The list and the graph each keep their own split: the graph gets more height. Set again with each new size, so a
        // graph with no kept position takes what the fields leave.
        bool dragging = false;
        stateSplit.SizeChanged += (_, _) => ApplyStatesSplit();
        stateSplit.SplitterMoving += (_, _) => dragging = true;
        stateSplit.SplitterMoved += (_, _) =>
        {
            if (!dragging) return;
            dragging = false;
            LayoutMemory.Set(StatesSplitKey, (int)Math.Round(stateSplit.SplitterDistance * 96.0 / stateSplit.DeviceDpi));
        };
        ApplyStatesView();
        return page;
    }

    private string StatesSplitKey => stateViewSwitch.SelectedIndex == 1 ? "formation.states.graph" : "formation.states";

    private void OnStatesViewPicked()
    {
        LayoutMemory.Set("formation.states.view", stateViewSwitch.SelectedIndex);
        ApplyStatesView();
        ApplyStatesSplit();
        if (stateViewSwitch.SelectedIndex == 1) stateGraph.Fit();
    }

    // The list or the graph, or what says there are no states.
    private void ApplyStatesView()
    {
        bool graph = stateViewSwitch.SelectedIndex == 1;
        bool none = current != null && current.States is not { Count: > 0 };
        stateEmpty.Visible = none;
        stateList.Visible = !none && !graph;
        stateGraph.Visible = !none && graph;
        // A collapsed split does not keep its position: it is set again when the fields come back.
        bool back = stateSplit.Panel2Collapsed && !none;
        stateSplit.Panel2Collapsed = none;
        if (back) ApplyStatesSplit();
    }

    // The split of the view in front: as kept, else 180 for the list and everything but the fields for the graph.
    private void ApplyStatesSplit()
    {
        int total = stateSplit.Height;
        if (stateSplit.Panel2Collapsed || total <= stateSplit.Panel1MinSize + stateSplit.Panel2MinSize + stateSplit.SplitterWidth) return;
        int distance = LayoutMemory.TryGet(StatesSplitKey, out int kept) ? LogicalToDeviceUnits(kept)
            : stateViewSwitch.SelectedIndex == 1 ? total - LogicalToDeviceUnits(240) : LogicalToDeviceUnits(180);
        LayoutMemory.Apply(stateSplit, distance);
    }

    private void SelectStateById(string id)
    {
        if (current?.States == null) return;
        int at = current.States.FindIndex(s => s.Id == id);
        if (at >= 0) stateList.SelectedIndex = at;
    }

    private static TableLayoutPanel SectionGrid(CollapsibleSection section)
    {
        TableLayoutPanel grid = FormationFields.Grid();
        grid.Dock = DockStyle.None;
        grid.Padding = new Padding(0, 0, 0, 4);
        section.Add(grid);
        return grid;
    }

    private void OnLeaderChanged()
    {
        openLeaderButton.Enabled = current != null && current.LeaderAi.Length > 0;
        UpdateLeaderSummaries();
        Touch();
        RefreshCanvas();
        FillSummons();
    }

    private void ShowLeader(FormationFile? file)
    {
        bool on = file != null;
        descriptionBox.Enabled = leaderUnit.Enabled = leaderAi.Enabled = bindToUnit.Enabled = spacing.Enabled = on;
        authorBox.Enabled = basedOnBox.Enabled = madeByBox.Enabled = readyBox.Enabled = on;
        descriptionBox.Text = file?.Description ?? "";
        authorBox.Text = file?.Author ?? "";
        basedOnBox.Text = file?.BasedOn ?? "";
        madeByBox.SelectedIndex = Array.FindIndex(AiCredits.MadeBy, o => o.Id.Equals(file?.MadeBy ?? "", StringComparison.OrdinalIgnoreCase));
        readyBox.Checked = file != null && AiCredits.IsReady(file.MadeBy, file.Ready);
        leaderUnit.Value = file?.Leader?.Unit ?? "";
        AiFill.Apply(leaderAi, file?.Leader?.Unit ?? "", file?.LeaderAi ?? "");
        FormationFields.SetNumber(spacing, file?.Spacing ?? 1.7f);
        bindToUnit.Checked = file?.BindToUnit ?? true;
        openLeaderButton.Enabled = on && file!.LeaderAi.Length > 0;
        UpdateSpacing();
        UpdateLeaderSummaries();
    }

    // Spacing is read only by a chain: gray until a member uses place chain.
    private void UpdateSpacing()
    {
        bool chain = current != null && current.Members.Any(member =>
            string.Equals(member.Place?.Kind, "chain", StringComparison.OrdinalIgnoreCase));
        FormationFields.SetLive(spacing, current != null && chain);
    }

    private void UpdateLeaderSummaries()
    {
        if (current == null)
        {
            leaderSection.Summary = settingsSection.Summary = aboutSection.Summary = "";
            return;
        }
        string unit = current.Leader?.Unit ?? "";
        leaderSection.Summary = (unit.Length > 0 ? unit : L.T("(no unit)")) + " · " + LeaderAiText();
        settingsSection.Summary = L.T("Spacing") + " " + FormationFields.Short(spacing) + " · " +
                                  (current.BindToUnit ? L.T("always with the leader unit") : L.T("only when an AI, a map or a biome names it"));
        string about = (current.Description ?? "").Trim();
        int cut = about.IndexOfAny(new[] { '\r', '\n' });
        aboutSection.Summary = cut >= 0 ? about.Substring(0, cut) : about;
    }

    private void OpenLeader()
    {
        if (current == null || current.LeaderAi.Length == 0) return;
        context.OpenAiTab?.Invoke(current.LeaderAi);
    }

    // ------------------------------------------------------------------ Members, Links, Points

    private TabPage BuildMembersPage()
    {
        var page = new TabPage(L.T("Members"));
        memberTools = new ListToolbar("Add") { ShowMove = false, ShowDuplicate = false };
        memberTools.AddButton.Tip = L.T("Adds a member (Insert in the list).");
        memberTools.AddButton.Click += (_, _) => AddMember();
        memberTools.DeleteButton.Tip = L.T("Deletes the selected member (Delete in the list).");
        memberTools.DeleteButton.Click += (_, _) => RemoveMember();
        repeatButton = memberTools.AddExtra(Ui.Button(L.T("Repeat..."), (_, _) => RepeatMember()));
        repeatButton.Compact = true;
        repeatButton.Tip = L.T("Makes more copies of the selected piece, each one after the last: the number at the end of the id and of the unit name goes up and a ring piece turns by the angle you give. A clock face is one piece of a ring with Count 1, repeated 11 times by 30 degrees.");
        createAiButton = memberTools.AddExtra(Ui.Button(L.T("Create AI"), (_, _) => CreateMemberAi()));
        createAiButton.Compact = true;
        createAiButton.Tip = L.T("Makes a new AI file for the selected piece (it holds still and shoots; the formation places it) and puts it on the piece.");
        memberTools.AddExtra(PageHelp(L.T("A member is one kind of piece born with the leader (or summoned by the leader's AI). Place decides which fields do anything: chain uses Count and Distance, slot and follow use x and y, ring uses Count, Radius, Spin and Angle, points uses the polygon, and free only uses Count. The fields a place does not read are hidden, or gray (Settings > General > Editors); they are kept in the file."),
            L.T("Members")));
        members.SelectedIndexChanged += (_, _) =>
        {
            if (!filling) ShowMember();
            UpdateListButtons();
            UpdateSimSelection();
        };
        ListKeys(members, AddMember, RemoveMember);
        var split = (SplitContainer)ListPage(members, memberTools, memberEditor, "formation.members");
        page.Controls.Add(split);
        memberEmpty = AddEmptyState(split, "\uE716", L.T("No members yet"),
            L.T("A member is a piece born with the leader, or summoned by its AI: an escort, a turret, a wagon of a train. Add one, then choose its unit, its AI and where it stays."),
            L.T("Add member"), AddMember);
        return page;
    }

    private TabPage BuildLinksPage()
    {
        var page = new TabPage(L.T("Links"));
        linkTools = new ListToolbar("Add") { ShowMove = false, ShowDuplicate = false };
        linkTools.AddButton.Tip = L.T("Adds a link (Insert in the list).");
        linkTools.AddButton.Click += (_, _) => AddLink();
        linkTools.DeleteButton.Tip = L.T("Deletes the selected link (Delete in the list).");
        linkTools.DeleteButton.Click += (_, _) => RemoveLink();
        linkTools.AddExtra(PageHelp(L.T("One list for every rule: a shield that holds, kill all when someone dies, drop the next shield at a health percent, or heal a target. Kind stays on this row. Only the fields of the chosen kind stay on."),
            L.T("Links")));
        links.SelectedIndexChanged += (_, _) =>
        {
            if (!filling) ShowLink();
            UpdateListButtons();
        };
        ListKeys(links, AddLink, RemoveLink);
        var split = (SplitContainer)ListPage(links, linkTools, linkEditor, "formation.links");
        page.Controls.Add(split);
        linkEmpty = AddEmptyState(split, "\uE71B", L.T("No links yet"),
            L.T("A link ties the pieces together: a shield that holds while a piece lives, a death that kills or heals others, a signal, or a change of state."),
            L.T("Add link"), AddLink);
        return page;
    }

    private TabPage BuildPointsPage()
    {
        var page = new TabPage(L.T("Points"));
        pointTools = new ListToolbar("Add") { ShowMove = false, ShowDuplicate = false };
        pointTools.AddButton.Tip = L.T("Adds a point (Insert in the list).");
        pointTools.AddButton.Click += (_, _) => AddPoint();
        pointTools.DeleteButton.Tip = L.T("Deletes the selected point (Delete in the list).");
        pointTools.DeleteButton.Click += (_, _) => RemovePoint();
        pointTools.AddExtra(PageHelp(L.T("Points are places around the leader: x to the right, y in front. A member whose place is points walks them (patrol, stay, fly to one, or orbit one). Edit points on the simulator bar does the same with the mouse."),
            L.T("Points")));
        pointList.SelectedIndexChanged += (_, _) =>
        {
            if (!filling) ShowPoint();
            UpdateListButtons();
            UpdateSimSelection();
        };
        ListKeys(pointList, AddPoint, RemovePoint);

        var polygon = new CollapsibleSection(L.T("Make a polygon"), L.T("replaces the points with the corners of a regular polygon")) { Expanded = false };
        polygon.MemoryKey = "formation.section.polygon";
        var make = Ui.Button(L.T("Make polygon"), (_, _) => MakePolygon());
        polygon.Add(Ui.Flow(Ui.Text(L.T("Count")), polygonCount, Ui.Text(L.T("Radius")), polygonRadius, make));
        context.ToolTip.SetToolTip(polygonCount, L.T("How many corners the polygon has. This replaces the points."));
        context.ToolTip.SetToolTip(polygonRadius, L.T("Distance from the leader to each corner, in map units. x is to the right and y is in front."));

        var fields = new SectionStack();
        fields.Add(pointEditor);
        fields.Add(polygon);
        var split = (SplitContainer)ListPage(pointList, pointTools, fields, "formation.points");
        page.Controls.Add(split);
        pointEmpty = AddEmptyState(split, "\uE707", L.T("No points yet"),
            L.T("Points are places around the leader that a member whose place is points walks, stays on, flies to or orbits. Add one, click Edit points on the simulator to place them with the mouse, or make a polygon below."),
            L.T("Add point"), AddPoint);
        split.SizeChanged += (_, _) => MakeRoomForNoPoints(current != null && current.Points.Count == 0);
        return page;
    }

    private HelpButton PageHelp(string text, string title)
    {
        HelpButton help = Ui.Help(text, title);
        help.Margin = new Padding(LogicalToDeviceUnits(6), LogicalToDeviceUnits(4), 0, 0);
        return help;
    }

    // While a list has no rows, what goes there and the button that adds the first one stand where the list is.
    private EmptyState AddEmptyState(SplitContainer split, string glyph, string title, string text, string button, Action add)
    {
        var empty = new EmptyState(glyph, title, text, Ui.Primary(button, (_, _) => add())) { Dock = DockStyle.Fill, Visible = false };
        Control top = split.Panel1.Controls[0];
        top.Controls.Add(empty);
        empty.BringToFront();
        return empty;
    }

    private void UpdateEmptyStates()
    {
        bool open = current != null;
        Stand(memberEmpty, members, open && current!.Members.Count == 0, true);
        Stand(linkEmpty, links, open && current!.Links.Count == 0, true);
        // The polygon stays under the points' fields: it is another way to start.
        bool noPoints = open && current!.Points.Count == 0;
        Stand(pointEmpty, pointList, noPoints, false);
        pointEditor.Visible = !noPoints;
        MakeRoomForNoPoints(noPoints);
        ApplyStatesView();

        void Stand(EmptyState empty, ListBox list, bool none, bool collapse)
        {
            empty.Visible = none;
            list.Visible = !none;
            if (!collapse || empty.Parent?.Parent?.Parent is not SplitContainer split) return;
            bool back = split.Panel2Collapsed && !none;
            split.Panel2Collapsed = none;
            if (back && split.Tag is string key) LayoutMemory.Apply(split, split.LogicalToDeviceUnits(LayoutMemory.Get(key, 180)));
        }
    }

    // With no points the upper part takes the room its explanation needs (only the polygon is below), and gives it back after.
    private bool pointsSplitRaised;

    private void MakeRoomForNoPoints(bool none)
    {
        if (pointEmpty.Parent?.Parent?.Parent is not SplitContainer split || split.Height <= 0) return;
        if (none)
        {
            int wanted = Math.Min(LogicalToDeviceUnits(260), split.Height - split.Panel2MinSize - split.SplitterWidth);
            if (split.SplitterDistance >= wanted) return;
            LayoutMemory.Apply(split, wanted);
            pointsSplitRaised = true;
        }
        else if (pointsSplitRaised)
        {
            pointsSplitRaised = false;
            LayoutMemory.Apply(split, split.LogicalToDeviceUnits(LayoutMemory.Get("formation.points", 180)));
        }
    }

    // A list with its toolbar over the fields of the selected row; the split is kept between sessions.
    private Control ListPage(ListBox list, ListToolbar toolbar, Control fields, string? memoryKey)
    {
        list.Dock = DockStyle.Fill;
        list.IntegralHeight = false;
        list.HorizontalScrollbar = true;
        list.BorderStyle = BorderStyle.FixedSingle;
        toolbar.Dock = DockStyle.Top;
        var top = new Panel { Dock = DockStyle.Fill, Padding = new Padding(LogicalToDeviceUnits(6), LogicalToDeviceUnits(6), LogicalToDeviceUnits(6), 0) };
        top.Controls.Add(list);
        top.Controls.Add(toolbar);
        fields.Dock = DockStyle.Fill;
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterWidth = LogicalToDeviceUnits(5),
            FixedPanel = FixedPanel.Panel1,
            // A new SplitContainer is 150 x 100 px: on a scaled screen (175%) the minimum sizes below do not fit in it and throw
            // InvalidOperationException, so the tab did not open. Dock gives it its real size afterwards.
            Size = new System.Drawing.Size(LogicalToDeviceUnits(1000), LogicalToDeviceUnits(1000)),
            Panel1MinSize = LogicalToDeviceUnits(90),
            Panel2MinSize = LogicalToDeviceUnits(120)
        };
        split.Panel1.Controls.Add(top);
        split.Panel2.Controls.Add(fields);
        if (memoryKey != null)
        {
            split.Tag = memoryKey;
            LayoutMemory.Bind(split, memoryKey, 180);
        }
        return split;
    }

    // The keys of a list: Insert adds, Delete deletes (F2 renames: ProcessCmdKey).
    private static void ListKeys(ListBox list, Action add, Action remove)
    {
        list.KeyDown += (_, e) =>
        {
            if (e.KeyData == Keys.Insert) add();
            else if (e.KeyData == Keys.Delete) remove();
            else return;
            e.Handled = true;
            e.SuppressKeyPress = true;
        };
    }

    // The buttons of the lists follow the selection.
    private void UpdateListButtons()
    {
        bool open = current != null;
        bool member = open && members.SelectedIndex >= 0;
        memberTools.AddButton.Enabled = open;
        memberTools.DeleteButton.Enabled = member;
        repeatButton.Enabled = member;
        createAiButton.Enabled = member;
        linkTools.AddButton.Enabled = open;
        linkTools.DeleteButton.Enabled = open && LinkOf(links) != null;
        pointTools.AddButton.Enabled = open;
        pointTools.DeleteButton.Enabled = open && pointList.SelectedIndex >= 0;
        int state = open ? stateList.SelectedIndex : -1;
        stateTools.AddButton.Enabled = open;
        stateTools.DeleteButton.Enabled = state >= 0;
        stateTools.UpButton.Enabled = state > 0;
        stateTools.DownButton.Enabled = state >= 0 && state < stateList.Items.Count - 1;
        UpdateEmptyStates();
    }
}
