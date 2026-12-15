using System.Diagnostics;
using System.Text;
using SteambirdsShared;

namespace SteambirdsGameFiles;

// The server of the package, started only while the game is open for the export, in its map test mode (--test-map, the
// same as the map editor's Play test): it has one map and nothing else, so there is no tutorial and no Rebel City, the
// pilot is a test pilot of server\maptest and the host's accounts are never touched. It listens on this PC only, on the
// ports of Shared\Network\MapTestPorts.cs, so a normal server can run at the same time. The game logs in as in the
// launcher's "This PC": OZY_URL=http://localhost:<port>/ozy and -connecttolocal. A test server already answering on the
// port (the map editor's) is used as it is.
internal sealed class LocalServer : IDisposable
{
    // The map the player flies around while the game gives its files: every terrain of the game, no enemies.
    public const string MapFileName = "map_maker_terrain.json";

    private readonly object gate = new object();
    private Process? process;
    private StreamWriter? output;

    public int HttpPort => MapTestPorts.Http;
    public int NexusPort => MapTestPorts.Nexus;
    public bool StartedHere => process != null;

    // The map file: the one of the server folder, or the copy the release carries in defaults\ when that one was deleted.
    // Null when there is none.
    public static string? FindMap(string serverFolder, string serverProgramFolder)
    {
        string[] places =
        {
            Path.Combine(serverFolder, "maps", MapFileName),
            Path.Combine(serverProgramFolder, SettingsDefaults.FolderName, "maps", MapFileName)
        };
        return places.FirstOrDefault(File.Exists);
    }

    // Does a Steambirds server answer GET /revive/info on the HTTP port of the test server?
    public bool IsAnswering()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            using HttpResponseMessage response = http.GetAsync("http://localhost:" + HttpPort + "/revive/info").GetAwaiter().GetResult();
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    // Starts SteambirdsServer.exe in its folder, with its output in logFile, and waits until it answers.
    // Returns an error or null.
    public string? Start(string serverExe, string serverFolder, string mapFile, string game, string logFile)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(logFile)!);
            output = new StreamWriter(logFile, append: false, new UTF8Encoding(false)) { AutoFlush = true };

            var info = new ProcessStartInfo(serverExe)
            {
                WorkingDirectory = serverFolder,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            info.ArgumentList.Add("--test-map");
            info.ArgumentList.Add(mapFile);
            // The server reads the configBinary of the game and, before the export, the BepInEx folder of the game.
            info.Environment["STEAMBIRDS_GAME"] = game;
            info.Environment["STEAMBIRDS_BEPINEX"] = GameInstallation.BepInExFolder(game);

            process = new Process { StartInfo = info };
            process.OutputDataReceived += (_, e) => WriteOutput(e.Data);
            process.ErrorDataReceived += (_, e) => WriteOutput(e.Data);
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            Stopwatch watch = Stopwatch.StartNew();
            while (watch.Elapsed < TimeSpan.FromSeconds(60))
            {
                if (process.HasExited)
                    return "the server closed right after starting (exit code " + process.ExitCode + "); see " + logFile;
                if (IsAnswering()) return null;
                Thread.Sleep(500);
            }
            return "the server did not answer on port " + HttpPort + " in 60 s; see " + logFile;
        }
        catch (Exception e)
        {
            return e.Message;
        }
    }

    // Closes the server started by the tool (a server that was already running is left alone).
    public void Stop()
    {
        if (process == null) return;
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(10000);
            }
        }
        catch
        {
            // Already closed.
        }
        process.Dispose();
        process = null;
        lock (gate)
        {
            output?.Dispose();
            output = null;
        }
    }

    public void Dispose() => Stop();

    private void WriteOutput(string? line)
    {
        if (line == null) return;
        lock (gate)
        {
            try
            {
                output?.WriteLine(line);
            }
            catch
            {
            }
        }
    }
}
