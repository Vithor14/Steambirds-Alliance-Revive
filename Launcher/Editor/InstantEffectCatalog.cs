using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.Editor;

// The short effects of the client ("instantEffects": dangerCircle_2, explosionSmallMuted, enemyDashMild...) grouped by
// what they are, so the warning-effect picker can list them under headings. The game gives no category: the groups come
// from the names, and anything that does not fit goes under "Other".
internal static class InstantEffectCatalog
{
    public static readonly string[] Groups =
    {
        "Danger warnings", "Detection zones", "Explosions and deaths", "Enemy effects", "Raptor mines",
        "Maneuvers and player", "Other"
    };

    public const string OtherGroup = "Other";

    public static string GroupOf(string name)
    {
        string key = name.ToLowerInvariant();
        if (key.StartsWith("danger", StringComparison.Ordinal)) return "Danger warnings";
        if (key.StartsWith("detection", StringComparison.Ordinal)) return "Detection zones";
        if (key.StartsWith("explosion", StringComparison.Ordinal) || key.StartsWith("epicdeath", StringComparison.Ordinal) ||
            key.StartsWith("death", StringComparison.Ordinal) || key.Contains("explosion"))
            return "Explosions and deaths";
        if (key.StartsWith("raptor", StringComparison.Ordinal)) return "Raptor mines";
        if (key.StartsWith("enemyeffect", StringComparison.Ordinal) || key.StartsWith("enemy", StringComparison.Ordinal) ||
            key.StartsWith("weakspot", StringComparison.Ordinal) || key.StartsWith("bite", StringComparison.Ordinal) ||
            key.StartsWith("punch", StringComparison.Ordinal))
            return "Enemy effects";
        if (key.StartsWith("maneuver", StringComparison.Ordinal) || key.StartsWith("player", StringComparison.Ordinal) ||
            key.StartsWith("pilot", StringComparison.Ordinal) || key.StartsWith("teleport", StringComparison.Ordinal) ||
            key.StartsWith("mulch", StringComparison.Ordinal) || key.StartsWith("newitem", StringComparison.Ordinal) ||
            key.StartsWith("flak", StringComparison.Ordinal))
            return "Maneuvers and player";
        return OtherGroup;
    }

    public static string ReachText(AssetPicture? picture)
    {
        return EffectCatalog.ReachText(picture);
    }
}
