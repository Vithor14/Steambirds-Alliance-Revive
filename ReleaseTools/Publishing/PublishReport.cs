using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace SteambirdsReleaseTools.Publishing;

// The facts of the nine steps of the publish screen. The page turns them into texts and states.
internal sealed class PublishReport(AppPaths paths, GitHubCli github, PublishState state)
{
    private readonly Dictionary<string, (long Size, DateTime At, string Hash)> _hashes = new(StringComparer.OrdinalIgnoreCase);

    // The newest release tag older than this version.
    public static async Task<string?> Previous(string project, string version)
    {
        var tags = await GitCli.Text(project, "tag", "--list") ?? "";
        Version.TryParse(version, out var current);
        return tags.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim())
            .Where(t => Regex.IsMatch(t, @"^\d+\.\d+\.\d+$") && (current == null || Version.Parse(t) < current))
            .OrderBy(Version.Parse).LastOrDefault();
    }

    public async Task<object> Build()
    {
        var project = paths.Project;
        var version = ProjectInfo.Version(project);
        var previous = await Previous(project, version);

        var notes = NotesCheck.Read(paths, version);
        var release = github.ReleaseOf(version);
        var releases = github.Releases();
        var credits = Credits.Find(paths, github, version, previous);
        var push = PushPreview.Build(project);
        var sources = Task.Run(() => Sources.Now(project));
        var branch = GitCli.Text(project, "rev-parse", "--abbrev-ref", "HEAD");
        var ahead = GitCli.Text(project, "rev-list", "--count", "origin/main..main");
        var behind = GitCli.Text(project, "rev-list", "--count", "main..origin/main");
        var log = GitCli.Text(project, "log", "--format=%h%x1f%an%x1f%cs%x1f%s", "-100", previous != null ? previous + "..HEAD" : "HEAD");
        var previousRelease = previous != null ? github.ReleaseOf(previous) : Task.FromResult<(GitHubCli.Release?, string?)>((null, null));
        await Task.WhenAll(notes, release, releases, credits, push, sources, branch, ahead, behind, log, previousRelease);

        var (published, githubError) = release.Result;
        var latest = releases.Result.Value?.FirstOrDefault(r => r.IsLatest)?.TagName;
        var saved = state.Of(version);
        var checks = saved.Checks;
        var now = sources.Result;
        var checksStale = checks != null && (now.Newest > checks.SourcesAt.AddSeconds(2) || now.List != checks.Sources);
        var zip = new FileInfo(Publisher.ReleaseZip(paths, version));

        object? discord = null;
        string? discordError = null;
        if (published is { PublishedAt: { } at })
        {
            var (runs, error) = await github.DiscordRuns();
            discordError = error;
            var run = runs?.Where(r => r.CreatedAt >= at.AddMinutes(-10)).OrderBy(r => r.CreatedAt).FirstOrDefault();
            if (run != null) discord = new { status = run.Status, conclusion = run.Conclusion, url = run.Url, at = run.CreatedAt };
        }

        var claude = Regex.Match(Read("CLAUDE.md"), @"^- Version: launcher \*\*(?<v>[\d.]+), (?<s>[^*\r\n]+)\*\*", RegexOptions.Multiline);
        var checklist = Regex.Match(Read("CHECKLIST.md"), @"launcher \*\*(?<v>[\d.]+)\*\* (?<s>in progress|closed)");
        var parts = version.Split('.').Select(p => int.TryParse(p, out var n) ? n : 0).ToArray();

        return new
        {
            version,
            previous,
            today = DateTime.Now.ToString("dd/MM/yyyy"),
            nextPatch = parts.Length == 3 ? $"{parts[0]}.{parts[1]}.{parts[2] + 1}" : version,
            nextMinor = parts.Length == 3 ? $"{parts[0]}.{parts[1] + 1}.0" : version,
            githubError = githubError ?? releases.Result.Error,
            latest,
            published = published == null ? null : new
            {
                url = published.Url,
                publishedAt = published.PublishedAt,
                draft = published.IsDraft,
                asset = published.Assets.FirstOrDefault(a => a.Name == Publisher.ZipName(version)),
            },
            project = new
            {
                branch = branch.Result,
                ahead = int.TryParse(ahead.Result, out var a) ? a : (int?)null,
                behind = int.TryParse(behind.Result, out var b) ? b : (int?)null,
                claude = claude.Success ? new { version = claude.Groups["v"].Value, state = claude.Groups["s"].Value } : null,
                checklist = checklist.Success ? new { version = checklist.Groups["v"].Value, state = checklist.Groups["s"].Value } : null,
                ai = AiOrigins(),
            },
            credits = new
            {
                people = credits.Result.People,
                key = credits.Result.Key,
                confirmed = saved.Credits == credits.Result.Key,
                error = credits.Result.GitHubError,
                since = credits.Result.Since,
            },
            notes = notes.Result,
            checks = new
            {
                items = checks?.Items ?? BuildChecks.Empty(),
                at = checks?.At,
                stale = checksStale,
                newest = checksStale ? now.NewestFile : null,
            },
            commits = (log.Result ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r').Split('\x1f'))
                .Where(p => p.Length == 4).Select(p => new { hash = p[0], author = p[1], date = p[2], subject = p[3] }).ToList(),
            push = push.Result,
            zip = new
            {
                name = zip.Name,
                exists = zip.Exists,
                size = zip.Exists ? zip.Length : 0,
                at = zip.Exists ? zip.LastWriteTime : (DateTime?)null,
                stale = zip.Exists && now.Newest > zip.LastWriteTimeUtc.AddSeconds(2),
                newest = zip.Exists && now.Newest > zip.LastWriteTimeUtc.AddSeconds(2) ? now.NewestFile : null,
            },
            previousZip = previous == null ? null : PreviousZip(previous, previousRelease.Result.Item1),
            install = Proof(saved.Install, zip),
            update = Proof(saved.Update, zip),
            discord,
            discordError,
        };

        string Read(string file)
        {
            var path = Path.Combine(project, file);
            return File.Exists(path) ? File.ReadAllText(path) : "";
        }
    }

    // Every AI, behavior and formation says how it was made: the release script stops on one that does not (the same test
    // as FindAiWithoutOrigin there).
    private object AiOrigins()
    {
        var server = Path.Combine(paths.Project, "Server");
        var files = new[] { "brains", "behaviors", "formations" }.Select(part => Path.Combine(server, "ai", part)).Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.json", SearchOption.AllDirectories)).ToList();
        var without = files.Where(file => !Regex.IsMatch(File.ReadAllText(file), "\"madeBy\"\\s*:\\s*\"(hand|assisted|original|batch)\"", RegexOptions.IgnoreCase))
            .Select(file => Path.GetRelativePath(server, file)).ToList();
        return new { total = files.Count, without };
    }

    // The zip of the previous version for the update proof: the one in Release\ or the one downloaded. "verified": the same
    // bytes as the published one.
    public (string? Path, bool Verified, bool Downloaded) FindPreviousZip(string previous, GitHubCli.Release? release)
    {
        var digest = release?.Assets.FirstOrDefault(a => a.Name == Publisher.ZipName(previous))?.Digest ?? "";
        var candidates = new[] { Publisher.ReleaseZip(paths, previous), System.IO.Path.Combine(Publisher.Downloads(paths), Publisher.ZipName(previous)) };
        var existing = candidates.Where(File.Exists).ToList();
        var verified = digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)
            ? existing.FirstOrDefault(f => Hash(f).Equals(digest[7..], StringComparison.OrdinalIgnoreCase))
            : null;
        var found = verified ?? existing.FirstOrDefault();
        return (found, verified != null, found == candidates[1]);
    }

    private object PreviousZip(string previous, GitHubCli.Release? release)
    {
        var (path, verified, downloaded) = FindPreviousZip(previous, release);
        var asset = release?.Assets.FirstOrDefault(a => a.Name == Publisher.ZipName(previous));
        return new
        {
            version = previous,
            name = Publisher.ZipName(previous),
            exists = path != null,
            downloaded,
            verified,
            publishedSize = asset?.Size,
        };
    }

    private string Hash(string file)
    {
        var info = new FileInfo(file);
        lock (_hashes)
            if (_hashes.TryGetValue(file, out var kept) && kept.Size == info.Length && kept.At == info.LastWriteTimeUtc) return kept.Hash;
        using var stream = File.OpenRead(file);
        var hash = Convert.ToHexString(SHA256.HashData(stream));
        lock (_hashes) _hashes[file] = (info.Length, info.LastWriteTimeUtc, hash);
        return hash;
    }

    // A proof's last run; "current": it ran on the zip that is there now.
    private static object? Proof(PublishState.ProofRun? run, FileInfo zip) => run == null ? null : new
    {
        at = run.At,
        ok = run.Ok,
        current = zip.Exists && zip.Length == run.ZipSize && zip.LastWriteTimeUtc == run.ZipAt,
        folder = run.Folder != null && Directory.Exists(run.Folder) ? run.Folder : null,
        items = run.Items,
    };
}
