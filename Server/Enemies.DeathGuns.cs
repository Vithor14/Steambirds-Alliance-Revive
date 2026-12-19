using SteambirdsAi;

// "deathGuns" of an AI file: the gun mounts a unit fires as it dies (shot down, blown up, out of time or killed with its summoner), one
// shot each. Rules and timing: Shared\EnemyAi\AiDeathGuns.cs. Remove asks HoldForDeathGuns before it takes a unit that died: a unit with
// shots to fire stays for a fraction of a second, and UpdateInstance removes it for good once they are out.
public static partial class Enemies
{
    // True while the unit still has to fire its death guns: it must not be removed yet. The first call is the death itself.
    private static bool HoldForDeathGuns(Enemy enemy, double now)
    {
        if (enemy.DiesAt >= 0) return !enemy.DeathGunsDone;
        int[] wanted = enemy.Ai?.Brain.DeathGuns ?? Array.Empty<int>();
        if (wanted.Length == 0 || enemy.Downed || enemy.NoDeathGuns || enemy.Wreck || enemy.Team != EnemyTeam) return false;

        MountSyncPlan? plan = SyncPlanOf(enemy);
        double last = now;
        var shots = new List<(double At, GunState Gun)>();
        for (int i = 0; i < enemy.Guns.Count; i++)
        {
            if (Array.IndexOf(wanted, enemy.Guns[i].Model.Index) < 0) continue;
            double at = now + AiDeathGuns.DelayOf(plan, i);
            shots.Add((at, enemy.Guns[i]));
            last = Math.Max(last, at);
        }
        if (shots.Count == 0) return false;

        enemy.DeathShots = shots;
        enemy.DiesAt = last + AiDeathGuns.EndSeconds;
        enemy.Invulnerable = true;
        enemy.Vel = 0f;
        // The clients are told "almost no health", not zero: the unit is still there until the last shot is out.
        enemy.Health = enemy.MaxHp * AiDeathGuns.HealthLeft;
        enemy.HealthChanged = true;
        return true;
    }

    // One tick of a unit that is dying. True when its last shot is out and it can be removed.
    private static bool TickDeathGuns(Instance inst, Enemy enemy, double now)
    {
        enemy.Vel = 0f;
        List<(double At, GunState Gun)>? shots = enemy.DeathShots;
        if (shots != null)
        {
            foreach ((double at, GunState gun) in shots.OrderBy(s => s.At).ToList())
            {
                if (now < at) continue;
                shots.Remove((at, gun));
                GameGun m = gun.Model;
                bool canAim = inst.HasPlayer && inst.PlayerAlive;
                float relative = canAim ? AngleDifference(enemy.Rot, Heading(enemy.X, enemy.Y, inst.PlayerX, inst.PlayerY)) : m.Angle;
                // A ring (JustShootDammit) leaves along its mount; a gun that aims looks at the player when its arc lets it.
                if (!AimGun(gun, enemy.Type.FreeAim, relative, now, out float rotation, 1)) rotation = m.Angle;
                SendShot(inst, enemy, m, rotation, now);
            }
        }
        if (now < enemy.DiesAt || shots is { Count: > 0 }) return false;
        enemy.DeathGunsDone = true;
        return true;
    }
}
