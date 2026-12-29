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
    public List<string>? Left { get; set; }
    public int Changed { get; set; }
}

// Runs the content engine of the build (through content_report.ps1), one run at a time.
internal sealed class ContentEngine
{
    private readonly AppPaths _paths;
    private readonly AppSettings _settings;
    private readonly SemaphoreSlim _one = new(1, 1);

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
            var script = Path.Combine(_paths.Data, "content_report.ps1");
            ScriptRunner.WriteScript("content_report.ps1", script);
            var output = Path.Combine(_paths.Data, "content-" + mode + ".json");
            File.Delete(output);
            if (input != null)
            {
                inputFile = Path.Combine(_paths.Data, "content-" + mode + "-job.json");
                TextFiles.WriteAtomic(inputFile, JsonSerializer.Serialize(input), withBom: false);
            }

            var start = new ProcessStartInfo(ScriptRunner.Shell(_settings))
            {
                WorkingDirectory = _paths.Project,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            foreach (var argument in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", script, "-Root", _paths.Project, "-Mode", mode, "-Out", output })
                start.ArgumentList.Add(argument);
            if (inputFile != null) { start.ArgumentList.Add("-In"); start.ArgumentList.Add(inputFile); }

            using var process = Process.Start(start) ?? throw new InvalidOperationException("PowerShell did not start.");
            var printed = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            try { await process.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw new InvalidOperationException("The comparison took too long and was stopped.");
            }

            if (!File.Exists(output))
            {
                var said = (await errors + "\n" + await printed).Trim();
                throw new InvalidOperationException(said.Length > 0 ? said : "The comparison gave no answer.");
            }
            var text = TextFiles.ReadShared(output);
            using (var check = JsonDocument.Parse(text))
                if (check.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String)
                    throw new InvalidOperationException(error.GetString());
            return JsonSerializer.Deserialize<T>(text, Json) ?? throw new InvalidOperationException("The comparison gave no answer.");
        }
        finally { _one.Release(); }
    }
}
