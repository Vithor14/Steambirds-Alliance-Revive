using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SteambirdsReleaseTools.Publishing;

// Step 2: everybody but the maintainer whose work goes into the version, from the commits, the merged pull requests and the
// authors of the changed content (docs\releasing.md). Says whether each one is thanked in the two notes and in the README.
internal static class Credits
{
    public sealed record Pull(int Number, string Title, string Url);

    public sealed class Person
    {
        public string Name { get; set; } = "";
        public string? Handle { get; set; }
        public int Commits { get; set; }
        public List<Pull> Pulls { get; } = [];
        public List<string> Content { get; } = [];      // files of this person changed since the last release
        public bool InRelease { get; set; }             // thanked in release-notes-<v>.md
        public bool InUpdate { get; set; }              // ... in update-notes-<v>.md
        public bool InReadme { get; set; }
        public string Draft { get; set; } = "";
    }

    public sealed record Result(List<Person> People, string Key, string? GitHubError, string? Since);

    private static readonly string[] ContentFolders = ["Server/maps", "Server/ai", "Server/procedural_dungeons", "Server/loot_tables"];
    // Content made by the project itself, not by a person to thank.
    private static readonly HashSet<string> Project = new(StringComparer.OrdinalIgnoreCase) { "Steambirds Revive" };

    public static async Task<Result> Find(AppPaths paths, GitHubCli github, string version, string? previous)
    {
        var people = new Dictionary<string, Person>(StringComparer.OrdinalIgnoreCase);
        var alias = ReadmeAliases(paths);
        var (maintainerNames, maintainerEmails) = await Maintainer(paths, github);
        Person? Of(string name, string? handle = null)
        {
            // One person goes by a name in git, a handle on GitHub and another spelling in a file.
            var key = handle != null && alias.TryGetValue(handle, out var known) ? known : alias.GetValueOrDefault(name, name);
            if (maintainerNames.Contains(name) || maintainerNames.Contains(key) || Project.Contains(name) || (handle != null && maintainerNames.Contains(handle)))
                return null;
            if (!people.TryGetValue(key, out var person)) people[key] = person = new Person { Name = key };
            person.Handle ??= handle;
            return person;
        }

        var range = previous != null ? previous + "..HEAD" : "HEAD";
        var log = await GitCli.Text(paths.Project, "log", range, "--format=%an%x1f%ae") ?? "";
        foreach (var line in log.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var part = line.Trim().Split('\x1f');
            if (part.Length < 2 || maintainerEmails.Contains(part[1])) continue;
            var noreply = Regex.Match(part[1], @"^(\d+\+)?(?<handle>[\w-]+)@users\.noreply\.github\.com$");
            if (Of(part[0], noreply.Success ? noreply.Groups["handle"].Value : null) is { } person) person.Commits++;
        }

        // The pull requests merged since the last release came out (the date of its tag when GitHub cannot say).
        DateTime? since = null;
        string? error = null;
        if (previous != null)
        {
            var (release, releaseError) = await github.ReleaseOf(previous);
            since = release?.PublishedAt?.ToUniversalTime();
            error = releaseError;
            if (since == null && DateTime.TryParse(await GitCli.Text(paths.Project, "log", "-1", "--format=%cI", previous), out var tagged))
                since = tagged.ToUniversalTime();
        }
        if (since != null)
        {
            var (pulls, pullsError) = await github.MergedPulls(since.Value.Date);
            error ??= pullsError;
            foreach (var pull in pulls ?? [])
            {
                // The search goes by day: what was merged that day before the release is in it already.
                if (pull.MergedAt is { } merged && merged.ToUniversalTime() <= since.Value) continue;
                if (pull.Author is not { } author || author.Is_bot) continue;
                Of(author.Login, author.Login)?.Pulls.Add(new Pull(pull.Number, pull.Title, pull.Url));
            }
        }

        foreach (var file in await ChangedContent(paths, previous))
        {
            var full = Path.Combine(paths.Project, file);
            if (!file.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || !File.Exists(full)) continue;
            var match = Regex.Match(TryRead(full), "\"author\"\\s*:\\s*\"(?<name>[^\"]+)\"");
            if (match.Success) Of(match.Groups["name"].Value)?.Content.Add(Path.GetFileNameWithoutExtension(file));
        }

        var release_ = ThanksSection(paths, "release-notes-" + version + ".md");
        var update = ThanksSection(paths, "update-notes-" + version + ".md");
        var readme = Section(TryRead(Path.Combine(paths.Project, "README.md")), "Credits");
        var list = people.Values.OrderByDescending(p => p.Pulls.Count).ThenByDescending(p => p.Commits).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var person in list)
        {
            person.InRelease = Mentions(release_, person);
            person.InUpdate = Mentions(update, person);
            person.InReadme = Mentions(readme, person);
            person.Draft = Draft(person);
        }
        var key = string.Join('\n', list.Select(p => p.Name + "|" + string.Join(',', p.Pulls.Select(x => x.Number)) + "|" + p.Content.Count + "|" + (p.Commits > 0)));
        return new Result(list, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(version + "\n" + key)))[..16], error,
            since?.ToLocalTime().ToString("yyyy-MM-dd"));
    }

    private static string TryRead(string file)
    {
        try { return File.Exists(file) ? File.ReadAllText(file) : ""; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return ""; }
    }

    // The maintainer's names and e-mails: the ones git signs with here and the owner of the repository on GitHub.
    private static async Task<(HashSet<string> Names, HashSet<string> Emails)> Maintainer(AppPaths paths, GitHubCli github)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var emails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (await GitCli.Text(paths.Project, "config", "user.name") is { Length: > 0 } name) names.Add(name);
        if (await GitCli.Text(paths.Project, "config", "user.email") is { Length: > 0 } email) emails.Add(email);
        if (await github.Repository() is { } repository) names.Add(repository.Owner);
        var authors = (await GitCli.Text(paths.Project, "log", "--all", "--format=%an%x1f%ae") ?? "")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim().Split('\x1f')).Where(p => p.Length == 2).ToList();
        foreach (var author in authors.Where(a => names.Contains(a[0]) && a[1].Length > 0)) emails.Add(author[1]);
        foreach (var author in authors.Where(a => emails.Contains(a[1]))) names.Add(author[0]);
        return (names, emails);
    }

    // "- **Melchi** ([@Melchi88](https://github.com/Melchi88)): ..." in the README's credits: the handle is the same person.
    private static Dictionary<string, string> ReadmeAliases(AppPaths paths)
    {
        var alias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var section = Section(TryRead(Path.Combine(paths.Project, "README.md")), "Credits");
        foreach (Match match in Regex.Matches(section, @"\*\*(?<name>[^*\[\]]+)\*\*\s*\(\[@(?<handle>[\w-]+)\]"))
        {
            alias[match.Groups["handle"].Value] = match.Groups["name"].Value.Trim();
            alias[match.Groups["name"].Value.Trim()] = match.Groups["name"].Value.Trim();
        }
        return alias;
    }

    private static async Task<IEnumerable<string>> ChangedContent(AppPaths paths, string? previous)
    {
        var tracked = previous == null ? "" : await GitCli.Text(paths.Project, ["diff", "--name-only", previous, "--", .. ContentFolders]) ?? "";
        var untracked = await GitCli.Text(paths.Project, ["ls-files", "--others", "--exclude-standard", "--", .. ContentFolders]) ?? "";
        return (tracked + "\n" + untracked).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct();
    }

    // The text under "## <title>" (to the next "## ").
    public static string Section(string text, string title)
    {
        var match = Regex.Match(text, @"^##\s+" + Regex.Escape(title) + @"\s*$(?<body>.*?)(?=^##\s|\z)", RegexOptions.Multiline | RegexOptions.Singleline);
        return match.Success ? match.Groups["body"].Value : "";
    }

    private static string ThanksSection(AppPaths paths, string file) =>
        Section(TryRead(Path.Combine(paths.Project, "docs", "notes", file)), "Thanks");

    private static bool Mentions(string section, Person person) =>
        section.Length > 0 && (section.Contains(person.Name, StringComparison.OrdinalIgnoreCase)
            || (person.Handle != null && section.Contains("@" + person.Handle, StringComparison.OrdinalIgnoreCase)));

    // A paragraph to paste under "## Thanks", to be reworded: what the pull requests say, else what files are theirs.
    private static string Draft(Person person)
    {
        var who = person.Handle == null ? person.Name : $"{person.Name} ([@{person.Handle}](https://github.com/{person.Handle}))";
        var what = person.Pulls.Count > 0
            ? string.Join(" ", person.Pulls.OrderBy(p => p.Number).Select(p => $"{p.Title.Trim().TrimEnd('.')} (pull request [#{p.Number}]({p.Url}))."))
            : person.Content.Count > 0
                ? "Made " + string.Join(", ", person.Content.Take(4).Select(c => "`" + c + "`")) + (person.Content.Count > 4 ? " and more" : "") + "."
                : "Code of this version.";
        return $"**Thank you, {who}.** {what}";
    }
}
