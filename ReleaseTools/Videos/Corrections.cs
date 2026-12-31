namespace SteambirdsReleaseTools.Videos;

// What you corrected in a video you marked as checked: how many units of the AI's answer you took out, added or swapped for
// another one. A count, not a score: the frames you did not look at are not known to be right. A reading that two AIs took
// part in counts for neither (Ai is "").
internal sealed record Corrections(string Ai, int Removed, int Added, int Swapped)
{
    public static Corrections? Of(Reading reading)
    {
        if (reading.Checked == null) return null;
        List<string> models = reading.Models.Count > 0 ? reading.Models : [reading.Model];
        // "swapOne" and "removeOne" (one plane) count as a swap and a removal of their unit.
        int Units(string op) => reading.Edits.Where(e => e.Op == op || e.Op == op + "One").Select(e => e.I).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        return new Corrections(models.Count == 1 ? models[0] : "", Units("remove"), Units("add"), Units("swap"));
    }
}
