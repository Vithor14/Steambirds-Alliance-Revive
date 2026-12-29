using System.Text.Json;
using SteambirdsReleaseTools.Videos;
using SteambirdsReleaseTools.Videos.Outline;

namespace SteambirdsReleaseTools;

// Map outlines from a video's radar: where the radar is, the job that reads it, and its pictures.
internal sealed partial class Bridge
{
    private sealed class OutlineRun
    {
        public required string Id { get; init; }
        public required double From { get; init; }
        public required double To { get; init; }
        public CancellationTokenSource Stop { get; } = new();
        public double Done { get; set; }
        public bool Running { get; set; } = true;
        public string Error { get; set; } = "";
    }

    private OutlineRun? _outline;
    private OutlineStore Outlines => _outlines ??= new OutlineStore(_paths.Data);
    private OutlineStore? _outlines;
    private string RadarFile => Path.Combine(_paths.Data, "videos", "outlines", "radar.json");

    private async Task<object?> Outline(string command, JsonElement args)
    {
        var id = Text(args, "id");
        switch (command)
        {
            case "outlineInfo": return await OutlineInfo(id);
            case "outlineBuild": return await OutlineStart(id, args);
            case "outlineCancel":
                _outline?.Stop.Cancel();
                return OutlineState(_outline?.Id ?? id);
            case "outlineOpen":
                var folder = Outlines.Folder(id);
                if (!Directory.Exists(folder)) throw new InvalidOperationException(Strings.T("That is not there yet."));
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder) { UseShellExecute = true });
                return true;
            case "outlinePath": return Path.Combine(Outlines.Folder(id), $"piece-{(int)Num(args, "n")}.png");
            default: throw new InvalidOperationException("Unknown command.");
        }
    }

    private async Task<object> OutlineInfo(string id)
    {
        var video = _videos.Find(id) ?? throw new InvalidOperationException(Strings.T("This video is not on the list."));
        var file = Reader.LocalFileOf(video);
        VideoShape? shape = null;
        var problem = "";
        if (file != null)
        {
            try { shape = await Ffmpeg.Probe(file); }
            catch (InvalidOperationException ex) { problem = ex.Message; }
        }
        object? circle = null;
        if (shape != null)
        {
            var kept = SavedCircle(shape.Width, shape.Height);
            var at = kept ?? RadarCircle.Usual(shape.Width, shape.Height);
            circle = new { at.X, at.Y, at.R, usual = kept == null };
        }
        return new
        {
            id, video.Title, url = file == null ? null : MapFile(file), problem,
            width = shape?.Width ?? 0, height = shape?.Height ?? 0, seconds = shape?.Seconds ?? 0, circle,
            job = OutlineState(id),
        };
    }

    // The circle you set last, kept as shares of the picture's height (from the right for x): it fits other resolutions.
    private RadarCircle? SavedCircle(int width, int height)
    {
        try
        {
            if (!File.Exists(RadarFile) || JsonSerializer.Deserialize<double[]>(File.ReadAllText(RadarFile)) is not { Length: 3 } s) return null;
            return new RadarCircle(width - s[0] * height, s[1] * height, s[2] * height);
        }
        catch (Exception ex) when (ex is IOException or JsonException) { return null; }
    }

    private async Task<object> OutlineStart(string id, JsonElement args)
    {
        var video = _videos.Find(id) ?? throw new InvalidOperationException(Strings.T("This video is not on the list."));
        var file = Reader.LocalFileOf(video) ?? throw new InvalidOperationException(Strings.T("The video file is no longer there."));
        if (_outline is { Running: true }) throw new InvalidOperationException(Strings.T("An outline is already being made."));
        var shape = await Ffmpeg.Probe(file);
        var circle = new RadarCircle(Num(args, "cx"), Num(args, "cy"), Num(args, "r"));
        var from = Math.Clamp(Num(args, "from"), 0, shape.Seconds);
        var to = Num(args, "to") is var t && t > from ? Math.Min(t, shape.Seconds) : shape.Seconds;
        Directory.CreateDirectory(Path.GetDirectoryName(RadarFile)!);
        File.WriteAllText(RadarFile, JsonSerializer.Serialize(new[] { (shape.Width - circle.X) / shape.Height, circle.Y / shape.Height, circle.R / shape.Height }));

        var run = _outline = new OutlineRun { Id = id, From = from, To = to };
        _ = RunOutline(run, video, file, shape, circle);
        return OutlineState(id);
    }

    private async Task RunOutline(OutlineRun run, VideoEntry video, string file, VideoShape shape, RadarCircle circle)
    {
        try
        {
            var told = 0L;
            var pieces = await OutlineJob.Run(file, shape, circle, run.From, run.To, done =>
            {
                run.Done = done;
                if (Environment.TickCount64 - told < 400) return;
                told = Environment.TickCount64;
                Event("outline", OutlineState(run.Id));
            }, run.Stop.Token);
            if (pieces.Count == 0) throw new InvalidOperationException(Strings.T("No outline came out: the radar showed too few walls."));
            Outlines.Save(video, run.From, run.To, pieces, PlaceNames(video));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            run.Error = ex.Message;
        }
        run.Running = false;
        Event("outline", OutlineState(run.Id));
    }

    // The place each piece shows, from the video's reading: the one named most at its times, "" without a reading.
    private Func<OutlinePiece, string> PlaceNames(VideoEntry video)
    {
        var (reading, _) = _videos.ViewReading(video.Id);
        if (reading == null) return _ => "";
        var frames = Analysis.Build(reading, video, _units, _barks, out _).Frames.Where(f => f.S == "luta" && f.Pl.Length > 0).ToList();
        return piece => frames.Where(f => piece.Times.Any(t => f.T >= t.From && f.T <= t.To)).GroupBy(f => f.Pl)
            .OrderByDescending(g => g.Count()).Select(g => _places.Get(g.Key).Name).FirstOrDefault() ?? "";
    }

    // The job of this video (when it is the running or the last one) and its saved pieces, with their pictures.
    private object OutlineState(string id)
    {
        var run = _outline?.Id == id ? _outline : null;
        var record = run is { Running: true } ? null : Outlines.Load(id);
        return new
        {
            id,
            busy = _outline is { Running: true } ? _outline.Id : "",
            running = run?.Running ?? false,
            done = run == null ? 0 : run.Done,
            total = run == null ? 0 : run.To - run.From,
            error = run?.Error ?? "",
            made = record?.Made,
            from = record?.From ?? 0,
            to = record?.To ?? 0,
            pieces = record?.Pieces.Select(p => new
            {
                p.N, p.Width, p.Height, p.Walls, p.From, p.To, p.Place,
                picture = Outlines.Picture(id, p.N) is { } png ? "data:image/png;base64," + Convert.ToBase64String(png) : null,
            }).ToList(),
        };
    }
}
