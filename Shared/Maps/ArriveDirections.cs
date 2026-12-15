namespace SteambirdsShared;

// "arrive" of a unit type of a dungeon map: the side a unit flies in from to the point where the map places it.
//
// It appears Distance away from that point along one axis of the map's u/v grid (the same units as the world), flies straight to it
// and slows down to its own speed as it gets there, so how long it takes does not depend on where the point is. The server flies it
// (DungeonServer.Units.cs, Enemies.Ai.cs) and the map editor lists the sides.
public static class ArriveDirections
{
    public const float Distance = 100f;

    // How fast it flies before it slows down, when neither the unit type ("arriveSpeed") nor the map ("flyInSpeed") says.
    public const float DefaultSpeed = 30f;

    public static readonly string[] All = { "v+", "v-", "u+", "u-" };

    // The id of All a written value stands for; any other value comes back as it was. 0.17.0 wrote the ends of The Dig's route:
    // "end" and "rocket" came from past its far end (+v), "start" from before its entrance.
    public static string Normalize(string? value)
    {
        string text = (value ?? "").Trim().ToLowerInvariant();
        return text switch
        {
            "end" or "rocket" => "v+",
            "start" => "v-",
            _ => text
        };
    }

    // From the unit's point to where it appears, in u/v. False = it does not fly in.
    public static bool TryOffset(string? value, out float du, out float dv)
    {
        du = 0f;
        dv = 0f;
        switch (Normalize(value))
        {
            case "v+": dv = Distance; return true;
            case "v-": dv = -Distance; return true;
            case "u+": du = Distance; return true;
            case "u-": du = -Distance; return true;
            default: return false;
        }
    }
}
