using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace SteambirdsReleaseTools.Videos;

// Why a download failed: the video itself (private, gone, members only...), YouTube refusing the program for a while (it
// takes it for a bot, or has had too many requests), the network, the disk, or yt-dlp itself.
internal enum DownloadFault { Video, Refused, Network, Disk, Tool }

internal sealed class DownloadException(DownloadFault fault, string message) : Exception(message)
{
    public DownloadFault Fault { get; } = fault;
}

// yt-dlp of this PC, which downloads a YouTube video for the AIs that need a file of it. Not part of the program: it is
// found where it is installed (winget install yt-dlp.yt-dlp brings ffmpeg and deno with it).
internal static class YtDlp
{
    // At most 720p, in an mp4 the page plays and ffmpeg cuts, as the maintainer's download script takes them.
    public const string Formats = "bv*[height<=720][ext=mp4]+ba[ext=m4a]/b[height<=720][ext=mp4]/bv*[height<=720]+ba/b[height<=720]/b";

    public static string? Program => Ffmpeg.Find("yt-dlp");
    public static bool Available => Program != null && Ffmpeg.Available;

    // A YouTube id, which only a video of the list that is not a file of yours has.
    public static bool IsId(string id) => id.Length == 11 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    // Downloads the video into the folder as <id>.<ext> and returns that file. done is told how far it is (0 to 1) and what
    // it gets: "video", "audio" or "merge". A stop kills yt-dlp and leaves what it got, which the next try goes on from.
    public static async Task<string> Download(string id, string folder, Action<double, string> done, CancellationToken stop)
    {
        var program = Program ?? throw new DownloadException(DownloadFault.Tool,
            Strings.T("yt-dlp is not on this PC: install it (winget install yt-dlp.yt-dlp) and open the program again."));
        var ffmpeg = Ffmpeg.Program ?? throw new DownloadException(DownloadFault.Tool,
            Strings.T("ffmpeg is not on this PC: install it (winget install ffmpeg) and open the program again."));
        Directory.CreateDirectory(folder);
        var start = new ProcessStartInfo(program)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, WorkingDirectory = folder,
        };
        foreach (var arg in new[]
        {
            "--ignore-config", "--no-playlist", "--newline", "--no-colors", "--progress", "--encoding", "utf-8",
            "--progress-template", "download:@%(info.vcodec)s|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s",
            "-f", Formats, "--merge-output-format", "mp4", "--ffmpeg-location", Path.GetDirectoryName(ffmpeg)!,
            "--continue", "--no-mtime", "-P", folder, "-o", "%(id)s.%(ext)s", "--", "https://www.youtube.com/watch?v=" + id,
        }) start.ArgumentList.Add(arg);
        // yt-dlp looks for deno, which it needs for YouTube, on the PATH: installed with it, it is in the same folder.
        start.Environment["PATH"] = Path.GetDirectoryName(program) + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");

        using var process = Process.Start(start) ?? throw new DownloadException(DownloadFault.Tool, Strings.T("yt-dlp did not start."));
        var errors = new StringBuilder();
        double last = -1;
        void Line(string line)
        {
            if (line.StartsWith("[Merger]", StringComparison.Ordinal)) done(0.98, "merge");
            if (!line.StartsWith('@')) return;
            var fields = line[1..].Split('|');
            if (fields.Length < 4) return;
            var total = Number(fields[2]) is var told && told > 0 ? told : Number(fields[3]);
            if (total <= 0) return;
            // Most of it is the video, then the sound.
            var audio = fields[0] == "none";
            var part = Math.Clamp(Number(fields[1]) / total, 0, 1);
            var all = audio ? 0.9 + part * 0.08 : part * 0.9;
            if (Math.Abs(all - last) < 0.002) return;
            last = all;
            done(all, audio ? "audio" : "video");
        }
        async Task Read(StreamReader from, Action<string> each)
        {
            while (await from.ReadLineAsync() is { } line) each(line);
        }

        // Killing the process closes its pipes, which ends the reading.
        await using (stop.Register(() => Kill(process)))
        {
            await Task.WhenAll(Read(process.StandardOutput, Line), Read(process.StandardError, l => errors.AppendLine(l)));
            await process.WaitForExitAsync(CancellationToken.None);
        }
        stop.ThrowIfCancellationRequested();
        if (process.ExitCode != 0) throw Failed(errors.ToString(), process.ExitCode);
        return Found(folder, id) ?? throw new DownloadException(DownloadFault.Tool, Strings.T("yt-dlp said it was done, but there is no file."));
    }

    // The downloaded file of a video in the folder, when it is whole.
    public static string? Found(string folder, string id) => !Directory.Exists(folder) ? null
        : Directory.EnumerateFiles(folder, id + ".*").FirstOrDefault(f => !Partial(f) && File.Exists(f));

    // The whole file is "<id>.<ext>". What yt-dlp and ffmpeg leave while they work has more (.mp4.part, .f137.mp4, .temp.mp4).
    public static bool Partial(string file) => Path.GetFileName(file).Split('.') is not [_, var ext] || ext is "part" or "ytdl";

    private static double Number(string text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : 0;

    private static void Kill(Process process)
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }     // it ended by itself
    }

    // What the last error of yt-dlp says, by kind: what to do next depends on it.
    public static DownloadException Failed(string errors, int code)
    {
        var lines = errors.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        var text = lines.LastOrDefault(l => l.StartsWith("ERROR:", StringComparison.Ordinal))?[6..].Trim()
            ?? lines.LastOrDefault() ?? "yt-dlp: " + code;
        if (text.Length > 400) text = text[..400] + "...";
        bool Says(params string[] words) => words.Any(w => text.Contains(w, StringComparison.OrdinalIgnoreCase));
        var fault =
            Says("not a bot", "HTTP Error 429", "Too Many Requests", "rate-limit", "rate limit") ? DownloadFault.Refused
            : Says("getaddrinfo", "urlopen error", "timed out", "Connection reset", "Connection refused", "Connection aborted",
                "Temporary failure", "Unable to download webpage", "Unable to download API page") ? DownloadFault.Network
            : Says("No space left", "not enough space", "Errno 28") ? DownloadFault.Disk
            : Says("Private video", "Video unavailable", "This video is unavailable", "has been removed", "no longer available",
                "members-only", "available to this channel's members", "Join this channel", "confirm your age", "age-restricted",
                "not available in your country", "Premieres in", "live event will begin", "This live event") ? DownloadFault.Video
            : DownloadFault.Tool;
        return new DownloadException(fault, text);
    }
}
