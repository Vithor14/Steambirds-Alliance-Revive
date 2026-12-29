using SteambirdsReleaseTools.Videos;

namespace SteambirdsReleaseTools;

// docs\video-index.md, written when you ask from the Zones screen: first what it would say and what changes, then the file.
internal sealed partial class Bridge
{
    private object VideoIndexFile(bool write)
    {
        var videos = _videos.Videos.Where(v => v.Off == null && !v.Revive).ToList();
        var readings = videos.Where(v => v.File == null)
            .Select(v => (Video: v, _videos.ViewReading(v.Id).Reading))
            .Where(x => x.Reading != null).Select(x => (x.Video, Reading: x.Reading!));
        var found = VideoIndex.Sightings(readings, _units, _barks);
        var text = VideoIndex.Text(found, _units, _places);

        var file = Path.Combine(_paths.Project, "docs", "video-index.md");
        var before = File.Exists(file) ? File.ReadAllText(file) : null;
        var same = before != null && before.ReplaceLineEndings("\n") == text.ReplaceLineEndings("\n");
        var changes = VideoIndex.Compare(before ?? "", text);
        if (write && found.Count > 0 && !same)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, text);
        }
        var shown = found.Values.SelectMany(v => v).ToList();
        return new
        {
            exists = before != null, same, changes,
            enemies = found.Count, videos = shown.Select(v => v.Video.Id).Distinct().Count(), moments = shown.Sum(v => v.Moments.Count),
            // read videos of your own files: no link to give
            noLink = videos.Count(v => v.File != null && (_videos.HasReading(v.Id, false) || _videos.HasReading(v.Id, true))),
        };
    }
}
