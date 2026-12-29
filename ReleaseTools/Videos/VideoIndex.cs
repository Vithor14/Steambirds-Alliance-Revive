using System.Text;
using System.Text.RegularExpressions;

namespace SteambirdsReleaseTools.Videos;

// docs\video-index.md: where each enemy was filmed, from the readings of the YouTube videos. It goes to the repository, so it
// only lists moments where the game named the enemy on screen (or it said a line of its own), or that you confirmed.
internal static class VideoIndex
{
    private const int MomentsShown = 8;     // of one enemy in one video; the rest are counted

    internal sealed record Moment(double At, string Place);
    internal sealed record InVideo(VideoEntry Video, string Version, List<Moment> Moments);
    internal sealed record Changes(int NewEnemies, int GoneEnemies, int NewVideos, int GoneVideos);

    // For each unit, the videos that show it and the moments in each.
    public static Dictionary<string, List<InVideo>> Sightings(IEnumerable<(VideoEntry Video, Reading Reading)> readings, UnitCatalog units, Barks barks)
    {
        var found = new Dictionary<string, List<InVideo>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (video, reading) in readings)
        {
            var view = Analysis.Build(reading, video, units, barks, out _);
            var confirmed = new HashSet<string>(view.Ok, StringComparer.OrdinalIgnoreCase);
            var last = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            var here = new Dictionary<string, InVideo>(StringComparer.OrdinalIgnoreCase);
            foreach (var frame in view.Frames.Where(f => f.S == "luta"))
                foreach (var group in frame.G)
                {
                    if (units.Get(group.I) is not { } unit || !Told(group, confirmed, view.Checked)) continue;
                    // frames one after the other are one moment
                    var goesOn = last.TryGetValue(unit.Id, out var before) && frame.T - before <= view.Step * 1.5;
                    last[unit.Id] = frame.T;
                    if (goesOn) continue;
                    if (!here.TryGetValue(unit.Id, out var entry))
                    {
                        here[unit.Id] = entry = new InVideo(video, view.GameVersion, []);
                        if (!found.TryGetValue(unit.Id, out var list)) found[unit.Id] = list = [];
                        list.Add(entry);
                    }
                    entry.Moments.Add(new Moment(Math.Floor(frame.T + view.Late), frame.Pl));
                }
        }
        return found;
    }

    // What makes a moment worth listing: your word, or the name or a line of the game with no doubt left.
    private static bool Told(ViewGroup group, IReadOnlySet<string> confirmed, bool checkedVideo) =>
        group.You > 0 || confirmed.Contains(group.I) || !group.D && (checkedVideo || group.Near || group.H is "nome" or "fala");

    public static string Text(Dictionary<string, List<InVideo>> found, UnitCatalog units, Places places)
    {
        var entries = found
            .Select(f => (Unit: units.Get(f.Key)!,
                Videos: f.Value.OrderByDescending(v => v.Moments.Count).ThenBy(v => v.Video.Id, StringComparer.Ordinal).ToList()))
            .OrderBy(e => e.Unit.Label, StringComparer.OrdinalIgnoreCase).ThenBy(e => e.Unit.Id, StringComparer.Ordinal).ToList();

        var md = new StringBuilder();
        md.AppendLine("# Video index").AppendLine();
        md.AppendLine("Where each enemy was filmed, for whoever writes or checks its AI. Written by Release Tools (Zones > Video index)");
        md.AppendLine("from the videos read there: **do not edit by hand**, the next update replaces the file.").AppendLine();
        md.AppendLine("Only moments where the game named the enemy on screen (or it said a line of its own), or that were confirmed by hand,");
        md.AppendLine("are listed. Videos of this project's own game, videos left out and videos without a YouTube link are not. Each time");
        md.AppendLine("opens the video at that second. An older version of the game may show an enemy as it no longer is.").AppendLine();

        md.AppendLine("## By place").AppendLine();
        // two units can carry one name: those are told apart by their ids
        var twice = entries.GroupBy(e => e.Unit.Label).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        string Link(Unit u) => $"[{Escape(u.Label)}{(twice.Contains(u.Label) ? Escape($" ({u.Id})") : "")}](#{Anchor(u)})";
        foreach (var place in places.All)
        {
            var there = entries.Where(e => e.Videos.Any(v => v.Moments.Any(m => m.Place == place.Key))).ToList();
            if (there.Count > 0)
                md.AppendLine($"- **{Escape(place.Name)}:** {string.Join(", ", there.Select(e => Link(e.Unit)))}");
        }

        md.AppendLine().AppendLine("## By enemy");
        foreach (var (unit, videos) in entries)
        {
            md.AppendLine().AppendLine($"### {Escape(unit.Label)} (`{unit.Id}`)").AppendLine();
            var seenIn = videos.SelectMany(v => v.Moments).Select(m => m.Place).ToHashSet();
            var names = places.All.Where(p => seenIn.Contains(p.Key)).Select(p => Escape(p.Name)).ToList();
            if (names.Count > 0) md.AppendLine($"Seen in {string.Join(", ", names)}.").AppendLine();
            foreach (var (video, version, moments) in videos)
            {
                var link = "https://youtu.be/" + video.Id;
                var about = new[]
                {
                    Escape(video.Channel), video.Published?.Year.ToString() ?? "", version.Length > 0 ? "game " + Escape(version) : "",
                }.Where(s => s.Length > 0).ToList();
                var times = string.Join(", ", moments.Take(MomentsShown).Select(m => $"[{Time(m.At)}]({link}?t={(int)m.At})"));
                md.Append($"- [{Escape(video.Title.Length > 0 ? video.Title : video.Id)}]({link})")
                    .Append(about.Count > 0 ? $" ({string.Join(", ", about)})" : "")
                    .Append($": {times}")
                    .AppendLine(moments.Count > MomentsShown ? $" and {moments.Count - MomentsShown} more" : "");
            }
        }
        return md.ToString();
    }

    // What a new text changes in the file, in enemies and videos.
    public static Changes Compare(string before, string after)
    {
        static HashSet<string> Found(string text, string pattern) =>
            Regex.Matches(text, pattern, RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        const string unit = @"^### .*\(`([^`]+)`\)\r?$", video = @"\(https://youtu\.be/([A-Za-z0-9_-]+)\)";
        var (oldUnits, newUnits) = (Found(before, unit), Found(after, unit));
        var (oldVideos, newVideos) = (Found(before, video), Found(after, video));
        return new(newUnits.Except(oldUnits).Count(), oldUnits.Except(newUnits).Count(), newVideos.Except(oldVideos).Count(), oldVideos.Except(newVideos).Count());
    }

    // GitHub's anchor of the unit's heading.
    private static string Anchor(Unit unit) =>
        Regex.Replace($"{unit.Label} ({unit.Id})".ToLowerInvariant(), @"[^\p{L}\p{N} _-]", "").Replace(' ', '-');

    private static string Escape(string text) => Regex.Replace(text.ReplaceLineEndings(" "), @"[\\\[\]*_`<>|]", m => "\\" + m.Value);

    private static string Time(double seconds)
    {
        var time = TimeSpan.FromSeconds(seconds);
        return time.TotalHours >= 1 ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}" : $"{time.Minutes}:{time.Seconds:00}";
    }
}
