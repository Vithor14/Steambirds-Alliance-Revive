namespace SteambirdsReleaseTools;

// The folders the program works with.
//
// Release Tools (the maintainer's): the project comes from --project, else it is found by walking up from the program (the
// built copy runs from ReleaseTools\data\app); --data moves the program's own folder (tests use a scratch one).
//
// Steambirds Video Analyser (the videos part, in the release): the launcher's data folder holds the server's files and the
// editor pictures, so it stands in for both the project and the testing copy. The program's own data goes to
// <data folder>\video-analyser-data; its pages, texts and shared readings are in video-analyser\ of the install (an update
// replaces those, so nothing of the player's is in there).
internal sealed class AppPaths
{
    public const string AnalyserFolder = "video-analyser", AnalyserDataFolder = "video-analyser-data";

    public required string Project { get; init; }
    public required string Data { get; init; }
    // Where the program's own files are (web\, lang\): beside the exe, or video-analyser\ of the release install.
    public string Program { get; init; } = AppContext.BaseDirectory;

    public string Web => Path.Combine(Program, "web");
    // The translation of a language, or null for English (the texts as written).
    public string? LanguageFile(string code) => code == "en" ? null : Path.Combine(Program, "lang", code + ".json");
    public string Logs => Path.Combine(Data, "logs");
    public string WebViewData => Path.Combine(Data, "webview2");
    public string Settings => Path.Combine(Data, "settings.json");
    public string RunHistory => Path.Combine(Data, "runs.json");
    public string Wrapper => Path.Combine(Data, "wrap.ps1");

    private readonly string? _testCopy;
    public string TestCopy
    {
        get => _testCopy ?? Path.Combine(Project, "Launcher", "dist");
        init => _testCopy = value;
    }

    // The launcher "Open its AI" starts.
    private readonly string? _launcher;
    public string LauncherExe
    {
        get => _launcher ?? Path.Combine(TestCopy, "SteambirdsLauncher.exe");
        init => _launcher = value;
    }

    // The videos and analyses everybody gets (VideoData\ in the project, shared\ in a release).
    private readonly string? _shared;
    public string SharedData
    {
        get => _shared ?? Path.Combine(Project, "VideoData");
        init => _shared = value;
    }

    // The maintainer's own data folder (not a scratch one of --data): only its changes are written to VideoData.
    public bool OwnData { get; init; }

    public static AppPaths Resolve(string[] args)
    {
        string? project = Option(args, "--project");
        if (project != null)
        {
            project = Path.GetFullPath(project);
            if (!Directory.Exists(project)) throw new DirectoryNotFoundException("The project folder does not exist: " + project);
        }
        else
        {
            for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null && project == null; folder = folder.Parent)
                if (LooksLikeProject(folder.FullName)) project = folder.FullName;
            if (project == null) throw new DirectoryNotFoundException("The project folder was not found. Start the program with \"Open release tools.ps1\".");
        }

        project = Path.TrimEndingDirectorySeparator(project);
        var own = Path.Combine(project, "ReleaseTools", "data");
        string data = Option(args, "--data") is { } folderOption ? Path.GetFullPath(folderOption) : own;

        return new AppPaths
        {
            Project = project, Data = data,
            OwnData = string.Equals(Path.TrimEndingDirectorySeparator(data), own, StringComparison.OrdinalIgnoreCase),
        };
    }

    // The analyser in a release: the launcher's data folder and its install (where video-analyser\ is).
    public static AppPaths ForAnalyser(string dataRoot, string install, string launcher)
    {
        dataRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataRoot));
        var program = Path.Combine(Path.GetFullPath(install), AnalyserFolder);
        return new AppPaths
        {
            Project = dataRoot,
            TestCopy = dataRoot,
            Data = Path.Combine(dataRoot, AnalyserDataFolder),
            Program = program,
            SharedData = Path.Combine(program, "shared"),
            LauncherExe = launcher,
        };
    }

    private static bool LooksLikeProject(string folder) =>
        File.Exists(Path.Combine(folder, "CLAUDE.md")) && File.Exists(Path.Combine(folder, "Launcher", "SteambirdsLauncher.csproj"));

    private static string? Option(string[] args, string name)
    {
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }
}
