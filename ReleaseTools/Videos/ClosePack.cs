using System.Globalization;
using System.Text;

namespace SteambirdsReleaseTools.Videos;

// The package for Claude Code that writes a unit's AI: its game sheet, where it was seen, what the close look saw, pictures
// from the files of the original game you have and the request itself, in data\packs\<unit>\. You paste the message the
// program copies into Claude Code, which works in the project with them.
internal sealed class ClosePack
{
    private readonly AppPaths _paths;
    private readonly Dossiers _dossiers;
    private readonly CloseStore _looks;
    private readonly Places _places;

    public ClosePack(AppPaths paths, Dossiers dossiers, CloseStore looks, Places places)
    {
        _paths = paths;
        _dossiers = dossiers;
        _looks = looks;
        _places = places;
    }

    public string Folder(string unit) => Path.Combine(_paths.Data, "packs", CloseStore.IsId(unit) ? unit : throw new InvalidOperationException("Not a unit id."));
    public string RequestFile(string unit) => Path.Combine(Folder(unit), "request.md");

    // What the clipboard gets.
    public string Message(string unit) => string.Format(Strings.T("Read the file {0} and do what it asks."), RequestFile(unit));

    // versionOf: the game version a reading saw on the screen of a video ("" when none).
    public async Task Make(string unit, IReadOnlyList<(VideoEntry Video, List<CloseStretch> Stretches)> sightings,
        Func<string, VideoEntry?> videoOf, Func<string, string> versionOf, CancellationToken stop = default)
    {
        var dossier = _dossiers.Of(unit);
        var folder = Folder(unit);
        Directory.CreateDirectory(folder);
        // Only the files this makes are replaced: anything you put beside them stays.
        foreach (var old in new[] { "request.md", "sheet.md", "sightings.md", "closeup.md" }) File.Delete(Path.Combine(folder, old));
        var frames = Path.Combine(folder, "frames");
        if (Directory.Exists(frames))
            foreach (var old in Directory.EnumerateFiles(frames, "f_*.jpg")) File.Delete(old);

        var look = _looks.Load(unit)?.Shown;
        var results = look?.Results ?? [];
        File.WriteAllText(Path.Combine(folder, "sheet.md"), _dossiers.Sheet(dossier));
        File.WriteAllText(Path.Combine(folder, "sightings.md"), Sightings(dossier.Unit, sightings, versionOf));
        var report = results.Count > 0;
        if (report)
            File.WriteAllText(Path.Combine(folder, "closeup.md"), look!.Report(dossier.Unit.Label, r => Named(videoOf(r.Video), r.A)));
        var pictures = report ? await Pictures(look!, videoOf, frames, stop) : 0;

        var from = results.Count > 0 ? Link(videoOf(results[0].Video), results[0].A)
            : sightings.Count > 0 ? Link(sightings[0].Video, sightings[0].Stretches[0].A) : "";
        var own = sightings.Any(s => OwnRecording(s.Video));
        File.WriteAllText(RequestFile(unit), Request(dossier, folder, report, pictures, own, from));
    }

    // A file of yours that is not footage of the original game: it shows the project's own units, so no movement comes from it.
    private static bool OwnRecording(VideoEntry? video) => video is { File: not null, Original: false };

    private string Request(UnitDossier d, string folder, bool report, int pictures, bool own, string basedOn)
    {
        var u = d.Unit;
        var text = new StringBuilder();
        text.Append($"# Write the AI of {u.Label} ({u.Id})\n\n");
        text.Append($"You are in the Steambirds Alliance Revive project ({_paths.Project}). Follow CLAUDE.md and docs\\writing-enemy-ai.md, its " +
            "\"Before you finish\" list included. Talk to Vithor in Brazilian Portuguese; write the files in English.\n");
        text.Append("\n## Read first\n\n");
        text.Append($"- {Path.Combine(folder, "sheet.md")}: the game sheet. Its numbers come from the game's data: never invent others.\n");
        if (report)
            text.Append($"- {Path.Combine(folder, "closeup.md")}: what an AI saw when it watched it closely, with times. Observations, not facts: " +
                "where they contradict the sheet, the sheet wins; where they are unsure and it changes the fight, ask.\n");
        else text.Append("- No close look was run for it yet: the game sheet and the videos are what there is.\n");
        text.Append($"- {Path.Combine(folder, "sightings.md")}: where it shows up in gameplay videos, with each one's year and game version when known. " +
            "The game changed from 2019 to 2021 (docs\\original-game-history.md): when videos disagree about an attack or a rule, the newest wins, " +
            "and the AI's description says which version it follows.\n");
        if (own) text.Append("  Those called your own recording were made on this project: they show what it does now, not the original game. Never take movement or attacks from them.\n");
        if (pictures > 0) text.Append($"- {Path.Combine(folder, "frames")}\\: pictures of the original game at the moments of the report.\n");
        text.Append("- Server\\ai\\README.md: the format of the files.\n");

        text.Append("\n## What the project has\n\n");
        var mine = d.Brains.Where(b => AiRank(b.MadeBy) > 0).OrderByDescending(b => AiRank(b.MadeBy)).ToList();
        if (mine.Count == 0)
        {
            var world = u.Places.Any(p => p.StartsWith("z:", StringComparison.Ordinal));
            var where = world ? "Server\\ai\\brains\\world\\" : $"Server\\ai\\brains\\dungeons\\{u.Places.FirstOrDefault(p => p.StartsWith("d:", StringComparison.Ordinal))?[2..] ?? "<dungeon>"}\\";
            text.Append($"- No AI of its own yet. Make it in {where} (the folder that fits where it lives: {string.Join(", ", u.Places.Select(p => _places.Get(p).Name))}).\n");
        }
        foreach (var brain in mine)
        {
            var how = brain.MadeBy == "batch" ? "made in batch, not reviewed: rewrite this file, keeping its id"
                : "reviewed: ask before changing how it fights";
            text.Append($"- AI {_dossiers.Relative(brain.Path)} ({how}).\n");
        }
        if (mine.Count > 0) text.Append("  Never add a second AI file for the same unit.\n");
        foreach (var original in d.Originals)
            text.Append($"- {_dossiers.Relative(original.Path)}: the original server script of an older version of the game. Do not edit it; keep what still holds.\n");
        foreach (var formation in d.Formations)
            text.Append($"- Formation {_dossiers.Relative(formation.Path)}.\n");

        text.Append("\n## Write\n\n");
        text.Append("- The AI (and its formation, when it fights with others), with \"author\": \"Steambirds Revive\", \"madeBy\": \"assisted\" and \"ready\": false");
        if (basedOn.Length > 0) text.Append($", and \"basedOn\": \"{basedOn}\"");
        text.Append(". Its description says it is a reconstruction from that video.\n");
        text.Append("- Its line in the update notes of the version in progress, then python tools/make_ai_checklist.py.\n");
        text.Append("- Ask before guessing anything that changes how the fight plays. Do not commit or push.\n");
        return text.ToString();
    }

    private static int AiRank(string madeBy) => madeBy switch { "hand" => 4, "assisted" => 3, "batch" => 2, "" => 1, _ => 0 };

    private static string Sightings(Unit unit, IReadOnlyList<(VideoEntry Video, List<CloseStretch> Stretches)> sightings,
        Func<string, string> versionOf)
    {
        var text = new StringBuilder($"# Where {unit.Label} ({unit.Id}) shows up\n");
        if (sightings.Count == 0) text.Append("\nNo video read so far shows it.\n");
        foreach (var (video, stretches) in sightings)
        {
            var (title, where) = Named(video, 0);
            text.Append($"\n## \"{title}\"\n\n{where}\n\n");
            var era = Era(video, versionOf(video.Id));
            if (era.Length > 0) text.Append($"{era}\n\n");
            foreach (var s in stretches)
                text.Append($"- {Prompts.Time(s.A)} to {Prompts.Time(s.B)}{(video.File == null ? ": " + Link(video, s.A) : "")}\n");
        }
        return text.ToString();
    }

    // Which version of the game the video shows, as far as it can be told. A file's own date says nothing about that.
    private static string Era(VideoEntry video, string version)
    {
        var parts = new List<string>();
        if (video.File == null && video.Published is { } date) parts.Add($"Published in {date.Year.ToString(CultureInfo.InvariantCulture)}");
        else if (video.File == null && video.AgeYears >= 1)
            parts.Add($"About {Math.Round(video.AgeYears).ToString(CultureInfo.InvariantCulture)} years old " +
                $"(around {(DateTime.Now.Year - (int)Math.Round(video.AgeYears)).ToString(CultureInfo.InvariantCulture)})");
        if (version.Length > 0) parts.Add($"the screen shows game version {version}");
        if (parts.Count == 0) return "";
        var text = string.Join("; ", parts);
        return char.ToUpperInvariant(text[0]) + text[1..] + ".";
    }

    private static (string Title, string Where) Named(VideoEntry? video, double at) => video == null
        ? ("?", "The video is no longer on the list.")
        : (video.Title, OwnRecording(video) ? $"Your own recording: {video.File}" : video.File != null ? $"A file of the original game: {video.File}" : Link(video, at));

    private static string Link(VideoEntry? video, double at) => video == null ? ""
        : video.File != null ? $"{(video.Original ? "file" : "own recording")} \"{video.Title}\", from {Prompts.Time(at)}"
        : $"https://www.youtube.com/watch?v={video.Id}" + (at >= 1 ? "&t=" + ((int)at).ToString(CultureInfo.InvariantCulture) + "s" : "");

    // Pictures of the original game, from the files you have of it, where a phase starts and a volley goes, so whoever
    // writes the AI sees them too.
    private static async Task<int> Pictures(CloseLook look, Func<string, VideoEntry?> videoOf, string folder, CancellationToken stop)
    {
        if (!Ffmpeg.Available) return 0;
        var moments = look.Results.SelectMany(r => r.Phases.Select(p => p.From + 0.3)
                .Concat(r.Attacks.SelectMany(a => a.Times.Take(2))).Select(t => (r.Video, At: t)))
            .OrderBy(m => m.Video).ThenBy(m => m.At).ToList();
        var made = 0;
        (string Video, double At) last = ("", -10);
        foreach (var moment in moments)
        {
            if (made >= 16) break;
            if (moment.Video == last.Video && moment.At - last.At < 1) continue;
            if (videoOf(moment.Video) is not { } video || OwnRecording(video) || Reader.LocalFileOf(video) is not { } file) continue;
            var tenths = (int)Math.Round(moment.At * 10);
            await Ffmpeg.Frame(file, moment.At, Path.Combine(folder, $"f_{made + 1:00}_{tenths / 600:00}m{tenths / 10 % 60:00}s{tenths % 10}.jpg"), 1280, stop);
            made++;
            last = moment;
        }
        return made;
    }
}
