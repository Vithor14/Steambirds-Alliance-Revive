using System.Text.RegularExpressions;
using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.EnemyAi;

// The field grid of the Formation tab, and the inline editors of one link and one point (MemberEditor.cs edits a member).
// They sit in the Formation tab; nothing here is a window.
internal static class FormationFields
{
    public static TableLayoutPanel Grid()
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            Padding = new Padding(0, 4, 0, 8)
        };
        // The label column of the Enemy AI forms (AiBrainEditor.LabelWidth), so the two tabs line up.
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, AiBrainEditor.LabelWidth));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return grid;
    }

    public static void Add(TableLayoutPanel grid, string label, Control box, bool stretch = true)
    {
        int row = grid.RowCount;
        grid.RowCount = row + 1;
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.Controls.Add(new Label
        {
            Text = label,
            AutoSize = true,
            MaximumSize = new Size(AiBrainEditor.LabelWidth - 8, 0),
            // At the top of the row: a choice with its line under it is taller than its caption.
            Anchor = AnchorStyles.Left | AnchorStyles.Top,
            Margin = new Padding(0, 7, 8, 0)
        }, 0, row);
        box.Margin = new Padding(0, 3, 8, 0);
        box.Anchor = stretch
            ? AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            : AnchorStyles.Left | AnchorStyles.Top;
        if (stretch) box.Width = Math.Max(box.Width, 160);
        grid.Controls.Add(box, 1, row);
    }

    // Turns a field (and its caption) on only when the current choice reads it. A gray field is kept in the file.
    public static void SetLive(Control box, bool on)
    {
        box.Enabled = on;
        // The choice may sit in a stack (the box, then the line that explains it) inside the grid cell.
        Control? cell = box;
        while (cell != null && cell.Parent is not TableLayoutPanel) cell = cell.Parent;
        if (cell?.Parent is not TableLayoutPanel grid) return;
        TableLayoutPanelCellPosition pos = grid.GetPositionFromControl(cell);
        if (pos.Row < 0) return;
        if (grid.GetControlFromPosition(0, pos.Row) is Control label)
            Ui.SetRole(label, on ? TextRole.Normal : TextRole.Muted);
    }

    // Hides a field and its caption (the fields a choice does not read, when Settings > General > Editors says so), or shows them.
    public static void SetShown(Control box, bool shown)
    {
        Control? cell = box;
        while (cell != null && cell.Parent is not TableLayoutPanel) cell = cell.Parent;
        // Visible reads false while the tab page is hidden, so it is set every time rather than compared: a field hidden while
        // another tab was in front would otherwise come back gray when its tab is shown.
        if (cell?.Parent is not TableLayoutPanel grid) return;
        TableLayoutPanelCellPosition pos = grid.GetPositionFromControl(cell);
        cell.Visible = shown;
        if (pos.Row >= 0 && grid.GetControlFromPosition(0, pos.Row) is Control label) label.Visible = shown;
    }

    // The value of a number field as a short text ("1.5", "-3").
    public static string Short(NumberBox box) => ((float)box.Value).ToString("0.##", System.Globalization.CultureInfo.CurrentCulture);

    public static NumberBox Number(decimal value, decimal min, decimal max, decimal step)
    {
        return new NumberBox
        {
            Minimum = min,
            Maximum = max,
            Increment = step,
            DecimalPlaces = step < 1m ? 1 : 0,
            Value = value,
            Width = 76
        };
    }

    public static void SetNumber(NumberBox box, float value)
    {
        decimal next = (decimal)value;
        if (next < box.Minimum) next = box.Minimum;
        if (next > box.Maximum) next = box.Maximum;
        box.Value = next;
    }

    // One stored id, the words shown in the list, and the sentence under the list for that choice.
    public sealed class NamedChoice
    {
        public NamedChoice(string id, string label, string detail)
        {
            Id = id;
            Label = L.T(label);
            Detail = L.T(detail);
        }

        public string Id { get; }
        public string Label { get; }
        public string Detail { get; }
        public override string ToString() => Label;
    }

    public static ThemedComboBox Choices(params NamedChoice[] items)
    {
        var box = new ThemedComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280, DropDownWidth = 460 };
        box.Items.AddRange(items);
        if (box.Items.Count > 0) box.SelectedIndex = 0;
        return box;
    }

    public static string IdOf(ComboBox box) => box.SelectedItem is NamedChoice choice ? choice.Id : box.SelectedItem?.ToString() ?? "";

    public static void SelectId(ComboBox box, string id)
    {
        for (int i = 0; i < box.Items.Count; i++)
        {
            if (box.Items[i] is NamedChoice choice && choice.Id.Equals(id, StringComparison.OrdinalIgnoreCase))
            {
                box.SelectedIndex = i;
                return;
            }
        }
        if (box.Items.Count > 0 && box.DropDownStyle == ComboBoxStyle.DropDownList) box.SelectedIndex = 0;
    }

    // The combo, and under it a line that says what the current choice does. The line also becomes the tooltip.
    public static Control Stack(ThemedComboBox box, ToolTip? tip = null, Func<string>? extra = null) =>
        Stacked(box, tip, () => extra != null ? extra() : box.SelectedItem is NamedChoice choice ? choice.Detail : "",
            show => box.SelectedIndexChanged += (_, _) => show());

    // The same for an effect field: the line says which effect the field holds.
    public static Control Stack(AssetPickerBox box, ToolTip? tip, Func<string> extra) => Stacked(box, tip, extra, _ => { });

    // A control and under it a line, read again whenever the control's text changes (and whenever "follow" says so).
    private static Control Stacked(Control box, ToolTip? tip, Func<string> line, Action<Action> follow)
    {
        var note = new Label { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 3, 0, 2) };
        Ui.SetRole(note, TextRole.Muted);
        void Show()
        {
            string text = line();
            note.Text = text;
            if (tip != null) tip.SetToolTip(box, text);
        }
        follow(Show);
        box.TextChanged += (_, _) => Show();
        Show();
        var panel = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        box.Dock = DockStyle.Top;
        box.Margin = new Padding(0);
        panel.Controls.Add(note);
        panel.Controls.Add(box);
        panel.Resize += (_, _) =>
        {
            int width = Math.Max(120, panel.Width - 8);
            if (note.MaximumSize.Width != width) note.MaximumSize = new Size(width, 0);
        };
        return panel;
    }

    // A field with a button on its right (the AI of a piece and the button that opens it in the Enemy AI tab).
    public static Control Beside(Control box, Control button)
    {
        var row = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        box.Dock = DockStyle.Fill;
        box.Margin = new Padding(0, 0, 6, 0);
        button.Margin = new Padding(0);
        row.Controls.Add(box, 0, 0);
        row.Controls.Add(button, 1, 0);
        return row;
    }

    // The AI a piece runs when its AI field is empty (what the server gives it: Server\Enemies.Formations.cs EnsureMemberType).
    public const string DefaultMemberAi = FormationFile.DefaultMemberAi;
}

// One link: a shield that holds, or something that happens once (death, health, heal).
internal sealed class LinkEditor : UserControl
{
    private readonly ThemedComboBox kind = FormationFields.Choices(
        new FormationFields.NamedChoice("shield", "Shield these pieces", "The pieces named below take no damage while the condition holds. This does not shield players."),
        new FormationFields.NamedChoice("signal", "Tell pieces a signal", "While the condition holds, the pieces named in Told pieces are told the word written in Signal. Nothing else happens to them: their AI reads it with the condition Formation signals and decides what to do, for example start shooting. Limit it to some states with Only in states."),
        new FormationFields.NamedChoice("killAll", "Kill everyone in the formation", "When the piece named in Piece that dies dies, every other piece of this formation dies too, at once or after the Delay. Players are not killed."),
        new FormationFields.NamedChoice("killBehind", "Kill the pieces behind the one that died", "When the piece named in Piece that dies dies, only the pieces of its chain that come after it die (a chain is a row of pieces that follow the leader's path, such as the Catipede's body). The pieces in front of it live. The leader dying takes the whole chain. Write any in Piece that dies and it fires for whichever piece of the chain dies. Players are not killed."),
        new FormationFields.NamedChoice("unshield", "Drop the next shield", "When the first living piece of Role falls under Health %, the next piece of that same role loses its shield."),
        new FormationFields.NamedChoice("heal", "Heal a piece of the formation", "When the piece named in Piece that dies dies, Target (a member id, or leader) gains Heal % of its health. Players are not healed."),
        new FormationFields.NamedChoice("state", "Change the state", "The formation goes to the state named in Target (States tab), from its start. It fires when the piece named in Piece that dies dies. With that box empty it fires when the leader's AI enters the state written in Leader AI state, and with both empty when the first living piece of Role (leader for the leader) falls under Health %."));
    private readonly ThemedTextBox inState = new ThemedTextBox();
    private readonly ThemedTextBox who = new ThemedTextBox();
    private readonly ThemedTextBox told = new ThemedTextBox();
    private readonly ThemedTextBox word = new ThemedTextBox();
    private readonly ThemedComboBox hold = FormationFields.Choices(
        new FormationFields.NamedChoice("whileAlive", "While this one piece lives", "The shield stays up until this member id dies. Write leader for the leader. It drops when that one piece is dead."),
        new FormationFields.NamedChoice("whileRole", "While this role has a living piece", "The shield stays up while any piece with this role is alive. It drops when that role is wiped out."),
        new FormationFields.NamedChoice("whileAny", "While any of these pieces lives", "The shield stays up while at least one of these ids is alive. It drops when every one of them is dead. Separate ids with commas."),
        new FormationFields.NamedChoice("always", "For the whole fight", "This rule never drops the shield. The value under it is not used."));
    private readonly ThemedTextBox holdValue = new ThemedTextBox();
    private readonly AssetPickerBox effect = new AssetPickerBox(AssetCatalog.Effects) { EmptyText = L.T("(none)") };
    private readonly ThemedTextBox died = new ThemedTextBox();
    private readonly ThemedTextBox role = new ThemedTextBox();
    private readonly NumberBox health = FormationFields.Number(33, 0, 100, 1);
    private readonly ThemedTextBox target = new ThemedTextBox();
    private readonly NumberBox amount = FormationFields.Number(25, 0, 100, 5);
    private readonly ThemedTextBox leaderState = new ThemedTextBox();
    private readonly NumberBox delay = FormationFields.Number(0, 0, 60, 0.1m);
    private readonly NumberBox delayMax = FormationFields.Number(0, 0, 60, 0.1m);
    private readonly Label ids = new Label { AutoSize = true, MaximumSize = new Size(420, 0), Tag = TextRole.Muted };
    private FormationLink? link;
    private bool filling;
    private bool hasStates;
    private readonly TableLayoutPanel grid;

    public LinkEditor(ToolTip tip)
    {
        Dock = DockStyle.Fill;
        AutoScroll = true;
        Padding = new Padding(LogicalToDeviceUnits(8), LogicalToDeviceUnits(4), LogicalToDeviceUnits(4), 0);

        void Tip(Control box, string text) => tip.SetToolTip(box, L.T(text));
        Tip(who, "Who is protected. leader, a member id, or role:name. Several names are separated by commas. Only a shield rule reads this. Players are not in this list.");
        Tip(told, "Who is told. leader, a member id, or role:name. Several names are separated by commas. Only a signal rule reads this.");
        Tip(word, "The word the pieces are told, such as laser. The condition Formation signals of their AI waits for the same word. Only a signal rule reads this.");
        Tip(holdValue, "The member id, the role, or the list of ids that Holds while is waiting on. Gray when the shield lasts the whole fight.");
        Tip(effect, "The bubble drawn while the shield is up. (none) draws nothing and the pieces still take no damage. tankShield is the player tank's bubble. Only a shield link reads this.");
        Tip(died, "A member id of this formation, leader, or any (kill-behind only: whichever piece of the chain dies). When that piece dies, the kill or heal fires. A chain piece has the id of its member and a number, such as 2#4. Players are not pieces of the formation.");
        Tip(role, "Role whose first living piece is watched. When its health falls under Health %, the next piece of that role loses its shield. Only unshield reads this.");
        Tip(health, "Percent of health. The unshield link fires when the watched piece falls under this. 33 means a third.");
        Tip(target, "Who is affected. For unshield, next is the following piece of the role. For heal, leader is the usual target. You can type a member id.");
        Tip(amount, "Percent of health the target gains when the chosen piece dies. Only a heal link reads this.");
        Tip(inState, "The link only counts while the formation is in one of these states (States tab). Separate ids with commas. Empty counts in every state.");
        Tip(leaderState, "Id of a state of the leader's AI (not of the formation). The link fires when the AI gets there, so any condition of the AI (time, distance to a player, health) can change the formation. Only a state rule with Piece that dies empty reads this.");
        Tip(delay, "Seconds each piece waits before it dies. Only a kill rule reads this. 0 is at once.");
        Tip(delayMax, "When larger than Delay, every piece rolls its own time between the two, so they blow up one by one in no order. 0 gives every piece the same Delay.");

        grid = FormationFields.Grid();
        FormationFields.Add(grid, L.T("Rule"), FormationFields.Stack(kind, tip));
        FormationFields.Add(grid, L.T("Shielded pieces"), who);
        FormationFields.Add(grid, L.T("Told pieces"), told);
        FormationFields.Add(grid, L.T("Signal"), word);
        FormationFields.Add(grid, L.T("Holds while"), FormationFields.Stack(hold, tip));
        FormationFields.Add(grid, L.T("Waits for"), holdValue);
        FormationFields.Add(grid, L.T("Shield look"), FormationFields.Stack(effect, tip, EffectDetail));
        FormationFields.Add(grid, L.T("Piece that dies"), died);
        FormationFields.Add(grid, L.T("Delay (s)"), delay, false);
        FormationFields.Add(grid, L.T("Delay up to (s)"), delayMax, false);
        FormationFields.Add(grid, L.T("Leader AI state"), leaderState);
        FormationFields.Add(grid, L.T("Role"), role);
        FormationFields.Add(grid, L.T("Health %"), health, false);
        FormationFields.Add(grid, L.T("Target"), target);
        FormationFields.Add(grid, L.T("Heal %"), amount, false);
        FormationFields.Add(grid, L.T("Only in states"), inState);
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        ids.Dock = DockStyle.Top;
        ids.Padding = new Padding(0, LogicalToDeviceUnits(4), 0, 0);
        grid.Dock = DockStyle.Top;
        // Last added is laid out first, so the fields stay above the id hint.
        scroll.Controls.Add(ids);
        scroll.Controls.Add(grid);
        Controls.Add(scroll);

        kind.SelectedIndexChanged += (_, _) =>
        {
            // The leader's death ends the formation, so a change of state does not wait for it: it starts from a health line.
            if (!filling && FormationFields.IdOf(kind) == "state" && died.Text.Trim().Equals("leader", StringComparison.OrdinalIgnoreCase))
            {
                filling = true;
                died.Text = "";
                filling = false;
            }
            ApplyKind();
            Push();
        };
        hold.SelectedIndexChanged += (_, _) => { ApplyKind(); Push(); };
        effect.ValueChanged += Push;
        who.TextChanged += (_, _) => Push();
        told.TextChanged += (_, _) => Push();
        word.TextChanged += (_, _) => Push();
        holdValue.TextChanged += (_, _) => Push();
        died.TextChanged += (_, _) => { ApplyKind(); Push(); };
        leaderState.TextChanged += (_, _) => { ApplyKind(); Push(); };
        delay.ValueChanged += (_, _) => Push();
        delayMax.ValueChanged += (_, _) => Push();
        role.TextChanged += (_, _) => Push();
        target.TextChanged += (_, _) => Push();
        health.ValueChanged += (_, _) => Push();
        amount.ValueChanged += (_, _) => Push();
        inState.TextChanged += (_, _) => Push();
        EditorPrefs.HideUnreadFieldsChanged += ApplyKind;
        Show(null, Array.Empty<string>(), Array.Empty<string>());
    }

    public event Action? Changed;

    protected override void Dispose(bool disposing)
    {
        if (disposing) EditorPrefs.HideUnreadFieldsChanged -= ApplyKind;
        base.Dispose(disposing);
    }

    public void Show(FormationLink? next, IEnumerable<string> memberIds, IReadOnlyList<string> stateIds)
    {
        link = next;
        filling = true;
        Enabled = next != null;
        hasStates = stateIds.Count > 0;
        ids.Text = L.T("Member ids here: ") + string.Join(", ", memberIds) +
                   (hasStates ? "\n" + L.T("State ids here: ") + string.Join(", ", stateIds) : "");
        inState.Text = next?.InState == null ? "" : string.Join(", ", next.InState);
        bool shield = next?.Shield != null && next.Shield.Count > 0;
        bool signal = !shield && next != null && (next.Signal != null || next.To != null);
        FormationFields.SelectId(kind, shield ? "shield" : signal ? "signal" : next?.Do?.Kind == "heal" ? "heal" : next?.Do?.Kind == "unshield" ? "unshield" : next?.Do?.Kind == "killBehind" ? "killBehind" : next?.Do?.Kind == "state" ? "state" : "killAll");
        who.Text = shield ? string.Join(", ", next!.Shield!) : "leader";
        told.Text = next?.To == null ? "" : string.Join(", ", next.To);
        word.Text = next?.Signal ?? "";
        if (!string.IsNullOrWhiteSpace(next?.WhileRole)) { FormationFields.SelectId(hold, "whileRole"); holdValue.Text = next!.WhileRole!; }
        else if (next?.WhileAnyAlive != null && next.WhileAnyAlive.Count > 0) { FormationFields.SelectId(hold, "whileAny"); holdValue.Text = string.Join(", ", next.WhileAnyAlive); }
        else if (!string.IsNullOrWhiteSpace(next?.WhileAlive)) { FormationFields.SelectId(hold, "whileAlive"); holdValue.Text = next!.WhileAlive!; }
        else { FormationFields.SelectId(hold, "always"); holdValue.Text = ""; }
        effect.Value = next?.Effect ?? "";
        died.Text = next?.When?.Died ?? "";
        leaderState.Text = next?.When?.LeaderState ?? "";
        FormationFields.SetNumber(delay, next?.Do?.Delay ?? 0f);
        FormationFields.SetNumber(delayMax, next?.Do?.DelayMax ?? 0f);
        role.Text = next?.When?.Member ?? next?.When?.Role ?? "";
        float line = next?.When?.HealthBelow ?? 33f;
        FormationFields.SetNumber(health, line <= 1f ? line * 100f : line);
        target.Text = next?.Do?.Target ?? "";
        float heal = next?.Do?.Amount ?? 25f;
        FormationFields.SetNumber(amount, heal > 0f && heal <= 1f ? heal * 100f : heal > 0f ? heal : 25f);
        filling = false;
        ApplyKind();
    }

    private void ApplyKind()
    {
        bool on = Enabled && link != null;
        string chosen = FormationFields.IdOf(kind);
        if (chosen.Length == 0) chosen = "shield";
        bool shield = chosen == "shield";
        bool signal = chosen == "signal";
        string mode = FormationFields.IdOf(hold);
        if (mode.Length == 0) mode = "always";
        bool hide = EditorPrefs.HideUnreadFields;
        grid.SuspendLayout();
        Field(kind, true);
        Field(who, shield);
        Field(told, signal);
        Field(word, signal);
        // A shield and a signal both last while something holds.
        Field(hold, shield || signal);
        Field(holdValue, (shield || signal) && mode != "always");
        Field(effect, shield);
        Field(died, chosen == "killAll" || chosen == "killBehind" || chosen == "heal" || chosen == "state");
        bool kill = chosen == "killAll" || chosen == "killBehind";
        Field(delay, kill);
        Field(delayMax, kill);
        bool noDeath = chosen == "state" && died.Text.Trim().Length == 0;
        Field(leaderState, noDeath);
        // A change of state by health line reads Role and Health %, when no piece that dies and no AI state is named.
        bool healthLine = chosen == "unshield" || (noDeath && leaderState.Text.Trim().Length == 0);
        Field(role, healthLine);
        Field(health, healthLine);
        Field(target, chosen == "unshield" || chosen == "heal" || chosen == "state");
        Field(amount, chosen == "heal");
        Field(inState, hasStates || inState.Text.Trim().Length > 0);
        grid.ResumeLayout(true);

        // A field the choice does not read is hidden or gray (Settings > General > Editors).
        void Field(Control box, bool read)
        {
            FormationFields.SetLive(box, on && read);
            FormationFields.SetShown(box, !hide || read);
        }
    }

    private void Push()
    {
        if (filling || link == null) return;
        string chosen = FormationFields.IdOf(kind);
        if (chosen.Length == 0) chosen = "shield";
        link.Shield = null;
        link.Signal = null;
        link.To = null;
        link.WhileAlive = null;
        link.WhileRole = null;
        link.WhileAnyAlive = null;
        link.Effect = null;
        link.When = null;
        link.Do = null;
        List<string> states = Split(inState.Text);
        link.InState = states.Count == 0 ? null : states;
        if (chosen == "shield" || chosen == "signal")
        {
            string mode = FormationFields.IdOf(hold);
            if (mode.Length == 0) mode = "always";
            if (mode == "whileAlive") link.WhileAlive = holdValue.Text.Trim();
            else if (mode == "whileRole") link.WhileRole = holdValue.Text.Trim();
            else if (mode == "whileAny") link.WhileAnyAlive = Split(holdValue.Text);
            if (chosen == "signal")
            {
                link.Signal = word.Text.Trim();
                link.To = Split(told.Text);
            }
            else
            {
                link.Shield = Split(who.Text);
                if (link.Shield.Count == 0) link.Shield.Add("leader");
                link.Effect = effect.Value;
            }
            Changed?.Invoke();
            return;
        }
        link.When = new FormationWhen();
        link.Do = new FormationDo { Kind = chosen };
        if (chosen == "killAll" || chosen == "killBehind")
        {
            link.When.Died = died.Text.Trim();
            link.Do.Delay = (float)delay.Value;
            link.Do.DelayMax = (float)delayMax.Value;
        }
        else if (chosen == "state")
        {
            link.Do.Target = target.Text.Trim();
            string watched = role.Text.Trim();
            if (died.Text.Trim().Length > 0) link.When.Died = died.Text.Trim();
            else if (leaderState.Text.Trim().Length > 0) link.When.LeaderState = leaderState.Text.Trim();
            else
            {
                link.When.HealthBelow = (float)health.Value;
                if (watched.Length == 0 || watched.Equals("leader", StringComparison.OrdinalIgnoreCase)) link.When.Member = "leader";
                else link.When.Role = watched;
            }
        }
        else if (chosen == "unshield")
        {
            link.When.Role = role.Text.Trim();
            link.When.Which = "firstAlive";
            link.When.HealthBelow = (float)health.Value;
            link.Do.Target = target.Text.Trim().Length == 0 ? "next" : target.Text.Trim();
        }
        else
        {
            link.When.Died = died.Text.Trim();
            link.Do.Kind = "heal";
            link.Do.Target = target.Text.Trim().Length == 0 ? "leader" : target.Text.Trim();
            link.Do.Amount = (float)amount.Value;
        }
        Changed?.Invoke();
    }

    private string EffectDetail()
    {
        string look = effect.Value;
        if (look.Length == 0)
            return L.T("No bubble is drawn. The pieces still take no damage. tankShield is the player tank's bubble, so an enemy should pick another look.");
        return L.F("The bubble drawn on the shielded pieces is {0}.", look);
    }

    private static List<string> Split(string text) =>
        text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
}

// One point of the polygon, in leader space (x to the right, y in front).
internal sealed class PointEditor : UserControl
{
    private readonly ThemedTextBox id = new ThemedTextBox();
    private readonly NumberBox x = FormationFields.Number(0, -80, 80, 0.5m);
    private readonly NumberBox y = FormationFields.Number(6, -80, 80, 0.5m);
    private readonly TableLayoutPanel grid;
    private FormationPoint? point;
    private bool filling;

    public PointEditor(ToolTip tip)
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        tip.SetToolTip(id, L.T("Name of this point. A member or a summon place refers to it. point:formation/id uses the file id plus this name."));
        tip.SetToolTip(x, L.T("Map units to the right of the leader. Negative is to the left."));
        tip.SetToolTip(y, L.T("Map units in front of the leader. Negative is behind."));
        grid = FormationFields.Grid();
        FormationFields.Add(grid, L.T("Point id"), id);
        FormationFields.Add(grid, "x", x, false);
        FormationFields.Add(grid, "y", y, false);
        Controls.Add(grid);
        id.TextChanged += (_, _) => Push();
        x.ValueChanged += (_, _) => Push();
        y.ValueChanged += (_, _) => Push();
        Show(null);
    }

    public event Action? Changed;

    // As tall as its fields: the Points page stacks it over the polygon maker.
    public override Size GetPreferredSize(Size proposedSize)
    {
        int width = proposedSize.Width > 1 && proposedSize.Width < int.MaxValue / 2 ? proposedSize.Width : Width;
        return new Size(width, grid.GetPreferredSize(new Size(width, 0)).Height + Padding.Vertical);
    }

    public void Show(FormationPoint? next)
    {
        point = next;
        filling = true;
        Enabled = next != null;
        id.Text = next?.Id ?? "";
        FormationFields.SetNumber(x, next?.X ?? 0f);
        FormationFields.SetNumber(y, next?.Y ?? 0f);
        filling = false;
    }

    private void Push()
    {
        if (filling || point == null) return;
        string next = id.Text.Trim();
        if (next.Length > 0) point.Id = next;
        point.X = (float)x.Value;
        point.Y = (float)y.Value;
        Changed?.Invoke();
    }
}

// One state of the formation (FormationStateDef): how long it lasts, what follows it, and how far the ring and the pieces turn
// while it lasts. The id is applied when its box is left (or with Enter), so typing it does not rewrite the references on every key.
internal sealed class StateEditor : UserControl
{
    private readonly ThemedTextBox id = new ThemedTextBox();
    private readonly NumberBox duration = FormationFields.Number(10, 0, 600, 0.5m);
    private readonly ThemedComboBox then = new ThemedComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private readonly NumberBox turn = FormationFields.Number(0, -3600, 3600, 5);
    private readonly NumberBox spin = FormationFields.Number(0, -3600, 3600, 5);
    private readonly ThemedTextBox push = new ThemedTextBox();
    private readonly ThemedCheckBox ease = new ThemedCheckBox { AutoSize = true };
    private FormationStateDef? state;
    // The ids of the other states: a new id may not be one of them.
    private readonly List<string> taken = new List<string>();
    private bool filling;

    public StateEditor(ToolTip tip)
    {
        Dock = DockStyle.Fill;
        AutoScroll = true;
        Padding = new Padding(LogicalToDeviceUnits(8), LogicalToDeviceUnits(4), LogicalToDeviceUnits(4), 0);

        void Tip(Control box, string text) => tip.SetToolTip(box, L.T(text));
        Tip(id, "Name of this state. Links and the other states refer to it. It is applied when you leave the box or press Enter.");
        Tip(duration, "Seconds the state lasts before the formation goes on. 0 has no end of its own: it stays until a link with the rule Change the state sends the formation elsewhere.");
        Tip(then, "The state that follows when the duration is over. The next in the list goes back to the first after the last.");
        Tip(turn, "Degrees every ring piece advances around the leader during the state (clockwise when positive). The advance is kept when the state ends. 420 is one lap and 60 degrees more.");
        Tip(spin, "Degrees every glued piece turns on itself during the state. 360 is a full turn and leaves it facing as before.");
        Tip(push, "Map units the ring pieces move away from the leader during the state (negative: closer), kept when it ends. One number moves every ring piece; role:units moves only that role, several separated by commas, such as first:1.7, second:2.9.");
        Tip(ease, "On: the turn and the move start and stop gently. Off: they go at a constant rate.");
        ease.Text = L.T("Start and stop gently");

        TableLayoutPanel grid = FormationFields.Grid();
        FormationFields.Add(grid, L.T("State id"), id);
        FormationFields.Add(grid, L.T("Duration (s)"), duration, false);
        FormationFields.Add(grid, L.T("Then"), then);
        FormationFields.Add(grid, L.T("Turn (degrees)"), turn, false);
        FormationFields.Add(grid, L.T("Spin (degrees)"), spin, false);
        FormationFields.Add(grid, L.T("Move ring out"), push);
        FormationFields.Add(grid, L.T("Easing"), ease, false);
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        grid.Dock = DockStyle.Top;
        scroll.Controls.Add(grid);
        Controls.Add(scroll);

        id.Leave += (_, _) => Commit();
        id.KeyDown += (_, e) =>
        {
            if (e.KeyData != Keys.Enter) return;
            Commit();
            e.Handled = true;
            e.SuppressKeyPress = true;
        };
        duration.ValueChanged += (_, _) => Push();
        then.SelectedIndexChanged += (_, _) => Push();
        turn.ValueChanged += (_, _) => Push();
        spin.ValueChanged += (_, _) => Push();
        push.TextChanged += (_, _) => Push();
        ease.CheckedChanged += (_, _) => Push();
        Show(null, Array.Empty<string>());
    }

    public event Action? Changed;
    // The id of the state changed: (the old one, the new one).
    public event Action<string, string>? Renamed;

    public void Show(FormationStateDef? next, IReadOnlyList<string> allIds)
    {
        state = next;
        filling = true;
        Enabled = next != null;
        taken.Clear();
        taken.AddRange(allIds.Where(s => next == null || !s.Equals(next.Id, StringComparison.OrdinalIgnoreCase)));
        id.Text = next?.Id ?? "";
        FormationFields.SetNumber(duration, next?.Duration ?? 0f);
        then.Items.Clear();
        then.Items.Add(L.T("(the next in the list)"));
        foreach (string other in allIds) then.Items.Add(other);
        string wanted = next?.Next ?? "";
        int at = 0;
        for (int i = 1; i < then.Items.Count; i++)
            if (wanted.Equals((string)then.Items[i]!, StringComparison.OrdinalIgnoreCase)) at = i;
        then.SelectedIndex = at;
        FormationFields.SetNumber(turn, next?.Turn ?? 0f);
        FormationFields.SetNumber(spin, next?.Spin ?? 0f);
        push.Text = PushText(next?.Push);
        ease.Checked = next?.Ease ?? false;
        filling = false;
    }

    // Puts the typed id on the state (an empty one, or one another state has, is put back).
    public void Commit()
    {
        if (filling || state == null) return;
        string typed = id.Text.Trim();
        if (typed == state.Id) return;
        if (typed.Length == 0 || taken.Contains(typed, StringComparer.OrdinalIgnoreCase))
        {
            filling = true;
            id.Text = state.Id;
            filling = false;
            return;
        }
        string old = state.Id;
        state.Id = typed;
        Renamed?.Invoke(old, typed);
    }

    private void Push()
    {
        if (filling || state == null) return;
        state.Duration = (float)duration.Value;
        state.Next = then.SelectedIndex > 0 ? (string)then.SelectedItem! : null;
        state.Turn = (float)turn.Value;
        state.Spin = (float)spin.Value;
        state.Push = ReadPush(push.Text);
        state.Ease = ease.Checked;
        Changed?.Invoke();
    }

    // "1.7" (every ring piece) or "first:1.7, second:2.9". The decimal mark may be a dot or a comma.
    public static string PushText(Dictionary<string, float>? values)
    {
        if (values == null || values.Count == 0) return "";
        string Number(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        if (values.Count == 1 && values.TryGetValue("*", out float all)) return Number(all);
        return string.Join(", ", values.Select(p => p.Key + ":" + Number(p.Value)));
    }

    private static Dictionary<string, float>? ReadPush(string text)
    {
        var values = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        float Value(string s) => float.TryParse(s.Replace(',', '.'), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : 0f;
        Match alone = Regex.Match(text, @"^\s*(-?\d+(?:[.,]\d+)?)\s*$");
        if (alone.Success) values["*"] = Value(alone.Groups[1].Value);
        else
            foreach (Match pair in Regex.Matches(text, @"([^:;,\s]+)\s*:\s*(-?\d+(?:[.,]\d+)?)"))
                values[pair.Groups[1].Value] = Value(pair.Groups[2].Value);
        return values.Count == 0 ? null : values;
    }
}
