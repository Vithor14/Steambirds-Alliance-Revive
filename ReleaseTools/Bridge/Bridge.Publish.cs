using System.Globalization;
using System.Text.Json;
using SteambirdsReleaseTools.Publishing;

namespace SteambirdsReleaseTools;

// The publish screen. One job at a time (the builds and tests, the proofs, a download or the publishing); its progress goes to
// the page as "publishJob" events. While it runs, scripts and file changes wait, and the other way round.
internal sealed partial class Bridge
{
    private GitHubCli _github = null!;
    private PublishState _published = null!;
    private PublishReport _report = null!;
    private PublishJob? _job;
    private long _sentJob = -1;
    private bool _jobFlashed = true;
    private Task<Fetched>? _fetch;

    // What "git fetch" did: whether it worked, and whether a tag or a branch of GitHub moved here.
    internal sealed record Fetched(bool Ok, bool Changed, string? Error);

    private void StartPublishing()
    {
        _github = new GitHubCli(_paths);
        _published = PublishState.Load(_paths);
        _report = new PublishReport(_paths, _github, _published);
    }

    // Tags and GitHub's branches, once when the program opens and again with "Check again". It only adds tags and moves
    // origin/*: a local tag that differs stays, and nothing of the work tree or the local branches changes.
    private async Task<Fetched> FetchTags()
    {
        var project = _paths.Project;
        Task<string?> Refs() => GitCli.Text(project, "for-each-ref", "--format=%(objectname) %(refname)", "refs/tags", "refs/remotes/origin");
        var before = await Refs();
        var (code, output) = await GitCli.Run(project, "fetch", "--tags", "--quiet", "origin");
        // git's own reason (a "fatal:", "error:" or refused tag line); its last line alone is often the end of a hint.
        var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var error = code == 0 ? null : lines.FirstOrDefault(l => l.StartsWith("fatal:") || l.StartsWith("error:") || l.StartsWith("! ["))
                                       ?? lines.LastOrDefault();
        return new Fetched(code == 0, before != await Refs(), error);
    }

    public bool JobRunning => _job is { Ended: false };
    public string? JobKind => _job?.Kind;

    private void NoJobRunning()
    {
        if (JobRunning) throw new InvalidOperationException(Strings.T("The publish screen is working. Wait for it to end."));
    }

    private async Task<object?> PublishCommand(string command, JsonElement args)
    {
        var version = ProjectInfo.Version(_paths.Project);
        switch (command)
        {
            case "publishState":
            case "publishRefresh":
                if (command == "publishRefresh")
                {
                    _github.Forget();
                    _fetch = null;
                }
                var fetched = await (_fetch ??= FetchTags());   // the facts are read after the tags are here
                return new { report = await _report.Build(), job = _job?.Snapshot(), fetched };
            case "publishChecks":
                return StartJob("checks", job => BuildChecks.Run(job, _paths, _published, version));
            case "publishProofs":
                return StartJob("proofs", job => RunProofs(job, Text(args, "which"), version));
            case "publishDownload":
                var previous = await PublishReport.Previous(_paths.Project, version)
                               ?? throw new InvalidOperationException(Strings.T("There is no previous version."));
                return StartJob("download", job => Publisher.Download(job, _paths, _github, previous));
            case "publishRelease":
                var confirm = Text(args, "confirm");
                return StartJob("publish", job => Publisher.Publish(job, _paths, _github, version, confirm));
            case "publishStop":
                if (_job is { Kind: not "publish" }) _job.Cancel();
                return true;
            case "publishCredits":
                var key = Text(args, "key");
                _published.Change(version, v => v.Credits = key);
                return true;
            case "publishPlan":
                return await Planned(args, version);
            case "publishApply":
                NoScriptRunning();
                var cycle = await Planned(args, version);
                var stamp = cycle.Apply(_paths);
                if (cycle.Undated is { } lines) _published.Change(version, v => v.Undated = lines);
                return new { stamp };
            case "publishUndo":
                NoScriptRunning();
                Cycle.Undo(_paths, Text(args, "stamp"));
                return true;
            default: throw new InvalidOperationException("Unknown command: " + command);
        }
    }

    private async Task<Cycle> Planned(JsonElement args, string version) => Text(args, "kind") switch
    {
        "date" => Cycle.Date(_paths, version, Day(args), DateTime.Now),
        "undate" => Cycle.Undate(_paths, version, _published.Of(version).Undated, await Started(version), DateTime.Now),
        "next" => Cycle.Next(_paths, version, Text(args, "next").Trim(), DateTime.Now),
        _ => throw new InvalidOperationException("Unknown change."),
    };

    // The release day chosen on the screen (yyyy-mm-dd), today when none is.
    private static DateTime Day(JsonElement args) =>
        DateTime.TryParseExact(Text(args, "day"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : DateTime.Now;

    // When the cycle started, for a date the program did not put: when the version's notes entered git.
    private async Task<string> Started(string version)
    {
        var log = await GitCli.Text(_paths.Project, "log", "--diff-filter=A", "--format=%ad", "--date=format:%d/%m/%Y",
            "--", "docs/notes/update-notes-" + version + ".md");
        return log?.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim() ?? DateTime.Now.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    }

    private object StartJob(string kind, Func<PublishJob, Task> work)
    {
        NoScriptRunning();
        _job?.Dispose();
        _job = new PublishJob(kind);
        _sentJob = -1;
        _jobFlashed = false;
        _job.Start(work);
        return _job.Snapshot();
    }

    private async Task RunProofs(PublishJob job, string which, string version)
    {
        var zip = Publisher.ReleaseZip(_paths, version);
        if (!File.Exists(zip)) throw new InvalidOperationException(Strings.T("The release zip is not built yet."));
        if (which is "install" or "both") await new Proofs(_paths, job).Install(zip, version, _published);
        if (which is not ("update" or "both")) return;

        job.Token.ThrowIfCancellationRequested();
        var previous = await PublishReport.Previous(_paths.Project, version)
                       ?? throw new InvalidOperationException(Strings.T("There is no previous version."));
        var (release, _) = await _github.ReleaseOf(previous);
        var old = _report.FindPreviousZip(previous, release).Path
                  ?? throw new InvalidOperationException(Strings.T("The zip of the previous version is missing: download it first."));
        await new Proofs(_paths, job).Update(old, zip, previous, version, _published);
    }

    private void PumpJob()
    {
        var job = _job;
        if (job == null) return;
        var version = job.Version;
        if (version == _sentJob) return;
        _sentJob = version;
        Event("publishJob", job.Snapshot());
        if (job.Ended && !_jobFlashed)
        {
            _jobFlashed = true;
            Native.Flash(_form.Handle);
        }
    }

    private void StopPublishing()
    {
        if (_job is not { Ended: false } job) return;
        if (job.Kind != "publish") job.Cancel();
        job.Done.Wait(TimeSpan.FromSeconds(8));
        if (job.Kind == "proofs") Proofs.KillLeftovers();
    }
}
