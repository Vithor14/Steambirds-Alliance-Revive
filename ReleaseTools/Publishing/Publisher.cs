namespace SteambirdsReleaseTools.Publishing;

// The two calls of the publish screen that write: publishing the release (step 8, the command of the recipe) and downloading the
// previous version's zip for the update proof. Both run only when you click, with your own GitHub CLI.
internal static class Publisher
{
    public static string ZipName(string version) => "SteambirdsLauncher-" + version + "-win-x64.zip";
    public static string ReleaseZip(AppPaths paths, string version) => Path.Combine(paths.Project, "Release", ZipName(version));
    public static string Downloads(AppPaths paths) => Path.Combine(paths.Data, "publish", "zips");

    public static async Task Publish(PublishJob job, AppPaths paths, GitHubCli github, string version, string confirm)
    {
        var item = job.Add("publish", JobItem.K("Publish the release on GitHub"));
        job.Set(item, "run");
        var zip = ReleaseZip(paths, version);
        var notes = Path.Combine("docs", "notes", "release-notes-" + version + ".md");
        // The screen asks first; these hold whatever it says.
        if (confirm != version) throw new InvalidOperationException(Strings.T("The version typed is not the one to publish."));
        if (!File.Exists(zip)) throw new InvalidOperationException(Strings.T("The release zip is not built yet."));
        if (!File.Exists(Path.Combine(paths.Project, notes))) throw new InvalidOperationException(Strings.T("The release notes are missing."));
        github.Forget();
        var (release, error) = await github.ReleaseOf(version);
        if (error != null) throw new InvalidOperationException(error);
        if (release != null) throw new InvalidOperationException(Strings.T("This version is already published."));
        var gh = GitHubCli.Exe ?? throw new InvalidOperationException(Strings.T("The GitHub CLI (gh) is not installed: https://cli.github.com"));

        // Not cancelled once started: a half-uploaded release is worse than waiting.
        var result = await Processes.Run(gh, ["release", "create", version, zip, "--title", "Steambirds Alliance Revive " + version,
            "--notes-file", notes, "--target", "main"], paths.Project, TimeSpan.FromMinutes(30), environment: GitHubCli.GhEnvironment);
        github.Forget();
        var last = result.Output.Trim().Split('\n').LastOrDefault()?.Trim() ?? "";
        if (result.Ok) job.Set(item, "ok", JobItem.K("Published: {0}"), last);
        else job.Set(item, "fail", "{0}", result.TimedOut ? "gh: timeout" : last);
    }

    public static async Task Download(PublishJob job, AppPaths paths, GitHubCli github, string version)
    {
        var item = job.Add("download", JobItem.K("Download the published zip of the previous version"));
        job.Set(item, "run", JobItem.K("Version {0}, about 150 MB"), version);
        var gh = GitHubCli.Exe ?? throw new InvalidOperationException(Strings.T("The GitHub CLI (gh) is not installed: https://cli.github.com"));
        var folder = Downloads(paths);
        Directory.CreateDirectory(folder);
        var result = await Processes.Run(gh, ["release", "download", version, "--pattern", ZipName(version), "--dir", folder, "--clobber"],
            paths.Project, TimeSpan.FromMinutes(30), job.Token, GitHubCli.GhEnvironment);
        var file = Path.Combine(folder, ZipName(version));
        if (result.Ok && File.Exists(file)) job.Set(item, "ok", JobItem.K("Saved in the program's data: {0} MB"), (new FileInfo(file).Length / 1048576.0).ToString("0"));
        else job.Set(item, "fail", "{0}", result.Output.Trim().Split('\n').LastOrDefault()?.Trim() ?? "gh");
    }
}
