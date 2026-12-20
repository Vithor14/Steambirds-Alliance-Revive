namespace SteambirdsAi;

// Who made a file and whether it is finished. AI, behavior and formation files (and maps and rooms, which the server does not read
// these from) carry, beside "author" and "description":
//   "madeBy"  how it was made (the values below)
//   "ready"   false = not finished: the open world leaves its unit out when world.json enemies.readyOnly is on
//   "basedOn" what it was made from (a video, the wiki, memory of the original game), free text
// Compiled into the server (which filters by it) and the launcher (which asks for it on the first save), so the two cannot disagree.
public static class AiCredits
{
    public const string Hand = "hand";
    public const string Assisted = "assisted";
    public const string Original = "original";
    public const string Batch = "batch";

    // The values of "madeBy", with the text the launcher shows for each.
    public static readonly (string Id, string Label)[] MadeBy =
    {
        (Hand, "By hand"),
        (Assisted, "AI assistant, from my description"),
        (Original, "Converted from the original game"),
        (Batch, "AI assistant, in batch, not reviewed")
    };

    // Every file has to say how it was made: one of the values above.
    public static bool IsKnown(string? madeBy)
    {
        foreach ((string id, string _) in MadeBy)
            if (id.Equals((madeBy ?? "").Trim(), System.StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public static bool IsBatch(string? madeBy) => string.Equals((madeBy ?? "").Trim(), Batch, StringComparison.OrdinalIgnoreCase);

    // "ready" in the file decides. A file without it is ready, unless it says it was made in batch: what a person made before these
    // fields existed stays in the world.
    public static bool IsReady(string? madeBy, bool? ready) => ready ?? !IsBatch(madeBy);

    public static string LabelOf(string madeBy)
    {
        foreach ((string id, string label) in MadeBy)
            if (id.Equals(madeBy, StringComparison.OrdinalIgnoreCase)) return label;
        return madeBy;
    }
}
