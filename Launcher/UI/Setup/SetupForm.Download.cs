using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.UI;

// Step 1: the player opens the Steam console from here, pastes the download command and waits. The window follows the
// download (DepotDownloadWatcher) and moves on by itself.
internal sealed partial class SetupForm
{
    // About what the depot takes on disk.
    private const string DownloadSize = "770 MB";
    private const string SteamDownloadPage = "https://store.steampowered.com/about/";

    // Kept when the step is built again (another language), so a download in progress is not lost.
    private DepotDownloadWatcher? watcher;
    private bool consoleOpened;
    private bool downloadTaken;

    private Label steamState = null!;
    private Label downloadStatus = null!;
    private SetupProgressBar downloadBar = null!;
    private ThemedButton consoleButton = null!;
    private ThemedButton existingButton = null!;

    private void BuildDownload()
    {
        watcher ??= new DepotDownloadWatcher();

        Add(Title(L.T("Download the game")));
        Add(Paragraph(L.F("The revival needs an older version of the game (about {0}), which Steam downloads through its console. Your Steam account needs Steambirds Alliance in its library (it was free to play).", DownloadSize)));

        // ------------------------------------------------------------ 1. the console
        consoleButton = Ui.Primary("", (_, _) => OpenSteamConsole());
        consoleButton.TextPoints = 10f;
        steamState = Ui.Text("");
        steamState.Margin = new Padding(Px(10), Px(9), 0, 0);
        FlowLayoutPanel consoleRow = Ui.Flow(consoleButton, steamState);
        Add(Instruction(1, L.T("Open the Steam console"), L.T("The button copies the download command for you."), consoleRow));

        // ------------------------------------------------------------ 2. paste
        var command = new CommandBox(LauncherInfo.DepotCommand, L.T("Copy"), () => CopyCommand())
        {
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Margin = new Padding(0, 0, 0, Px(6))
        };
        var keys = new KeyHint(("Ctrl", true), ("+", false), ("V", true), (L.T("then"), false), ("Enter", true))
        {
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Margin = Padding.Empty
        };
        Add(Instruction(2, L.T("Paste the command and press Enter"), L.T("Click the text box at the bottom of the Steam console."), command, keys));

        // ------------------------------------------------------------ 3. wait
        downloadBar = new SetupProgressBar { Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, 0, Px(6)) };
        downloadStatus = Paragraph("", below: 0);
        existingButton = Ui.Button(L.T("Use the copy already on this PC"), (_, _) => UseFolder(watcher!.TargetFolder!, ask: true));
        existingButton.Margin = new Padding(0, Px(6), 0, 0);
        existingButton.Visible = false;
        Add(Instruction(3, L.T("Wait here"), L.T("This window follows the download and moves on by itself."), downloadBar, downloadStatus, existingButton));

        Add(Paragraph(L.T("Don't use the Install button of your Steam library: that version no longer has the game's content."), TextRole.Warn, below: 0));

        FooterLink(footerLeft, L.T("I already have the game..."), ChooseFolder, L.F("Pick the folder that has Steambirds.exe (build {0}).", LauncherInfo.ExpectedGameBuild));
        AddLaterLink();
        AcceptButton = consoleButton;
    }

    private void TickDownload()
    {
        if (watcher == null) return;
        bool noSteam = watcher.TargetFolder == null;
        bool open = !noSteam && GameProcess.IsSteamRunning();

        Ui.SetStatus(steamState, noSteam ? L.T("Steam was not found on this PC") : open ? L.T("Steam is open") : L.T("Steam is closed"),
            open ? TextRole.Good : TextRole.Bad);
        string action = noSteam ? L.T("Get Steam")
            : !open ? L.T("Open Steam")
            : consoleOpened ? L.T("Open the console again")
            : L.T("Open Steam console");
        if (consoleButton.Text != action) consoleButton.Text = action;

        watcher.Poll();
        string size = DepotDownloadWatcher.FormatSize(watcher.DownloadedBytes);
        DepotDownloadWatcher.Phase phase = watcher.State;
        downloadBar.Marquee = phase == DepotDownloadWatcher.Phase.Downloading || (phase == DepotDownloadWatcher.Phase.Waiting && consoleOpened);
        downloadBar.Value = phase == DepotDownloadWatcher.Phase.Done ? 1 : 0;
        switch (phase)
        {
            case DepotDownloadWatcher.Phase.Waiting:
                Ui.SetStatus(downloadStatus, consoleOpened ? L.T("Waiting for the download to start...") : L.T("Nothing is downloading yet."), TextRole.Muted);
                break;
            case DepotDownloadWatcher.Phase.Downloading:
                Ui.SetStatus(downloadStatus, L.F("Downloading... {0} of about {1}", size, DownloadSize), TextRole.Normal);
                break;
            case DepotDownloadWatcher.Phase.Done:
                Ui.SetStatus(downloadStatus, L.T("Download complete."), TextRole.Good);
                break;
            default:
                Ui.SetStatus(downloadStatus, L.T("Steam says the download failed. Check that Steambirds Alliance is in the library of the account signed in, then paste the command again."), TextRole.Bad);
                break;
        }

        bool hasCopy = GameInstall.HasGame(watcher.TargetFolder);
        existingButton.Visible = hasCopy && phase != DepotDownloadWatcher.Phase.Downloading;

        if (phase == DepotDownloadWatcher.Phase.Done && hasCopy && !downloadTaken)
        {
            downloadTaken = true;
            UseFolder(watcher.TargetFolder!, ask: false);
            Activate();
        }
    }

    private bool CopyCommand()
    {
        try
        {
            Clipboard.SetText(LauncherInfo.DepotCommand);
            context.ClientNotice(L.F("copied to the clipboard: {0}", LauncherInfo.DepotCommand));
            return true;
        }
        catch (Exception e)
        {
            Ui.ShowError(this, L.F("Could not copy: {0}", e.Message));
            return false;
        }
    }

    // The main button: get Steam, open it, or copy the command and open its console.
    private void OpenSteamConsole()
    {
        if (watcher?.TargetFolder == null)
        {
            Ui.OpenUrl(this, SteamDownloadPage);
            return;
        }
        if (!GameProcess.IsSteamRunning())
        {
            try
            {
                GameProcess.OpenSteam();
            }
            catch (Exception e)
            {
                Ui.ShowError(this, L.F("Could not open Steam: {0}", e.Message));
            }
            return;
        }

        // A download that failed before starts to be followed again from here.
        if (watcher.State == DepotDownloadWatcher.Phase.Done)
        {
            watcher = new DepotDownloadWatcher();
            downloadTaken = false;
        }
        CopyCommand();
        try
        {
            DepotDownloadWatcher.OpenSteamConsole();
            consoleOpened = true;
            context.ClientNotice(L.T("Steam console opened: paste the command (Ctrl+V) and press Enter"));
        }
        catch (Exception e)
        {
            Ui.ShowError(this, L.F("Could not open the Steam console: {0}\n\nOpen it by typing steam://open/console in the address bar of a browser or of Windows Run (Win+R).", e.Message));
        }
        Tick();
    }

    private void ChooseFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = L.T("Game folder (where Steambirds.exe is)"),
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };
        if (Directory.Exists(context.GameFolder)) dialog.SelectedPath = context.GameFolder;
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        if (!GameInstall.HasGame(dialog.SelectedPath))
        {
            Ui.ShowError(this, L.F("Steambirds.exe was not found in:\n{0}", dialog.SelectedPath));
            return;
        }
        UseFolder(dialog.SelectedPath, ask: true);
    }

    // The folder becomes the game folder of the launcher, with steam_appid.txt, and the setup goes on.
    private void UseFolder(string folder, bool ask)
    {
        string build = GameInstall.ReadBuildId(folder);
        if (ask && build.Length > 0 && build != LauncherInfo.ExpectedGameBuild &&
            !Ui.Confirm(this, L.F("This game is the build {0}, and the launcher and the server were made for {1}. Use it anyway?", build, LauncherInfo.ExpectedGameBuild)))
            return;

        context.SetGameFolder(folder);
        string? appIdError = GameInstall.EnsureSteamAppId(folder);
        context.ClientNotice(L.F("game folder: {0} (build {1})", folder, build.Length > 0 ? build : "?"));
        if (appIdError != null)
        {
            context.ClientNotice(L.F("could not create steam_appid.txt: {0}", appIdError));
            Ui.ShowError(this, L.F("steam_appid.txt could not be created ({0}). Open the launcher as administrator once, or create the file with the text 386010 in the game folder.", appIdError));
        }
        ShowStep(GameFilesTool.IsSetUp(folder) ? Step.Ready : Step.Prepare);
    }
}
