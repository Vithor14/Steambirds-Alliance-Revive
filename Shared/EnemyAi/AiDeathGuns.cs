namespace SteambirdsAi;

// Guns a unit fires as it dies ("deathGuns" of an AI file), one shot of each. The client can only draw a shot from a unit that is still
// there, so a unit with death guns does not go the moment its health runs out: it stops, cannot be hurt any more, fires them (a mount
// that follows another one waits its syncOffset, as in the game data) and is destroyed EndSeconds after the last one. The bullets stay
// after it. Shared by the server (Enemies.DeathGuns.cs) and the simulator (AiSimUnit).
public static class AiDeathGuns
{
    // Seconds between the last shot and the end of the unit: the clients have to know the shot before they lose the shooter.
    public const float EndSeconds = 0.15f;

    // Health a unit that is dying, or that went to its downedState, is shown with: an empty bar, but the unit is still there.
    public const float HealthLeft = 0.002f;

    public static int[] Clean(IEnumerable<int>? guns) => guns == null ? Array.Empty<int>() : guns.Where(g => g >= 0).Distinct().ToArray();

    // Seconds after the death until the mount at this place of the unit's list fires.
    public static float DelayOf(MountSyncPlan? plan, int place) => plan != null && place >= 0 && place < plan.Offset.Length ? plan.Offset[place] : 0f;
}
