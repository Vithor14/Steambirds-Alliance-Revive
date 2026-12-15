using System.Diagnostics;
using System.Text;
using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.UI;

// Step 2: SteambirdsGameFiles.exe takes the files from the game. It opens the game once, so the step says what will happen
// before the player starts it. The tool's own output is under "Show details".
internal sealed partial class SetupForm
{
    private GameFilesRun? running;
    private readonly Stopwatch elapsed = new Stopwatch();
    private readonly StringBuilder log = new StringBuilder();
    private double progress;
    private string lastLine = "";
    // Why the last try failed: made when shown, so it follows the language picked afterwards.
    private Func<string>? failure;
    private bool showDetails;

    private SetupProgressBar prepareBar = null!;
    private Label prepareStatus = null!;
    private RichTextBox details = null!;
    private Card detailsCard = null!;
    private ThemedButton startButton = null!;
    private ThemedButton detailsButton = null!;

    private void BuildPrepare()
    {
        Add(Title(L.T("Set up the game files")));
        Add(Paragraph(L.T("The launcher takes what the server and the map editor need from your copy of the game, and adds BepInEx with the community fixes.")));

        Add(Instruction(1, L.T("The game opens by itself, once"), L.T("Keep Steam open. A game that is already open is closed first.")));
        Add(Instruction(2, L.T("Leave it running"), L.T("Don't close it. It runs very slowly meanwhile, which is normal: its chat shows how far it is. If it asks something (language, terms), answer it. Your accounts are not touched.")));
        Add(Instruction(3, L.T("It closes by itself"), L.T("That takes a few minutes. Then you are ready to play.")));

        prepareBar = new SetupProgressBar { Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, 0, Px(6)) };
        prepareStatus = Paragraph("", below: 6);
        Add(prepareBar);
        Add(prepareStatus);

        details = new RichTextBox
        {
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.P.Input,
            ForeColor = Theme.P.Text,
            DetectUrls = false,
            Font = new Font(FontFamily.GenericMonospace, 8.5f),
            Text = log.ToString()
        };
        detailsCard = Ui.Framed(details);
        detailsCard.Dock = DockStyle.None;
        detailsCard.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        detailsCard.Height = Px(150);
        detailsCard.Visible = showDetails;
        Add(detailsCard);

        detailsButton = FooterLink(footerLeft, "", ToggleDetails);
        if (running == null) FooterLink(footerLeft, L.T("Download the game again"), () => ShowStep(Step.Download));

        if (running == null)
        {
            AddLaterLink();
            startButton = Ui.Primary(failure != null ? L.T("Try again") : L.T("Set up now"), (_, _) => StartPrepare());
        }
        else
        {
            startButton = Ui.Button(L.T("Cancel"), (_, _) =>
            {
                if (!Ui.Confirm(this, L.T("Stop setting up the game files? You can do it again later."))) return;
                StopPrepare();
                ShowStep(Step.Prepare);
            });
        }
        startButton.TextPoints = 10f;
        footerRight.Controls.Add(startButton);
        if (running == null) AcceptButton = startButton;
    }

    private void TickPrepare()
    {
        string detailsText = showDetails ? L.T("Hide details") : L.T("Show details");
        if (detailsButton.Text != detailsText) detailsButton.Text = detailsText;
        detailsButton.Visible = running != null || log.Length > 0;
        detailsCard.Visible = showDetails && (running != null || log.Length > 0);
        prepareBar.Visible = running != null;
        prepareBar.Value = progress;

        if (running != null)
        {
            TimeSpan time = elapsed.Elapsed;
            Ui.SetStatus(prepareStatus, L.F("{0}  ({1}:{2:00})", PrepareStage(progress), (int)time.TotalMinutes, time.Seconds), TextRole.Normal);
        }
        else if (failure != null)
        {
            Ui.SetStatus(prepareStatus, failure(), TextRole.Bad);
        }
        else if (!GameFilesTool.Exists)
        {
            Ui.SetStatus(prepareStatus, L.F("SteambirdsGameFiles.exe was not found next to the launcher ({0}). Extract the whole zip of the release again.", GameFilesTool.ExePath), TextRole.Bad);
            startButton.Enabled = false;
        }
        else
        {
            Ui.SetStatus(prepareStatus, "", TextRole.Muted);
        }
    }

    // What the tool is doing, from how far it says it is.
    private static string PrepareStage(double fraction) =>
        fraction < 0.15 ? L.T("Reading your copy of the game...")
        : fraction < 0.25 ? L.T("Installing BepInEx and the community fixes...")
        : fraction < 0.3 ? L.T("Starting the server...")
        : fraction < 0.9 ? L.T("The game is reading its files. It closes by itself.")
        : L.T("Copying the files...");

    private void StartPrepare()
    {
        if (!GameProcess.IsSteamRunning())
        {
            failure = () => L.T("Steam is closed. Open Steam, sign in, then try again.");
            Tick();
            try
            {
                GameProcess.OpenSteam();
            }
            catch (Exception e)
            {
                Ui.ShowError(this, L.F("Could not open Steam: {0}", e.Message));
            }
            ShowStep(Step.Prepare);
            return;
        }

        var run = new GameFilesRun();
        run.Output += line => OnUi(run, () => OnPrepareLine(line));
        run.Exited += code => OnUi(run, () => OnPrepareExited(code));
        log.Clear();
        progress = 0;
        lastLine = "";
        failure = null;
        try
        {
            run.Start(context.GameFolder);
        }
        catch (Exception e)
        {
            run.Dispose();
            string message = e.Message;
            failure = () => L.F("Could not start SteambirdsGameFiles.exe: {0}", message);
            ShowStep(Step.Prepare);
            return;
        }
        running = run;
        elapsed.Restart();
        languageBox.Enabled = false;
        context.ClientNotice(L.T("SteambirdsGameFiles.exe started"));
        ShowStep(Step.Prepare);
    }

    // Brings an event of the tool to the window, and drops it when that run is over or the window is gone.
    private void OnUi(GameFilesRun run, Action action)
    {
        if (IsDisposed || !IsHandleCreated) return;
        try
        {
            BeginInvoke(new Action(() =>
            {
                if (!IsDisposed && running == run) action();
            }));
        }
        catch (InvalidOperationException)
        {
            // The window is closing.
        }
    }

    private void OnPrepareLine(string line)
    {
        if (GameFilesRun.TryReadProgress(line, out double fraction))
        {
            progress = fraction;
            prepareBar.Value = fraction;
            return;
        }
        if (line.Trim().Length > 0) lastLine = line.Trim();
        log.Append(line).Append('\n');
        details.AppendText(line + "\n");
        details.SelectionStart = details.TextLength;
        details.ScrollToCaret();
    }

    private void OnPrepareExited(int code)
    {
        running?.Dispose();
        running = null;
        languageBox.Enabled = true;
        if (code == 0)
        {
            context.ClientNotice(L.T("SteambirdsGameFiles.exe finished: the game data is ready"));
            context.ReloadGameData();
            ShowStep(Step.Ready);
        }
        else
        {
            // With --prepare the last line is the reason.
            string reason = lastLine;
            failure = () => L.F("The setup did not finish: {0}", reason.Length > 0 ? reason : L.F("error code {0}", code));
            context.ClientNotice(failure());
            ShowStep(Step.Prepare);
        }
        Activate();
    }

    private void StopPrepare()
    {
        if (running == null) return;
        running.Cancel();
        running.Dispose();
        running = null;
        progress = 0;
        languageBox.Enabled = true;
        context.ClientNotice(L.T("SteambirdsGameFiles.exe was stopped"));
    }

    private void ToggleDetails()
    {
        showDetails = !showDetails;
        Tick();
        if (showDetails) content.ScrollControlIntoView(detailsCard);
    }
}
