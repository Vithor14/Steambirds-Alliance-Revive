using System.Diagnostics;

namespace SteambirdsReleaseTools.Publishing;

// Step 4 of the recipe (docs\releasing.md): the five builds and the four self-tests of the launcher, one after another, with
// one button. The commands are the recipe's own. This program is built too: it uses some of the launcher's files, so a change
// there can break it (it does not go into the release, so that only warns).
internal static class BuildChecks
{
    private sealed record Check(string Id, string Label, string[] Command, string? SelfTest = null, bool Soft = false);

    private static string[] Build(string project, params string[] more) => ["build", project, .. more, "-nologo", "-v", "q", "-clp:ErrorsOnly"];

    private static readonly Check[] All =
    [
        new("server", JobItem.K("Build: server"), Build(@"Server\SteambirdsServer.csproj")),
        new("launcher", JobItem.K("Build: launcher"), Build(@"Launcher\SteambirdsLauncher.csproj")),
        new("plugin", JobItem.K("Build: game plugin"), Build(@"QuieterPlugin\QuieterPlugin.csproj", "-c", "Release")),
        new("export", JobItem.K("Build: exporter"), Build(@"ExportPlugin\SteambirdsExport.csproj", "-c", "Release")),
        new("gamefiles", JobItem.K("Build: game files tool"), Build(@"GameFiles\SteambirdsGameFiles.csproj")),
        new("releasetools", JobItem.K("Build: this program"), Build(@"ReleaseTools\SteambirdsReleaseTools.csproj"), Soft: true),
        new("notes", JobItem.K("Launcher test: notes"), [], "--notes-selftest"),
        new("controller", JobItem.K("Launcher test: controller"), [], "--controller-selftest"),
        new("selfupdate", JobItem.K("Launcher test: update"), [], "--self-update-selftest"),
        new("quieter", JobItem.K("Launcher test: plugin settings"), [], "--quieter-config-selftest"),
    ];

    // The ten as the screen shows them before any run.
    public static List<JobItem> Empty() => All.Select(c => new JobItem { Id = c.Id, Label = c.Label }).ToList();

    public static async Task Run(PublishJob job, AppPaths paths, PublishState state, string version)
    {
        var folder = Path.Combine(paths.Data, "publish", "checks");
        Directory.CreateDirectory(folder);
        var sources = await Task.Run(() => Sources.Now(paths.Project), job.Token);
        var items = All.Select(c => job.Add(c.Id, c.Label)).ToList();
        var dotnet = ScriptRunner.FindOnPath("dotnet.exe") ?? "dotnet";
        var launcher = Path.Combine(paths.Project, "Launcher", "bin", "Debug", "net8.0-windows", "SteambirdsLauncher.exe");
        var environment = new Dictionary<string, string?> { ["MSBUILDTERMINALLOGGER"] = "off", ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1" };

        for (var i = 0; i < All.Length; i++)
        {
            var check = All[i];
            var item = items[i];
            if (check.SelfTest != null && items[1].State != "ok")
            {
                job.Set(item, "skip", JobItem.K("The launcher did not build."));
                continue;
            }
            job.Set(item, "run");
            var watch = Stopwatch.StartNew();
            var result = check.SelfTest == null
                ? await Processes.Run(dotnet, check.Command, paths.Project, TimeSpan.FromMinutes(10), job.Token, environment)
                : await Processes.Run(launcher, [check.SelfTest], Path.GetDirectoryName(launcher)!, TimeSpan.FromMinutes(3), job.Token);
            item.Seconds = watch.Elapsed.TotalSeconds;
            var log = Path.Combine(folder, check.Id + ".log");
            try { File.WriteAllText(log, result.Output); }
            catch (IOException) { log = ""; }
            item.Log = log.Length > 0 ? log : null;
            if (result.Ok) job.Set(item, "ok", JobItem.K("Passed in {0} s."), Math.Ceiling(item.Seconds).ToString("0"));
            else if (result.TimedOut) job.Set(item, "fail", JobItem.K("It did not finish in time."));
            else if (check.Soft) job.Set(item, "warn", JobItem.K("The release does not need it: {0}"), FirstError(result.Output));
            else job.Set(item, "fail", "{0}", FirstError(result.Output));
        }

        state.Change(version, v => v.Checks = new PublishState.ChecksRun
        {
            At = job.Started,
            SourcesAt = sources.Newest,
            Sources = sources.List,
            Items = job.Items(),
        });
    }

    // The line that says what went wrong: the compiler's first error, else the last line written.
    private static string FirstError(string output)
    {
        var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var error = lines.FirstOrDefault(l => l.Contains(": error ", StringComparison.Ordinal))
                    ?? lines.FirstOrDefault(l => l.Contains("Exception", StringComparison.Ordinal))
                    ?? lines.LastOrDefault() ?? "?";
        return error.Length > 300 ? error[..300] + "…" : error;
    }
}
