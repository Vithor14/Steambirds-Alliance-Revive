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
        var command = new StringBuilder("PS " + _paths.Project + "> & \".\\" + ScriptCatalog.Folder + "\\" + script.File + "\"");
        bool On(string param) => switches.TryGetValue(param, out var value) && value;
        foreach (var option in script.Switches)
        {
            if (!On(option.Param) || (option.OffWhen != null && On(option.OffWhen))) continue;
            arguments[option.Param] = true;
            command.Append(" -" + option.Param);
        }
        foreach (var param in script.Always)
        {
            arguments[param] = true;
            command.Append(" -" + param);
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

        WriteScript("wrap.ps1", _paths.Wrapper);
        var run = new ScriptRun(script, _history, new Dictionary<string, string>(_settings.Answers));
        run.Finished += finished => Finished?.Invoke(finished);
        Current = run;
        run.Start(Shell(_settings), _paths.Wrapper, _paths.Project, arguments, command.ToString());
        return run;
    }

    public void Stop() => Current?.Stop();

    // Windows PowerShell is what "Run with PowerShell" uses; PowerShell 7 is a setting.
    public static string Shell(AppSettings settings)
    {
        if (settings.PowerShell == "core" && FindOnPath("pwsh.exe") is { } core) return core;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
    }

    public static string? FindOnPath(string exe) =>
        (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(folder => Path.Combine(folder.Trim('"'), exe)).FirstOrDefault(File.Exists);

    // A script of the program goes to the data folder, with a BOM so Windows PowerShell reads it as UTF-8.
    public static void WriteScript(string name, string file)
    {
        using var source = typeof(ScriptRunner).Assembly.GetManifestResourceStream(name)
                           ?? throw new InvalidOperationException(name + " is missing from the program.");
        using var reader = new StreamReader(source);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, reader.ReadToEnd(), new UTF8Encoding(true));
    }
}
