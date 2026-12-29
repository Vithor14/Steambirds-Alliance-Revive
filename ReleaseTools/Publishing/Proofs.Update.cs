using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace SteambirdsReleaseTools.Publishing;

// The update proof. The previous version is installed and used, then changed the way a player changes it, then updated with its
// own updater (--apply-update, the same one the launcher's Update button runs). The expected result of each file comes from
// Shared\Defaults\ReleaseContent.cs: what the release changes arrives, what the player changed or made stays.
internal sealed partial class Proofs
{
    private const string PlayerName = "ProofPlayer";
    private const string PlayerServerName = "Release proof player";
    private const string PlayerAccount = @"server\accounts\release-proof\proof-note.txt";
    private const string PlayerAi = @"server\ai\brains\generic\proof_player_ai.json";
    private static readonly string[] ContentFolders = ["maps", "ai", "procedural_dungeons", "loot_tables"];

    // Name (relative to server\) -> hash, of the content a release lists.
    private sealed record Content(Dictionary<string, string> Files);

    // The files of the content the player touches. Null: the two releases give no file for that case.
    private sealed class Player
    {
        public string? DeletedKept;       // unchanged by the release, deleted by the player: stays deleted
        public string? EditedKept;        // unchanged by the release, edited by the player: stays edited
        public string? DeletedChanged;    // changed by the release, deleted by the player: comes back
        public string? EditedChanged;     // changed by the release, edited by the player: replaced, their copy in _backup
        public string EditedKeptHash = "";
        public string EditedChangedHash = "";
        public string Progression = "";
        public string HttpPort = "";
    }

    public async Task Update(string oldZip, string newZip, string oldVersion, string newVersion, PublishState state)
    {
        KillLeftovers();
        var install = job.Add("update-old", JobItem.K("Install the previous version in a new folder"));
        var open = job.Add("update-open", JobItem.K("The previous version opens and starts its server"));
        var change = job.Add("update-change", JobItem.K("Change it the way a player would"));
        var apply = job.Add("update-apply", JobItem.K("Update it with its own updater"));
        var mine = job.Add("update-mine", JobItem.K("What was the player's stayed"));
        var release = job.Add("update-release", JobItem.K("What the release brings arrived"));
        var server = job.Add("update-server", JobItem.K("The updated server starts with the player's data"));

        var folder = Fresh("update");
        var target = Path.Combine(folder, "install");
        var serverFolder = Path.Combine(target, "server");
        Content before = new([]), after = new([]);
        var player = new Player();

        var ok = await Step(install, () =>
        {
            var unzipped = Unzip(oldZip, target);
            if (!unzipped.Item1) return Task.FromResult(unzipped);
            var seeded = Seed(target);
            if (!seeded.Item1) return Task.FromResult(seeded);
            WriteProofSettings(target);
            before = ReadContent(oldZip);
            after = ReadContent(newZip);
            return Task.FromResult((true, JobItem.K("Version {0}"), new[] { LauncherVersion(target) }));
        });
        ok = ok && await Step(open, async () =>
        {
            var opened = await OpenLauncher(target, open);
            if (!opened.Item1) return opened;
            var run = await RunServer(serverFolder, open, "update-old-server");
            if (!run.Item1) return run;
            var lost = before.Files.Where(f => HashOf(Path.Combine(serverFolder, f.Key)) != f.Value).Select(f => f.Key).ToList();
            return lost.Count == 0
                ? (true, JobItem.K("Its {0} content files are in place"), [before.Files.Count.ToString()])
                : (false, JobItem.K("Content files missing after the first start: {0}"), [Short(lost)]);
        });
        ok = ok && await Step(change, () => Task.FromResult(ChangeLikeAPlayer(target, before, after, player)));
        ok = ok && await Step(apply, () => Apply(folder, target, newZip, apply));
        if (ok)
        {
            // Both checks run even when the first one fails: the list of what went wrong is what matters.
            var stayed = await Step(mine, () => Task.FromResult(CheckMine(target, player)));
            var arrived = await Step(release, () => Task.FromResult(CheckRelease(target, newZip, newVersion, before, after, player)));
            var started = await Step(server, () => RunServer(serverFolder, server, "update-new-server"));
            ok = stayed && arrived && started;
        }
        Finish(state, newVersion, newZip, folder, ok, [install, open, change, apply, mine, release, server], (v, run) => v.Update = run);
    }

    // launcher.json of a set-up player. No Discord presence, no search of the network and no update question during a proof.
    private static void WriteProofSettings(string install)
    {
        var settings = new
        {
            gameFolder = GameFolder() ?? "",
            playerName = PlayerName,
            discordPresence = false,
            autoSearch = false,
            checkForUpdates = false,
        };
        File.WriteAllText(Path.Combine(install, "launcher.json"), JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
    }

    // ------------------------------------------------------------------ the two releases' content

    private static Content ReadContent(string zip)
    {
        using var archive = ZipFile.OpenRead(zip);
        var root = PackageRoot(archive);
        var entries = archive.Entries.ToDictionary(e => e.FullName.Replace('\\', '/'), e => e, StringComparer.OrdinalIgnoreCase);
        var defaults = root + "server/defaults/";
        if (!entries.TryGetValue(defaults + "release-content.txt", out var list))
            throw new InvalidDataException(string.Format(Strings.T("{0} has no list of its content (release-content.txt)."), Path.GetFileName(zip)));

        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var reader = new StreamReader(list.Open());
        while (reader.ReadLine() is { } line)
        {
            var name = line.Trim().Replace('/', '\\');
            var parts = name.Split('\\');
            if (parts.Length < 2 || name.Contains("..") || !ContentFolders.Contains(parts[0], StringComparer.OrdinalIgnoreCase)
                || parts[^1].Equals("_dungeonhost.json", StringComparison.OrdinalIgnoreCase)) continue;
            if (!entries.TryGetValue(defaults + name.Replace('\\', '/'), out var entry)) continue;
            using var stream = entry.Open();
            using var bytes = new MemoryStream();
            stream.CopyTo(bytes);
            files[name] = HashOfText(bytes.ToArray());
        }
        return new Content(files);
    }

    // The launcher's own rule: the same text with other line ends or a BOM is the same file.
    private static string HashOfText(byte[] bytes)
    {
        var start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
        var plain = new byte[bytes.Length - start];
        var length = 0;
        for (var i = start; i < bytes.Length; i++)
        {
            if (bytes[i] == '\r' && i + 1 < bytes.Length && bytes[i + 1] == '\n') continue;
            plain[length++] = bytes[i];
        }
        return Convert.ToHexString(SHA256.HashData(plain.AsSpan(0, length)));
    }

    private static string? HashOf(string file) => File.Exists(file) ? HashOfText(File.ReadAllBytes(file)) : null;

    private static string Short(List<string> names) =>
        string.Join(", ", names.Take(4)) + (names.Count > 4 ? ", +" + (names.Count - 4) : "");

    // ------------------------------------------------------------------ the player

    private (bool, string, string[]) ChangeLikeAPlayer(string install, Content before, Content after, Player player)
    {
        var server = Path.Combine(install, "server");
        // A file a setting names (a dungeon's map, an AI of a unit) is not deleted: the server would miss it.
        var settings = string.Join('\n', Directory.GetFiles(server, "*.json").Select(File.ReadAllText));
        var shared = before.Files.Keys.Where(after.Files.ContainsKey).ToList();
        int Rank(string name) => name.StartsWith("maps\\", StringComparison.OrdinalIgnoreCase) ? 0
            : name.StartsWith("loot_tables\\", StringComparison.OrdinalIgnoreCase) ? 1
            : name.StartsWith("procedural_dungeons\\", StringComparison.OrdinalIgnoreCase) ? 2 : 3;
        var same = shared.Where(n => before.Files[n] == after.Files[n] && n.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            .OrderBy(Rank).ThenBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        var changed = shared.Where(n => before.Files[n] != after.Files[n]).OrderBy(Rank).ThenBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();

        player.DeletedKept = same.FirstOrDefault(n => !settings.Contains(Path.GetFileNameWithoutExtension(n), StringComparison.OrdinalIgnoreCase));
        player.EditedKept = same.FirstOrDefault(n => n != player.DeletedKept);
        player.EditedChanged = changed.FirstOrDefault();
        player.DeletedChanged = changed.Skip(1).FirstOrDefault();

        foreach (var name in new[] { player.DeletedKept, player.DeletedChanged }.OfType<string>())
            File.Delete(Path.Combine(server, name));
        // An edit that keeps the file readable for the server: empty lines at its end.
        foreach (var name in new[] { player.EditedKept, player.EditedChanged }.OfType<string>())
            File.AppendAllText(Path.Combine(server, name), "\n\n");
        if (player.EditedKept != null) player.EditedKeptHash = HashOf(Path.Combine(server, player.EditedKept))!;
        if (player.EditedChanged != null) player.EditedChangedHash = HashOf(Path.Combine(server, player.EditedChanged))!;

        // Settings, an account and an AI of the player's own.
        var network = Path.Combine(server, "network.json");
        var text = File.ReadAllText(network);
        player.HttpPort = JsoncEdit.Raw(text, ["httpPort"]) ?? "";
        File.WriteAllText(network, JsoncEdit.Set(text, ["serverName"], JsonSerializer.Serialize(PlayerServerName)) ?? text);
        var progression = Path.Combine(server, "progression.json");
        if (File.Exists(progression))
        {
            var content = File.ReadAllText(progression);
            player.Progression = JsoncEdit.Raw(content, ["hangarSlots"]) == "9" ? "8" : "9";
            File.WriteAllText(progression, JsoncEdit.Set(content, ["hangarSlots"], player.Progression) ?? content);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(install, PlayerAccount))!);
        File.WriteAllText(Path.Combine(install, PlayerAccount), "An account file of the update proof.\n");
        var brain = Directory.EnumerateFiles(Path.Combine(server, "ai", "brains"), "*.json", SearchOption.AllDirectories).Order().FirstOrDefault();
        if (brain != null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(install, PlayerAi))!);
            File.Copy(brain, Path.Combine(install, PlayerAi), true);
        }

        var touched = new[] { player.DeletedKept, player.EditedKept, player.DeletedChanged, player.EditedChanged }.Count(n => n != null);
        return (true, JobItem.K("Settings, a server name, an account, an AI of their own and {0} files of the release"), [touched.ToString()]);
    }

    // ------------------------------------------------------------------ the update

    private async Task<(bool, string, string[])> Apply(string folder, string install, string newZip, JobItem item)
    {
        // As the launcher does: a copy of the old launcher applies the zip from outside the install.
        var helper = Path.Combine(folder, "helper");
        Directory.CreateDirectory(helper);
        var helperExe = Path.Combine(helper, "SteambirdsLauncher.exe");
        File.Copy(Path.Combine(install, "SteambirdsLauncher.exe"), helperExe, true);
        var zipCopy = Path.Combine(helper, Path.GetFileName(newZip));   // the updater deletes the zip it applied
        File.Copy(newZip, zipCopy, true);
        var request = Path.Combine(helper, "apply.json");
        File.WriteAllText(request, JsonSerializer.Serialize(new { Zip = zipCopy, Install = install, Data = "", Pid = int.MaxValue }));
        var log = Path.Combine(install, "logs", "launcher-update.txt");

        using (var process = Processes.Start(helperExe, ["--apply-update", request], helper, Clean)
                             ?? throw new InvalidOperationException("The updater did not start."))
        {
            _ = Processes.Read(process, new System.Text.StringBuilder());
            var watch = Stopwatch.StartNew();
            try
            {
                while (!process.HasExited)
                {
                    // A failed update shows a dialog and waits: read the log instead of waiting for the click. No log line
                    // at all after a while is a failure before it could write one.
                    var written = LastLines(log);
                    if (written.Any(l => l.Contains("  failed: ", StringComparison.Ordinal))) break;
                    if (watch.Elapsed > TimeSpan.FromMinutes(written.Count == 0 ? 1 : 5)) break;
                    await Task.Delay(400, job.Token);
                }
            }
            finally
            {
                if (!process.HasExited) Processes.Kill(process);
            }
        }

        var lines = LastLines(log);
        item.Log = SaveLog("update-apply", string.Join('\n', lines));
        var failed = lines.LastOrDefault(l => l.Contains("  failed: ", StringComparison.Ordinal));
        if (failed != null) return (false, "{0}", [failed[(failed.IndexOf("failed: ", StringComparison.Ordinal) + 8)..]]);
        var summary = lines.Select(l => System.Text.RegularExpressions.Regex.Match(l, @"updated (\d+) files; left (\d+) player files alone"))
            .LastOrDefault(m => m.Success);
        if (summary == null || !lines.Any(l => l.EndsWith("  applied", StringComparison.Ordinal)))
            return (false, JobItem.K("The updater did not finish (see its log)."), []);

        // The updater then opens the new launcher, which brings the release's content as it starts. Wait for its window.
        var window = false;
        var opening = Stopwatch.StartNew();
        while (opening.Elapsed < TimeSpan.FromSeconds(90) && !window)
        {
            await Task.Delay(500, job.Token);
            foreach (var launcher in Process.GetProcessesByName("SteambirdsLauncher"))
                using (launcher)
                    if (PathOf(launcher)?.StartsWith(install + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) == true)
                        window |= launcher.MainWindowHandle != IntPtr.Zero;
        }
        if (window) await Task.Delay(3000, job.Token);
        KillLeftovers();
        return window
            ? (true, JobItem.K("{0} files updated, {1} of the player left alone, and the new launcher opened"), [summary.Groups[1].Value, summary.Groups[2].Value])
            : (false, JobItem.K("The new launcher did not open after the update."), []);
    }

    private static List<string> LastLines(string file)
    {
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }

    // ------------------------------------------------------------------ the results

    private static (bool, string, string[]) CheckMine(string install, Player player)
    {
        var server = Path.Combine(install, "server");
        var lost = new List<string>();
        var checks = 0;
        void Expect(bool kept, string what)
        {
            checks++;
            if (!kept) lost.Add(what);
        }
        static string Read(string file) => File.Exists(file) ? File.ReadAllText(file) : "";

        var network = Read(Path.Combine(server, "network.json"));
        Expect(JsoncEdit.Raw(network, ["serverName"]) == JsonSerializer.Serialize(PlayerServerName), "network.json: serverName");
        Expect(JsoncEdit.Raw(network, ["httpPort"]) == player.HttpPort, "network.json: httpPort");
        if (player.Progression.Length > 0)
            Expect(JsoncEdit.Raw(Read(Path.Combine(server, "progression.json")), ["hangarSlots"]) == player.Progression, "progression.json: hangarSlots");
        Expect(Read(Path.Combine(install, "launcher.json")).Contains(PlayerName, StringComparison.Ordinal), "launcher.json");
        Expect(Read(Path.Combine(install, PlayerAccount)).StartsWith("An account file", StringComparison.Ordinal), PlayerAccount);
        Expect(File.Exists(Path.Combine(install, PlayerAi)), PlayerAi);
        if (player.EditedKept != null) Expect(HashOf(Path.Combine(server, player.EditedKept)) == player.EditedKeptHash, player.EditedKept);
        if (player.DeletedKept != null) Expect(!File.Exists(Path.Combine(server, player.DeletedKept)), player.DeletedKept);

        return lost.Count == 0
            ? (true, JobItem.K("Settings, account, their own AI and their changes: {0} of {0} kept"), [checks.ToString()])
            : (false, JobItem.K("Not kept: {0}"), [Short(lost)]);
    }

    private static (bool, string, string[]) CheckRelease(string install, string newZip, string newVersion, Content before, Content after, Player player)
    {
        var server = Path.Combine(install, "server");
        var wrong = new List<string>();
        var version = LauncherVersion(install);
        if (version != newVersion) wrong.Add("launcher " + version);

        // The programs are the new zip's, byte for byte.
        using (var archive = ZipFile.OpenRead(newZip))
        {
            var root = PackageRoot(archive);
            foreach (var name in new[] { "SteambirdsLauncher.exe", "server/SteambirdsServer.exe", "SteambirdsGameFiles.exe", "plugin/QuieterPlugin.dll" })
            {
                var entry = archive.Entries.FirstOrDefault(e => e.FullName.Replace('\\', '/').Equals(root + name, StringComparison.OrdinalIgnoreCase));
                if (entry == null) continue;
                var file = Path.Combine(install, name.Replace('/', '\\'));
                using var stream = entry.Open();
                using var mine = File.Exists(file) ? File.OpenRead(file) : null;
                if (mine == null || !SHA256.HashData(stream).AsSpan().SequenceEqual(SHA256.HashData(mine))) wrong.Add(name);
            }
        }

        foreach (var (name, hash) in after.Files)
        {
            if (name == player.DeletedKept || name == player.EditedKept) continue;   // the player's: checked above
            if (HashOf(Path.Combine(server, name)) != hash) wrong.Add(name);
        }
        var dropped = before.Files.Keys.Where(n => !after.Files.ContainsKey(n)).ToList();
        wrong.AddRange(dropped.Where(n => File.Exists(Path.Combine(server, n))));
        if (player.EditedChanged != null)
        {
            var backups = Path.Combine(server, "_backup");
            var copied = Directory.Exists(backups) && Directory.GetDirectories(backups, "update-*")
                .Any(d => HashOf(Path.Combine(d, player.EditedChanged)) == player.EditedChangedHash);
            if (!copied) wrong.Add("_backup: " + player.EditedChanged);
        }
        wrong.AddRange(Directory.EnumerateFiles(install, "*.update-*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(install, f)));
        if (wrong.Count > 0) return (false, JobItem.K("Not as the release says: {0}"), [Short(wrong)]);

        var added = after.Files.Keys.Count(n => !before.Files.ContainsKey(n));
        var changed = after.Files.Count(f => before.Files.TryGetValue(f.Key, out var old) && old != f.Value);
        return changed + added + dropped.Count == 0
            ? (true, JobItem.K("Programs replaced. This release changes no map, AI, room or loot table"), [])
            : (true, JobItem.K("Programs replaced; content: {0} new, {1} changed, {2} removed"), [added.ToString(), changed.ToString(), dropped.Count.ToString()]);
    }
}
