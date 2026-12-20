using System.Text.Json;
using SteambirdsAi;
using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.EnemyAi;

// Who made a file, in the order the "Made by" column sorts: what a person made or checked first, what nobody did last.
internal enum CreditKind { Hand, Assisted, Original, Unsaid, Batch, None }

internal enum AiFileType { Ai, Formation, Behavior }

// One file of server\ai as the Units page lists it.
internal sealed class CreditFile
{
    public AiFileType Type { get; init; }
    public string Id { get; init; } = "";
    // Folder inside brains\, behaviors\ or formations\ ("world", "dungeons/bomb", "generic"; "" = loose in it).
    public string Folder { get; init; } = "";
    public string Path { get; init; } = "";
    public string Author { get; init; } = "";
    public string Description { get; init; } = "";
    public string BasedOn { get; init; } = "";
    // "madeBy" as the file has it ("" = the file does not say).
    public string MadeBy { get; init; } = "";
    public bool Ready { get; init; }
    // The units it was made for: the "units" of an AI, the leader of a formation. Empty for a behavior and for a generic AI.
    public List<string> Units { get; } = new List<string>();

    public CreditKind Credit => KindOf(MadeBy);

    public bool Generic => Type == AiFileType.Ai && AiLibrary.IsGenericOrigin(Folder);

    public string Key => Type + ":" + Id;

    public static CreditKind KindOf(string? madeBy) => (madeBy ?? "").Trim().ToLowerInvariant() switch
    {
        AiCredits.Hand => CreditKind.Hand,
        AiCredits.Assisted => CreditKind.Assisted,
        AiCredits.Original => CreditKind.Original,
        AiCredits.Batch => CreditKind.Batch,
        _ => CreditKind.Unsaid
    };
}

// What was made for one unit.
internal sealed class UnitCredits
{
    public static readonly UnitCredits Nothing = new UnitCredits();

    // AIs of their own (not the generic ones): finished first, then world, dungeons, original.
    public List<CreditFile> Ais { get; } = new List<CreditFile>();
    // Formations the unit leads.
    public List<CreditFile> Formations { get; } = new List<CreditFile>();
    // Formations the unit is a piece of.
    public List<CreditFile> PartOf { get; } = new List<CreditFile>();

    // The file that stands for the unit in the list.
    public CreditFile? Primary => Ais.Count > 0 ? Ais[0] : Formations.Count > 0 ? Formations[0] : null;

    public IEnumerable<CreditFile> Own => Ais.Concat(Formations);

    public bool Has(CreditKind kind) => Own.Any(f => f.Credit == kind);
}

// Every AI, formation and behavior file of the server, and which of them were made for which unit.
internal sealed class AiCreditIndex
{
    private readonly Dictionary<string, UnitCredits> units = new Dictionary<string, UnitCredits>(StringComparer.OrdinalIgnoreCase);

    public List<CreditFile> Files { get; } = new List<CreditFile>();

    public UnitCredits Of(string unit) => units.TryGetValue(unit, out UnitCredits? found) ? found : UnitCredits.Nothing;

    // Never throws: a file that cannot be read is left out (the Enemy AI tab says what is wrong with it).
    public static AiCreditIndex Load(string aiFolder)
    {
        var index = new AiCreditIndex();
        index.ReadBrains(AiLibrary.BrainsPath(aiFolder));
        index.ReadBehaviors(AiLibrary.BehaviorsPath(aiFolder));
        index.ReadFormations(aiFolder);
        foreach (UnitCredits unit in index.units.Values)
        {
            unit.Ais.Sort((a, b) =>
            {
                int order = b.Ready.CompareTo(a.Ready);
                if (order == 0) order = FolderRank(a.Folder).CompareTo(FolderRank(b.Folder));
                return order != 0 ? order : StringComparer.OrdinalIgnoreCase.Compare(a.Id, b.Id);
            });
        }
        return index;
    }

    private static int FolderRank(string folder) =>
        folder.Equals(AiCatalog.WorldFolder, StringComparison.OrdinalIgnoreCase) ? 0
        : folder.StartsWith(AiCatalog.DungeonsFolder, StringComparison.OrdinalIgnoreCase) ? 1
        : folder.Equals(AiCatalog.OriginalFolder, StringComparison.OrdinalIgnoreCase) ? 2 : 3;

    private static IEnumerable<(string Path, string Id, string Folder)> JsonFiles(string root)
    {
        if (!Directory.Exists(root)) yield break;
        foreach (string path in Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            string id = AiCatalog.CleanId(System.IO.Path.GetFileNameWithoutExtension(path));
            if (id.Length > 0) yield return (path, id, AiLibrary.OriginOf(root, path));
        }
    }

    private static T? TryRead<T>(string path, Func<string, T> parse) where T : class
    {
        try
        {
            return parse(TextFiles.ReadShared(path));
        }
        catch (Exception e) when (e is JsonException || e is IOException || e is UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void ReadBrains(string root)
    {
        foreach ((string path, string id, string folder) in JsonFiles(root))
        {
            AiBrainFile? brain = TryRead(path, AiJson.ParseBrain);
            if (brain == null) continue;
            var entry = new CreditFile
            {
                Type = AiFileType.Ai,
                Id = id,
                Folder = folder,
                Path = path,
                Author = brain.Author ?? "",
                Description = brain.Description ?? "",
                BasedOn = brain.BasedOn ?? "",
                MadeBy = brain.MadeBy ?? "",
                Ready = AiCredits.IsReady(brain.MadeBy, brain.Ready)
            };
            Files.Add(entry);
            if (entry.Generic) continue;
            foreach (string unit in brain.Units ?? new List<string>())
            {
                foreach (string name in Names(unit))
                {
                    entry.Units.Add(name);
                    Unit(name).Ais.Add(entry);
                }
            }
        }
    }

    private void ReadBehaviors(string root)
    {
        foreach ((string path, string id, string folder) in JsonFiles(root))
        {
            AiBehaviorFile? behavior = TryRead(path, AiJson.ParseBehavior);
            if (behavior == null) continue;
            Files.Add(new CreditFile
            {
                Type = AiFileType.Behavior,
                Id = id,
                Folder = folder,
                Path = path,
                Author = behavior.Author ?? "",
                Description = behavior.Description ?? "",
                BasedOn = behavior.BasedOn ?? "",
                MadeBy = behavior.MadeBy ?? "",
                Ready = AiCredits.IsReady(behavior.MadeBy, behavior.Ready)
            });
        }
    }

    private void ReadFormations(string aiFolder)
    {
        FormationLibrary library;
        try
        {
            library = FormationLibrary.Load(aiFolder);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            return;
        }
        foreach (FormationFile formation in library.ById.Values.OrderBy(f => f.Id, StringComparer.OrdinalIgnoreCase))
        {
            var entry = new CreditFile
            {
                Type = AiFileType.Formation,
                Id = formation.Id,
                Folder = formation.Origin,
                Path = formation.SourcePath,
                Author = formation.Author ?? "",
                Description = formation.Description ?? "",
                BasedOn = formation.BasedOn ?? "",
                MadeBy = formation.MadeBy ?? "",
                Ready = AiCredits.IsReady(formation.MadeBy, formation.Ready)
            };
            Files.Add(entry);
            var leaders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in Names(formation.Leader?.Unit))
            {
                leaders.Add(name);
                entry.Units.Add(name);
                Unit(name).Formations.Add(entry);
            }
            foreach (string name in (formation.Members ?? new List<FormationMember>()).SelectMany(m => Names(m?.Unit)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!leaders.Contains(name)) Unit(name).PartOf.Add(entry);
            }
        }
    }

    // "a|auto:weak|b" names a and b.
    private static IEnumerable<string> Names(string? template) => UnitOriginsFile.TemplateNames(template ?? "");

    private UnitCredits Unit(string name)
    {
        if (!units.TryGetValue(name, out UnitCredits? found))
        {
            found = new UnitCredits();
            units[name] = found;
        }
        return found;
    }
}
