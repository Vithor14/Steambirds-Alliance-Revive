using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using SteambirdsReleaseTools.Videos;

namespace SteambirdsReleaseTools;

// The commands of the Release Tools' window: the maintainer's screens, then the videos.
internal sealed partial class Bridge
{
    private async Task<object?> Handle(string command, JsonElement args)
    {
        switch (command)
        {
            case "init": return Init();
            case "project": return await ProjectInfo.Read(_paths.Project);
            case "tags": return await (_fetch ??= FetchTags());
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
            case "openAi": return OpenAiInLauncher(Text(args, "id"), Text(args, "unit"));
            case "indexPreview": return VideoIndexFile(false);
            case "indexWrite": return VideoIndexFile(true);
            case "differences": return await _differences.Report();
            case "diffApply": return await ApplyDifferences(args);
            case "diffUndo": NoScriptRunning(); return await _differences.Undo(Text(args, "stamp"));
            case "diffUnkeep": _differences.Unkeep(args.GetProperty("rels").EnumerateArray().Select(r => r.GetString() ?? "")); return true;
            case "diffDetail": return _differences.Detail(Text(args, "rel"), Flag(args, "release"));
            case "defaults": return await _defaults.Report();
            case "defaultsSave": NoScriptRunning(); return await _defaults.Save(Changes(args));
            case "defaultsUndo": NoScriptRunning(); return _defaults.Undo(Text(args, "stamp"));
            case "setupKeep": return _setups.Keep(Text(args, "id"), Text(args, "name"), Map<string>(args, "values"));
            case "setupDelete": NoScriptRunning(); return _setups.Delete(Text(args, "id"));
            case "setupOn": NoScriptRunning(); return _setups.TurnOn(Text(args, "id"));
            case "setupOff": NoScriptRunning(); return _setups.Off();
            case var publish when publish.StartsWith("publish", StringComparison.Ordinal): return await PublishCommand(publish, args);
            case var inbox when inbox.StartsWith("received", StringComparison.Ordinal): return await ReceivedCommand(inbox, args);
            default: return await Videos(command, args);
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
            settings = PageSettings(),
            scripts = Catalog(),
            runs = LastRuns(),
            paths = new { project = _paths.Project, test = Path.Combine(_paths.TestCopy, "server"), data = _paths.Data },
            version = ProjectInfo.Version(_paths.Project),
            setup = _setups.On()?.Name,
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
        file = ScriptCatalog.Folder + "\\" + s.File,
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
        NoJobRunning();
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

    private Task<object> ApplyDifferences(JsonElement args)
    {
        NoScriptRunning();
        var wanted = args.GetProperty("actions").EnumerateArray().Select(a => (Text(a, "rel"), Text(a, "action"))).ToList();
        return _differences.Apply(wanted);
    }

    private static List<(string File, string Key, string Literal)> Changes(JsonElement args) =>
        args.GetProperty("changes").EnumerateArray().Select(c => (Text(c, "file"), Text(c, "key"), Text(c, "value"))).ToList();

    // A running script (a build) writes the same files, and the publish screen's job reads them.
    private void NoScriptRunning()
    {
        if (_runner.Busy) throw new InvalidOperationException(Strings.T("A script is running. Wait for it to end."));
        NoJobRunning();
    }

    // The project, its release folder and the publish screen's logs and proof folders.
    partial void ToolFolder(string what, string path, ref string? target)
    {
        target = what switch
        {
            "project" => _paths.Project,
            "release" => Path.Combine(_paths.Project, "Release"),
            "publish" => Path.GetFullPath(path),
            "inbox" => Inbox.Folder(ReceivedInbox.FromServer),
            "received" => Inbox.Folder(ReceivedInbox.Added),
            _ => null,
        };
        var folder = target ?? "";
        if (what == "publish" && !new[] { Path.Combine(_paths.Data, "publish"), SteambirdsReleaseTools.Publishing.Proofs.Root }
                .Any(root => folder.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Outside the publish folders.");
    }
}
