using System.Text.Json;
using System.Text.Json.Nodes;
using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;

namespace SteambirdsLauncher.EnemyAi;

internal enum RefKind
{
    Brain,
    Formation
}

// One file (or one open editor) that names an AI or a formation, and how many times.
internal sealed class RefUse
{
    public string Where = "";
    public int Count;
}

// Everything that points at an AI file or a formation file by its id: the unit types of enemies.json, of the maps and of the
// procedural dungeons, the AI and the formation each enemy of a biome of the open world runs, the default AIs of Settings > Units,
// the AIs that summon it or turn into it, the formations that use it for the leader or a piece. Renaming a file has to keep all of
// those pointing at it, so it goes through here: Find lists them (for the questions "rename anyway?" and "delete?") and Rename
// changes them. The text files keep their comments and layout (JsonStringRefs); the AI files and the open map are edited where they
// live, in memory, because they may have changes that are not saved yet.
internal static class AiReferences
{
    // Raised after every Rename, so a tab that holds its own copy of a file (the formations, the world enemies, a procedural
    // dungeon) can follow. A copy may name the old id where the disk does not (a pick not saved yet).
    public static event Action<RefKind, string, string>? Renamed;

    // ------------------------------------------------------------------ where an id can be written

    private static bool IsBrainField(IReadOnlyList<string> path) =>
        JsonStringRefs.Is(path, "types", "*", "ai") ||                                    // enemies.json, the types of a map or of a procedural dungeon
        JsonStringRefs.Is(path, "regions", "*", "ai", "*") ||                              // world-enemies.json: unit -> AI
        JsonStringRefs.Is(path, "options", "defaultAi") ||                                 // unit-origins.json: the default AI of Settings > Units
        JsonStringRefs.Is(path, "units", "*", "ai") ||                                     // unit-origins.json: the default AI of one unit
        JsonStringRefs.Is(path, "leader", "ai") ||                                         // a formation: its leader
        JsonStringRefs.Is(path, "members", JsonStringRefs.Item, "ai") ||                   // a formation: one of its pieces
        JsonStringRefs.Is(path, "states", JsonStringRefs.Item, "summons", JsonStringRefs.Item, "ai") ||
        JsonStringRefs.Is(path, "states", JsonStringRefs.Item, "summonAi") ||
        JsonStringRefs.Is(path, "states", JsonStringRefs.Item, "becomesAi") ||             // an AI: what the unit runs after it turns into another
        JsonStringRefs.Is(path, "deathSummons", JsonStringRefs.Item, "ai") ||              // an AI: what its unit leaves where it dies
        JsonStringRefs.Is(path, "leaderAi") ||                                             // a formation: the copy of leader.ai at the top
        JsonStringRefs.Is(path, "formations", "*", "leaderAi");                            // the old formations.json

    private static bool IsFormationField(IReadOnlyList<string> path) =>
        JsonStringRefs.Is(path, "types", "*", "formation") ||
        JsonStringRefs.Is(path, "regions", "*", "formations", "*") ||
        JsonStringRefs.Is(path, "regions", "*", "formations", "*", JsonStringRefs.Item) ||
        JsonStringRefs.Is(path, "formation");                                              // an AI names its formation

    // A summon place "point:<formation>/<point>" names a formation too.
    private static bool IsPlaceField(IReadOnlyList<string> path) =>
        JsonStringRefs.Is(path, "states", JsonStringRefs.Item, "summons", JsonStringRefs.Item, "place") ||
        JsonStringRefs.Is(path, "states", JsonStringRefs.Item, "summons", JsonStringRefs.Item, "to") ||    // where a thrown unit lands
        JsonStringRefs.Is(path, "states", JsonStringRefs.Item, "summonPlace") ||
        JsonStringRefs.Is(path, "deathSummons", JsonStringRefs.Item, "place");

    private static JsonRefReplacer ReplacerFor(RefKind kind, string oldId, string newId)
    {
        return (path, value) =>
        {
            if (kind == RefKind.Brain)
            {
                if (!IsBrainField(path)) return null;
                return string.Equals(AiCatalog.IdOfReference(value), oldId, StringComparison.OrdinalIgnoreCase) ? newId : null;
            }
            if (IsFormationField(path))
                return string.Equals(value.Trim(), oldId, StringComparison.OrdinalIgnoreCase) ? newId : null;
            string prefix = "point:" + oldId + "/";
            if (IsPlaceField(path) && value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return "point:" + newId + "/" + value.Substring(prefix.Length);
            return null;
        };
    }

    // ------------------------------------------------------------------ the files

    // The JSON files of the server that can name an AI or a formation, and what to call each one in a list.
    private static IEnumerable<(string Path, string Label)> TextFilesToScan()
    {
        yield return (LauncherPaths.ServerFile("enemies.json"), "enemies.json");
        yield return (WorldEnemyFiles.EditsPath, WorldEnemyFiles.EditsFileName);
        yield return (LauncherPaths.ServerFile("formations.json"), "formations.json");
        yield return (UnitOriginsFile.FilePath, UnitOriginsFile.FileName);

        foreach (string path in SafeFiles(LauncherPaths.MapsFolder, SearchOption.TopDirectoryOnly))
            yield return (path, L.F("map {0}", Path.GetFileNameWithoutExtension(path)));

        // A procedural dungeon keeps the AI and the formation of its unit types in the host's file (the rooms may not name them).
        foreach (string name in ProceduralPreview.Folders())
            yield return (DungeonSettingsFile.HostPath(name), L.F("procedural dungeon {0}", name));

        foreach (string path in SafeFiles(Path.Combine(LauncherPaths.AiFolder, AiCatalog.FormationsFolder), SearchOption.AllDirectories))
            yield return (path, L.F("formation {0}", Path.GetFileNameWithoutExtension(path)));
    }

    private static IEnumerable<string> SafeFiles(string folder, SearchOption option)
    {
        try
        {
            return Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.json", option).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList() : new List<string>();
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            return new List<string>();
        }
    }

    private static bool SamePath(string a, string b)
    {
        try
        {
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is PathTooLongException)
        {
            return false;
        }
    }

    // ------------------------------------------------------------------ find and rename

    // The places that name this id now (nothing is changed). "leaveOut": the file that is about to be deleted, whose own lines
    // about itself do not count.
    public static List<RefUse> Find(RefKind kind, string id, AiStore store, AiDoc? leaveOut = null)
    {
        return Visit(kind, id, id + "_renamed", store, apply: false, leaveOut, out _);
    }

    // Points every place that names oldId at newId. Returns what was changed and the files that could not be read or written
    // (the rename is still done for the others).
    public static List<RefUse> Rename(RefKind kind, string oldId, string newId, AiStore store, out List<string> problems)
    {
        List<RefUse> changed = Visit(kind, oldId, newId, store, apply: true, null, out problems);
        // unit-origins.json may just have been written: what the default AI of a unit is gets read again at once.
        SteambirdsShared.DefaultUnitAi.UseFolder(LauncherPaths.ServerFolder);
        Renamed?.Invoke(kind, oldId, newId);
        return changed;
    }

    // The same change on a tree a tab holds in memory (the Procedural page). Returns how many values changed.
    public static int Replace(JsonNode tree, RefKind kind, string oldId, string newId) => JsonStringRefs.Replace(tree, ReplacerFor(kind, oldId, newId));

    private static List<RefUse> Visit(RefKind kind, string oldId, string newId, AiStore store, bool apply, AiDoc? leaveOut, out List<string> problems)
    {
        var uses = new List<RefUse>();
        problems = new List<string>();
        JsonRefReplacer replacer = ReplacerFor(kind, oldId, newId);
        string open = EnemyAiEditors.OpenMapFile?.Invoke() ?? "";

        foreach ((string path, string label) in TextFilesToScan())
        {
            if (!File.Exists(path)) continue;
            // The map that is open in the editor is changed in memory (below): its file may be older than what is on screen.
            if (open.Length > 0 && SamePath(path, open)) continue;
            try
            {
                string text = TextFiles.ReadKeepingBom(path, out bool bom);
                string changed = JsonStringRefs.Replace(text, replacer, out int count);
                if (count == 0) continue;
                uses.Add(new RefUse { Where = label, Count = count });
                if (apply) TextFiles.WriteAtomic(path, changed, bom);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
            {
                problems.Add(label + ": " + e.Message);
            }
        }

        // The AI files, as the launcher holds them (a file with changes that are not saved keeps them). A behavior file that is a
        // pack of states can summon too.
        foreach (AiDoc doc in store.Docs.Where(d => d.LoadError == null && !ReferenceEquals(d, leaveOut)).ToList())
        {
            string where = doc.Kind == AiKind.Behavior ? L.F("behavior {0}", doc.Id) : L.F("AI {0}", doc.Id);
            if (!apply)
            {
                int count = JsonStringRefs.Replace(doc.Root.DeepClone(), replacer);
                if (count > 0) uses.Add(new RefUse { Where = where, Count = count });
                continue;
            }
            // A generic AI is never changed from the launcher; nothing shipped there names an AI or a formation of yours.
            if (store.IsProtected(doc)) continue;
            bool clean = !doc.Dirty && !doc.IsNew;
            int done = JsonStringRefs.Replace(doc.Root, replacer);
            if (done == 0) continue;
            uses.Add(new RefUse { Where = where, Count = done });
            doc.Dirty = true;
            if (!clean) continue;
            try
            {
                store.Save(doc, askOrigin: false);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException)
            {
                problems.Add(where + ": " + e.Message);
            }
        }

        // The map open in the editor.
        Func<JsonRefReplacer, bool, int>? inOpenMap = EnemyAiEditors.OpenMapReplace;
        if (inOpenMap != null)
        {
            int count = inOpenMap(replacer, apply);
            if (count > 0) uses.Add(new RefUse { Where = L.T("the map open in the editor"), Count = count });
        }
        return uses;
    }

    // "enemies.json (3), map dungeon_ice (2), AI ambassador (1)": a line to show in a question.
    public static string Describe(List<RefUse> uses, int most = 8)
    {
        IEnumerable<string> lines = uses.Take(most).Select(u => "  - " + u.Where + (u.Count > 1 ? " (" + u.Count + ")" : ""));
        string text = string.Join("\n", lines);
        if (uses.Count > most) text += "\n  - " + L.F("and {0} more", uses.Count - most);
        return text;
    }
}
