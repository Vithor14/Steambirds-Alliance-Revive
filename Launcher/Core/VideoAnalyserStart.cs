// The analyser brings its own copy of a few launcher files (TextFiles, JsoncFile...): an alias keeps the two apart.
extern alias analyser;

using Analyser = analyser::SteambirdsVideoAnalyser.AnalyserApp;
using AnalyserOptions = analyser::SteambirdsVideoAnalyser.AnalyserOptions;

namespace SteambirdsLauncher.Core;

// Steambirds Video Analyser (VideoAnalyser\): "Steambirds Video Analyser.exe" starts this launcher with Switch, and the
// analyser runs instead of the launcher's window, on the launcher's data folder. Both can be open at the same time.
public static class VideoAnalyserStart
{
    public const string Switch = "--video-analyser";

    public static void Run()
    {
        // The analyser reads the server's maps, AI and unit list: on a new install they are still in server\defaults.
        SteambirdsShared.SettingsDefaults.CopyMissing(LauncherPaths.ServerFolder, LauncherPaths.ServerProgramFolder);

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => CrashLog.Report(e.Exception, showDialog: true);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) CrashLog.Report(ex, showDialog: false);
        };

        var settings = LauncherSettings.Load(out _);
        Analyser.Run(new AnalyserOptions(
            DataFolder: LauncherPaths.DataFolder,
            Install: LauncherPaths.BaseFolder,
            Launcher: Environment.ProcessPath ?? Path.Combine(LauncherPaths.BaseFolder, "SteambirdsLauncher.exe"),
            Language: File.Exists(LauncherPaths.SettingsFile) ? settings.Language : "",
            PlayerName: settings.PlayerName,
            Server: LauncherInfo.FeaturedServers[0],
            Repository: LauncherInfo.GitHubRepo));
    }

    // Whether the analyser of this install is open: it runs the same SteambirdsLauncher.exe, which an update replaces.
    public static bool IsOpen()
    {
        if (!Mutex.TryOpenExisting(Analyser.InstallMutex(LauncherPaths.BaseFolder), out Mutex? held)) return false;
        held.Dispose();
        return true;
    }
}
