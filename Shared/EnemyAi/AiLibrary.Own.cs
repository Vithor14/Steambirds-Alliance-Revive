namespace SteambirdsAi;

// The AIs made for one unit, in the order Settings > Units lists them (its "Own AI" column shows the first).
public sealed partial class AiLibrary
{
    // Finished before unfinished, then world, dungeons, original and the rest, then by id.
    public static int CompareOwn(bool readyA, string folderA, string idA, bool readyB, string folderB, string idB)
    {
        int order = readyB.CompareTo(readyA);
        if (order == 0) order = FolderRank(folderA).CompareTo(FolderRank(folderB));
        return order != 0 ? order : StringComparer.OrdinalIgnoreCase.Compare(idA, idB);
    }

    private static int FolderRank(string folder) =>
        folder.Equals(AiCatalog.WorldFolder, StringComparison.OrdinalIgnoreCase) ? 0
        : folder.StartsWith(AiCatalog.DungeonsFolder, StringComparison.OrdinalIgnoreCase) ? 1
        : folder.Equals(AiCatalog.OriginalFolder, StringComparison.OrdinalIgnoreCase) ? 2 : 3;

    // The AIs of their own (not the generic ones) that load and name this unit in their "units".
    public List<string> OwnAisOf(string unit)
    {
        var found = new List<(string Id, string Folder, bool Ready)>();
        foreach (KeyValuePair<string, AiBrainFile> pair in BrainFiles)
        {
            string folder = BrainOrigins.TryGetValue(pair.Key, out string? origin) ? origin : "";
            if (IsGenericOrigin(folder) || !Brains.ContainsKey(pair.Key) || !Names(pair.Value.Units, unit)) continue;
            found.Add((pair.Key, folder, AiCredits.IsReady(pair.Value.MadeBy, pair.Value.Ready)));
        }
        found.Sort((a, b) => CompareOwn(a.Ready, a.Folder, a.Id, b.Ready, b.Folder, b.Id));
        return found.Select(entry => entry.Id).ToList();
    }

    // "units" of an AI file; one entry may be "a|b".
    private static bool Names(IEnumerable<string>? units, string unit) =>
        units != null && units.Any(entry => (entry ?? "").Split('|').Any(name => name.Trim().Equals(unit, StringComparison.OrdinalIgnoreCase)));
}
