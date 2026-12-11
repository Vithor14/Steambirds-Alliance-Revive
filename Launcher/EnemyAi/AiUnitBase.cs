using System.Globalization;
using System.Text.Json.Nodes;
using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;

namespace SteambirdsLauncher.EnemyAi;

// What the unit in the simulator flies with before an AI says anything: its top speed and how fast it may turn, from the game's own
// unit data times the speed and turn multipliers of its enemy type (the same numbers the server flies it with). The Movement fields
// that take a speed or a spin show them beside the box (FieldSpec.Note), so a number typed in can be judged against the unit.
// The Enemy AI tab sets them whenever the unit or its multipliers change; the fields ask again on every change.
internal static class AiUnitBase
{
    // The turn rate the server and the simulator use for a unit the game data gives none (degrees per second).
    private const float DefaultTurn = 120f;

    private static AiUnitStats? unit;
    private static float speedMult = 1f;
    private static float turnMult = 1f;

    public static void Set(AiUnitStats? stats, AiSimTuning? tuning)
    {
        unit = stats;
        speedMult = tuning != null && tuning.SpeedMult > 0f ? tuning.SpeedMult : 1f;
        turnMult = tuning != null && tuning.TurnMult > 0f ? tuning.TurnMult : 1f;
    }

    // Top speed of the unit in map units per second, the enemy type's multiplier included. A turret is 0.
    public static double TopSpeed => unit == null ? 0.0 : Math.Max(0f, unit.VelMax) * speedMult;

    // How fast the unit may turn in degrees per second, the enemy type's multiplier included.
    public static double TurnRate => (unit != null && unit.Turn > 1f ? unit.Turn : DefaultTurn) * turnMult;

    public static bool Known => unit != null;

    // "9 u/s", or "9 x 1.2 = 10.8 u/s" when the enemy type changes the speed.
    public static string TopSpeedText() => WithMultiplier(unit == null ? 0.0 : Math.Max(0f, unit.VelMax), speedMult, TopSpeed, "u/s");

    // "120 °/s", or "120 x 1.5 = 180 °/s".
    public static string TurnRateText() => WithMultiplier(unit != null && unit.Turn > 1f ? unit.Turn : DefaultTurn, turnMult, TurnRate, "°/s");

    private static string WithMultiplier(double own, float mult, double total, string suffix)
    {
        if (Math.Abs(mult - 1f) < 0.001f) return Number(total) + " " + suffix;
        return Number(own) + " × " + Number(mult) + " = " + Number(total) + " " + suffix;
    }

    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    // ------------------------------------------------------------------ the notes of the fields

    // Beside "Speed (fraction of top speed)" and "Speed when far": the top speed the fraction is a part of (the Top speed of this
    // state when it has one, else the unit's own) and the speed it comes to. A fraction of nothing is the cue to set Top speed.
    public static string OfTopSpeed(JsonObject data, double fraction, bool showResult)
    {
        if (!Known) return "";
        double top = Json.Num(Json.ObjOrNull(data, "move"), "topSpeed");
        if (top <= 0.0) top = TopSpeed;
        if (top <= 0.05) return L.T("the unit has no speed of its own: set Top speed");
        return showResult
            ? L.F("of {0} u/s = {1} u/s", Number(top), Number(top * fraction))
            : L.F("of {0} u/s", Number(top));
    }

    // Beside the multiplier of the unit's speed (the built-in flights): the unit's own top speed, and what the multiplier makes of it.
    public static string OfUnitSpeed(double factor)
    {
        if (!Known) return "";
        if (Math.Abs(factor - 1.0) < 0.001) return UnitSpeed();
        return TopSpeed <= 0.05
            ? L.T("the unit has no speed of its own: set Top speed")
            : L.F("of {0} u/s = {1} u/s", Number(TopSpeed), Number(TopSpeed * factor));
    }

    // Beside Top speed (units/s), which replaces the unit's own: what it replaces.
    public static string UnitSpeed()
    {
        if (!Known) return "";
        return TopSpeed <= 0.05
            ? L.T("unit: 0 u/s (it does not move on its own)")
            : L.F("unit: {0}", TopSpeedText());
    }

    // Beside the fields that spin or turn the body in degrees per second: how fast the unit turns by itself.
    public static string UnitTurn()
    {
        return Known ? L.F("unit turns at {0}", TurnRateText()) : "";
    }

    // Beside Engine trail: whether this unit already carries that plume in the game data.
    public static string EngineSmokeText()
    {
        if (unit == null || unit.Name.Length == 0) return "";
        if (!EditorAssets.EngineParticlesKnown) return L.T("Engine smoke is read from the game's config, which is not loaded.");
        IReadOnlyList<string> particles = EditorAssets.EngineParticlesOf(unit.Name);
        if (particles.Count == 0) return L.T("This unit has no engine smoke.");
        return L.F("This unit's engine smoke: {0}.", string.Join(", ", particles));
    }

    // Beside the Turn multiplier: the unit's turn rate and what the multiplier makes of it.
    public static string OfUnitTurn(double factor)
    {
        if (!Known) return "";
        if (Math.Abs(factor - 1.0) < 0.001) return UnitTurn();
        return L.F("of {0} °/s = {1} °/s", Number(TurnRate), Number(TurnRate * factor));
    }
}
