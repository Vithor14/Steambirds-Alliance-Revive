using System.Text.RegularExpressions;

namespace SteambirdsReleaseTools;

// What the program knows about each script of the scripts folder: how to show it, which switches and texts it takes and
// which questions it asks. A new .ps1 there shows up with no information, with a plain "Run" button.
internal sealed record ScriptQuestion(
    string Id,
    Regex Prompt,
    string? Ask,                 // the question as the card shows it; null: show the script's own words
    string? Ahead = null,        // label among the answers given before running; null: cannot be answered ahead
    string Kind = "yesno",       // yesno, confirm (sends YES), text
    string? Auto = null);        // sent by itself, never shown (the "press Enter" pauses)

internal sealed record ScriptSwitch(
    string Param,
    string Label,
    bool Default,
    string? Hint = null,
    string? Group = null,        // switches of one group are chips under its caption
    string? OffWhen = null);     // the switch that makes this one pointless: greyed out while it is on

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
    public string[] Always { get; init; } = [];   // switches passed every time the program runs it
    public bool Known { get; init; } = true;

    public ScriptQuestion? Match(string prompt) =>
        Questions.FirstOrDefault(q => q.Prompt.IsMatch(prompt)) ?? ScriptCatalog.Pauses.FirstOrDefault(q => q.Prompt.IsMatch(prompt));
}

internal static class ScriptCatalog
{
    // Where the scripts are, inside the project. Only "Open release tools.ps1" stays at the root: it opens this program.
    public const string Folder = "scripts";

    public static readonly ScriptQuestion[] Pauses =
    [
        new("enter", Rx(@"^Press Enter to close$"), null, Auto: ""),
        new("ok", Rx(@"^everything ok\?$"), null, Auto: ""),
    ];

    // The questions of a build (and of the push, which builds first).
    private static ScriptQuestion[] BuildQuestions(bool ahead) =>
    [
        new("newest", Rx(@"^Keep only the newest of each pair\?"), "Duplicated .cs files. Keep only the newest of each pair?",
            ahead ? "Duplicated .cs files: keep only the newest" : null),
        new("extra", Rx(@"^Move the extra copies to"), "The same .cs file is in two folders. Move the extra copies out?",
            ahead ? "Same .cs file in two folders: move the extras out" : null),
        new("close", Rx(@"^Close them now\?"), "Your testing copy is open. Close it now?"),
    ];

    private static readonly string[] NoPause = ["NoPause"];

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
                "Brings what the project added, changed or removed into your testing copy",
                "Never touches what you changed there: \"Compare content\" decides that",
            ],
            Switches =
            [
                new("ContentOnly", "Only update the content, build nothing", false, "Maps, AI, settings, languages and pictures. Takes seconds."),
                new("SkipServer", "Server", false, Group: "Do not build", OffWhen: "ContentOnly"),
                new("SkipLauncher", "Launcher", false, Group: "Do not build", OffWhen: "ContentOnly"),
                new("SkipPlugin", "Plugins", false, Group: "Do not build", OffWhen: "ContentOnly"),
                new("SkipGameFiles", "Game files tool", false, Group: "Do not build", OffWhen: "ContentOnly"),
                new("CloseOpen", "Close the testing copy without asking", false, OffWhen: "ContentOnly"),
                new("OpenLauncher", "Open the launcher at the end", false),
            ],
            Questions = BuildQuestions(ahead: true),
            Always = NoPause,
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
                "An open game keeps the file locked",
            ],
            Switches = [new("CloseGame", "Close the game first if it is open", false)],
            Always = NoPause,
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
            Switches = [new("ListOnly", "Only list the differences", false, "Changes nothing and opens no window.")],
            Always = NoPause,
        },
        new()
        {
            Id = "pull", File = "pull FROM github.ps1", Icon = "dl",
            Title = "Get from GitHub",
            Description = "Brings the new commits to your main. What you did not commit is put aside and given back.",
            Summary =
            [
                "Shows the new commits before bringing them",
                "Only updates main: it never commits and never pushes",
                "Stops if another branch has commits main does not",
            ],
            Switches = [new("Build", "Build the testing copy afterwards", false)],
            Questions = BuildQuestions(ahead: false),
            Always = NoPause,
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
            Switches =
            [
                new("SkipBuild", "Send without building first", false),
                new("CommitOnly", "Only commit, send nothing", false),
                new("CloseOpen", "Close the testing copy without asking", false, OffWhen: "SkipBuild"),
            ],
            Texts = [new("Message", "Commit message", Required: true)],
            Questions = BuildQuestions(ahead: false),
            Always = NoPause,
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
            Switches =
            [
                new("CheckOnly", "Only check, build nothing", false, "AI origins, uncommitted files, dist against Server, the manifest."),
                new("OpenFolder", "Open the Release folder at the end", false, OffWhen: "CheckOnly"),
            ],
            Texts = [new("Version", "Version", "empty: the launcher's")],
            Always = NoPause,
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
                new("RenameFolders", "Rename the old folders with Portuguese names", false, "VersoesAntigas becomes OldVersions, decompilado becomes decompiled."),
            ],
            Questions =
            [
                new("all", Rx(@"^Type YES to do all of the above$"), "Delete everything in the list above?", Kind: "confirm"),
            ],
            Always = NoPause,
        },
    ];

    // The scripts of the project, known ones first and in a fixed order, then any other .ps1 of the scripts folder.
    public static List<ScriptInfo> For(string project)
    {
        var folder = Path.Combine(project, Folder);
        var found = Directory.Exists(folder)
            ? Directory.GetFiles(folder, "*.ps1").Select(Path.GetFileName).OfType<string>().ToList()
            : [];
        var result = new List<ScriptInfo>();
        foreach (var script in Known)
        {
            var file = found.FirstOrDefault(f => f.Equals(script.File, StringComparison.OrdinalIgnoreCase));
            if (file != null) result.Add(script);
        }
        foreach (var file in found.OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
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
