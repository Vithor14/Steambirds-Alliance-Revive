using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace SteambirdsReleaseTools.Videos;

internal sealed record VideoShape(double Seconds, int Width, int Height, string Codec);

// ffmpeg and ffprobe of this PC, for the recordings tested against the ground truth: what they are, copies the page and
// Google take, and the frames of the package for Claude Code. Not part of the program: it is found where it is installed.
internal static class Ffmpeg
{
    public static string? Program => Find("ffmpeg");
    public static bool Available => Program != null && Find("ffprobe") != null;

    // A program of this PC: on the PATH, where winget links what it installs, or ffmpeg's own folder. yt-dlp too (YtDlp.cs).
    public static string? Find(string name)
    {
        var file = name + ".exe";
        var folders = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WinGet", "Links"))
            .Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ffmpeg", "bin"));
        foreach (var folder in folders)
        {
            try
            {
                var path = Path.Combine(folder.Trim('"'), file);
                if (File.Exists(path)) return path;
            }
            catch (ArgumentException) { }
        }
        return null;
    }

    public static async Task<VideoShape> Probe(string file, CancellationToken stop = default)
    {
        var text = await Run(Find("ffprobe") ?? throw Missing(), stop,
            "-v", "error", "-select_streams", "v:0", "-show_entries", "format=duration:stream=width,height,codec_name", "-of", "json", file);
        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;
        double seconds = 0;
        if (root.TryGetProperty("format", out var format) && format.TryGetProperty("duration", out var d))
            double.TryParse(d.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out seconds);
        if (!root.TryGetProperty("streams", out var streams) || streams.GetArrayLength() == 0 || seconds <= 0)
            throw new InvalidOperationException(Strings.T("This file is not a video."));
        var stream = streams[0];
        return new VideoShape(seconds, stream.GetProperty("width").GetInt32(), stream.GetProperty("height").GetInt32(),
            stream.TryGetProperty("codec_name", out var codec) ? codec.GetString() ?? "" : "");
    }

    // The same pictures and sound in an mp4 (an OBS recording in mkv plays in the page only like this).
    public static Task Remux(string source, string target, CancellationToken stop = default) => Into(target, stop, part =>
        ["-i", source, "-map", "0:v:0", "-map", "0:a:0?", "-c", "copy", "-movflags", "+faststart", part]);

    // ffmpeg's "fps" gives each slot the last picture that rounds to it, which by default is half a slot later than its time.
    // Rounding up, the picture of second n is the one on screen at second n.
    public static string Every(string rate) => $"fps={rate}:round=up:start_time=0";

    // What is sent to Google: two frames a second (the times stay), at most 1280 wide, no sound.
    public static Task Proxy(string source, string target, CancellationToken stop = default) => Into(target, stop, part =>
        ["-i", source, "-an", "-vf", Every("2") + ",scale='min(1280,iw)':-2", "-c:v", "libx264", "-preset", "veryfast", "-crf", "26",
         "-pix_fmt", "yuv420p", "-movflags", "+faststart", part]);

    // The first seconds of a video, small, with their sound: what a look for cuts is sent when you have the file.
    public static Task Clip(string source, string target, double seconds, CancellationToken stop = default) => Into(target, stop, part =>
        ["-t", seconds.ToString("0.###", CultureInfo.InvariantCulture), "-i", source, "-vf", "scale='min(960,iw)':-2", "-c:v", "libx264",
         "-preset", "veryfast", "-crf", "28", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "96k", "-movflags", "+faststart", part]);

    // One frame every "step" seconds, named by the second its stretch starts at. The picture is the one of the middle of the
    // stretch (ffmpeg's default rounding), as Google takes them from a video: Reading.PictureLate, so the AIs see the same moments.
    // Frames nothing else is built from are not decoded: the cut is half again as fast, and a picture is at most a few
    // hundredths of a second off.
    // "done" is told the seconds of the video cut so far.
    public static async Task<List<string>> Frames(string source, string folder, int step, int width, CancellationToken stop = default,
        Action<double>? done = null)
    {
        Directory.CreateDirectory(folder);
        foreach (var old in Directory.EnumerateFiles(folder, "*.jpg")) File.Delete(old);
        var start = Start(Program ?? throw Missing(), ["-nostdin", "-v", "error", "-nostats", "-progress", "pipe:1", "-y", "-skip_frame", "noref", "-i", source, "-an",
            "-vf", $"fps=1/{step}:round=near,scale='min({width},iw)':-2", "-q:v", "3", "-start_number", "0", Path.Combine(folder, "raw_%05d.jpg")]);
        using (var process = System.Diagnostics.Process.Start(start) ?? throw Missing())
        {
            using var kill = stop.Register(() => Kill(process));       // also when the window closes
            var errors = process.StandardError.ReadToEndAsync(stop);
            try
            {
                while (await process.StandardOutput.ReadLineAsync(stop) is { } line)
                    if (line.StartsWith("out_time_us=", StringComparison.Ordinal) && long.TryParse(line["out_time_us=".Length..], out var at) && at > 0)
                        done?.Invoke(at / 1_000_000.0);
                await process.WaitForExitAsync(stop);
            }
            catch (OperationCanceledException)
            {
                Kill(process);
                throw;
            }
            stop.ThrowIfCancellationRequested();
            if (process.ExitCode != 0) throw Failed(await errors);
        }
        var names = new List<string>();
        foreach (var raw in Directory.EnumerateFiles(folder, "raw_*.jpg").Order(StringComparer.Ordinal).ToList())
        {
            var number = int.Parse(Path.GetFileNameWithoutExtension(raw)[4..], CultureInfo.InvariantCulture);
            var name = $"t_{number * step:00000}.jpg";
            File.Move(raw, Path.Combine(folder, name), overwrite: true);
            names.Add(name);
        }
        return names;
    }

    // The picture on screen at one second, for the package of a close look.
    public static async Task Frame(string source, double at, string target, int width, CancellationToken stop = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await Run(Program ?? throw Missing(), stop, "-nostdin", "-v", "error", "-y", "-ss", at.ToString("0.###", CultureInfo.InvariantCulture),
            "-i", source, "-frames:v", "1", "-vf", $"scale='min({width},iw)':-2", "-q:v", "3", target);
    }

    // The grey pixels of a stretch of a recording, one frame after the other, through "filter" (what finds the offset of a test).
    public static async Task<byte[]> Gray(string source, double from, double seconds, string filter, CancellationToken stop = default)
    {
        var start = Start(Program ?? throw Missing(),
            ["-nostdin", "-v", "error", "-ss", from.ToString("0.###", CultureInfo.InvariantCulture), "-t", seconds.ToString("0.###", CultureInfo.InvariantCulture),
             "-i", source, "-an", "-vf", filter, "-f", "rawvideo", "-"]);
        using var process = System.Diagnostics.Process.Start(start) ?? throw Missing();
        var errors = process.StandardError.ReadToEndAsync(stop);
        using var pixels = new MemoryStream();
        try
        {
            await process.StandardOutput.BaseStream.CopyToAsync(pixels, stop);
            await process.WaitForExitAsync(stop);
        }
        catch (OperationCanceledException)
        {
            Kill(process);
            throw;
        }
        if (process.ExitCode != 0) throw Failed(await errors);
        return pixels.ToArray();
    }

    // A square cut out of every frame of a stretch (the radar, for a map outline), "rate" of them a second, one after the other
    // as rgb24 bytes; "frame" is awaited before the next one is read, so only what it keeps is in memory.
    public static async Task Squares(string source, double from, double seconds, int rate, int x, int y, int side, Func<byte[], Task> frame,
        CancellationToken stop = default)
    {
        var start = Start(Program ?? throw Missing(),
            ["-nostdin", "-v", "error", "-skip_frame", "noref", "-ss", from.ToString("0.###", CultureInfo.InvariantCulture),
             "-t", seconds.ToString("0.###", CultureInfo.InvariantCulture), "-i", source, "-an",
             "-vf", $"fps={rate},format=rgb24,crop={side}:{side}:{x}:{y}", "-f", "rawvideo", "-"]);
        using var process = System.Diagnostics.Process.Start(start) ?? throw Missing();
        using var kill = stop.Register(() => Kill(process));       // also when the window closes
        var errors = process.StandardError.ReadToEndAsync(stop);
        var pixels = process.StandardOutput.BaseStream;
        try
        {
            while (true)
            {
                var bytes = new byte[side * side * 3];
                var got = await pixels.ReadAtLeastAsync(bytes, bytes.Length, throwOnEndOfStream: false, stop);
                if (got < bytes.Length) break;
                await frame(bytes);
            }
            await process.WaitForExitAsync(stop);
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException)
        {
            Kill(process);
            stop.ThrowIfCancellationRequested();
            throw;
        }
        stop.ThrowIfCancellationRequested();
        if (process.ExitCode != 0) throw Failed(await errors);
    }

    // Written beside and renamed at the end, so a copy that was cut short is never taken for a whole one.
    private static async Task Into(string target, CancellationToken stop, Func<string, string[]> arguments)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var part = target + ".part.mp4";
        await Run(Program ?? throw Missing(), stop, ["-nostdin", "-y", .. arguments(part)]);
        File.Move(part, target, overwrite: true);
    }

    private static InvalidOperationException Missing() =>
        new(Strings.T("ffmpeg is not on this PC: install it (winget install ffmpeg) and open the program again."));

    private static async Task<string> Run(string program, CancellationToken stop, params string[] arguments)
    {
        using var process = System.Diagnostics.Process.Start(Start(program, arguments)) ?? throw Missing();
        using var kill = stop.Register(() => Kill(process));       // also when the window closes
        var output = process.StandardOutput.ReadToEndAsync(stop);
        var errors = process.StandardError.ReadToEndAsync(stop);
        try { await process.WaitForExitAsync(stop); }
        catch (OperationCanceledException)
        {
            Kill(process);
            throw;
        }
        if (process.ExitCode != 0) throw Failed(await errors);
        return await output;
    }

    private static ProcessStartInfo Start(string program, string[] arguments)
    {
        var start = new ProcessStartInfo(program)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        return start;
    }

    private static void Kill(System.Diagnostics.Process process)
    {
        try { process.Kill(entireProcessTree: true); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }

    private static InvalidOperationException Failed(string errors)
    {
        var lines = errors.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new InvalidOperationException(string.Format(Strings.T("ffmpeg failed: {0}"), string.Join(" / ", lines.TakeLast(3))));
    }
}
