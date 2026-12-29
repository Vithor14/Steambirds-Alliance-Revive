using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Win32;

namespace SteambirdsReleaseTools.Publishing;

// The two proofs of a release zip, both in a folder of %TEMP% that is deleted when they pass:
//   - installation: unpacked into a new folder, the launcher and the server open (on other ports, this PC only);
//   - update (Proofs.Update.cs): the previous version is installed, changed as a player would change it and updated with its
//     own updater; what was the player's stayed and what the release brings arrived.
// They only read the release zips. The game data they need is copied from the testing copy, never its accounts or settings.
internal sealed partial class Proofs(AppPaths paths, PublishJob job)
{
    public static readonly string Root = Path.Combine(Path.GetTempPath(), "SteambirdsProofs");
    private const string Mark = ".release-tools-proof";
    // What the server and the launcher read from the game (Launcher\dist\server\data, else the game folder).
    private static readonly string[] GameData = ["configBinary", "units_config.txt", "actions_config.txt", "mapinfo_config.txt", "portraits_config.txt"];
    // A child of the proofs must not see the data folder RecompLauncher gives: it would use it instead of the temporary one.
    private static readonly Dictionary<string, string?> Clean = new() { ["RECOMPLAUNCHER_DATA"] = null, ["RECOMPLAUNCHER"] = null };

    private string LogFolder => Path.Combine(paths.Data, "publish", "proofs");

    public async Task Install(string zip, string version, PublishState state)
    {
        KillLeftovers();
        var unzip = job.Add("install-unzip", JobItem.K("Unpack the zip into a new folder"));
        var files = job.Add("install-files", JobItem.K("The release has what it needs, and nothing of the game or of a player"));
        var data = job.Add("install-data", JobItem.K("Give it the game data, like a PC that was set up"));
        var launcher = job.Add("install-launcher", JobItem.K("The launcher opens"));
        var server = job.Add("install-server", JobItem.K("The server starts and answers"));

        var folder = Fresh("install");
        var install = Path.Combine(folder, "install");
        var ok = await Step(unzip, () => Task.FromResult(Unzip(zip, install)));
        ok = ok && await Step(files, () => Task.FromResult(CheckFiles(install, version)));
        ok = ok && await Step(data, () =>
        {
            var seeded = Seed(install);
            if (seeded.Item1) WriteProofSettings(install);   // no Discord presence, search or update check while it is open
            return Task.FromResult(seeded);
        });
        ok = ok && await Step(launcher, () => OpenLauncher(install, launcher));
        ok = ok && await Step(server, () => RunServer(Path.Combine(install, "server"), server, "install-server"));
        Finish(state, version, zip, folder, ok, [unzip, files, data, launcher, server], (v, run) => v.Install = run);
    }

    // Runs one step: its outcome is (passed, text with "{0}" marks, values).
    private async Task<bool> Step(JobItem item, Func<Task<(bool Ok, string Text, string[] Args)>> work)
    {
        job.Token.ThrowIfCancellationRequested();
        job.Set(item, "run");
        var watch = Stopwatch.StartNew();
        try
        {
            var (ok, text, args) = await work();
            item.Seconds = watch.Elapsed.TotalSeconds;
            job.Set(item, ok ? "ok" : "fail", text, args);
            return ok;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            item.Seconds = watch.Elapsed.TotalSeconds;
            job.Set(item, "fail", "{0}", ex.Message);
            return false;
        }
    }

    private void Finish(PublishState state, string version, string zip, string folder, bool ok, JobItem[] items,
        Action<PublishState.VersionState, PublishState.ProofRun> keep)
    {
        KillLeftovers();
        if (ok) Delete(folder);
        var info = new FileInfo(zip);
        state.Change(version, v => keep(v, new PublishState.ProofRun
        {
            At = job.Started,
            Ok = ok,
            Zip = info.Name,
            ZipSize = info.Length,
            ZipAt = info.LastWriteTimeUtc,
            Folder = ok ? null : folder,
            Items = [.. items.Select(i => i.Copy())],
        }));
    }

    // ------------------------------------------------------------------ folders and processes

    // A folder of the proofs, emptied first. Only a folder with this program's mark, or an empty one, is ever deleted.
    private static string Fresh(string name)
    {
        var folder = Path.Combine(Root, name);
        if (Directory.Exists(folder))
        {
            if (!File.Exists(Path.Combine(folder, Mark)) && Directory.EnumerateFileSystemEntries(folder).Any())
                throw new InvalidOperationException(string.Format(Strings.T("{0} is not a folder of this program: move it away."), folder));
            Delete(folder);
        }
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, Mark), "Made by Release Tools for a proof of a release zip. Safe to delete.\n");
        return folder;
    }

    private static void Delete(string folder)
    {
        for (var attempt = 0; ; attempt++)
        {
            try { Directory.Delete(folder, true); return; }
            catch (DirectoryNotFoundException) { return; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt >= 10) return;   // the next run tries again, and says so if it cannot
                Thread.Sleep(500);
            }
        }
    }

    // Launchers and servers this program left running from its proof folders (a stopped proof): only those.
    public static void KillLeftovers()
    {
        foreach (var name in new[] { "SteambirdsLauncher", "SteambirdsServer" })
            foreach (var process in Process.GetProcessesByName(name))
                using (process)
                    if (PathOf(process) is { } path && path.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        Processes.Kill(process);
    }

    private static string? PathOf(Process process)
    {
        try { return process.MainModule?.FileName; }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException) { return null; }
    }

    // ------------------------------------------------------------------ the zip

    // The folder of the zip that holds everything (the one with SteambirdsLauncher.exe), as the launcher's updater finds it.
    private static string PackageRoot(ZipArchive zip)
    {
        var exe = zip.Entries.Where(e => e.Name.Equals("SteambirdsLauncher.exe", StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => e.FullName.Count(c => c is '/' or '\\')).FirstOrDefault()
            ?? throw new InvalidDataException(Strings.T("The zip has no SteambirdsLauncher.exe: it is not a release."));
        var name = exe.FullName.Replace('\\', '/');
        return name[..(name.LastIndexOf('/') + 1)];
    }

    private (bool, string, string[]) Unzip(string zip, string install)
    {
        using var archive = ZipFile.OpenRead(zip);
        var root = PackageRoot(archive);
        var prefix = Path.GetFullPath(install) + Path.DirectorySeparatorChar;
        int count = 0;
        long bytes = 0;
        foreach (var entry in archive.Entries)
        {
            job.Token.ThrowIfCancellationRequested();
            var name = entry.FullName.Replace('\\', '/');
            if (name.EndsWith('/') || !name.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
            var target = Path.GetFullPath(Path.Combine(install, name[root.Length..]));
            if (!target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(name);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, true);
            count++;
            bytes += entry.Length;
        }
        return (count > 0, JobItem.K("{0} files, {1} MB"), [count.ToString(), (bytes / 1048576.0).ToString("0")]);
    }

    private static string LauncherVersion(string install)
    {
        var info = FileVersionInfo.GetVersionInfo(Path.Combine(install, "SteambirdsLauncher.exe"));
        return (info.ProductVersion ?? info.FileVersion ?? "?").Split('+')[0];
    }

    private static (bool, string, string[]) CheckFiles(string install, string version)
    {
        var missing = new[] { "SteambirdsLauncher.exe", @"server\SteambirdsServer.exe", "SteambirdsGameFiles.exe", "recomplauncher.json", @"server\defaults\release-content.txt" }
            .Where(f => !File.Exists(Path.Combine(install, f))).ToList();
        if (missing.Count > 0) return (false, JobItem.K("Missing: {0}"), [string.Join(", ", missing)]);
        var forbidden = ForbiddenFiles(install);
        if (forbidden.Count > 0) return (false, JobItem.K("Files that must not be in a release: {0}"), [string.Join(", ", forbidden.Take(6))]);
        var found = LauncherVersion(install);
        return found == version
            ? (true, JobItem.K("The launcher inside says {0}"), [found])
            : (false, JobItem.K("The launcher inside says {0}, not {1}"), [found, version]);
    }

    // The rules of "Build launcher release.ps1", checked again on the zip itself.
    private static List<string> ForbiddenFiles(string install)
    {
        string[] names = ["configBinary", "ground_assets.txt", "thumbs.json", "item_catalog.json", "item_catalog.md", "account.json",
            "inventory.json", "acceptances.json", "launcher.json", "server-report.txt", "discord.json", "discord-status.json"];
        string[] extensions = [".assets", ".ress", ".resource", ".bundle", ".unity3d", ".ogg", ".wav", ".glb", ".fbx", ".png", ".jpg", ".pdb", ".log"];
        string[] folders = ["accounts", "maptest", "data", "catalog", "client-uploads", "death-clips", "truth", "_backup", "logs", "editor-assets", "BepInEx"];
        var found = new List<string>();
        foreach (var file in Directory.EnumerateFiles(install, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(install, file);
            var parts = relative.Split('\\');
            var name = parts[^1];
            var badDll = name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) &&
                         !relative.Equals(@"plugin\QuieterPlugin.dll", StringComparison.OrdinalIgnoreCase) &&
                         !relative.Equals(@"plugin\SteambirdsExport.dll", StringComparison.OrdinalIgnoreCase);
            if (parts[..^1].Any(p => folders.Contains(p, StringComparer.OrdinalIgnoreCase)) ||
                names.Contains(name, StringComparer.OrdinalIgnoreCase) || name.EndsWith("_config.txt", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(".missing.json", StringComparison.OrdinalIgnoreCase) || name.StartsWith("SteambirdsReleaseTools", StringComparison.OrdinalIgnoreCase) ||
                extensions.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase) || badDll)
                found.Add(relative);
        }
        return found;
    }

    // ------------------------------------------------------------------ the game data

    private static string? GameFolder()
    {
        const string depot = @"steamapps\content\app_386010\depot_386011";
        var steam = (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string)?.Replace('/', '\\');
        var places = new[] { Environment.GetEnvironmentVariable("STEAMBIRDS_GAME"), steam == null ? null : Path.Combine(steam, depot),
            Path.Combine(@"C:\Program Files (x86)\Steam", depot) };
        return places.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p) && File.Exists(Path.Combine(p, "Steambirds.exe")));
    }

    // Without the game data the launcher opens its first-time setup and waits. The game folder also needs BepInEx.
    private (bool, string, string[]) Seed(string install)
    {
        var game = GameFolder();
        if (game == null || !File.Exists(Path.Combine(game, "BepInEx", "core", "BepInEx.dll")))
            return (false, JobItem.K("The game with its mod loader is needed: set it up once with the launcher."), []);
        var target = Path.Combine(install, "server", "data");
        Directory.CreateDirectory(target);
        var testCopy = Path.Combine(paths.TestCopy, "server", "data");
        foreach (var name in GameData)
        {
            var from = Path.Combine(testCopy, name);
            if (name == "configBinary" && !File.Exists(from)) from = Path.Combine(game, "Steambirds_Data", "StreamingAssets", name);
            if (File.Exists(from)) File.Copy(from, Path.Combine(target, name), true);
        }
        var missing = GameData.Take(2).Where(n => !File.Exists(Path.Combine(target, n))).ToList();
        return missing.Count == 0
            ? (true, JobItem.K("Copied from your testing copy (game data only)"), [])
            : (false, JobItem.K("Missing: {0}. Build the test copy and open the game once."), [string.Join(", ", missing)]);
    }

    // ------------------------------------------------------------------ the launcher and the server

    private async Task<(bool, string, string[])> OpenLauncher(string install, JobItem item)
    {
        var timing = Path.Combine(install, "logs", "startup-timing.txt");
        if (File.Exists(timing)) File.Delete(timing);
        var result = await Processes.Run(Path.Combine(install, "SteambirdsLauncher.exe"), ["--startup-selftest"], install,
            TimeSpan.FromMinutes(3), job.Token, Clean);
        if (result.TimedOut) return (false, JobItem.K("It did not close by itself: a window may be waiting for an answer."), []);
        if (result.Code != 0 || !File.Exists(timing))
        {
            item.Log = SaveLog(item.Id, result.Output);
            return (false, JobItem.K("It closed with an error (code {0})."), [result.Code.ToString()]);
        }
        return (true, JobItem.K("Opened, loaded PLAY and CREATE and closed by itself"), []);
    }

    private async Task<(bool, string, string[])> RunServer(string server, JobItem item, string logName)
    {
        var ports = FreePorts();
        EditNetwork(Path.Combine(server, "network.json"), ports);
        var output = new StringBuilder();
        var answered = false;
        using (var process = Processes.Start(Path.Combine(server, "SteambirdsServer.exe"), [], server, Clean)
                             ?? throw new InvalidOperationException("SteambirdsServer.exe did not start."))
        {
            var reading = Processes.Read(process, output);
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
                var watch = Stopwatch.StartNew();
                while (watch.Elapsed < TimeSpan.FromSeconds(90) && !process.HasExited && !answered)
                {
                    try
                    {
                        using var reply = await http.GetAsync($"http://localhost:{ports[0]}/ozy/alive", job.Token);
                        answered = reply.IsSuccessStatusCode;
                    }
                    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { job.Token.ThrowIfCancellationRequested(); }
                    if (!answered) await Task.Delay(500, job.Token);
                }
                if (answered) await Task.Delay(2000, job.Token);   // the game ports start after the web server
            }
            finally
            {
                if (!process.HasExited) Processes.Kill(process);
            }
            await Task.WhenAny(reading, Task.Delay(1500));
        }

        string text;
        lock (output) text = output.ToString();
        item.Log = SaveLog(logName, text);
        var errors = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => l.Contains("Unhandled exception", StringComparison.OrdinalIgnoreCase) || l.Contains(" ERROR", StringComparison.Ordinal)
                        || l.StartsWith("ERROR", StringComparison.Ordinal)).ToList();
        if (!answered) return (false, JobItem.K("It did not answer. Last line: {0}"), [text.Trim().Split('\n').LastOrDefault()?.Trim() ?? ""]);
        return errors.Count == 0
            ? (true, JobItem.K("Answered on port {0}, this PC only"), [ports[0].ToString()])
            : (false, JobItem.K("Answered, but wrote errors: {0}"), [errors[0]]);
    }

    private string SaveLog(string name, string text)
    {
        Directory.CreateDirectory(LogFolder);
        var file = Path.Combine(LogFolder, name + ".log");
        File.WriteAllText(file, text);
        return file;
    }

    // HTTP, Nexus, tutorial, dungeon, open world, Combat Sim, search, extra Nexus: free ports away from the usual ones.
    private static int[] FreePorts()
    {
        var ports = new List<int>();
        for (var port = 21000 + Environment.ProcessId % 500 * 10; ports.Count < 8; port++)
            if (Free(port)) ports.Add(port);
        return [.. ports];
    }

    private static bool Free(int port)
    {
        try
        {
            var tcp = new TcpListener(IPAddress.Loopback, port);
            tcp.Start();
            tcp.Stop();
            using var udp = new UdpClient(port);
            return true;
        }
        catch (SocketException) { return false; }
    }

    // network.json of the install: other ports and this PC only, so nothing clashes and no one else reaches it.
    private static void EditNetwork(string file, int[] ports, string? serverName = null)
    {
        var text = File.ReadAllText(file);
        string[] keys = ["httpPort", "nexusPort", "tutorialPort", "dungeonPort", "worldPort", "combatSimPort", "searchPort", "extraNexusPort"];
        for (var i = 0; i < keys.Length; i++) text = JsoncEdit.Set(text, [keys[i]], ports[i].ToString()) ?? text;
        text = JsoncEdit.Set(text, ["allowOtherPlayers"], "false") ?? text;
        text = JsoncEdit.Set(text, ["showInServerSearch"], "false") ?? text;
        if (serverName != null) text = JsoncEdit.Set(text, ["serverName"], System.Text.Json.JsonSerializer.Serialize(serverName)) ?? text;
        File.WriteAllText(file, text);
    }
}
