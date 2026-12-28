namespace SteambirdsReleaseTools;

// The folders the program works with. The project comes from --project, else it is found by walking up from the program
// (the built copy runs from ReleaseTools\data\app). --data moves the program's own folder (tests use a scratch one).
internal sealed class AppPaths
{
    public required string Project { get; init; }
    public required string Data { get; init; }

    public string Web => Path.Combine(AppContext.BaseDirectory, "web");
    public string LanguageFile => Path.Combine(AppContext.BaseDirectory, "lang", "pt-BR.json");
    public string Logs => Path.Combine(Data, "logs");
    public string WebViewData => Path.Combine(Data, "webview2");
    public string Settings => Path.Combine(Data, "settings.json");
    public string RunHistory => Path.Combine(Data, "runs.json");
    public string Wrapper => Path.Combine(Data, "wrap.ps1");
    public string TestCopy => Path.Combine(Project, "Launcher", "dist");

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
        string data = Option(args, "--data") is { } folderOption
            ? Path.GetFullPath(folderOption)
            : Path.Combine(project, "ReleaseTools", "data");

        return new AppPaths { Project = project, Data = data };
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
