using System.Security.Cryptography;
using System.Text;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--quieter-config-selftest")
        {
            try
            {
                QuieterConfig.SelfTest();
                Console.WriteLine("ok");
                Environment.Exit(0);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                Environment.Exit(1);
            }
            return;
        }
        if (args.Length > 0 && args[0] == "--controller-selftest")
        {
            try
            {
                Application.EnableVisualStyles();
                Controller.ControllerSelfTest.Run();
                Console.WriteLine("ok");
                Environment.Exit(0);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                Environment.Exit(1);
            }
            return;
        }
        if (args.Length > 0 && args[0] == "--notes-selftest")
        {
            try
            {
                ReleaseNotes.SelfTest();
                Console.WriteLine("ok");
                Environment.Exit(0);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                Environment.Exit(1);
            }
            return;
        }
        if (args.Length > 0 && args[0] == "--self-update-selftest")
        {
            try
            {
                SelfUpdate.RunSelfTest();
                Environment.Exit(0);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                Environment.Exit(1);
            }
            return;
        }
        if (args.Length >= 2 && args[0] == "--apply-update")
        {
            Environment.Exit(SelfUpdate.ApplyFromFile(args[1], text =>
                MessageBox.Show(text, LauncherInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Error)));
            return;
        }

        // --startup-selftest: opens the window, loads PLAY and CREATE, writes logs\startup-timing.txt and closes (MainForm.RunStartupSelfTest).
        PerfLog.Enabled = args.Contains("--startup-selftest");
        int shotsAt = Array.IndexOf(args, "--shots");
        if (shotsAt >= 0 && shotsAt + 1 < args.Length) PerfLog.ShotsFolder = args[shotsAt + 1];
        int tabAt = Array.IndexOf(args, "--tab");
        if (tabAt >= 0 && tabAt + 1 < args.Length) PerfLog.Tab = args[tabAt + 1];
        int languageAt = Array.IndexOf(args, "--language");
        if (languageAt >= 0 && languageAt + 1 < args.Length) PerfLog.Language = args[languageAt + 1];
        int idleAt = Array.IndexOf(args, "--idle");
        if (idleAt >= 0 && idleAt + 1 < args.Length && double.TryParse(args[idleAt + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double idle))
            PerfLog.IdleSeconds = idle;
        PerfLog.Mark("Main");

        // Data folder (--data <folder> or RECOMPLAUNCHER_DATA): launcher.json, logs, editor pictures and the server's files live there,
        // the programs stay where the release put them. Without one, everything stays next to the exe.
        string? dataFolder = SteambirdsShared.DataRoot.Resolve(args, out string? dataError);
        if (dataError != null)
        {
            MessageBox.Show(dataError, LauncherInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Environment.Exit(2);
            return;
        }
        // RecompLauncher keeps each game's data in "recompdata" inside its folder and passes it in. Should a start of it say
        // nothing, the accounts and settings there are still the ones to use.
        if (dataFolder == null)
        {
            string recompData = Path.Combine(LauncherPaths.BaseFolder, "recompdata");
            if (Directory.Exists(recompData)) dataFolder = recompData;
        }
        if (dataFolder != null) LauncherPaths.UseDataFolder(dataFolder);

        // "Steambirds Video Analyser.exe": the analyser instead of the launcher's window (Core\VideoAnalyserStart.cs).
        if (args.Contains(VideoAnalyserStart.Switch))
        {
            VideoAnalyserStart.Run();
            return;
        }

        // One launcher per folder: two launchers would fight over the same server, ports and settings.
        // With --open-ai the open one takes the request and this one closes (Core\OpenRequest.cs).
        OpenRequest.Ask? ask = OpenRequest.Read(args);
        string mutexName = "SteambirdsLauncher_" + StableHash(LauncherPaths.BaseFolder.ToLowerInvariant() + "|" + LauncherPaths.DataFolder.ToLowerInvariant());
        using var mutex = new Mutex(true, mutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            if (ask != null && OpenRequest.HandOver(mutexName, ask)) return;
            L.Load(LauncherSettings.Load(out _).Language, out _);
            MessageBox.Show(L.T("The launcher is already open."), LauncherInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using EventWaitHandle openSignal = OpenRequest.Signal(mutexName);

        // Release packages carry the host settings, maps, rooms, AI files and loot tables in server\defaults: create the ones that do
        // not exist yet and bring the maps, AI, rooms and loot tables up to the release, so the launcher's pages find them before the first
        // server start. What an update replaced is told once the window is open (MainForm).
        SteambirdsShared.SettingsDefaults.CopyMissing(LauncherPaths.ServerFolder, LauncherPaths.ServerProgramFolder);
        SteambirdsShared.DefaultUnitAi.UseFolder(LauncherPaths.ServerFolder);

        // --game <folder>: the game folder for this launcher, as if it had been picked in the Client tab.
        if (LauncherArgs.GameFolder(args) != null)
        {
            L.Load(LauncherSettings.Load(out _).Language, out _);
            string? gameFolderProblem = LauncherArgs.ApplyGameFolder(args);
            if (gameFolderProblem != null)
                MessageBox.Show(gameFolderProblem, LauncherInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetDefaultFont(new Font("Segoe UI", 9f));

        // Unexpected errors go to logs\launcher-errors.txt instead of closing the launcher silently.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => CrashLog.Report(e.Exception, showDialog: true);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) CrashLog.Report(ex, showDialog: false);
        };

        var window = new MainForm();
        window.TakeOpenRequests(openSignal, ask);
        Application.Run(window);
    }

    private static string StableHash(string text)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(hash, 0, 8);
    }
}
