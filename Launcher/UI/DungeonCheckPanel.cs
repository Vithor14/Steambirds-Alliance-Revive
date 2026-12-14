using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.UI;

// "Check" page of the Room editor tab (DungeonCheck): runs the check of a procedural dungeon on another thread and shows the report.
internal sealed class DungeonCheckPanel : UserControl
{
    private string folder = "";
    private readonly NumberBox seedsBox;
    private readonly Label status;
    private readonly ThemedTextBox output;
    private readonly ThemedButton run;
    private readonly ThemedButton runFirst;
    private readonly Control report;
    private readonly Control empty;
    private bool running;

    public DungeonCheckPanel()
    {
        seedsBox = new NumberBox { Minimum = 10, Maximum = 5000, Value = 300, Width = 90, TextAlign = HorizontalAlignment.Right };
        run = Ui.Primary(L.T("Check"), (_, _) => Start());
        status = Ui.Note("");
        var top = Ui.WrapFlow(Ui.Text(L.T("Seeds to try:")), seedsBox, run, status,
            Ui.Help(L.T("Reads the folder as the server does, makes a layout from each seed (1, 2, 3...), assembles its map and runs the checks of the map editor on it. A room that stays out of every layout is listed: its doors probably fit nothing. A few seeds that make no layout are normal (the server tries another); many are a sign that the rooms do not fit together."),
                L.T("Check dungeon")));
        top.Dock = DockStyle.Top;
        top.Padding = new Padding(4);

        output = new ThemedTextBox
        {
            Multiline = true,
            ReadOnly = true,
            WordWrap = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            Font = new Font("Consolas", 10f)
        };
        // before the first check the page says what it does, instead of an empty box
        runFirst = Ui.Button(L.T("Check"), (_, _) => Start());
        empty = new EmptyState("\uE73E", L.T("Check the whole dungeon"),
            L.T("Runs the server's own check on every room, then makes a layout from each seed and checks its map. Problems, and rooms that never appear in a layout, are listed here."),
            runFirst) { Dock = DockStyle.Fill };
        report = Ui.Framed(output);
        report.Visible = false;
        Controls.Add(report);
        Controls.Add(empty);
        Controls.Add(top);
        run.Enabled = runFirst.Enabled = false;
    }

    private void ShowReport(bool show)
    {
        report.Visible = show;
        empty.Visible = !show;
    }

    // The dungeon to check; the report of the last one is cleared. The check starts when the host asks (Check) or when the page is opened with `runNow`.
    public void SetDungeon(string folderName, bool runNow)
    {
        folder = folderName;
        output.Text = "";
        ShowReport(false);
        run.Enabled = runFirst.Enabled = folder.Length > 0 && !running;
        Ui.SetStatus(status, folder.Length > 0 ? L.T("Not checked yet.") : "", TextRole.Muted);
        if (runNow && folder.Length > 0) Start();
    }

    private async void Start()
    {
        if (running || folder.Length == 0) return;
        running = true;
        run.Enabled = runFirst.Enabled = false;
        ShowReport(true);
        string checking = folder;
        int seeds = (int)seedsBox.Value;
        output.Text = "";
        Ui.SetStatus(status, L.T("Checking..."), TextRole.Muted);
        DungeonCheckReport report;
        try
        {
            report = await Task.Run(() => DungeonCheck.Run(checking, seeds, n =>
            {
                if (n % 20 == 0 && IsHandleCreated && !IsDisposed) BeginInvoke(() => Ui.SetStatus(status, L.F("Checking... seed {0} of {1}", n, seeds), TextRole.Muted));
            }));
        }
        catch (Exception e)
        {
            if (IsDisposed) return;
            Ui.SetStatus(status, e.Message, TextRole.Bad);
            output.Text = e.ToString();
            running = false;
            run.Enabled = runFirst.Enabled = folder.Length > 0;
            return;
        }
        if (IsDisposed) return;
        running = false;
        run.Enabled = runFirst.Enabled = folder.Length > 0;
        if (!string.Equals(checking, folder, StringComparison.OrdinalIgnoreCase)) return;     // another dungeon was picked meanwhile
        output.Text = report.Text().Replace("\r\n", "\n").Replace("\n", "\r\n");
        Ui.SetStatus(status, report.Clean ? L.T("No problem found.") : L.F("{0} problem(s) found.", Math.Max(1, report.Problems.Count)), report.Clean ? TextRole.Good : TextRole.Bad);
    }
}
