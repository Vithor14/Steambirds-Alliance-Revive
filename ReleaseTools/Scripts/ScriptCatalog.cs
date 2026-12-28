using System.Text.RegularExpressions;

namespace SteambirdsReleaseTools;

// What the program knows about each script of the root: how to show it, which switches and texts it takes and which
// questions it asks. A new .ps1 at the root shows up with no information, with a plain "Run" button.
internal sealed record ScriptQuestion(
    string Id,
    Regex Prompt,
    string? Ask,                 // the question as the card shows it; null: show the script's own words
    string? Ahead = null,        // label among the answers given before running; null: cannot be answered ahead
    string Kind = "yesno",       // yesno, confirm (sends YES), text
    string? Auto = null);        // sent by itself, never shown (the "press Enter" pauses)

internal sealed record ScriptSwitch(string Param, string Label, bool Default);
internal sealed record ScriptText(string Param, string Label, string Placeholder = "", bool Required = false);

internal sealed class ScriptInfo
{
    public required string Id { get; init; }
    public required string File { get; init; }
    public required string Title { get; init; }
    public required string Icon { get; init; }
    public string Description { get; init; } = "";
    public string[] Summary { get; init; } = [];
    public bool OnlyYou { get; init; }
    public ScriptSwitch[] Switches { get; init; } = [];
    public ScriptText[] Texts { get; init; } = [];
    public ScriptQuestion[] Questions { get; init; } = [];
    public bool Known { get; init; } = true;

    public ScriptQuestion? Match(string prompt) =>
        Questions.FirstOrDefault(q => q.Prompt.IsMatch(prompt)) ?? ScriptCatalog.Pauses.FirstOrDefault(q => q.Prompt.IsMatch(prompt));
}

internal static class ScriptCatalog
{
    // Not a script to run from the program: it opens the program.
    private const string OwnLauncher = "Open release tools.ps1";

    public static readonly ScriptQuestion[] Pauses =
    [
        new("enter", Rx(@"^Press Enter to close$"), null, Auto: ""),
        new("ok", Rx(@"^everything ok\?$"), null, Auto: ""),
    ];

    private static readonly ScriptInfo[] Known =
    [
        new()
        {
            Id = "build", File = "Build launcher.ps1", Icon = "box",
            Title = "Build the test copy",
            Description = "Builds the server and the launcher and updates Launcher\\dist, your testing copy.",
            Summary =
            [
                "Publishes the server, the launcher, the plugins and the game files tool",
                "Copies the new maps, AI and other content to your testing copy",
                "Asks in its own window before replacing any file of yours",
            ],
            Questions =
            [
                new("newest", Rx(@"^Keep only the newest of each pair\?"), "Duplicated .cs files. Keep only the newest of each pair?",
                    "Duplicated .cs files: keep only the newest"),
                new("extra", Rx(@"^Move the extra copies to"), "The same .cs file is in two folders. Move the extra copies out?",
                    "Same .cs file in two folders: move the extras out"),
                new("close", Rx(@"^Close them now\?"), "Your testing copy is open. Close it now?",
                    "Close the testing copy if it is open"),
                new("open", Rx(@"^Open the launcher now\?"), "Open the launcher now?", "Open the launcher at the end"),
            ],
        },
        new()
        {
            Id = "plugin", File = "Build plugin.ps1", Icon = "bolt",
            Title = "Build the game plugin",
            Description = "Builds Steambirds Quieter and copies it into the BepInEx folder of your game.",
            Summary =
            [
                "Builds the plugin against your game's files",
                "Copies the DLL into BepInEx\\plugins",
                "Close the game first, or the copy fails",
            ],
        },
        new()
        {
            Id = "sync", File = "Sync content.ps1", Icon = "swap",
            Title = "Compare content",
            Description = "Compares Server\\ with your testing copy in the content window, without building.",
            Summary =
            [
                "Builds nothing",
                "Each difference is asked in the content window",
                "What it replaces is saved in dist\\server\\_backup first",
            ],
        },
        new()
        {
            Id = "pull", File = "pull FROM github.ps1", Icon = "dl",
            Title = "Get from GitHub",
            Description = "Brings the new commits to your main. What you did not commit is put aside and given back.",
            Summary =
            [
                "Only updates main: it never commits and never pushes",
                "Stops if another branch has commits main does not",
            ],
        },
        new()
        {
            Id = "push", File = "Push to GitHub.ps1", Icon = "up", OnlyYou = true,
            Title = "Send to GitHub",
            Description = "Builds the testing copy, commits what is missing and pushes main.",
            Summary =
            [
                "Builds first: a build that fails stops everything",
                "Commits every change of the project",
                "Pushes only main",
            ],
            Texts = [new("Message", "Commit message", Required: true)],
            Questions =
            [
                new("newest", Rx(@"^Keep only the newest of each pair\?"), "Duplicated .cs files. Keep only the newest of each pair?"),
                new("extra", Rx(@"^Move the extra copies to"), "The same .cs file is in two folders. Move the extra copies out?"),
                new("close", Rx(@"^Close them now\?"), "Your testing copy is open. Close it now?"),
            ],
        },
        new()
        {
            Id = "release", File = "Build launcher release.ps1", Icon = "folder", OnlyYou = true,
            Title = "Build the release zip",
            Description = "Builds Release\\SteambirdsLauncher-<version>-win-x64.zip and checks what goes inside.",
            Summary =
            [
                "Stops on an AI file with no known origin",
                "Stops if a game file or a player's file got in",
                "Stops if this program got in",
            ],
            Texts = [new("Version", "Version", "empty: it asks")],
            Questions =
            [
                new("version", Rx(@"^Release version \(Enter = (?<default>[^)]*)\)$"), "Which version is this release?", Kind: "text"),
                new("folder", Rx(@"^Open the Release folder\?"), "Open the Release folder?", "Open the Release folder at the end"),
            ],
        },
        new()
        {
            Id = "clean", File = "Clean project.ps1", Icon = "del",
            Title = "Clean the project",
            Description = "Deletes build leftovers, logs and duplicate copies.",
            Summary =
            [
                "Lists everything first",
                "Deletes only after you say yes",
                "Never touches accounts, game data or old versions",
            ],
            Switches =
            [
                new("DryRun", "Only list, delete nothing", true),
                new("IncludeLogs", "Include the logs", false),
                new("IncludeRelease", "Include old releases", false),
            ],
            Questions =
            [
                new("all", Rx(@"^Type YES to do all of the above$"), "Delete everything in the list above?", Kind: "confirm"),
            ],
        },
    ];

    // The scripts of the project, known ones first and in a fixed order, then any other .ps1 of the root.
    public static List<ScriptInfo> For(string project)
    {
        var found = Directory.Exists(project)
            ? Directory.GetFiles(project, "*.ps1").Select(Path.GetFileName).OfType<string>().ToList()
            : [];
        var result = new List<ScriptInfo>();
        foreach (var script in Known)
        {
            var file = found.FirstOrDefault(f => f.Equals(script.File, StringComparison.OrdinalIgnoreCase));
            if (file != null) result.Add(script);
        }
        foreach (var file in found.OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            if (file.Equals(OwnLauncher, StringComparison.OrdinalIgnoreCase)) continue;
            if (result.Any(s => s.File.Equals(file, StringComparison.OrdinalIgnoreCase))) continue;
            result.Add(new ScriptInfo
            {
                Id = "other-" + Regex.Replace(Path.GetFileNameWithoutExtension(file).ToLowerInvariant(), "[^a-z0-9]+", "-"),
                File = file,
                Title = Path.GetFileNameWithoutExtension(file),
                Icon = "term",
                Description = "A script of the project this program does not know yet: it runs as it is.",
                Known = false,
            });
        }
        return result;
    }

    private static Regex Rx(string pattern) => new(pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);
}
