using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace SteambirdsLauncher.Core;

// A picture of the open world with the server not running. One short run of SteambirdsServer.exe --preview-world writes a
// temporary file (the same shape as world-map.json) and this deletes it. world-map.json itself is not touched: the server
// builds the world again from the seed when it starts.
internal static class WorldMapPreview
{
    // What changes the regions and the spawn sites. The edge and the carrier rings are drawn on top and do not need a new picture.
    public static string PictureSignature()
    {
        string path = WorldOverlaySettings.FilePath;
        if (!File.Exists(path)) return "";
        try
        {
            using JsonDocument document = JsonDocument.Parse(TextFiles.ReadShared(path), JsoncFile.ParseOptions);
            JsonElement root = document.RootElement;
            JsonElement spawn = root.TryGetProperty("spawn", out JsonElement s) && s.ValueKind == JsonValueKind.Object ? s : default;
            JsonElement enemies = root.TryGetProperty("enemies", out JsonElement e) && e.ValueKind == JsonValueKind.Object ? e : default;
            return string.Join("|",
                Raw(root, "seed"), Raw(root, "sizeScale"), Raw(root, "biomeScale"), Raw(root, "biomeSizes"),
                Raw(root, "layout"), Raw(root, "landFraction"),
                Raw(spawn, "x"), Raw(spawn, "y"), Raw(spawn, "rotation"), Raw(spawn, "safeZoneRadius"),
                Raw(enemies, "siteSpacingTiles"), Raw(enemies, "density"), Raw(enemies, "skip"),
                Raw(root, "bossArenas"), Raw(root, "bossArenaSize"), Raw(root, "bossArenaMinDistance"),
                Raw(root, "bossArenaSafeZone"), Raw(root, "bossArenaBosses"));
        }
        catch (Exception)
        {
            return File.GetLastWriteTimeUtc(path).Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    private static string Raw(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out JsonElement value) ? value.GetRawText() : "";

    // Null map and a reason when it failed. Both null when the run was cancelled.
    public static (WorldMapData? Map, string? Error) Run(string gameFolder, CancellationToken cancel)
    {
        if (!File.Exists(LauncherPaths.ServerExe))
            return (null, L.F("The server was not found at:\n{0}", LauncherPaths.ServerExe));

        string output = Path.Combine(Path.GetTempPath(), "steambirds-world-preview-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var info = new ProcessStartInfo(LauncherPaths.ServerExe)
            {
                WorkingDirectory = LauncherPaths.ServerFolder,
                Arguments = "--preview-world \"" + output + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            if (!string.IsNullOrWhiteSpace(gameFolder))
            {
                info.Environment["STEAMBIRDS_GAME"] = gameFolder;
                info.Environment["STEAMBIRDS_BEPINEX"] = GameInstall.BepInExFolder(gameFolder);
            }
            if (LauncherPaths.HasDataFolder)
                info.Environment[SteambirdsShared.DataRoot.EnvironmentVariable] = LauncherPaths.DataFolder;

            using Process process = Process.Start(info) ?? throw new InvalidOperationException(L.T("Windows did not start the process."));
            var log = new StringBuilder();
            process.OutputDataReceived += (_, e) => { if (e.Data != null) lock (log) log.AppendLine(e.Data); };
            process.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (log) log.AppendLine(e.Data); };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            while (!process.WaitForExit(250))
            {
                if (!cancel.IsCancellationRequested) continue;
                try { process.Kill(true); } catch (Exception) { }
                return (null, null);
            }
            if (cancel.IsCancellationRequested) return (null, null);
            if (process.ExitCode == 0 && File.Exists(output))
            {
                WorldMapData? data = WorldMapData.LoadFile(output, out string? error);
                return (data, data == null ? error : null);
            }

            string text;
            lock (log) text = log.ToString().Trim();
            string[] lines = text.Split('\n');
            string tail = string.Join("\n", lines.Skip(Math.Max(0, lines.Length - 6))).Trim();
            return (null, tail.Length > 0 ? tail : L.T("The preview could not be built."));
        }
        catch (Exception e)
        {
            return (null, e.Message);
        }
        finally
        {
            try
            {
                if (File.Exists(output)) File.Delete(output);
            }
            catch (Exception)
            {
                // A leftover temporary file is not the world. The next preview uses another name.
            }
        }
    }
}
