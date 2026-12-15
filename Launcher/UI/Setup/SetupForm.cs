using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.UI;

// The setup window: download the game, set up its files, play. It opens before the main window when the game is missing or
// its files were never set up (IsNeeded), and from the Client tab ("Download the game with Steam"). One window and one step
// at a time, with one main button. The steps are in SetupForm.Download.cs and SetupForm.Prepare.cs, the drawn controls in
// SetupControls.cs. Closing the window at any point only leaves the setup for later.
internal sealed partial class SetupForm : Form
{
    private enum Step { Download, Prepare, Ready }

    private readonly LauncherContext context;

    // True before the main window: the last button opens the launcher and the window can be left "for later".
    private readonly bool firstRun;

    private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 1000 };
    private readonly ToolTip tip = Ui.StyledTip(new ToolTip());
    private Step step;

    private SetupStepper stepper = null!;
    private Panel content = null!;
    private TableLayoutPanel body = null!;
    private FlowLayoutPanel footerLeft = null!;
    private FlowLayoutPanel footerRight = null!;
    private ThemedComboBox languageBox = null!;

    // startAtDownload: the player asked for the download, even if a copy of the game is already set.
    public SetupForm(LauncherContext context, bool firstRun, bool startAtDownload = false)
    {
        this.context = context;
        this.firstRun = firstRun;
        step = startAtDownload || !GameInstall.HasGame(context.GameFolder) ? Step.Download
            : GameFilesTool.IsSetUp(context.GameFolder) ? Step.Ready
            : Step.Prepare;

        SuspendLayout();
        // Sizes are written for 96 DPI and converted by hand (Px): the window is built again when the language changes.
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = firstRun ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
        ShowInTaskbar = firstRun;
        MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        Rectangle screen = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
        ClientSize = new Size(Px(720), Math.Min(Px(640), screen.Height - Px(48)));
        try
        {
            Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? Application.ExecutablePath);
        }
        catch
        {
            // Default icon.
        }
        Build();
        ResumeLayout(true);
        Theme.AttachWindow(this);

        timer.Tick += (_, _) => Tick();
        timer.Start();
        Shown += (_, _) => Tick();
        FormClosing += OnSetupClosing;
    }

    // The game is missing, or it is there and its files were never set up (and the tool that does it is in the package).
    public static bool IsNeeded(string gameFolder) =>
        !GameInstall.HasGame(gameFolder) || (GameFilesTool.Exists && !GameFilesTool.IsSetUp(gameFolder));

    private int Px(int pixels96) => Dpi.Px(this, pixels96);

    // ------------------------------------------------------------------ the frame

    private void Build()
    {
        foreach (Control old in Controls.Cast<Control>().ToList()) old.Dispose();
        Text = LauncherInfo.Title;

        // Already as wide as the window, so the language box keeps its place at the right.
        var header = new SetupHeader("Steambirds Alliance Revive", L.T("First-time setup")) { Dock = DockStyle.Fill, Margin = Padding.Empty, Size = new Size(ClientSize.Width, Px(76)) };

        // The first thing a player may want to change: the language of these screens.
        languageBox = new ThemedComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Px(170), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        List<L.LanguageInfo> languages = L.Available();
        foreach (L.LanguageInfo info in languages) languageBox.Items.Add(info);
        languageBox.SelectedIndex = Math.Max(0, languages.FindIndex(l => string.Equals(l.Code, L.Code, StringComparison.OrdinalIgnoreCase)));
        languageBox.SelectedIndexChanged += (_, _) => OnLanguagePicked();
        languageBox.Location = new Point(ClientSize.Width - languageBox.Width - Px(20), Px(24));
        languageBox.Visible = languages.Count > 1;
        header.Controls.Add(languageBox);

        stepper = new SetupStepper(L.T("Download the game"), L.T("Set up"), L.T("Play the game")) { Dock = DockStyle.Fill, Margin = Padding.Empty };

        content = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty, Padding = new Padding(Px(28), Px(4), Px(28), Px(8)) };
        body = Column();
        body.Dock = DockStyle.Top;
        content.Controls.Add(body);

        footerLeft = Ui.Flow();
        footerLeft.Anchor = AnchorStyles.Left;
        footerRight = Ui.Flow();
        footerRight.Anchor = AnchorStyles.Right;
        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty, Padding = new Padding(Px(24), 0, Px(24), 0) };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        footer.Controls.Add(footerLeft, 0, 0);
        footer.Controls.Add(footerRight, 1, 0);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = Padding.Empty };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(76)));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(58)));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(56)));
        root.Controls.Add(header, 0, 0);
        root.Controls.Add(stepper, 0, 1);
        root.Controls.Add(content, 0, 2);
        root.Controls.Add(footer, 0, 3);
        Controls.Add(root);

        ShowStep(step);
    }

    private void ShowStep(Step next)
    {
        step = next;
        SuspendLayout();
        foreach (Panel panel in new Panel[] { body, footerLeft, footerRight })
        {
            foreach (Control old in panel.Controls.Cast<Control>().ToList()) old.Dispose();
        }
        body.RowStyles.Clear();
        body.RowCount = 0;
        AcceptButton = null;
        content.AutoScrollPosition = Point.Empty;
        stepper.Current = (int)next;

        switch (next)
        {
            case Step.Download:
                BuildDownload();
                break;
            case Step.Prepare:
                BuildPrepare();
                break;
            default:
                BuildReady();
                break;
        }
        ResumeLayout(true);
        Tick();
    }

    private void Tick()
    {
        if (IsDisposed) return;
        if (step == Step.Download) TickDownload();
        else if (step == Step.Prepare) TickPrepare();
    }

    private void OnLanguagePicked()
    {
        if (languageBox.SelectedItem is not L.LanguageInfo chosen || chosen.Code == L.Code) return;
        context.Settings.Language = chosen.Code;
        context.SaveSettings();
        // After the combo box finished its event: building again disposes it.
        BeginInvoke(new Action(() =>
        {
            L.Load(context.Settings.Language, out string? error);
            if (error != null) Ui.ShowError(this, error);
            SuspendLayout();
            Build();
            ResumeLayout(true);
        }));
    }

    // ------------------------------------------------------------------ step 3

    private void BuildReady()
    {
        Add(new SuccessMark { Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, Px(48), 0, Px(18)) });
        Label title = Title(L.T("You're ready to play"));
        title.TextAlign = ContentAlignment.TopCenter;
        Add(title);
        Label text = Paragraph(L.T("The game and its files are set up. In the launcher, click PLAY at the top to join a server or to host your own."));
        text.TextAlign = ContentAlignment.TopCenter;
        Add(text);

        ThemedButton done = Ui.Primary(firstRun ? L.T("Open the launcher") : L.T("Done"), (_, _) =>
        {
            DialogResult = DialogResult.OK;
            Close();
        });
        done.TextPoints = 11f;
        done.Padding = new Padding(Px(16), Px(4), Px(16), Px(4));
        footerRight.Controls.Add(done);
        AcceptButton = done;
    }

    // ------------------------------------------------------------------ building blocks

    private TableLayoutPanel Column()
    {
        var table = new TableLayoutPanel
        {
            ColumnCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Margin = Padding.Empty
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        return table;
    }

    private void Add(Control control) => Ui.AddRow(body, control);

    private Label Title(string text)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = true,
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Font = Theme.Heading(16f),
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, Px(4))
        };
        return label;
    }

    // Text that wraps in the width of its column.
    private Label Paragraph(string text, TextRole role = TextRole.Muted, int below = 12)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = true,
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, Px(below))
        };
        Ui.SetRole(label, role);
        return label;
    }

    // A numbered instruction: the number, a short bold line, one sentence and, under them, what belongs to it.
    private Control Instruction(int number, string heading, string text, params Control[] extras)
    {
        TableLayoutPanel column = Column();
        var title = new Label
        {
            Text = heading,
            AutoSize = true,
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Font = Theme.Heading(10.5f),
            UseMnemonic = false,
            Margin = new Padding(0, Px(3), 0, Px(2))
        };
        Ui.AddRow(column, title);
        Ui.AddRow(column, Paragraph(text, below: extras.Length > 0 ? 6 : 0));
        foreach (Control extra in extras) Ui.AddRow(column, extra);

        var row = new TableLayoutPanel
        {
            ColumnCount = 2,
            RowCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Margin = new Padding(0, 0, 0, Px(12))
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        row.Controls.Add(new NumberBadge(number), 0, 0);
        row.Controls.Add(column, 1, 0);
        return row;
    }

    private ThemedButton FooterLink(FlowLayoutPanel side, string text, Action click, string? hint = null)
    {
        ThemedButton button = Ui.Quiet(text, (_, _) => click());
        // Centered on the height of the main button next to it.
        button.Anchor = AnchorStyles.Left;
        if (hint != null) tip.SetToolTip(button, hint);
        side.Controls.Add(button);
        return button;
    }

    // "Set up later" (before the main window) or "Close" (opened from the Client tab).
    private void AddLaterLink()
    {
        FooterLink(footerRight, firstRun ? L.T("Set up later") : L.T("Close"), Close,
            firstRun ? L.T("The server and the map editor don't work until this is done. This window comes back the next time you open the launcher.") : null);
    }

    private void OnSetupClosing(object? sender, FormClosingEventArgs e)
    {
        if (running != null)
        {
            if (!Ui.Confirm(this, L.T("Stop setting up the game files? You can do it again later.")))
            {
                e.Cancel = true;
                return;
            }
            StopPrepare();
        }
        timer.Stop();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            tip.Dispose();
            running?.Dispose();
        }
        base.Dispose(disposing);
    }
}
