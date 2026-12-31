using System.Text.Json.Nodes;

namespace SteambirdsReleaseTools.Videos;

// What the AI is asked and the shape of its answers. Times are MM:SS (or H:MM:SS) of the whole video; positions are 0 to
// 1000 from the left and from the top of the frame.
internal static partial class Prompts
{
    // A menu open over a fight is still a fight: the enemies behind it are what matters.
    private const string Scenes =
        "\"fight\" (the game seen from above, flying in a level or in the open world; a menu or panel open over it with enemies " +
        "still visible is still a fight), \"nexus\" (Rebel City, the hub town with buildings and other players' planes), " +
        "\"menu\" (a screen of menus: hangar, store, workshop, mission select, rewards), \"loading\" (a loading or black " +
        "transition screen) or \"other\" (not the game: a channel intro, credits, a webcam, another game)";

    public const string TriageSystem =
        "You look at frames of a video of Steambirds Alliance, a top-down aerial shooter (a community revival of the game). " +
        "Answer only with the JSON that was asked, one entry for every frame.";

    public static string Triage(double from, double to, int every, IEnumerable<string> places) =>
        $"These frames were taken every {every} seconds from {Time(from)} to {Time(to)} of the video; the first one is at {Time(from)}.\n" +
        "For every frame give:\n" +
        "- time: MM:SS of the whole video.\n" +
        "- scene: " + Scenes + ".\n" +
        "- place: the zone or dungeon only when its name is written on screen, exactly one of: " + string.Join("; ", places) + ". Else \"none\".\n" +
        "- text: the words that name the place as written on screen, else \"\".\n" +
        "- ground: for a fight in the open world with no place name on screen, the number on the ground sheet of the zone whose " +
        "floor looks most like it; 0 when you cannot tell or it does not apply.";

    public static JsonNode TriageSchema(IEnumerable<string> places) => Object(("frames", Array(Object(
        ("time", Text()),
        ("scene", Choice("fight", "nexus", "menu", "loading", "other")),
        ("place", Choice(places.Prepend("none").ToArray())),
        ("text", Text()),
        ("ground", Whole())).Required("time", "scene")))).Required("frames");

    // What an AI most often takes for a small enemy. The sheet of these goes with it where there is one (PhotoSheets.Loot).
    public const string Loot =
        "Loot lies on the ground and is not an enemy: a small glowing icon (a gun, an engine, a crystal, a crate) inside a " +
        "coloured ring or over a sun, star or shield shape, often with a tier number, and the green (health) and cyan (steam) " +
        "pickups. Loot shoots nothing and has no health bar: never list it.";

    public const string ReadSystem =
        "You read frames of a video of Steambirds Alliance, a top-down aerial shooter, to say which enemies are on screen. " +
        "The player's own plane stays in the middle of the screen: never list it, nor other players' planes, bullets, explosions, " +
        "buildings, walls, decoration or pickups. Enemies are the planes, turrets, creatures and bosses that fight the player. " +
        "A portrait in a round frame with an arrow, often beside the word \"Target\" or a name and a distance number, is a signpost " +
        "to something off the screen: do not list it, although its name is written there. An enemy really on screen has its own " +
        "label with its level, such as \"Surgeon L10\", over its health bar. Nothing on the minimap, the quest list or the chat " +
        "is an enemy either. " +
        Loot + " " +
        "Enemies are recognised with the numbered photo sheets: each photo is one enemy seen from above, pointing up; in the game " +
        "they turn to where they fly, and several of one kind are often on screen together. " +
        "A name written above or near an enemy is the best clue, better than its look. When you are not sure, say so with a low " +
        "certainty and give the other numbers it could be. Never invent an enemy that is not in the frame. " +
        "Answer only with the JSON that was asked, one entry for every frame.";

    public static string Read(double from, double to, int step, IEnumerable<string> places, IReadOnlyList<string> legends) =>
        "Legend of the photo sheets (number: name, size on screen, who it flies with):\n" + string.Join("\n", legends) + "\n\n" +
        $"The frames of this video were taken every {step} seconds from {Time(from)} to {Time(to)}; the first one is at {Time(from)}. " +
        "The video is about 16:9; an enemy's size on screen grows with the video's width.\n" +
        "Also give version: the game's version number when it is written on screen (such as 201219.1413), else \"\".\n" +
        "For every frame give:\n" +
        "- time: MM:SS of the whole video.\n" +
        "- scene: " + Scenes + ".\n" +
        "- place: the zone or dungeon only when its name is written on screen, one of: " + string.Join("; ", places) + ". Else \"none\".\n" +
        "- texts: lines written on screen that name a place, an enemy or a boss, or that a character says (speech bubbles and " +
        "chat lines), copied exactly as written. Not the numbers of the HUD.\n" +
        "- units: one entry for each kind of enemy in the frame, with: photo (its number on the sheets, 0 if none looks like it), " +
        "name (the name written by it, else \"\"), at (the centre of each enemy of that kind, x 0 to 1000 from the left and y 0 to " +
        "1000 from the top), sure (0 to 100), or_photo (other numbers it could be, when you cannot tell them apart).";

    public static JsonNode ReadSchema(IEnumerable<string> places) => Object(("version", Text()), ("frames", Array(Object(
        ("time", Text()),
        ("scene", Choice("fight", "nexus", "menu", "loading", "other")),
        ("place", Choice(places.Prepend("none").ToArray())),
        ("texts", Array(Text())),
        ("units", Array(Object(
            ("photo", Whole()),
            ("name", Text()),
            ("at", Array(Object(("x", Whole()), ("y", Whole())).Required("x", "y"))),
            ("sure", Whole()),
            ("or_photo", Array(Whole()))).Required("photo", "at", "sure")))).Required("time", "scene", "units")))).Required("frames");

    // Whether a video is edited from cuts: a guide, a montage or highlights tell nothing that can be relied on.
    public const string CutSystem =
        "You watch the beginning of a video of Steambirds Alliance, a top-down aerial shooter, to tell whether it shows one " +
        "continuous play session or is edited together from separate cuts. Judge by what you see and what is said, not by the " +
        "title alone. Answer only with the JSON that was asked.";

    public static string Cuts(string title, double to, int every, string language) =>
        $"The video is titled \"{title}\". This is it from 00:00 to {Time(to)}: a frame every {every} seconds, with what is said in it.\n" +
        "Give:\n" +
        "- cuts: true when it is edited together from several separate cuts (clips of different moments, highlights, a montage, " +
        "a guide or review that jumps between examples, sections split by title cards). False when it is one continuous " +
        "recording of play, even with someone talking over it, with a channel intro or outro, or with one or two trims (a " +
        "skipped wait, two attempts joined). Loading screens, portals, entering a dungeon, dying and coming back, menus, the " +
        "town and flying from one zone to the next are part of playing: they are not cuts.\n" +
        "- talk: \"none\" when nobody speaks, \"live\" when someone talks while playing, reacting to what happens, " +
        "\"narration\" when a voice explains over the footage (a guide, a review, tips, a list).\n" +
        $"- why: one short sentence in {language} saying what shows it.\n" +
        "- quotes: up to 4 short lines exactly as said, each starting with its MM:SS; empty when nobody speaks.";

    public static JsonNode CutSchema() => Object(
        ("cuts", YesNo()),
        ("talk", Choice("none", "live", "narration")),
        ("why", Text()),
        ("quotes", Array(Text()))).Required("cuts", "talk", "why", "quotes");

    public static string Time(double seconds)
    {
        var s = (int)Math.Round(seconds);
        return s >= 3600 ? $"{s / 3600}:{s % 3600 / 60:00}:{s % 60:00}" : $"{s / 60:00}:{s % 60:00}";
    }

    // "1:02:03", "02:03", "123" or "123s"; -1 when it is none of them.
    public static double Seconds(string? time)
    {
        if (string.IsNullOrWhiteSpace(time)) return -1;
        var parts = time.Trim().TrimEnd('s').Split(':');
        if (parts.Length > 3) return -1;
        double total = 0;
        foreach (var part in parts)
        {
            if (!double.TryParse(part, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value) || value < 0) return -1;
            total = total * 60 + value;
        }
        return total;
    }

    // --- the schema pieces ----------------------------------------------------------------------------

    private static JsonObject Object(params (string Name, JsonNode Schema)[] properties)
    {
        var fields = new JsonObject();
        foreach (var (name, schema) in properties) fields[name] = schema;
        return new JsonObject { ["type"] = "object", ["properties"] = fields };
    }

    private static JsonObject Required(this JsonObject schema, params string[] names)
    {
        schema["required"] = new JsonArray(names.Select(n => (JsonNode)JsonValue.Create(n)!).ToArray());
        return schema;
    }

    private static JsonObject Array(JsonNode items) => new() { ["type"] = "array", ["items"] = items };
    private static JsonObject Text() => new() { ["type"] = "string" };
    private static JsonObject Whole() => new() { ["type"] = "integer" };
    private static JsonObject YesNo() => new() { ["type"] = "boolean" };

    private static JsonObject Choice(params string[] values) =>
        new() { ["type"] = "string", ["enum"] = new JsonArray(values.Select(v => (JsonNode)JsonValue.Create(v)!).ToArray()) };
}
