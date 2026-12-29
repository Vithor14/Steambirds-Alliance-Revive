namespace SteambirdsReleaseTools.Videos.Outline;

// The radar's circle in the video, in its pixels.
internal sealed record RadarCircle(double X, double Y, double R)
{
    // Where the game's own interface puts it, which grows with the height of the picture (measured at 1080p).
    public static RadarCircle Usual(int width, int height) => new(width - 100 * height / 1080.0, 99 * height / 1080.0, 80 * height / 1080.0);
}

// Reads the radar out of a video, twice a second, and fits it into the outlines of the places it shows (RadarReader.cs,
// OutlineBuilder.cs). The frames are read on other threads; the rest runs where it was called.
internal static class OutlineJob
{
    public const int Rate = 2;

    public static async Task<List<OutlinePiece>> Run(string file, VideoShape shape, RadarCircle circle, double from, double to,
        Action<double> progress, CancellationToken stop)
    {
        var side = (int)Math.Ceiling(circle.R * 2) + 8 & ~1;
        if (side > shape.Width || side > shape.Height || circle.R < 20) throw new InvalidOperationException(Strings.T("The circle does not fit in the picture."));
        var x = (int)Math.Clamp(Math.Round(circle.X - side / 2.0), 0, shape.Width - side);
        var y = (int)Math.Clamp(Math.Round(circle.Y - side / 2.0), 0, shape.Height - side);
        RadarReader Reader() => new(side, side, circle.X - x, circle.Y - y, circle.R);

        var builder = new OutlineBuilder();
        var waiting = new List<byte[]>();               // frames kept until the grid of the radar is measured
        var probes = new List<byte[]>();
        var probing = Reader();
        double period = 0;
        var done = 0;

        async Task Read(List<byte[]> frames)
        {
            var read = new RadarCells?[frames.Count];
            await Task.Run(() => Parallel.For(0, frames.Count, new ParallelOptions { CancellationToken = stop }, Reader,
                (i, _, reader) =>
                {
                    read[i] = reader.Read(frames[i], period);
                    return reader;
                }, _ => { }), stop);
            foreach (var cells in read) builder.Add(cells, from + done++ / (double)Rate);
            progress(done / (double)Rate);
        }

        async Task Measure()
        {
            if (probes.Count == 0) throw new InvalidOperationException(Strings.T("No radar with walls was found: check that the circle is on the radar and that the video goes into a dungeon."));
            period = await Task.Run(() => RadarReader.FindPeriod(probing, probes, circle.R), stop);
        }

        await Ffmpeg.Squares(file, from, to - from, Rate, x, y, side, async frame =>
        {
            waiting.Add(frame);
            if (period == 0)
            {
                // Frames with walls, whatever their exact grid, to measure it with.
                if (probes.Count < 12 && new[] { 0.93, 1.0, 1.07 }.Any(s => probing.Sharpness(frame, circle.R * RadarReader.PeriodShare * s) > 0.4))
                    probes.Add(frame);
                if (probes.Count < 12)
                {
                    // Before the first one there is nothing to read: those frames only count the time.
                    if (probes.Count == 0 && waiting.Count >= 64)
                    {
                        for (int n = 0; n < waiting.Count; n++) builder.Add(null, from + done++ / (double)Rate);
                        waiting.Clear();
                        progress(done / (double)Rate);
                    }
                    return;
                }
                await Measure();
            }
            if (waiting.Count >= 64)
            {
                await Read(waiting);
                waiting.Clear();
            }
        }, stop);

        if (period == 0) await Measure();
        if (waiting.Count > 0) await Read(waiting);
        return await Task.Run(builder.Finish, stop);
    }
}
