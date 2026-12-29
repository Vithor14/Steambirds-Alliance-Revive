using System.Text.Json;
using System.Text.RegularExpressions;

namespace SteambirdsReleaseTools.Publishing;

// What the publish screen asks GitHub, through the maintainer's own GitHub CLI (gh, signed in by them): releases, merged pull
// requests and the run of the Discord workflow. Only publishing and downloading change or fetch files, and only on a click.
internal sealed class GitHubCli(AppPaths paths)
{
    public sealed record Asset(string Name, long Size, string Digest, string Url);
    public sealed record Release(string TagName, string Url, DateTime? PublishedAt, bool IsDraft, bool IsPrerelease, Asset[] Assets);
    public sealed record Listed(string TagName, bool IsLatest, bool IsDraft, bool IsPrerelease, DateTime? PublishedAt);
    public sealed record Author(string Login, bool Is_bot);
    public sealed record Pull(int Number, string Title, string Url, Author? Author, DateTime? MergedAt);
    public sealed record WorkflowRun(string Status, string Conclusion, DateTime CreatedAt, string Url, string DisplayTitle);

    public const string Workflow = "github-releases-to-discord.yml";
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(90);
    private readonly Dictionary<string, (DateTime At, string Output, string? Error)> _cache = [];

    public static readonly Dictionary<string, string?> GhEnvironment = new()
    {
        ["GH_PROMPT_DISABLED"] = "1",
        ["GH_NO_UPDATE_NOTIFIER"] = "1",
        ["GH_SPINNER_DISABLED"] = "1",
        ["NO_COLOR"] = "1",
    };

    public static string? Exe => ScriptRunner.FindOnPath("gh.exe");

    public void Forget() { lock (_cache) _cache.Clear(); }

    // The owner of the repository on GitHub ("owner", "name"), from the origin remote.
    public async Task<(string Owner, string Name)?> Repository()
    {
        var url = await GitCli.Text(paths.Project, "remote", "get-url", "origin");
        var match = url == null ? null : Regex.Match(url, @"github\.com[:/](?<owner>[^/]+)/(?<name>[^/]+?)(\.git)?$");
        return match is { Success: true } ? (match.Groups["owner"].Value, match.Groups["name"].Value) : null;
    }

    // The output of a gh command, remembered for a short while; the error is its last words, ready to show.
    private async Task<(string Output, string? Error)> Ask(params string[] arguments)
    {
        var key = string.Join('\u001f', arguments);
        lock (_cache)
            if (_cache.TryGetValue(key, out var kept) && DateTime.UtcNow - kept.At < Fresh) return (kept.Output, kept.Error);

        if (Exe is not { } gh) return ("", Strings.T("The GitHub CLI (gh) is not installed: https://cli.github.com"));
        var result = await Processes.Run(gh, arguments, paths.Project, TimeSpan.FromSeconds(30), environment: GhEnvironment);
        var error = result.Ok ? null : result.TimedOut ? Strings.T("GitHub did not answer in time.") : LastLine(result.Output);
        lock (_cache) _cache[key] = (DateTime.UtcNow, result.Output, error);
        return (result.Output, error);
    }

    private async Task<(T? Value, string? Error)> Read<T>(params string[] arguments)
    {
        var (output, error) = await Ask(arguments);
        if (error != null) return (default, error);
        try { return (JsonSerializer.Deserialize<T>(output, Json), null); }
        catch (JsonException) { return (default, LastLine(output)); }
    }

    private static string LastLine(string output) =>
        output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? "gh";

    public Task<(Listed[]? Value, string? Error)> Releases() =>
        Read<Listed[]>("release", "list", "--limit", "20", "--json", "tagName,isLatest,isDraft,isPrerelease,publishedAt");

    // Null value and null error: there is no release of that tag.
    public async Task<(Release? Value, string? Error)> ReleaseOf(string tag)
    {
        var (value, error) = await Read<Release>("release", "view", tag, "--json", "tagName,url,publishedAt,isDraft,isPrerelease,assets");
        return error != null && error.Contains("release not found", StringComparison.OrdinalIgnoreCase) ? (null, null) : (value, error);
    }

    public Task<(Pull[]? Value, string? Error)> MergedPulls(DateTime since) =>
        Read<Pull[]>("pr", "list", "--state", "merged", "--search", "merged:>=" + since.ToString("yyyy-MM-dd"), "--limit", "60",
            "--json", "number,title,url,author,mergedAt");

    public Task<(WorkflowRun[]? Value, string? Error)> DiscordRuns() =>
        Read<WorkflowRun[]>("run", "list", "--workflow", Workflow, "--limit", "10", "--json", "status,conclusion,createdAt,url,displayTitle");
}
