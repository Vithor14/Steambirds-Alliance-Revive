using System.Text.Json.Nodes;

namespace SteambirdsReleaseTools.Videos;

// The close look at one unit (CloseLook.cs): what the AI is asked and the shape of its answer.
internal static partial class Prompts
{
    public const string CloseSystem =
        "You study a short stretch of a video of Steambirds Alliance, a top-down aerial shooter, to describe exactly how one " +
        "enemy behaves, so that its AI can be rebuilt. You get several frames a second. The player's own plane stays in the " +
        "middle of the screen. The game sheet holds facts from the game's data (health, speed, guns): never contradict it or " +
        "invent numbers, and say which gun of the sheet fires each attack when you can tell from its shots. Describe only what " +
        "these frames show; when you are not sure, say it under unsure. Answer only with the JSON that was asked.";

    public static string Close(string name, double from, double to, int fps, string language, bool script) =>
        $"This is the video from {Time(from)} to {Time(to)}, {fps} frames a second. Watch {name}: what it does, when and why.\n" +
        $"Give every time as seconds from the start of the whole video, with one decimal ({from:0} is the first frame here).\n" +
        "- overview: what happens to it in this stretch, in a few sentences.\n" +
        "- phases: each way of behaving it goes through: from, to, name (short), starts_when (what makes it begin: a time, its " +
        "health, the players coming close, an attack ending…), movement, attacks.\n" +
        "- attacks: each kind of shot: gun (its index on the sheet, -1 when you cannot tell), what (how the shots look and " +
        "spread), bullets (how many at once, 0 when you cannot count), every_seconds (the time between two volleys, counted over " +
        "several; 0 when it fired once), times (when volleys start, up to 12).\n" +
        "- movement: from, to, what (where it goes, how fast, and how it places itself against the player).\n" +
        "- summons: at, what (which unit appears, and how), count.\n" +
        "- health: at, percent, whenever its health bar can be read.\n" +
        "- lines: at, text, for every line it says on screen, exactly as written.\n" +
        (script ? "- changed_from_script: where what you see differs from the original server script given above (that script is an " +
            "older version of the game).\n" : "") +
        "- unsure: what you could not tell.\n" +
        $"Write the descriptions in {language}; keep names of units and lines as written in the game.";

    public static JsonNode CloseSchema(bool script)
    {
        var schema = Object(
            ("overview", Text()),
            ("phases", Array(Object(("from", Decimal()), ("to", Decimal()), ("name", Text()), ("starts_when", Text()), ("movement", Text()),
                ("attacks", Text())).Required("from", "to", "name"))),
            ("attacks", Array(Object(("gun", Whole()), ("what", Text()), ("bullets", Whole()), ("every_seconds", Decimal()), ("times", Array(Decimal())))
                .Required("gun", "what"))),
            ("movement", Array(Object(("from", Decimal()), ("to", Decimal()), ("what", Text())).Required("from", "what"))),
            ("summons", Array(Object(("at", Decimal()), ("what", Text()), ("count", Whole())).Required("at", "what"))),
            ("health", Array(Object(("at", Decimal()), ("percent", Whole())).Required("at", "percent"))),
            ("lines", Array(Object(("at", Decimal()), ("text", Text())).Required("at", "text"))),
            ("unsure", Array(Text())));
        if (script) schema["properties"]!.AsObject()["changed_from_script"] = Array(Text());
        return schema.Required("overview", "phases");
    }

    private static JsonObject Decimal() => new() { ["type"] = "number" };
}
