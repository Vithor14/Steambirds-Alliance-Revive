using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.UI;

// The server's chat commands, on the Console page: a filter, the list (click a command to put it in the box) and, beside it,
// what the command does and each of its arguments. A click on a choice of an argument (on, off, effects...) writes that word
// in the box after the command.
internal sealed class CommandBrowser : Panel
{
    private readonly List<ServerCommandList.Entry> entries = ServerCommandList.All();
    private readonly ThemedTextBox filterBox;
    private readonly ThemedListView commandList;
    private readonly Label usageLabel;
    private readonly Label groupLabel;
    private readonly Label descriptionLabel;
    private readonly ThemedListView argumentList;
    private readonly Card argumentCard;
    private readonly Label emptyArguments;
    private readonly Action<string> putCommand;
    private readonly Action<string> putChoice;

    public CommandBrowser(Action<string> putCommand, Action<string> putChoice)
    {
        this.putCommand = putCommand;
        this.putChoice = putChoice;
        Dock = DockStyle.Fill;
        Padding = new Padding(0, 6, 0, 0);

        filterBox = new ThemedTextBox { Dock = DockStyle.Top, PlaceholderText = L.T("Filter the commands...") };
        filterBox.TextChanged += (_, _) => FillCommands();

        commandList = Ui.Grid((L.T("Command"), 210), (L.T("What it does"), 180));
        commandList.SelectedIndexChanged += (_, _) => ShowSelected();
        commandList.Click += (_, _) => PickCommand();
        commandList.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = true;
            PickCommand();
        };

        usageLabel = Ui.Bold("");
        usageLabel.Dock = DockStyle.Top;
        usageLabel.Padding = new Padding(4, 4, 4, 0);
        groupLabel = Ui.Note("");
        groupLabel.Dock = DockStyle.Top;
        groupLabel.Padding = new Padding(4, 0, 4, 0);
        descriptionLabel = Ui.Wrapping("", 420, gray: true);
        descriptionLabel.Dock = DockStyle.Top;
        descriptionLabel.Padding = new Padding(4, 2, 4, 4);

        argumentList = Ui.Grid((L.T("Argument"), 100), (L.T("Need"), 72), (L.T("What it is"), 180));
        argumentList.Click += (_, _) => PickChoice();
        argumentList.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = true;
            PickChoice();
        };

        emptyArguments = Ui.Note(L.T("This command has no arguments."));
        emptyArguments.Dock = DockStyle.Fill;
        emptyArguments.TextAlign = ContentAlignment.MiddleLeft;
        emptyArguments.Padding = new Padding(8, 0, 8, 0);
        emptyArguments.Visible = false;

        argumentCard = Ui.Framed(argumentList);
        var details = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6, 0, 0, 0) };
        var argumentHost = new Panel { Dock = DockStyle.Fill };
        argumentHost.Controls.Add(argumentCard);
        argumentHost.Controls.Add(emptyArguments);
        details.Controls.Add(argumentHost);
        details.Controls.Add(descriptionLabel);
        details.Controls.Add(groupLabel);
        details.Controls.Add(usageLabel);

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterWidth = LogicalToDeviceUnits(5),
            // A new SplitContainer is 150 x 100 px: on a scaled screen the minimum sizes below do not fit in it and throw.
            Size = new Size(LogicalToDeviceUnits(1000), LogicalToDeviceUnits(400)),
            Panel1MinSize = LogicalToDeviceUnits(220),
            Panel2MinSize = LogicalToDeviceUnits(220)
        };
        split.Panel1.Controls.Add(Ui.Framed(commandList));
        split.Panel2.Controls.Add(details);
        LayoutMemory.Bind(split, "server.commands", 460);

        var heading = Ui.Bold(L.T("Server commands"));
        heading.Dock = DockStyle.Top;
        heading.Padding = new Padding(0, 0, 0, 4);

        Controls.Add(split);
        Controls.Add(filterBox);
        Controls.Add(heading);
        FillCommands();
        ShowSelected();
    }

    public void FocusFilter() => filterBox.Focus();

    private void FillCommands()
    {
        string filter = filterBox.Text.Trim();
        ServerCommandList.Entry? keep = SelectedCommand;
        commandList.BeginUpdate();
        commandList.Items.Clear();
        ListViewItem? restore = null;
        foreach (ServerCommandList.Entry entry in entries)
        {
            if (filter.Length > 0 && !Matches(entry, filter)) continue;
            var item = new ListViewItem(entry.Usage) { Tag = entry };
            item.SubItems.Add(entry.Description);
            commandList.Items.Add(item);
            if (keep != null && ReferenceEquals(keep, entry)) restore = item;
        }
        commandList.EndUpdate();
        if (restore != null) restore.Selected = true;
        else if (commandList.Items.Count > 0 && commandList.SelectedItems.Count == 0)
            commandList.Items[0].Selected = true;
        ShowSelected();
    }

    private static bool Matches(ServerCommandList.Entry entry, string filter)
    {
        if (entry.Usage.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (entry.Description.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (entry.Group.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        foreach (ServerCommandList.Arg arg in entry.Arguments)
        {
            if (arg.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (arg.Description.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            foreach (string choice in arg.Choices)
                if (choice.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        return false;
    }

    private ServerCommandList.Entry? SelectedCommand =>
        commandList.SelectedItems.Count > 0 ? commandList.SelectedItems[0].Tag as ServerCommandList.Entry : null;

    private void ShowSelected()
    {
        ServerCommandList.Entry? entry = SelectedCommand;
        if (entry == null)
        {
            usageLabel.Text = L.T("Pick a command");
            groupLabel.Text = "";
            descriptionLabel.Text = L.T("Click a command to put it in the box. The arguments of that command are listed here.");
            argumentList.Items.Clear();
            argumentCard.Visible = false;
            emptyArguments.Visible = true;
            emptyArguments.Text = L.T("Click a command to put it in the box. The arguments of that command are listed here.");
            return;
        }

        usageLabel.Text = entry.Usage;
        groupLabel.Text = entry.Group;
        descriptionLabel.Text = entry.Description;
        argumentList.BeginUpdate();
        argumentList.Items.Clear();
        foreach (ServerCommandList.Arg arg in entry.Arguments)
        {
            string need = arg.Optional ? L.T("optional") : L.T("required");
            string label = arg.Optional ? "[" + arg.Name.Trim('[', ']') + "]" : arg.Name;
            var item = new ListViewItem(label);
            item.SubItems.Add(need);
            item.SubItems.Add(arg.Description);
            argumentList.Items.Add(item);
            // Each word the argument accepts is its own row: a click writes it in the box.
            foreach (string choice in arg.Choices)
            {
                var choiceItem = new ListViewItem("    " + choice) { Tag = choice };
                choiceItem.SubItems.Add(need);
                choiceItem.SubItems.Add(L.F("Choice of {0}: click to write it in the box.", label));
                argumentList.Items.Add(choiceItem);
            }
        }
        argumentList.EndUpdate();
        bool any = entry.Arguments.Length > 0;
        argumentCard.Visible = any;
        emptyArguments.Visible = !any;
        emptyArguments.Text = L.T("This command has no arguments.");
        // The wrapping label needs the width of the details panel.
        if (descriptionLabel.Parent != null)
            descriptionLabel.MaximumSize = new Size(Math.Max(100, descriptionLabel.Parent.ClientSize.Width - 12), 0);
    }

    private void PickCommand()
    {
        ServerCommandList.Entry? entry = SelectedCommand;
        if (entry == null) return;
        putCommand(entry.Command);
    }

    private void PickChoice()
    {
        if (argumentList.SelectedItems.Count == 0) return;
        if (argumentList.SelectedItems[0].Tag is string choice && choice.Length > 0) putChoice(choice);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (descriptionLabel.Parent != null)
            descriptionLabel.MaximumSize = new Size(Math.Max(100, descriptionLabel.Parent.ClientSize.Width - 12), 0);
    }
}
