using System.Diagnostics;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace SteambirdsReleaseTools;

internal sealed partial class Bridge
{
    private async Task<object?> Handle(string command, JsonElement args)
    {
        switch (command)
        {
            case "init": return Init();
            case "project": return await ProjectInfo.Read(_paths.Project);
            case "preview": return await PushPreview.Build(_paths.Project);
            case "run": return Run(args);
            case "answer": return _runner.Current?.Answer(Text(args, "value")) ?? false;
            case "stop": _runner.Stop(); return true;
            case "front": return BringScriptToFront();
            case "lines": return Lines(Text(args, "script"));
            case "set": Set(args); return true;
            case "theme": _form.ApplyTheme(Flag(args, "dark")); return true;
            case "open": return Open(Text(args, "what"), Text(args, "path"));
            case "link": MainForm.OpenLink(Text(args, "url")); return true;
            default: throw new InvalidOperationException("Unknown command: " + command);
        }
    }

    private object Init()
    {
        // A fresh page gets the whole output of the current run again.
        _sentRun = "";
        var pwsh = ScriptRunner.FindOnPath("pwsh.exe");
        return new
        {
            strings = Strings.All,
            settings = new
            {
                theme = _settings.Theme,
                powershell = _settings.PowerShell,
                answers = _settings.Answers,
                switches = _settings.Switches,
                lastScript = _settings.LastScript,
            },
            scripts = Catalog(),
            runs = LastRuns(),
            paths = new { project = _paths.Project, test = Path.Combine(_paths.TestCopy, "server"), data = _paths.Data },
            version = ProjectInfo.Version(_paths.Project),
            about = new
            {
                webview = CoreWebView2Environment.GetAvailableBrowserVersionString(),
                dotnet = Environment.Version.ToString(),
                pwsh,
            },
        };
    }

    private IEnumerable<object> Catalog() => ScriptCatalog.For(_paths.Project).Select(s => new
    {
        id = s.Id,
        file = s.File,
        title = s.Title,
        icon = s.Icon,
        description = s.Description,
        summary = s.Summary,
        onlyYou = s.OnlyYou,
        known = s.Known,
        switches = s.Switches,
        texts = s.Texts,
        ahead = s.Questions.Where(q => q.Ahead != null).Select(q => new { id = s.Id + "." + q.Id, label = q.Ahead }),
    });

    private Dictionary<string, object> LastRuns()
    {
        var result = new Dictionary<string, object>();
        foreach (var script in ScriptCatalog.For(_paths.Project))
            if (_history.Last(script.Id) is { } run)
                result[script.Id] = new { started = run.Started, seconds = run.Seconds, state = run.State, errors = run.Errors, warnings = run.Warnings };
        return result;
    }

    private object Run(JsonElement args)
    {
        var id = Text(args, "script");
        var script = ScriptCatalog.For(_paths.Project).FirstOrDefault(s => s.Id == id)
                     ?? throw new InvalidOperationException("Unknown script: " + id);
        var run = _runner.Start(script, Map<bool>(args, "switches"), Map<string>(args, "texts"));
        _settings.LastScript = id;
        _settings.Save();
        return new { runId = run.Id };
    }

    private bool BringScriptToFront()
    {
        var process = _runner.Current?.ProcessId ?? 0;
        if (process == 0) return false;
        var windows = Native.WindowsOf(process);
        foreach (var window in windows) Native.BringToFront(window.Handle);
        return windows.Count > 0;
    }

    // The last run of a script (or the last of all), for the console after it ended.
    private object? Lines(string script)
    {
        var record = script.Length == 0 ? _history.Last() : _history.Last(script);
        if (record == null) return null;
        return new
        {
            script = record.Script,
            started = record.Started,
            seconds = record.Seconds,
            state = record.State,
            errors = record.Errors,
            warnings = record.Warnings,
            lines = _history.Lines(record).Select(l => new[] { l.Kind.ToString(), l.Text }).ToArray(),
        };
    }

    private void Set(JsonElement args)
    {
        if (args.TryGetProperty("theme", out var theme) && theme.GetString() is "dark" or "light" or "system")
            _settings.Theme = theme.GetString()!;
        if (args.TryGetProperty("powershell", out var shell) && shell.GetString() is "windows" or "core")
            _settings.PowerShell = shell.GetString()!;
        if (args.TryGetProperty("lastScript", out var last)) _settings.LastScript = last.GetString();
        if (args.TryGetProperty("answers", out _)) _settings.Answers = Map<string>(args, "answers");
        if (args.TryGetProperty("switches", out _)) _settings.Switches = Map<bool>(args, "switches");
        _settings.Save();
    }

    // Folders and files of the project only.
    private bool Open(string what, string path)
    {
        var target = what switch
        {
            "project" => _paths.Project,
            "test" => _paths.TestCopy,
            "data" => _paths.Data,
            "logs" => _paths.Logs,
            "release" => Path.Combine(_paths.Project, "Release"),
            "file" => Path.GetFullPath(Path.Combine(_paths.Project, path)),
            _ => throw new InvalidOperationException("Unknown folder."),
        };
        if (what == "file" && !target.StartsWith(_paths.Project + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Outside the project.");

        var info = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
        if (what == "file" && File.Exists(target)) info.Arguments = "/select,\"" + target + "\"";
        else if (Directory.Exists(target)) info.Arguments = "\"" + target + "\"";
        else return false;
        Process.Start(info);
        return true;
    }

    private static string Text(JsonElement args, string name) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? "" : "";

    private static bool Flag(JsonElement args, string name) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static Dictionary<string, T> Map<T>(JsonElement args, string name) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object
            ? value.Deserialize<Dictionary<string, T>>() ?? [] : [];
}
