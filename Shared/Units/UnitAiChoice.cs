using SteambirdsAi;

namespace SteambirdsShared;

// "ai": "unit_default" on a unit type: the unit runs what Settings > Units shows for it instead of a file the map names. The map
// keeps only this word, so it follows the host's picks and the AIs added later. The server resolves it when the unit is born and
// the launcher (map editor, simulator) when it shows it, both with this one rule.
public static class UnitAiChoice
{
    public const string UnitDefault = "unit_default";

    public static bool IsUnitDefault(string? ai) => string.Equals((ai ?? "").Trim(), UnitDefault, StringComparison.OrdinalIgnoreCase);

    // The first of these that loads:
    //  1. the leader AI of the formation the type names ("formation");
    //  2. the AI picked for the unit in Settings > Units ("Default AI" column);
    //  3. the leader AI of the formation the unit leads ("Formation" column), unless the type brings another one or none;
    //  4. the first AI made for the unit ("Own AI" column);
    //  5. the default AI of that page.
    // template: the type's game unit; of "a|b" the first real unit counts, as for the default AI.
    public static string Resolve(string? template, string? formationChoice, AiLibrary ais, FormationLibrary formations)
    {
        FormationFile? named = FormationLibrary.IsNoFormation(formationChoice) ? null : formations.Get(formationChoice);
        if (ais.Get(named?.LeaderAi) is { } commanded) return commanded.Id;

        string unit = FirstUnit(template);
        if (unit.Length == 0) return DefaultUnitAi.Current;
        if (ais.Get(DefaultUnitAi.Picked(unit)) is { } picked) return picked.Id;
        if (named == null && !FormationLibrary.IsNoFormation(formationChoice) && ais.Get(formations.ForUnit(unit)?.LeaderAi) is { } leader)
            return leader.Id;
        List<string> own = ais.OwnAisOf(unit);
        return own.Count > 0 ? own[0] : DefaultUnitAi.Current;
    }

    // The first real game unit of a template ("a|auto:weak|b" is a). "" when it only has automatic choices.
    private static string FirstUnit(string? template)
    {
        foreach (string raw in (template ?? "").Split('|'))
        {
            string option = raw.Trim();
            if (option.Length > 0 && !option.StartsWith("auto:", StringComparison.OrdinalIgnoreCase)) return option;
        }
        return "";
    }
}
