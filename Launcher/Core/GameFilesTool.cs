using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace SteambirdsLauncher.Core;

// SteambirdsGameFiles.exe (GameFiles\README.md), next to the launcher: it takes the server's data and the editor pictures
// from the player's copy of the game and installs BepInEx and the plugin. The setup window runs it with --prepare, which
// prints "progress 0.4 Text" lines and, on a failure, the reason as the last line. The tool writes its own log
// (logs\game-files.log).
internal static class GameFilesTool
{
    public static string ExePath => Path.Combine(LauncherPaths.BaseFolder, "SteambirdsGameFiles.exe");

    public static bool Exists => File.Exists(ExePath);

    // The game folder has the mod loader and the server has the files taken from the game.
    public static bool IsSetUp(string? gameFolder) =>
        GameInstall.HasBepInEx(gameFolder) &&
        File.Exists(LauncherPaths.ServerFile(Path.Combine("data", "configBinary"))) &&
        File.Exists(LauncherPaths.ServerFile(Path.Combine("data", "units_config.txt")));
}

// One run of the tool. Output and Exited are raised on background threads.
internal sealed class GameFilesRun : IDisposable
{
    private Process? process;

    // Every line the tool prints (without color codes).
    public event Action<string>? Output;

    // Exit code of the tool (-1 when it cannot be read). Not raised after Cancel.
    public event Action<int>? Exited;

    public bool Cancelled { get; private set; }

    // Throws when the tool cannot be started.
    public void Start(string gameFolder)
    {
        var startInfo = new ProcessStartInfo(GameFilesTool.ExePath)
        {
            WorkingDirectory = LauncherPaths.BaseFolder,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        startInfo.ArgumentList.Add("--prepare");
        startInfo.ArgumentList.Add("--game");
        startInfo.ArgumentList.Add(gameFolder);
        // With a data folder the tool writes the server's data, the editor pictures and its log there, like the launcher does.
        if (LauncherPaths.HasDataFolder)
        {
            startInfo.ArgumentList.Add(SteambirdsShared.DataRoot.OptionName);
            startInfo.ArgumentList.Add(LauncherPaths.DataFolder);
        }

        process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, e) => Report(e.Data);
        process.ErrorDataReceived += (_, e) => Report(e.Data);
        process.Exited += (_, _) => OnExited();
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
    }

    // "progress 0.4 Text" -> 0.4. False for any other line.
    public static bool TryReadProgress(string line, out double fraction)
    {
        fraction = 0;
        const string prefix = "progress ";
        if (!line.StartsWith(prefix, StringComparison.Ordinal)) return false;
        int end = line.IndexOf(' ', prefix.Length);
        string number = end < 0 ? line.Substring(prefix.Length) : line.Substring(prefix.Length, end - prefix.Length);
        if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out fraction)) return false;
        fraction = Math.Clamp(fraction, 0, 1);
        return true;
    }

    // Stops the tool with what it started (the game and the server of the export).
    public void Cancel()
    {
        Cancelled = true;
        try
        {
            if (process is { HasExited: false }) process.Kill(entireProcessTree: true);
        }
        catch
        {
            // Already gone.
        }
    }

    public void Dispose() => process?.Dispose();

    private void Report(string? line)
    {
        if (line == null) return;
        if (line.IndexOf('\x1B') >= 0) line = System.Text.RegularExpressions.Regex.Replace(line, "\x1B\\[[0-9;]*[A-Za-z]", "");
        if (line.Length > 0) Output?.Invoke(line);
    }

    private void OnExited()
    {
        int code;
        try
        {
            // Also waits for the last lines of the output.
            process!.WaitForExit();
            code = process.ExitCode;
        }
        catch
        {
            code = -1;
        }
        if (!Cancelled) Exited?.Invoke(code);
    }
}
