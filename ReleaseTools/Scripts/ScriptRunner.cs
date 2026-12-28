using System.Text;

namespace SteambirdsReleaseTools;

// Starts scripts, one at a time: two builds would write the same files.
internal sealed class ScriptRunner
{
    private readonly AppPaths _paths;
    private readonly AppSettings _settings;
    private readonly RunHistory _history;

    public ScriptRun? Current { get; private set; }
    public bool Busy => Current is { Ended: false };

    public event Action<ScriptRun>? Finished;

    public ScriptRunner(AppPaths paths, AppSettings settings, RunHistory history)
    {
        _paths = paths;
        _settings = settings;
        _history = history;
    }

    public ScriptRun Start(ScriptInfo script, IReadOnlyDictionary<string, bool> switches, IReadOnlyDictionary<string, string> texts)
    {
        if (Busy) throw new InvalidOperationException("A script is already running. One at a time.");

        var arguments = new Dictionary<string, object>();
        var command = new StringBuilder("PS " + _paths.Project + "> .\\\"" + script.File + "\"");
        foreach (var option in script.Switches)
        {
            if (!switches.TryGetValue(option.Param, out var on) || !on) continue;
            arguments[option.Param] = true;
            command.Append(" -" + option.Param);
        }
        foreach (var option in script.Texts)
        {
            var value = texts.TryGetValue(option.Param, out var given) ? given.Trim() : "";
            if (value.Length == 0)
            {
                if (option.Required) throw new InvalidOperationException("Fill in: " + option.Label);
                continue;
            }
            arguments[option.Param] = value;
            command.Append(" -" + option.Param + " \"" + value + "\"");
        }

        WriteWrapper();
        var run = new ScriptRun(script, _history, new Dictionary<string, string>(_settings.Answers));
        run.Finished += finished => Finished?.Invoke(finished);
        Current = run;
        run.Start(Shell(), _paths.Wrapper, _paths.Project, arguments, command.ToString());
        return run;
    }

    public void Stop() => Current?.Stop();

    // Windows PowerShell is what "Run with PowerShell" uses; PowerShell 7 is a setting.
    private string Shell()
    {
        if (_settings.PowerShell == "core" && FindOnPath("pwsh.exe") is { } core) return core;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
    }

    public static string? FindOnPath(string exe) =>
        (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(folder => Path.Combine(folder.Trim('"'), exe)).FirstOrDefault(File.Exists);

    // The wrapper goes to the data folder, with a BOM so Windows PowerShell reads it as UTF-8.
    private void WriteWrapper()
    {
        using var source = typeof(ScriptRunner).Assembly.GetManifestResourceStream("wrap.ps1")
                           ?? throw new InvalidOperationException("wrap.ps1 is missing from the program.");
        using var reader = new StreamReader(source);
        Directory.CreateDirectory(_paths.Data);
        File.WriteAllText(_paths.Wrapper, reader.ReadToEnd(), new UTF8Encoding(true));
    }
}
