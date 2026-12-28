using SteambirdsAi;
using SteambirdsShared;

namespace SteambirdsLauncher.Core;

// The AI "use this unit's default AI" stands for now, for the launcher (map editor, simulator), by the server's rule
// (Shared\Units\UnitAiChoice.cs). The map canvas asks while it paints, so the AI files are looked at once a second at most.
internal static class UnitDefaultAiLookup
{
    private static readonly object Gate = new object();
    private static AiLibrary? brains;
    private static FormationLibrary? formations;
    private static long checkedAt;

    public static string Of(string template, string formationChoice)
    {
        lock (Gate)
        {
            try
            {
                if (brains == null || formations == null || Environment.TickCount64 - checkedAt >= 1000)
                {
                    (brains, formations) = WorldEnemyFiles.DefaultSources();
                    checkedAt = Environment.TickCount64;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Text.Json.JsonException)
            {
                // Files being written right now: what was read before, else the page default until the next read.
            }
            return brains == null || formations == null
                ? DefaultUnitAi.Current
                : UnitAiChoice.Resolve(template, formationChoice, brains, formations);
        }
    }
}
