using System.Globalization;
using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;
using SteambirdsShared;

namespace SteambirdsLauncher.Editor;

// The fields of a unit type that override the game's own rules for its game unit (Shared\Units\UnitGameData.cs). The game's value for the
// unit the type is made of shows beside each box, so the creator sees what an empty box means.
internal sealed partial class UnitTypesPage
{
    private static IEnumerable<FieldSpec> GameRuleFields()
    {
        yield return FieldSpec.Header("Game rules");
        yield return new FieldSpec("spawnInvulnerabilitySeconds", "Spawn protection (s)", FieldKind.OptionalNumber)
        {
            Min = 0,
            Max = 100000,
            Help = "Seconds the unit takes no damage after it appears. Empty = the game's own value for its game unit (shown beside the box; a game value above 10 seconds counts as 1 second). 0 = no protection. For a unit that must never be hurt use Invulnerable.",
            Note = obj => GameValueNote(obj, data => SpawnProtectionNote(data))
        };
        yield return new FieldSpec("minionCap", "Summon limit", FieldKind.OptionalNumber)
        {
            Min = 0,
            Max = 500,
            Help = "The most countable minions this unit may have alive at once from its AI's summons (it waits until some die). Empty = the game's value, which only the Combat Sim master has; every other unit is not limited. 0 = no limit.",
            Note = obj => GameValueNote(obj, data => data.HasMinionCap ? L.F("Game: {0}", data.MinionCap.ToString(CultureInfo.CurrentCulture)) : L.T("Game: no limit"))
        };
    }

    // The game's value for the unit this type is made of (its "template"), or nothing when the game data is not loaded.
    private static string GameValueNote(JsonObject type, Func<UnitGameData, string> note)
    {
        string template = type["template"] is JsonValue value && value.TryGetValue(out string? text) ? text ?? "" : "";
        UnitGameData? data = UnitGameCatalog.Find(template);
        return data == null ? "" : note(data);
    }

    private static string SpawnProtectionNote(UnitGameData data)
    {
        float seconds = data.SpawnInvulnerabilitySeconds;
        if (seconds <= 0f) return L.T("Game: none");
        if (SpawnProtection.IsCapped(seconds))
            return L.F("Game: {0} s, counts as {1} s", seconds.ToString("0.##", CultureInfo.CurrentCulture),
                SpawnProtection.CappedSeconds.ToString("0.##", CultureInfo.CurrentCulture));
        return L.F("Game: {0} s", seconds.ToString("0.##", CultureInfo.CurrentCulture));
    }
}
