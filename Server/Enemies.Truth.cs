// Enemies: the samples of the ground truth (Admin\TruthRecorder.cs), taken from what each recorded player's game is
// shown: the units it knows within reach of the screen.
public static partial class Enemies
{
    private const double TruthSeconds = 0.5;
    // Farther than any corner of the screen, with the camera zoomed out by a boss (1.25).
    private const float TruthReach = 35f;
    // A boss zooms the camera out from farther than it can be seen (its cameraZoomRadius, up to 100), so it is written too.
    private const float TruthBossReach = 105f;

    private sealed partial class Instance
    {
        public readonly Dictionary<long, double> TruthAt = new Dictionary<long, double>();
    }

    private static void SampleTruth(Instance inst, double now)
    {
        if (!TruthRecorder.Any) return;
        foreach (var member in inst.Members)
        {
            string? account = PlayerSessions.AccountOf(member)?.Key;
            if (account == null || !TruthRecorder.Wants(account)) continue;
            long peer = member.RemoteUniqueIdentifier;
            if (inst.TruthAt.TryGetValue(peer, out double last) && now - last < TruthSeconds) continue;
            if (!inst.Tracks.TryGetValue(peer, out PlayerTrack? track) || !track.Has) continue;
            inst.TruthAt[peer] = now;

            // The screen follows the plane, or the camera of a spectator (Admin\Spectate.cs).
            float viewX = track.X, viewY = track.Y;
            if (Spectate.TryViewpoint(member, out float cameraX, out float cameraY))
            {
                viewX = cameraX;
                viewY = cameraY;
            }

            var seen = new List<(int, string, float, float, int)>();
            foreach (Enemy enemy in inst.Enemies.Values)
            {
                float reach = enemy.IsBoss ? TruthBossReach : TruthReach;
                if (enemy.Model.Wall || MathF.Abs(enemy.X - viewX) > reach || MathF.Abs(enemy.Y - viewY) > reach) continue;
                if (!IsKnownTo(inst, member, enemy) || enemy.HiddenUntil > now) continue;
                int flags = (enemy.Wreck ? 1 : 0) | (enemy.AllyKind != 0 ? 2 : 0) | (enemy.DiesAt >= 0 ? 4 : 0);
                seen.Add((enemy.ShortId, enemy.Model.Name, enemy.X, enemy.Y, flags));
            }
            TruthRecorder.Write(account, inst.Role.Trim('[', ']'), viewX, viewY, track.Alive, seen);
        }
    }
}
