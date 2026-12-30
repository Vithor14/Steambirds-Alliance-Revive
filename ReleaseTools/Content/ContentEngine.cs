using System.Diagnostics;
using System.Text;
using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools;

// What Scripts\content_report.ps1 answers.
internal sealed class EngineReport
{
    public bool NoTestCopy { get; set; }
    public int Unchanged { get; set; }
    public List<string>? New { get; set; }
    public List<EngineItem>? Items { get; set; }
    public List<TextDifference>? Texts { get; set; }
    public List<string>? TestOnly { get; set; }
}

internal sealed class EngineItem
{
    public string Rel { get; set; } = "";
    public string State { get; set; } = "";
    public string Kind { get; set; } = "";
    public bool Shippable { get; set; } = true;
    public List<string>? Actions { get; set; }
    public string? Previous { get; set; }
    public bool EditedSince { get; set; }
    public bool Untouched { get; set; }
    public List<EngineConflict>? Conflicts { get; set; }
    public List<string>? Needs { get; set; }
    public List<string>? AlsoNew { get; set; }
    public List<string>? Uses { get; set; }
}

internal sealed class EngineConflict
{
    public string Rel { get; set; } = "";
    public string Code { get; set; } = "";
    public string? Detail { get; set; }
    public string? Id { get; set; }
}

internal sealed class TextDifference
{
    public string Rel { get; set; } = "";
    public string State { get; set; } = "";
}

internal sealed class EngineResult
{
    public List<string>? Log { get; set; }
    public List<string>? Skipped { get; set; }
    public Dictionary<string, string>? Why { get; set; }   // skipped file -> what stopped it, when something did
    public List<string>? Left { get; set; }
    public int Changed { get; set; }
}

// Runs the content engine of the build (through content_report.ps1), one request at a time. PowerShell stays open between
// them with the engine loaded: starting it and reading every file again took seconds on each click.
internal sealed class ContentEngine : IDisposable
{
    private const string Script = "content_report.ps1";
    private const string Done = "##done##";

    private readonly AppPaths _paths;
    private readonly AppSettings _settings;
    private readonly SemaphoreSlim _one = new(1, 1);
    private Process? _worker;
    private string _loaded = "";                          // the shell and the engine the open worker was started with
    private readonly List<string> _errors = [];

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public ContentEngine(AppPaths paths, AppSettings settings)
    {
        _paths = paths;
        _settings = settings;
    }

    public Task<EngineReport> Report() => Run<EngineReport>("report", null);

    public Task<EngineResult> Apply(object job) => Run<EngineResult>("apply", job);

    public Task<EngineResult> Undo(string journal) => Run<EngineResult>("undo", null, journal);

    private async Task<T> Run<T>(string mode, object? input, string? inputFile = null)
    {
        await _one.WaitAsync();
        try
        {
            var output = Path.Combine(_paths.Data, "content-" + mode + ".json");
            File.Delete(output);
            if (input != null)
            {
                inputFile = Path.Combine(_paths.Data, "content-" + mode + "-job.json");
                TextFiles.WriteAtomic(inputFile, JsonSerializer.Serialize(input), withBom: false);
            }

            // The serializer escapes everything that is not ASCII, so the code page of the pipe does not matter.
            await Ask(Worker(), JsonSerializer.Serialize(new Dictionary<string, string?> { ["mode"] = mode, ["in"] = inputFile, ["out"] = output }));

            if (!File.Exists(output)) throw Failed();
            var text = TextFiles.ReadShared(output);
            using (var check = JsonDocument.Parse(text))
                if (check.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String)
                    throw new InvalidOperationException(error.GetString());
            return JsonSerializer.Deserialize<T>(text, Json) ?? throw new InvalidOperationException("The comparison gave no answer.");
        }
        finally { _one.Release(); }
    }

    // The open worker, started again when it ended or the shell or the engine changed.
    private Process Worker()
    {
        var shell = ScriptRunner.Shell(_settings);
        var engine = new FileInfo(Path.Combine(_paths.Project, "tools", "content_sync.ps1"));
        var version = shell + "|" + (engine.Exists ? engine.Length + "|" + engine.LastWriteTimeUtc.Ticks : "");
        if (_worker is { HasExited: false } && _loaded == version) return _worker;
        Stop();

        var script = Path.Combine(_paths.Data, Script);
        ScriptRunner.WriteScript(Script, script);
        var start = new ProcessStartInfo(shell)
        {
            WorkingDirectory = _paths.Project,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", script, "-Root", _paths.Project, "-Serve" })
            start.ArgumentList.Add(argument);
        var worker = Process.Start(start) ?? throw new InvalidOperationException("PowerShell did not start.");
        lock (_errors) _errors.Clear();
        worker.ErrorDataReceived += (_, e) =>
        {
            if (e.Data == null) return;
            lock (_errors)
            {
                _errors.Add(e.Data);
                if (_errors.Count > 40) _errors.RemoveAt(0);
            }
        };
        worker.BeginErrorReadLine();
        _worker = worker;
        _loaded = version;
        return worker;
    }

    // One request: a line in, and "##done##" back once the answer is written.
    private async Task Ask(Process worker, string request)
    {
        lock (_errors) _errors.Clear();
        var answered = Task.Run(async () =>
        {
            try
            {
                await worker.StandardInput.WriteLineAsync(request);
                await worker.StandardInput.FlushAsync();
                while (await worker.StandardOutput.ReadLineAsync() is { } line)
                    if (line == Done) return true;
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException) { }
            return false;
        });
        // A read of a pipe cannot be canceled: stopping the worker is what ends it.
        if (await Task.WhenAny(answered, Task.Delay(TimeSpan.FromMinutes(3))) != answered)
        {
            Stop();
            throw new InvalidOperationException("The comparison took too long and was stopped.");
        }
        if (await answered) return;
        var failed = Failed();
        Stop();
        throw failed;
    }

    private InvalidOperationException Failed()
    {
        string said;
        lock (_errors) said = string.Join('\n', _errors).Trim();
        return new InvalidOperationException(said.Length > 0 ? said : "The comparison gave no answer.");
    }

    private void Stop()
    {
        var worker = _worker;
        _worker = null;
        if (worker == null) return;
        try
        {
            if (!worker.HasExited) worker.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        worker.Dispose();
    }

    // The window is closing. The worker ends by itself when its input does; one in the middle of an apply finishes it first.
    public void Dispose()
    {
        try { _worker?.StandardInput.Close(); }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException) { }
        _worker = null;
    }
}
