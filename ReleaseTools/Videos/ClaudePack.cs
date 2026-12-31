using System.Globalization;
using System.Text;
using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos;

// The second AI of a test: Claude Code, on the maintainer's subscription. The program puts the frames, the photo sheets and
// the request in a folder of its own; Claude Code is asked (by a message you paste) to write answer.json there, and the
// program reads it back as that AI's reading. The truth is in another folder, and the request says to read only this one.
internal sealed class ClaudePack
{
    public const int FrameWidth = 960;

    private readonly TrialStore _trials;
    private readonly PhotoSheets _sheets;
    private readonly Places _places;
    private readonly UnitCatalog _units;

    public ClaudePack(TrialStore trials, PhotoSheets sheets, Places places, UnitCatalog units)
    {
        _trials = trials;
        _sheets = sheets;
        _places = places;
        _units = units;
    }

    public string RequestFile(string id) => Path.Combine(_trials.PackFolder(id), "request.md");
    public string AnswerFile(string id) => Path.Combine(_trials.PackFolder(id), "answer.json");
    public bool Made(string id) => File.Exists(RequestFile(id));

    public async Task Make(Trial trial, int step, CancellationToken stop = default)
    {
        var folder = _trials.PackFolder(trial.Id);
        var frames = await Ffmpeg.Frames(trial.File, Path.Combine(folder, "frames"), step, FrameWidth, stop);
        // An old answer is for other frames: it goes.
        if (File.Exists(AnswerFile(trial.Id))) File.Delete(AnswerFile(trial.Id));

        var (numbers, names) = await _sheets.OneAtATime(() => WriteSheets(Path.Combine(folder, "sheets")), stop);
        TextFiles.WriteAtomic(_trials.NumbersPath(trial.Id), JsonSerializer.Serialize(numbers), withBom: false);
        File.WriteAllText(RequestFile(trial.Id), Request(frames.Count, step, names, null));
    }

    // The triage of a video of the queue, by an agent: what each frame shows, from grids of small frames.
    public static string TriageRequest(IReadOnlyList<string> grids, IEnumerable<string> places, bool ground) => string.Join("\n",
        "# What each frame shows",
        "",
        "Tell what each frame of a gameplay video of Steambirds Alliance, a top-down aerial shooter, shows, so the fights can be",
        "found. **Read only the files of this folder.** Do not open any other file of the project.",
        "",
        "## Files",
        "",
        "- `grids/`: pictures of up to four frames, left to right, top to bottom, each with its time in the corner. Read all of",
        "  these, each once: " + string.Join(", ", grids.Select(g => $"`grids/{g}`")) + ".",
        ground ? "- `ground.png`: the floor of each open world zone, numbered." : "",
        "",
        "## The answer",
        "",
        "Answer with only this JSON as your last message, without any other text (do not write files), one entry for every frame:",
        "",
        "```json",
        "{\"frames\":[{\"time\":\"00:05\",\"scene\":\"fight\",\"place\":\"none\",\"ground\":0}]}",
        "```",
        "",
        "- `scene`: \"fight\" (the game seen from above; a menu or panel over it with enemies still visible is still a fight), \"nexus\"",
        "  (Rebel City, the hub town), \"menu\", \"loading\" or \"other\".",
        "- `place`: the zone or dungeon only when its name is written on screen, one of: " + string.Join("; ", places) + ". Else \"none\".",
        ground ? "- `ground`: for a fight in the open world with no place name on screen, the number on `ground.png` of the zone whose floor\n" +
                 "  looks most like it; 0 when you cannot tell." : "- `ground`: 0.");

    // Every place's photo sheet with an index, for someone who opens only the ones that matter; the numbers of the
    // photos and the names of the places.
    public (Dictionary<int, List<string>> Numbers, List<string> Places) WriteSheets(string sheetFolder)
    {
        if (_units.All.Count == 0) throw new InvalidOperationException(_units.Problem.Length > 0 ? Strings.T(_units.Problem) : Strings.T("There are no unit pictures on this PC yet."));
        var places = _places.All.Where(p => p.Kind != "event").ToList();
        var sheets = _sheets.Each(places.Select(p => p.Key).ToList());
        Directory.CreateDirectory(sheetFolder);
        foreach (var old in Directory.EnumerateFiles(sheetFolder)) File.Delete(old);
        var index = new StringBuilder("# The places and their photo sheets\n\nEach photo is one enemy seen from above, pointing up. The number is what you answer in \"photo\".\n");
        var numbers = new Dictionary<int, List<string>>();
        for (var i = 0; i < sheets.Count; i++)
        {
            var place = _places.Get(sheets[i].Place);
            var name = $"{i + 1:00}-{Slug(place.Name)}.png";
            File.WriteAllBytes(Path.Combine(sheetFolder, name), sheets[i].Png);
            index.Append($"\n## {place.Name}{(place.Kind == "zone" ? " (open world zone)" : "")}: {name}\n\n{sheets[i].Legend}\n");
            foreach (var look in sheets[i].Looks)
            {
                if (!numbers.TryGetValue(look.No, out var ids)) numbers[look.No] = ids = [];
                ids.AddRange(look.Units.Where(u => !ids.Contains(u)));
            }
        }
        if (_sheets.Loot() is { } loot)
        {
            File.WriteAllBytes(Path.Combine(sheetFolder, "loot.png"), loot);
            index.Append("\n## Loot on the ground (not enemies): loot.png\n\nOpen it once. Nothing on it is ever listed.\n");
        }
        File.WriteAllText(Path.Combine(sheetFolder, "index.md"), index.ToString());
        return (numbers, places.Select(p => p.Name).Distinct().ToList());
    }

    // "only": the frames a run of the program reads, answering with the JSON itself; null: a paste, all the frames,
    // answering in answer.json. "queue": a video of the queue instead of a test against the ground truth.
    public static string Request(int frames, int step, IEnumerable<string> places, IReadOnlyList<string>? only, bool queue = false) => string.Join("\n",
        "# Which enemies are on screen",
        "",
        queue ? "Read the frames of a gameplay video of Steambirds Alliance, a top-down aerial shooter, and write down the enemies on each"
            : "You are a second AI in a test: read the frames of a recording of Steambirds Alliance, a top-down aerial shooter (a community",
        queue ? "one. Your answer is what the program knows of the video: write only what you see."
            : "revival of the game), and write down the enemies on each one. Your answer is compared with what the server knows was there.",
        "",
        queue ? "**Read only the files of this folder.** Do not open any other file of the project."
            : "**Read only the files of this folder.** Do not open any other file of the project: it would spoil the test.",
        "",
        "## Files",
        "",
        $"- `frames/`: {frames} pictures, one every {step} seconds. The name is the second of the video: `t_00065.jpg` is 01:05.",
        only == null ? "- Read every one of them." : "- **Read only these ones**, all of them: " + string.Join(", ", only.Select(f => $"`frames/{f}`")) + ".",
        "- `sheets/index.md`: the places of the game and their numbered photo sheets (`sheets/*.png`). Open the sheets of the places",
        "  you see named on screen; when no name is on screen, open the ones that fit the ground and the enemies.",
        "",
        "## Rules",
        "",
        "- The player's own plane stays in the middle of the screen: never list it, nor other players' planes, bullets, explosions,",
        "  buildings, walls, decoration or pickups. Enemies are the planes, turrets, creatures and bosses that fight the player.",
        "- " + Prompts.Loot,
        "  When `sheets/loot.png` is there, it shows what loot looks like: **open it once before the frames**.",
        "- A portrait in a round frame with an arrow, often beside the word \"Target\" or a name, points to something off the",
        "  screen: do not list it. Nothing on the minimap, the quest list or the chat is an enemy either.",
        "- A name written above or near an enemy is the best clue, better than its look. In the game the enemies turn to where they",
        "  fly, and several of one kind are often on screen together.",
        "- When you are not sure, give a low \"sure\" and the other numbers it could be. Never invent an enemy that is not there.",
        "- Look at every frame, even when it looks like the one before. Do not skip and do not guess from the neighbours.",
        "",
        "## The answer",
        "",
        only == null ? "Write `answer.json` in this folder, one entry for every frame, in order:"
            : "Answer with only this JSON as your last message, without any other text (do not write files), one entry for every frame you were asked, in order:",
        "",
        "```json",
        "{\"version\":\"\",\"frames\":[{\"time\":\"00:05\",\"scene\":\"fight\",\"place\":\"none\",\"texts\":[],",
        "  \"units\":[{\"photo\":3,\"name\":\"\",\"at\":[{\"x\":500,\"y\":300}],\"sure\":80,\"or_photo\":[]}]}]}",
        "```",
        "",
        "- `time`: MM:SS of the video.",
        "- `scene`: \"fight\" (the game seen from above; a menu or panel over it with enemies still visible is still a fight), \"nexus\"",
        "  (Rebel City, the hub town), \"menu\", \"loading\" or \"other\".",
        "- `place`: only when its name is written on screen, one of: " + string.Join("; ", places) + ". Else \"none\".",
        "- `texts`: lines written on screen that name a place, an enemy or a boss, or that a character says. Not the numbers of the HUD.",
        "- `units`: one entry for each kind of enemy in the frame: `photo` (its number on the sheets, 0 if none looks like it), `name`",
        "  (the name written by it, else \"\"), `at` (the centre of each enemy of that kind, x 0 to 1000 from the left and y 0 to 1000",
        "  from the top), `sure` (0 to 100), `or_photo` (other numbers it could be).",
        "- `version`: the game's version number when it is written on screen, else \"\".",
        only == null ? "\nWhen it is done, say only how many frames you wrote." : "",
        "");

    private static string Slug(string name) => string.Join("-", new string(name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray())
        .Split(' ', StringSplitOptions.RemoveEmptyEntries));

    // answer.json as a reading; null when there is none. A newer answer replaces the run.
    public Reading? Read(Trial trial, int step, out string problem)
    {
        problem = "";
        var file = AnswerFile(trial.Id);
        if (!File.Exists(file)) return null;
        Dictionary<int, Look> looks;
        JsonDocument doc;
        try
        {
            var numbers = JsonSerializer.Deserialize<Dictionary<int, List<string>>>(TextFiles.ReadShared(_trials.NumbersPath(trial.Id))) ?? [];
            looks = numbers.ToDictionary(n => n.Key, n => new Look(n.Key, n.Value));
            doc = JsonDocument.Parse(TextFiles.ReadShared(file), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            problem = string.Format(Strings.T("answer.json cannot be read: {0}"), ex.Message);
            return null;
        }
        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("frames", out var frames) || frames.ValueKind != JsonValueKind.Array)
            {
                problem = Strings.T("answer.json has no list of frames.");
                return null;
            }
            var reading = new Reading
            {
                Video = "trial-" + trial.Id, Source = "claude-code", Model = "claude-code", Step = step, TriageStep = step,
                TriageDone = true, Started = File.GetLastWriteTime(RequestFile(trial.Id)), Finished = File.GetLastWriteTime(file),
                GameVersion = Reader.TextOf(root, "version"), Read = [new Span(0, trial.Duration)],
            };
            double? Grid(double seconds) => seconds < trial.Duration ? Math.Round(seconds / step) * step : null;
            foreach (var (raw, place) in Answers.Frames(root, Grid, _places, _units, looks, ""))
            {
                reading.Frames.Add(raw);
                reading.Triage.Add(new TriageFrame { T = raw.T, S = raw.S, Pl = place });
            }
            if (reading.Frames.Count == 0)
            {
                problem = Strings.T("answer.json has no list of frames.");
                return null;
            }
            reading.Frames.Sort((a, b) => a.T.CompareTo(b.T));
            reading.Triage.Sort((a, b) => a.T.CompareTo(b.T));
            // What Claude Code read is not told: a frame of this size is about width x height / 750 tokens.
            var tall = Math.Round(FrameWidth * (double)trial.Height / Math.Max(1, trial.Width));
            reading.Usage.InputTokens = (long)(reading.Frames.Count * FrameWidth * tall / 750);
            var expected = (int)Math.Ceiling(trial.Duration / step);
            if (reading.Frames.Count < expected * 0.9)
                reading.Warnings.Add(string.Format(CultureInfo.InvariantCulture, Strings.T("Only {0} of {1} frames came back from {2} to {3}."),
                    reading.Frames.Count, expected, Prompts.Time(0), Prompts.Time(trial.Duration)));
            return reading;
        }
    }
}
