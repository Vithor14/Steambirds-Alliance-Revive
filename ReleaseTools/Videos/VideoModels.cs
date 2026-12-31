using System.Text.Json.Serialization;

namespace SteambirdsReleaseTools.Videos;

// The data of the video screens, as it is kept in data\videos\ (camelCase JSON). The names of the frame fields (t, s, pl,
// x, u / i, h, c, p, alt) are the ones of the hand-made readings, so those import as they are.

internal sealed class VideoEntry
{
    // The reasons to leave a video out that the program itself gives.
    public const string ByYou = "ignored by you", Edited = "edited video";

    public string Id { get; set; } = "";            // the YouTube id, or "file-<hash>" for a video of your own
    public string Title { get; set; } = "";
    public string Channel { get; set; } = "";
    public int Duration { get; set; }               // seconds, 0 while nobody knows it
    public long Views { get; set; }
    public DateTime? Published { get; set; }
    public string AgeText { get; set; } = "";       // "há 7 anos" when a list only says that
    public double AgeYears { get; set; }
    public DateTime Added { get; set; }
    public string? File { get; set; }               // the video file, for a video of your own
    public string? Copy { get; set; }               // a YouTube video's file, for the other AIs: attached or downloaded
    public bool AutoCopy { get; set; }              // that file was downloaded for the queue: it goes once read
    public string NoDownload { get; set; } = "";    // why it could not be downloaded; it is not tried again by itself
    public bool Original { get; set; }              // a File that is footage of the original game, not a recording of yours
    public string? Off { get; set; }                // why it is left out, null while it is in
    public string? Top { get; set; }                // place guessed from the title
    public bool Revive { get; set; }                // shows our AIs, not the game's
    public bool Boss { get; set; }
    public string Error { get; set; } = "";         // why the last try to read it failed
    public int Step { get; set; }                   // seconds between two frames of its fights, 0 = the general setting
    public CutCheck? Cuts { get; set; }             // whether it is edited from cuts, null while nobody looked
    public bool Keep { get; set; }                  // you brought it back: it is never left out for its cuts again
    public string Ai { get; set; } = "";            // the AI you chose to read it, "" = the program chooses
    public string ReadBy { get; set; } = "";        // the AI reading it (Reader.Queue.cs), kept while its reading is
}

// What the look at a video's first minutes found: decisions cannot be made from one edited together from cuts.
internal sealed class CutCheck
{
    public bool Cuts { get; set; }
    public string Talk { get; set; } = "none";      // none, live (someone talks while playing) or narration (explains over it)
    public string Why { get; set; } = "";
    public List<string> Quotes { get; set; } = [];  // lines heard, with their times
    public DateTime At { get; set; }
    public long Tokens { get; set; }                // what the look took
}

internal sealed class VideoLibrary
{
    public List<VideoEntry> Videos { get; set; } = [];
    public List<string> Queue { get; set; } = [];   // first = the one being read
    public bool Running { get; set; }               // the queue reads on its own while the program is open
    public List<string> Checks { get; set; } = [];  // videos waiting to be looked at for cuts, before the queue
    public bool Checking { get; set; }              // those are looked at on their own, even with the queue paused
    public List<string> Tests { get; set; } = [];   // tests against the ground truth waiting: "<trial>/<ai>", after the looks
    public bool Testing { get; set; }               // those run on their own, even with the queue paused
    public List<string> CloseUps { get; set; } = []; // units waiting for a close look (CloseLook.cs), after the looks for cuts
    public bool ClosingUp { get; set; }             // those run on their own, even with the queue paused
    public string Hearing { get; set; } = "";       // how what is said reaches Google: "" not known yet, transcript or audio
    public Calibration Measured { get; set; } = new();
}

// The tokens Google counted against the ones the program expected, over every request: what puts the estimates right.
internal sealed class Calibration
{
    public long In { get; set; }
    public long PredictedIn { get; set; }
    public long Out { get; set; }
    public long PredictedOut { get; set; }
}

internal sealed class VideoConfig
{
    public bool SkipNexus { get; set; } = true;
    public bool SkipMenu { get; set; } = true;
    public bool SkipLoading { get; set; } = true;
    public bool SkipOutside { get; set; } = true;
    public bool SkipEdited { get; set; } = true;    // videos edited from cuts are left out before they are read
    public List<string> SkipPlaces { get; set; } = [];   // place ids whose fights are not read (ZoneSkip.cs)
    public int SkipSeconds { get; set; } = 15;      // 10 to 20: the triage looks at one frame in this many seconds
    public string Model { get; set; } = "helium";   // helium or lite: the first choice
    public bool TwoReaders { get; set; } = true;    // the other model reads another video of the queue at the same time
    public bool SwitchReader { get; set; } = true;  // a video whose model runs out for the day goes on with the other
    public string Plan { get; set; } = "free";      // free or paid
    public int Step { get; set; } = 5;              // 1 to 30: seconds between two frames of a fight
    public string Quality { get; set; } = "high";   // media resolution of the reading: low, medium or high
    public double DailySpend { get; set; } = 5;     // US$: the paid queue stops for the day when it gets there
    public bool AskPaid { get; set; } = true;       // show the cost and ask before a paid queue starts
    public bool AutoRead { get; set; }              // videos added go to the queue at once
    public bool AutoDownload { get; set; } = true;  // your other AIs' videos are downloaded for them (Downloader.cs)
    public bool HideRevive { get; set; }
    // The limits of your free account and the frames sent in one request, for each model ("helium", "lite").
    public Dictionary<string, ModelLimits> Limits { get; set; } = [];

    public ModelLimits Of(string model) => Limits.TryGetValue(model, out var limits) ? limits : ModelLimits.Start(model);

    public bool Skips(string scene) => scene switch
    {
        "nexus" => SkipNexus,
        "menu" => SkipMenu,
        "carregando" => SkipLoading,
        "fora" => SkipOutside,
        _ => false,
    };
}

// What your free account allows of one model, as AI Studio shows it (0 = no limit), and how many frames of a fight go in one
// request: with few requests a day, more go in each. The first values are a free account's in December 2026.
internal sealed class ModelLimits
{
    public static readonly string[] Models = ["helium", "lite"];

    public int Rpm { get; set; }                    // requests a minute
    public int Tpm { get; set; }                    // tokens sent a minute
    public int Rpd { get; set; }                    // requests a day
    public int Frames { get; set; }

    public static ModelLimits Start(string model) => model == "lite"
        ? new() { Rpm = 15, Tpm = 250_000, Rpd = 500, Frames = 30 }
        : new() { Rpm = 5, Tpm = 250_000, Rpd = 20, Frames = 80 };
}

internal sealed class Span
{
    public Span() { }
    public Span(double a, double b) { A = a; B = b; }
    public double A { get; set; }
    public double B { get; set; }
}

internal sealed class TriageFrame
{
    public double T { get; set; }
    public string S { get; set; } = "luta";
    public string Pl { get; set; } = "";            // place id, "" when the screen showed none
    public string Text { get; set; } = "";          // the place as it was written
    public string G { get; set; } = "";             // with no place written: the zone its ground looks like
}

internal sealed class RawUnit
{
    public string I { get; set; } = "";             // unit id, "?" when it is not known
    public string H { get; set; } = "foto";         // nome (read on screen), foto (by its look), voce (put by you)
    public int C { get; set; } = 100;               // certainty 0 to 100
    public List<double[]> P { get; set; } = [];     // centres, 0 to 1 of the frame
    public List<string>? Alt { get; set; }          // the units it may be, when the picture does not settle it
    public string? Name { get; set; }               // the text read next to it
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Clash { get; set; }                 // the name read and the photo point at different units
}

internal sealed class RawFrame
{
    public double T { get; set; }
    public string S { get; set; } = "luta";
    public string? Pl { get; set; }
    public List<string>? X { get; set; }            // texts read on screen
    public List<RawUnit> U { get; set; } = [];
}

// One correction of yours. The frames of the AI are never changed: the corrections are applied on top, so they can be undone
// and so the AI's own answer stays for measuring how good it was.
internal sealed class ReadingEdit
{
    public int Id { get; set; }
    public int Batch { get; set; }                  // edits made by one click: undone together
    public string Op { get; set; } = "";            // swap, remove, add, ok, scene, close, swapOne, removeOne (one plane)
    public double T { get; set; }
    public string I { get; set; } = "";
    public string To { get; set; } = "";
    public List<double>? Times { get; set; }        // swap: only these frames (null = every frame with the unit)
    public List<string>? Units { get; set; }        // ok: several units at once
    public double[]? P { get; set; }                // add: where; swapOne, removeOne: which plane
    public double A { get; set; }                   // scene: from, to
    public double B { get; set; }
    public DateTime At { get; set; }
}

internal sealed class SpeciesLook
{
    public int No { get; set; }
    public int Col { get; set; }
}

internal sealed class ReadingUsage
{
    public double VideoSeconds { get; set; }
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public double Spend { get; set; }               // US$, from the tokens and the price list
    public int Requests { get; set; }
}

internal sealed class Reading
{
    public string Video { get; set; } = "";
    public string Source { get; set; } = "gemini";  // gemini; claude-code, grok or api for the tests' other AIs; claude for a video read by hand
    public string Model { get; set; } = "";
    public List<string> Models { get; set; } = [];  // every model that read part of it
    public int Step { get; set; } = 5;
    public int TriageStep { get; set; } = 15;
    public bool TriageDone { get; set; }
    public List<TriageFrame> Triage { get; set; } = [];
    public List<Span> Read { get; set; } = [];      // ranges already read at Step
    public List<Span> Forced { get; set; } = [];    // skipped ranges you asked to read
    public List<RawFrame> Frames { get; set; } = [];
    public List<ReadingEdit> Edits { get; set; } = [];
    public int NextEdit { get; set; } = 1;
    public Dictionary<string, SpeciesLook> Numbers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string GameVersion { get; set; } = "";
    public ReadingUsage Usage { get; set; } = new();
    public DateTime? Started { get; set; }
    public DateTime? Finished { get; set; }
    public DateTime? Checked { get; set; }          // you closed it as checked
    public List<string> Warnings { get; set; } = [];

    // How many seconds after the time of a frame the picture the AI saw was taken. A frame of second t stands for the stretch
    // from t to t + Step, and both Google and the frames the program cuts take its middle (measured against the ground truth).
    // A reading made by hand keeps the times it was written with.
    [JsonIgnore] public double PictureLate => Source is "gemini" or "claude-code" or "grok" or "api" ? Step / 2.0 : 0;
    [JsonIgnore] public bool Complete => Finished != null;
    // Where the reading is kept when it is not the video's own (a test against the ground truth), else "".
    [JsonIgnore] public string Store { get; set; } = "";
}

// What was sent today, to keep inside the free plan's hours and the paid plan's limit. The day is the one of the quota
// (it starts at midnight in California).
internal sealed class QuotaDay
{
    public string Day { get; set; } = "";
    public double VideoSeconds { get; set; }
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public double Spend { get; set; }
    public int Requests { get; set; }
    public int Searches { get; set; }               // YouTube searches (100 a day)
    public long PeakMinute { get; set; }            // tokens sent in the busiest minute
    public Dictionary<string, int> ByModel { get; set; } = [];   // requests of each model: the free plan counts them apart

    public int Asked(string model) => ByModel.GetValueOrDefault(model);
}
