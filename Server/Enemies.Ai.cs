using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Lidgren.Network;
using SteambirdsAi;

// Enemy AI: flight, aim and guns of each tick (called 20 times per second).
public static partial class Enemies
{
    // ================================================================== tick: IA

    private static void UpdateInstance(Instance inst, float dt, double now, Action<string, string> log)
    {
        ReadPlayer(inst, now);

        // The player's plane fell: the current wave disappears and comes back when they spawn again.
        if (inst.PlayerWasAlive && !inst.PlayerAlive)
        {
            log("ENEMY", inst.Role + " player's plane fell with " + inst.Enemies.Count + " enemy(ies) alive");
            EncounterConfig? encounter = inst.Encounter;
            if (encounter != null && encounter.RestartWaveOnDeath && !inst.Done && inst.CurrentWave >= 0 && inst.WaveScheduled < 0)
            {
                Remove(inst, inst.Enemies.Values.Where(i => i.FromWave).ToList(), ReasonVanished, ResultNone, now);
                inst.WaveScheduled = inst.CurrentWave;
                inst.WaveScheduledFor = now + 4.0;
                Warn(inst, "You fell! The wave " + (inst.CurrentWave + 1) + " restarts when you come back.");
            }
        }
        inst.PlayerWasAlive = inst.PlayerAlive;

        Steer(inst, now, log);

        if (inst.Enemies.Count == 0) return;

        // Shields that ended: the visual effect goes back to the normal one of the unit.
        foreach (Enemy enemy in inst.Enemies.Values)
        {
            if (enemy.ShieldUntil <= 0 || now < enemy.ShieldUntil) continue;
            enemy.ShieldUntil = 0;
            if (enemy.EffectId != enemy.BaseEffect)
            {
                enemy.EffectId = enemy.BaseEffect;
                enemy.EffectChanged = true;
            }
        }

        // Chests that were hit: they open (explode) when time passes.
        List<Enemy>? open = null;
        foreach (Enemy enemy in inst.Enemies.Values)
        {
            if (enemy.Type.OpensAfterHitSeconds > 0f && enemy.HitAt >= 0 && now >= enemy.HitAt + enemy.Type.OpensAfterHitSeconds)
                (open ??= new List<Enemy>()).Add(enemy);
        }
        if (open != null)
        {
            Remove(inst, open, ReasonDestroyedByDamage, ResultDamage, now);
            foreach (Enemy enemy in open)
            {
                log("ENEMY", inst.Role + " " + Describe(enemy) + " opened at (" + Num(enemy.X) + ", " + Num(enemy.Y) + ")");
                // Chest opened: its loot (the tutorial crate uses loot_tables\tutorial_walker_chest.json).
                foreach (NetConnection member in inst.Members.ToList())
                    LootDrops.EnemyKilled(inst.Server, member, inst.Role.Trim('[', ']'), enemy.Model.Name, enemy.Model.Tier,
                        false, enemy.X, enemy.Y, now, log);
            }
            if (inst.Enemies.Count == 0) return;
        }

        // A copy of the units alive at the start of this pass. Think summons into inst.Enemies (the Bee Queen
        // every 6 s, the Ambassador, a fence left at a corner) and a drill hit removes one. Enumerating the
        // dictionary live throws "Collection was modified" and drops the rest of the tick.
        List<Enemy>? exploded = null;
        List<Enemy>? expired = null;
        foreach (Enemy enemy in inst.Enemies.Values.ToList())
        {
            if (!inst.Enemies.ContainsKey(enemy.ShortId)) continue;

            // Stunned (EMP): stands still and does not shoot.
            if (now < enemy.StunUntil)
            {
                enemy.Vel = 0f;
                continue;
            }

            if (enemy.Wreck)
            {
                enemy.Vel = 0f;
                FireWreck(inst, enemy, now);
                continue;
            }

            FocusNearest(inst, enemy);
            Think(inst, enemy, dt, now, log);
            if (!enemy.Arriving) Fire(inst, enemy, now);
            if (enemy.Type.DrawsHarmlessGuns) DrawHarmlessGuns(inst, enemy, now);
            if (ThreatenDrill(inst, enemy, dt, now, log)) (exploded ??= new List<Enemy>()).Add(enemy);

            // Bombs ("kamikaze") and mines ("mine"): a player inside the contact radius blows them up (no XP, no loot: the
            // bomb used itself). A mine does nothing until it is armed: that happens once no player is inside its radius.
            if ((enemy.Ai == null || enemy.Ai.Out.UseBuiltin) && (enemy.Behavior == "kamikaze" || enemy.Behavior == "mine") &&
                !enemy.Asleep && enemy.Aggro && inst.HasPlayer && inst.PlayerAlive &&
                (enemy.Behavior == "kamikaze" || now >= enemy.ActiveAt))
            {
                float reach = Math.Max(0.5f, enemy.Type.ContactRadius);
                bool inside = Distance(enemy.X, enemy.Y, inst.PlayerX, inst.PlayerY) <= reach;
                if (enemy.Behavior == "mine" && !inside) enemy.Armed = true;
                if (inside && (enemy.Behavior == "kamikaze" || enemy.Armed)) (exploded ??= new List<Enemy>()).Add(enemy);
            }
            // The same, for an AI file: a state with "contact.explodeRadius" or "selfDestruct" asks for it.
            else if (enemy.Ai != null && !enemy.Asleep && now >= enemy.ActiveAt && enemy.Ai.Out.Explode)
                (exploded ??= new List<Enemy>()).Add(enemy);

            // The AI's "durationSeconds" ran out: the unit blows up by itself, like a timed unit of a dungeon map.
            if (LifetimeOver(enemy, now) && exploded?.Contains(enemy) != true) (expired ??= new List<Enemy>()).Add(enemy);
        }
        if (exploded != null)
        {
            if (inst.SelfDestructed.Count > 500) inst.SelfDestructed.Clear();
            foreach (Enemy enemy in exploded) inst.SelfDestructed.Add(enemy.ShortId);
            Remove(inst, exploded, ReasonDestroyedByDamage, ResultDamage, now);
            foreach (Enemy enemy in exploded)
                log("ENEMY", inst.Role + " " + Describe(enemy) + " exploded at (" + Num(enemy.X) + ", " + Num(enemy.Y) + ")");
        }
        if (expired != null)
        {
            Remove(inst, expired, ReasonDestroyedByDamage, ResultDamage, now);
            foreach (Enemy enemy in expired)
                log("ENEMY", inst.Role + " " + Describe(enemy) + " lived its " + Num(enemy.Ai!.Brain.DurationSeconds) + " s and blew up");
        }

        // Summons whose summoner died, when its AI takes them along (killSummonsOnDeath).
        KillOrphanedSummons(inst, now, log);

        // What the AIs of the units that died since the last tick leave on the spot (deathSummons).
        SummonOnDeath(inst, now, log);

        // Units attached to a leader: shields and places them.
        UpdateFormations(inst, now);

        // Turrets and mines of the players.
        UpdateAllies(inst, now, log);

        // Shield paint and the other status flags, from the type and from a shield that is up right now.
        SyncStatusFlags(inst, now);

        // Units that became another unit show their new body when their time comes.
        ShowBecomeUnits(inst, now);

        // Open world: each player is told about the units near them (and only those) before the updates go out.
        UpdateInterest(inst, now);
        SendDueEffects(inst, now);
        RemoveExpired(inst, now);

        if (now - inst.LastSend >= SendInterval)
        {
            inst.LastSend = now;
            SendUpdates(inst, now);
        }
    }

    // Position and velocity of the planes of the players of the instance (the velocity is estimated from samples, for
    // the lead aim). Afterwards inst.Player* describes the first live player; with several players, every enemy looks at
    // the nearest one (FocusNearest).
    private static void ReadPlayer(Instance inst, double now)
    {
        PlayerTrack? main = null;
        PlayerTrack? firstWithPlane = null;
        foreach (NetConnection member in inst.Members.ToList())
        {
            long peer = member.RemoteUniqueIdentifier;
            if (!inst.Tracks.TryGetValue(peer, out PlayerTrack? t))
            {
                t = new PlayerTrack { Peer = peer };
                inst.Tracks[peer] = t;
            }

            if (!Game.GetPlane(peer, out float x, out float y, out bool alive, out int shortId))
            {
                t.Has = false;
                t.Alive = false;
                continue;
            }

            t.Has = true;
            t.Alive = alive;
            t.ShortId = shortId;

            if (!t.HasSample)
            {
                t.HasSample = true;
                t.SampleX = x;
                t.SampleY = y;
                t.SampleAt = now;
                t.VX = 0f;
                t.VY = 0f;
            }
            else if (now - t.SampleAt >= 0.1)
            {
                float interval = (float)(now - t.SampleAt);
                float vx = (x - t.SampleX) / interval;
                float vy = (y - t.SampleY) / interval;
                if (vx * vx + vy * vy > 60f * 60f)
                {
                    // A big jump (teleport or respawn): it is not velocity.
                    vx = 0f;
                    vy = 0f;
                }
                t.VX += (vx - t.VX) * 0.5f;
                t.VY += (vy - t.VY) * 0.5f;
                t.SampleX = x;
                t.SampleY = y;
                t.SampleAt = now;
            }

            t.X = x;
            t.Y = y;
            firstWithPlane ??= t;
            if (alive) main ??= t;
        }

        PlayerTrack? pick = main ?? firstWithPlane;
        if (pick == null)
        {
            inst.HasPlayer = false;
            inst.PlayerAlive = false;
            return;
        }
        Focus(inst, pick);
        inst.PlayerAlive = main != null;
    }

    private static void Focus(Instance inst, PlayerTrack t)
    {
        inst.HasPlayer = true;
        inst.PlayerAlive = t.Alive;
        inst.PlayerShortId = t.ShortId;
        inst.FocusPeer = t.Peer;
        inst.PlayerX = t.X;
        inst.PlayerY = t.Y;
        inst.PlayerVX = t.VX;
        inst.PlayerVY = t.VY;
    }

    // With several players: the enemy looks at the nearest live plane (the one it chases, aims at and can blow up on).
    private static void FocusNearest(Instance inst, Enemy enemy)
    {
        if (inst.Members.Count < 2) return;
        PlayerTrack? best = null;
        float bestDistance = float.MaxValue;
        foreach (PlayerTrack t in inst.Tracks.Values)
        {
            if (!t.Has || !t.Alive) continue;
            float d = Distance(enemy.X, enemy.Y, t.X, t.Y);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = t;
            }
        }
        if (best != null) Focus(inst, best);
    }

    // The plane of this connection spawned again: the estimated velocity restarts from zero (lead aim).
    private static void ResetSample(Instance inst, NetConnection connection)
    {
        if (inst.Tracks.TryGetValue(connection.RemoteUniqueIdentifier, out PlayerTrack? t)) t.HasSample = false;
    }

    // Plane flight: picks a destination point according to the behavior, turns at most MaxTurn degrees
    // per second and accelerates between the minimum and maximum speed. Rotation 0 = +Y, positive = clockwise.
    private static void Think(Instance inst, Enemy enemy, float dt, double now, Action<string, string> log)
    {
        if (now < enemy.ActiveAt)
        {
            // The AI has not started: a shield its first state asks for already holds.
            HoldSpawnShield(enemy, now);
            return;
        }

        // Walls, chests and wrecks: they do not move or turn. (A unit with an AI file decides by itself.)
        if (enemy.Behavior == "idle" && enemy.Ai == null)
        {
            enemy.Vel = 0f;
            return;
        }

        bool validTarget = inst.HasPlayer && inst.PlayerAlive;
        float dx = inst.PlayerX - enemy.X;
        float dy = inst.PlayerY - enemy.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);

        // The Dig: still flying in from an end of the route. No shooting until it reaches the placed point.
        if (enemy.Arriving)
        {
            float adx = enemy.DestX - enemy.X;
            float ady = enemy.DestY - enemy.Y;
            float ad = MathF.Sqrt(adx * adx + ady * ady);
            float speed = enemy.ArriveSpeed > 0f ? enemy.ArriveSpeed : Math.Max(enemy.VelMax, 8f);
            if (ad <= 2.2f)
            {
                enemy.X = enemy.DestX;
                enemy.Y = enemy.DestY;
                enemy.Vel = 0f;
                enemy.Arriving = false;
                enemy.HasDest = false;
                enemy.Aggro = true;
                return;
            }
            AiMotion.Steer(ref enemy.X, ref enemy.Y, ref enemy.Rot, ref enemy.Vel, enemy.DestX, enemy.DestY, speed,
                speed, speed, Math.Max(enemy.MaxTurn, 270f), false, dt);
            return;
        }

        // Waiting in place (pre-placed by the script): does not move, turn or aim.
        if (enemy.Asleep)
        {
            if (!(validTarget && enemy.WakeRadius > 0f && dist <= enemy.WakeRadius))
            {
                enemy.Vel = 0f;
                // Not stepping the AI: drop a plume the state it fell asleep in had asked for.
                if (enemy.Ai != null) enemy.Ai.Out.Trail = "";
                return;
            }
            WakeGroupInternal(inst, enemy, now);
        }

        // A unit with an AI file: the AI decides when it fights (aggroRadius does not apply), unless the state flies the unit
        // with a built-in flight: then the unit type's aggroRadius decides, as it does without an AI.
        bool builtinState = enemy.Ai != null && enemy.Ai.Out.UseBuiltin;
        if (enemy.Ai != null && !builtinState) enemy.Aggro = validTarget;
        else if (!validTarget) enemy.Aggro = false;
        else if (!enemy.Aggro && (enemy.Type.AggroRadius <= 0f || dist <= enemy.Type.AggroRadius)) enemy.Aggro = true;

        // Glued to a leader (a train car, a pod, a ring piece): UpdateFormations places it. The AI still runs so it can shoot.
        // A piece whose state flies on its own (AiMove.LeavePlace) goes on below, like a unit in no formation.
        AiOutput? stepped = null;
        if (enemy.Formation != null && enemy.PartIndex >= 0)
        {
            if (enemy.Ai != null)
                stepped = BrainStep(inst, enemy, now, dt, Math.Min(enemy.VelMin, enemy.VelMax), enemy.VelMax, validTarget, log);
            if (!LeftFormationPlace(enemy))
            {
                enemy.Vel = enemy.Formation.Leader.Vel;
                return;
            }
            // It flies by itself now: the course the formation gave a bolted piece would push the client's picture off.
            enemy.Course = null;
        }

        // Fixed cannon: does not move or turn; it fires straight where it points (see Fire). A mine does not move either.
        if ((enemy.Behavior == "fixed" || enemy.Behavior == "mine") && enemy.Ai == null)
        {
            enemy.Vel = 0f;
            return;
        }

        float velMax = enemy.VelMax;
        float velMin = Math.Min(enemy.VelMin, velMax);
        float turnRate = enemy.MaxTurn;
        string mode = FlightMode(enemy, enemy.Behavior, velMax);
        float preferred = Math.Max(2f, enemy.Type.PreferredDistance);

        float targetX = 0f;
        float targetY = 0f;
        float targetVel = 0f;
        bool brainHold = false;
        bool slide = false;
        if (enemy.Ai != null)
        {
            // The AI picks the destination itself ("brain"), or hands the flight to one of the built-in ones below.
            // A follower that left its place has already stepped its AI this tick (above).
            AiOutput brain = stepped ?? BrainStep(inst, enemy, now, dt, velMin, velMax, validTarget, log);
            if (brain.TurnMult > 0f) turnRate *= brain.TurnMult;
            if (brain.TopSpeed > 0f)
            {
                velMax = brain.TopSpeed;
                velMin = Math.Min(velMin, velMax);
            }
            if (brain.UseBuiltin)
            {
                string flight = brain.Builtin.Length > 0 ? NormalizeBehavior(brain.Builtin) : enemy.Behavior;
                velMax *= brain.SpeedMult;
                velMin = Math.Min(velMin * brain.SpeedMult, velMax);
                if (flight is "fixed" or "mine" or "idle")
                {
                    // Walls, crates, wrecks and fixed cannons do not move or turn.
                    enemy.Vel = 0f;
                    return;
                }
                mode = FlightMode(enemy, flight, velMax);
            }
            else
            {
                mode = "brain";
                targetX = brain.TargetX;
                targetY = brain.TargetY;
                targetVel = brain.TargetVel;
                brainHold = brain.Hold;
                slide = brain.Slide;
            }
        }

        // Thrown (the toss move): the AI says where it is. No steering, no separation, and it flies over walls.
        if (enemy.Ai != null && enemy.Ai.Out.Thrown)
        {
            enemy.Thrown = true;
            enemy.Course = enemy.Ai.Out.ThrowDir;
            AiMotion.Thrown(ref enemy.X, ref enemy.Y, ref enemy.Rot, ref enemy.Vel, enemy.Ai.Out, SpinOf(enemy), dt);
            return;
        }
        // It landed: nothing of the flight speed is left.
        if (enemy.Thrown)
        {
            enemy.Thrown = false;
            enemy.Course = null;
            enemy.Vel = 0f;
        }

        switch (mode)
        {
            case "brain":
                break;

            case "turret":
                targetX = validTarget ? inst.PlayerX : enemy.X + MathF.Sin(enemy.Rot * Rad);
                targetY = validTarget ? inst.PlayerY : enemy.Y + MathF.Cos(enemy.Rot * Rad);
                targetVel = 0f;
                break;

            case "circle":
                OrbitPoint(inst, enemy, preferred, 75f, out targetX, out targetY);
                targetVel = Lerp(velMin, velMax, 0.75f);
                break;

            case "route":
                // Follows the path of the map, whether or not the player is close: forever (a boss circling a ring), or once
                // ("routeStops": a boss that backs down a tunnel). Where it stops, or waits for the drill, it stands turned
                // the way it was.
                targetVel = velMax;
                if (enemy.Type.RoutePoints is not { Count: > 1 } || AwaitsDrill(inst, enemy) ||
                    !RouteTarget(enemy, velMax, out targetX, out targetY))
                {
                    targetX = enemy.X + MathF.Sin(enemy.Rot * Rad) * 5f;
                    targetY = enemy.Y + MathF.Cos(enemy.Rot * Rad) * 5f;
                    targetVel = 0f;
                    brainHold = true;
                }
                break;

            case "drill":
                // The tunneling drill: the dungeon server sets where it goes and when it stops. No aggro, no dodging, no separation.
                targetX = enemy.HasDest ? enemy.DestX : enemy.X + MathF.Sin(enemy.Rot * Rad);
                targetY = enemy.HasDest ? enemy.DestY : enemy.Y + MathF.Cos(enemy.Rot * Rad);
                targetVel = enemy.DrillHold || !enemy.HasDest ? 0f : velMax;
                break;

            case "kamikaze":
                // Bomb: goes straight for the player (a little ahead of where the plane is going) at 60% of its top
                // speed, so it can be outrun and shot down; it explodes on contact (see Update).
                targetX = validTarget ? inst.PlayerX + inst.PlayerVX * 0.25f : enemy.X + MathF.Sin(enemy.Rot * Rad);
                targetY = validTarget ? inst.PlayerY + inst.PlayerVY * 0.25f : enemy.Y + MathF.Cos(enemy.Rot * Rad);
                targetVel = velMax * 0.6f;
                break;

            case "charge":
                if (enemy.Charging)
                {
                    // Dives at the player...
                    targetX = inst.PlayerX + inst.PlayerVX * 0.4f;
                    targetY = inst.PlayerY + inst.PlayerVY * 0.4f;
                    targetVel = velMax;
                    if (dist < Math.Max(3f, preferred * 0.35f))
                    {
                        enemy.Charging = false;
                        enemy.ManeuverChangeAt = now + 1.4;
                    }
                }
                else
                {
                    // ...passes straight through and turns around.
                    targetX = enemy.X + MathF.Sin(enemy.Rot * Rad) * 20f;
                    targetY = enemy.Y + MathF.Cos(enemy.Rot * Rad) * 20f;
                    targetVel = velMax;
                    if (now >= enemy.ManeuverChangeAt) enemy.Charging = true;
                }
                break;

            case "patrol":
                if (now >= enemy.NextPatrol || Distance(enemy.X, enemy.Y, enemy.PatrolX, enemy.PatrolY) < 3f)
                {
                    float a = (float)(rng.NextDouble() * Math.PI * 2.0);
                    float r = 4f + (float)rng.NextDouble() * 8f;
                    enemy.PatrolX = enemy.HomeX + MathF.Sin(a) * r;
                    enemy.PatrolY = enemy.HomeY + MathF.Cos(a) * r;
                    enemy.NextPatrol = now + 4.0 + rng.NextDouble() * 3.0;
                }
                targetX = enemy.PatrolX;
                targetY = enemy.PatrolY;
                targetVel = Math.Max(velMin, velMax * 0.45f);
                break;

            case "escort":
                if (enemy.HasDest)
                {
                    // Goes to the destination and circles there (shows the way to the player).
                    float until = Distance(enemy.X, enemy.Y, enemy.DestX, enemy.DestY);
                    if (until > 3f)
                    {
                        targetX = enemy.DestX;
                        targetY = enemy.DestY;
                    }
                    else
                    {
                        float around = (float)(now * 90.0) * Rad;
                        targetX = enemy.DestX + MathF.Sin(around) * 3f;
                        targetY = enemy.DestY + MathF.Cos(around) * 3f;
                    }
                    targetVel = velMax;
                }
                else if (validTarget)
                {
                    // Follows the player closely.
                    OrbitPoint(inst, enemy, preferred, 40f, out targetX, out targetY);
                    targetVel = dist > preferred * 2f ? velMax : Lerp(velMin, velMax, 0.5f);
                }
                else
                {
                    targetX = enemy.X + MathF.Sin(enemy.Rot * Rad) * 5f;
                    targetY = enemy.Y + MathF.Cos(enemy.Rot * Rad) * 5f;
                    targetVel = velMin;
                }
                break;

            default: // chase: gets close and circles at the preferred distance
                OrbitPoint(inst, enemy, preferred, 30f, out targetX, out targetY);
                targetVel = dist > preferred * 1.6f ? velMax : Lerp(velMin, velMax, 0.55f);
                break;
        }

        // The Dig: a magnet bomb flies at the drill, and a turret turns to face it while the drill is in range.
        if (DrillOf(inst) is Enemy drill)
        {
            if (string.Equals(enemy.Type.DrillThreat, "blast", StringComparison.OrdinalIgnoreCase))
            {
                targetX = drill.X;
                targetY = drill.Y;
                targetVel = velMax;
            }
            else if (string.Equals(enemy.Type.DrillThreat, "shot", StringComparison.OrdinalIgnoreCase) &&
                Distance(enemy.X, enemy.Y, drill.X, drill.Y) <= DrillShotRange(enemy))
            {
                targetX = drill.X;
                targetY = drill.Y;
                targetVel = 0f;
            }
        }

        // A route flown once ("routeStops") is a path the map drew: no room holds the unit back on it, and the units it goes
        // past do not push it aside.
        bool onRails = mode == "route" && enemy.Type.RouteStops;

        // Separation: enemies do not stack. A unit that slides (a locked guard, a dash) keeps the place its AI gives it, and one
        // that holds does not move anyway: the push would only swing its nose off where its state points it.
        if (!slide && !brainHold && mode != "drill" && !onRails)
        {
            foreach (Enemy outro in inst.Enemies.Values)
            {
                if (outro == enemy || outro.Lobbed) continue;
                if (enemy.Formation != null && ReferenceEquals(outro.Formation, enemy.Formation)) continue;   // its own cars and pods
                float ox = enemy.X - outro.X;
                float oy = enemy.Y - outro.Y;
                float d2 = ox * ox + oy * oy;
                if (d2 >= 16f || d2 < 0.0001f) continue;
                float d = MathF.Sqrt(d2);
                float push = (4f - d) * 3f;
                targetX += ox / d * push;
                targetY += oy / d * push;
            }
        }

        // A turret stands where it was placed. The room margin below is for units that fly: on a corridor only a few
        // units wide (The Dig's tunnel is 9) it clamps a turret on the wall into the middle of the room.
        bool standing = mode == "turret";

        // Area: outside it, goes back to the center; the destination is never outside.
        // With an area (script room) the room's rotated rectangle applies; without one, the arena square.
        ArenaConfig arena = config.Arena;
        float limit = Math.Max(5f, arena.Limit);
        if (standing || enemy.FreeRoam || onRails)
        {
            // No limit: an ally that passes through the rooms, a turret on its point, or a unit on its route.
        }
        else if (enemy.Area.HasValue)
        {
            Ground.Rect room = enemy.Area.Value;
            if (!Inside(room, enemy.X, enemy.Y, HardMargin))
                Ground.ToWorld(room.CenterA, room.CenterB, out targetX, out targetY);
            ConfineTo(room, false, ref targetX, ref targetY, DestMargin);
        }
        else
        {
            if (Math.Abs(enemy.X - arena.CenterX) > limit || Math.Abs(enemy.Y - arena.CenterY) > limit)
            {
                targetX = arena.CenterX;
                targetY = arena.CenterY;
            }
            targetX = Math.Clamp(targetX, arena.CenterX - limit, arena.CenterX + limit);
            targetY = Math.Clamp(targetY, arena.CenterY - limit, arena.CenterY + limit);
        }

        float prevX = enemy.X;
        float prevY = enemy.Y;

        // Turn toward the destination, or slide straight there while the body spins (Shared\EnemyAi\AiMath.cs).
        if (slide && enemy.Ai != null)
            AiMotion.Slide(ref enemy.X, ref enemy.Y, ref enemy.Rot, ref enemy.Vel, out _, targetX, targetY,
                brainHold ? 0f : targetVel, velMax, turnRate, SpinOf(enemy), enemy.Ai.Out.FaceRot, dt);
        else
            AiMotion.Steer(ref enemy.X, ref enemy.Y, ref enemy.Rot, ref enemy.Vel, targetX, targetY, targetVel,
                velMin, velMax, turnRate, mode == "turret" || brainHold, dt);

        if (enemy.FreeRoam) return;
        if (!standing && !onRails)
        {
            if (enemy.Area.HasValue)
            {
                // Never crosses the room's wall.
                ConfineTo(enemy.Area, false, ref enemy.X, ref enemy.Y, HardMargin);
            }
            else
            {
                float hard = limit + 4f;
                enemy.X = Math.Clamp(enemy.X, arena.CenterX - hard, arena.CenterX + hard);
                enemy.Y = Math.Clamp(enemy.Y, arena.CenterY - hard, arena.CenterY + hard);
            }
        }

        // The walls inside the room (pillars, narrowings, the sides of a corridor): the unit stops at them and slides along.
        if (mode != "drill") KeepOutOfWalls(inst, enemy, prevX, prevY);
    }

    // A piece of a formation flies on its own while the state of its AI says so (AiMove.LeavePlace): it leaves the place it was
    // glued to (ring, slot, chain, points or follow) until a state without it begins.
    private static bool LeftFormationPlace(Enemy enemy)
    {
        return enemy.Formation != null && enemy.Ai != null && enemy.Ai.Out.LeavePlace && enemy.FormationSlot is { Glued: true };
    }

    // Degrees per second the body of the unit turns by itself in the state it is in (0 = it does not). The turn multipliers
    // of the state and of the unit type scale it, like they scale how fast the unit may turn.
    private static float SpinOf(Enemy enemy)
    {
        AiOutput? o = enemy.Ai?.Out;
        if (o == null || o.SpinRate == 0f) return 0f;
        return AiMotion.ScaledSpin(o.SpinRate, o.TurnMult, enemy.Type.TurnMultiplier);
    }

    // Which flight code a behavior name runs: away from the player a unit patrols; a route needs its points; a unit that
    // cannot move stands like a turret.
    private static string FlightMode(Enemy enemy, string behavior, float velMax)
    {
        if (behavior == "route") return "route";    // without points it stands turned the way it is (Think)
        if (behavior == "drill") return "drill";
        if (velMax <= 0.05f) return "turret";
        return behavior == "escort" ? "escort" : (enemy.Aggro ? behavior : "patrol");
    }

    // Next point of the unit's route: starts at the nearest one (a route flown once: at the first) and goes on to the next
    // each time it gets close. False = a route flown once has reached its end.
    private static bool RouteTarget(Enemy enemy, float velMax, out float x, out float y)
    {
        List<(float X, float Y)> points = enemy.Type.RoutePoints!;
        bool once = enemy.Type.RouteStops;
        if (enemy.RouteIndex < 0 || enemy.RouteIndex >= points.Count)
        {
            float best = float.MaxValue;
            int pick = 0;
            for (int i = 0; !once && i < points.Count; i++)
            {
                float d = Distance(enemy.X, enemy.Y, points[i].X, points[i].Y);
                if (d < best)
                {
                    best = d;
                    pick = i;
                }
            }
            enemy.RouteIndex = pick;
        }
        for (int guard = 0; guard < points.Count && Distance(enemy.X, enemy.Y, points[enemy.RouteIndex].X, points[enemy.RouteIndex].Y) < RouteArrival; guard++)
        {
            if (once && enemy.RouteIndex == points.Count - 1) break;
            enemy.RouteIndex = (enemy.RouteIndex + 1) % points.Count;
        }
        x = points[enemy.RouteIndex].X;
        y = points[enemy.RouteIndex].Y;
        if (once && enemy.RouteIndex == points.Count - 1 && Distance(enemy.X, enemy.Y, x, y) <= Math.Max(0.3f, velMax * 0.1f))
            enemy.RouteDone = true;
        return !enemy.RouteDone;
    }

    // The Dig: a unit the drill follows stands while the drill is far behind it (a little more than the distance the drill
    // waits at, so the two move together).
    private static bool AwaitsDrill(Instance inst, Enemy enemy) =>
        enemy.Type.DrillFollowDistance > 0f && DrillOf(inst) is Enemy drill &&
        Distance(enemy.X, enemy.Y, drill.X, drill.Y) > enemy.Type.DrillFollowDistance + 2f;

    // Point on the circle of radius "radius" around the player, ahead by "deviation" degrees in the orbit direction.
    // Far from the player the point is almost on the line to them (the enemy approaches); close, it goes around.
    private static void OrbitPoint(Instance inst, Enemy enemy, float radius, float deviation, out float x, out float y)
    {
        float heading = Heading(inst.PlayerX, inst.PlayerY, enemy.X, enemy.Y);
        float a = (heading + enemy.OrbitDirection * deviation) * Rad;
        x = inst.PlayerX + MathF.Sin(a) * radius;
        y = inst.PlayerY + MathF.Cos(a) * radius;
    }

    // The tunneling drill of this instance, if it is still alive.
    private static Enemy? DrillOf(Instance inst)
    {
        foreach (Enemy enemy in inst.Enemies.Values)
        {
            if (enemy.Health > 0f && string.Equals(enemy.Behavior, "drill", StringComparison.OrdinalIgnoreCase)) return enemy;
        }
        return null;
    }

    // How far a "shot" threat reaches the drill. The ancient turrets' own guns have range 1.5 and damage 0 (a muzzle
    // marker), so a type that does not set shotRange uses this instead.
    private static float DrillShotRange(Enemy enemy)
    {
        return enemy.Type.ShotRange > 0f ? enemy.Type.ShotRange : 16f;
    }

    // A planted mine as the drill comes by: the ring around it, then the flight at the drill. Returns how far it is now.
    private static float ApproachDrill(Enemy enemy, Enemy drill, float dt)
    {
        float distance = Distance(enemy.X, enemy.Y, drill.X, drill.Y);
        if (enemy.Type.DrillChaseDistance > 0f && distance <= enemy.Type.DrillChaseDistance) enemy.DrillChasing = true;

        if (enemy.Type.DrillWarningEffect.Length > 0 && enemy.Type.DrillWarningDistance > 0f && enemy.ShieldUntil <= 0)
        {
            bool near = enemy.DrillChasing || distance <= enemy.Type.DrillWarningDistance;
            short effect = near ? MonoHash.StatefulEffectId(enemy.Type.DrillWarningEffect) : enemy.BaseEffect;
            if (enemy.EffectId != effect)
            {
                enemy.EffectId = effect;
                enemy.EffectChanged = true;
            }
        }

        if (!enemy.DrillChasing || distance < 0.001f) return distance;
        float speed = enemy.Type.DrillChaseSpeed > 0f ? enemy.Type.DrillChaseSpeed : 3f;
        float step = Math.Min(distance, speed * dt);
        // Rot and Vel are what the clients fly the mine with between two updates.
        enemy.Rot = Heading(enemy.X, enemy.Y, drill.X, drill.Y);
        enemy.Vel = speed;
        enemy.X += (drill.X - enemy.X) / distance * step;
        enemy.Y += (drill.Y - enemy.Y) / distance * step;
        return distance - step;
    }

    // Turrets and magnet bombs of The Dig. The client's bullets of the AI team are not authoritative against a green-team
    // unit (BulletScript.IsCollisionAuthoritative), so a shot at the drill would only draw. This applies the damage here.
    // Returns true when a bomb touched the drill or a player and has to be removed.
    private static bool ThreatenDrill(Instance inst, Enemy enemy, float dt, double now, Action<string, string> log)
    {
        if (enemy.Asleep || enemy.Team != EnemyTeam) return false;
        string threat = enemy.Type.DrillThreat ?? "";
        if (threat.Length == 0) return false;
        Enemy? drill = DrillOf(inst);
        if (drill == null) return false;

        if (string.Equals(threat, "planted", StringComparison.OrdinalIgnoreCase))
        {
            if (enemy.Arriving) return false;
            float radius = enemy.Type.ContactRadius > 0f ? enemy.Type.ContactRadius : 1.5f;
            if (ApproachDrill(enemy, drill, dt) > radius) return false;
            float fraction = enemy.Type.DrillFraction > 0f ? enemy.Type.DrillFraction : 0.05f;
            if (GetHealthPoints(inst.Connection, drill.ShortId, out _, out float max) && max > 0f)
            {
                TakeDamage(inst.Connection, drill.ShortId, max * fraction, now, log);
                foreach (NetConnection member in inst.Members.ToList())
                    ScreenEffects.ShowDamage(inst.Server, member, drill.X, drill.Y, enemy.Rot + 180f);
                log("ENEMY", inst.Role + " " + Describe(enemy) + " blew up on the drill for " + Num(max * fraction));
            }
            return true;
        }

        if (string.Equals(threat, "blast", StringComparison.OrdinalIgnoreCase))
        {
            // The drill's own radius is 0 in the game data; the extra is the body of the machine.
            float reach = Math.Max(1.6f, enemy.Type.ContactRadius) + 1.2f;
            bool onDrill = Distance(enemy.X, enemy.Y, drill.X, drill.Y) <= reach;
            bool onPlayer = inst.HasPlayer && inst.PlayerAlive &&
                Distance(enemy.X, enemy.Y, inst.PlayerX, inst.PlayerY) <= Math.Max(1.2f, enemy.Type.ContactRadius);
            if (!onDrill && !onPlayer) return false;
            if (onDrill)
            {
                float damage = enemy.Type.DrillDamage > 0f ? enemy.Type.DrillDamage : 160f;
                TakeDamage(inst.Connection, drill.ShortId, damage, now, log);
                foreach (NetConnection member in inst.Members.ToList())
                    ScreenEffects.ShowDamage(inst.Server, member, drill.X, drill.Y, enemy.Rot + 180f);
                log("ENEMY", inst.Role + " " + Describe(enemy) + " hit the drill for " + Num(damage));
            }
            return true;
        }

        if (!string.Equals(threat, "shot", StringComparison.OrdinalIgnoreCase)) return false;
        if (now < enemy.ActiveAt + FirstShotDelay(enemy)) return false;
        if (Distance(enemy.X, enemy.Y, drill.X, drill.Y) > DrillShotRange(enemy)) return false;

        // A missile (escortturretmissile): it flies at the drill and the pilots can shoot it down. The turret's own gun
        // deals 0 (a muzzle marker), so the missile is the shot. Without "missile", the old instant damage still applies.
        if (enemy.Type.Missile.Length > 0)
        {
            if (!MissileReady(enemy, now, out GunState? gun)) return false;
            float rot = Heading(enemy.X, enemy.Y, drill.X, drill.Y);
            LaunchDrillMissile(inst, enemy, drill, rot, now, log);
            SpendMissile(enemy, gun, now);
            return false;
        }

        if (enemy.Guns.Count == 0) return false;
        // The ancient turrets' guns deal 0 in the game data (a muzzle marker). drillDamage is the points of one shot.
        float perShot = enemy.Type.DrillDamage > 0f ? enemy.Type.DrillDamage : 5f;
        float fireRateMult = Positive(enemy.Type.FireRateMultiplier) * DungeonFireScale(inst, enemy, 1f);
        foreach (GunState gun in enemy.Guns)
        {
            GameGun m = gun.Model;
            if (!GunAllowed(enemy, m.Index)) continue;
            if (gun.Ammo <= 0)
            {
                if (now < gun.ReloadUntil) continue;
                gun.Ammo = Math.Max(1, m.Burst);
            }
            if (now < gun.NextShot) continue;

            float relative = AngleDifference(enemy.Rot, Heading(enemy.X, enemy.Y, drill.X, drill.Y));
            if (!AimGun(gun, true, relative, now, out float gunRotation)) gunRotation = relative;
            SendShot(inst, enemy, m, gunRotation, now);
            TakeDamage(inst.Connection, drill.ShortId, perShot, now, log);
            foreach (NetConnection member in inst.Members.ToList())
                ScreenEffects.ShowDamage(inst.Server, member, drill.X, drill.Y, enemy.Rot + 180f);
            gun.Aim = gunRotation;
            gun.AimAt = now;
            gun.Ammo--;
            float fireRate = (m.FireRate > 0.05f ? m.FireRate : 2f) * fireRateMult;
            double between = 1.0 / Math.Max(0.05f, fireRate);
            gun.NextShot = now + between;
            double reload = Math.Max(0f, m.Reload) / Math.Max(0.05f, fireRateMult);
            gun.ReloadUntil = now + Math.Max(reload, between);
            if (!inst.Enemies.ContainsKey(drill.ShortId)) break;
        }
        return false;
    }

    // True when the turret's gun (or a plain timer, when it has none) is ready to launch another ball.
    private static bool MissileReady(Enemy enemy, double now, out GunState? gun)
    {
        gun = null;
        if (enemy.Guns.Count == 0) return now >= enemy.NextMissile;
        foreach (GunState candidate in enemy.Guns)
        {
            if (!GunAllowed(enemy, candidate.Model.Index)) continue;
            if (candidate.Ammo <= 0 && now < candidate.ReloadUntil) continue;
            if (now < candidate.NextShot) continue;
            gun = candidate;
            return true;
        }
        return false;
    }

    private static void SpendMissile(Enemy enemy, GunState? gun, double now)
    {
        float rate = gun != null && gun.Model.FireRate > 0.05f ? gun.Model.FireRate : 0.45f;
        // The mount's own rate is a muzzle marker (2 a second). The gap is the map's drillSecondsBetweenTurretMissiles (3.2 s).
        double between = enemy.Type.MissileGap > 0f ? enemy.Type.MissileGap : Math.Max(3.2, 1.0 / rate);
        if (gun == null)
        {
            enemy.NextMissile = now + between;
            return;
        }
        if (gun.Ammo <= 0) gun.Ammo = Math.Max(1, gun.Model.Burst);
        gun.Ammo--;
        gun.NextShot = now + between;
        double reload = Math.Max(0f, gun.Model.Reload);
        gun.ReloadUntil = now + Math.Max(reload, between);
    }

    // One ball, at the turret, already flying. The pilots can shoot it; reaching the drill is the blast.
    private static void LaunchDrillMissile(Instance inst, Enemy turret, Enemy drill, float rot, double now, Action<string, string> log)
    {
        int slash = turret.TypeKey.LastIndexOf('/');
        string key = (slash >= 0 ? turret.TypeKey.Substring(0, slash + 1) : "") + turret.Type.Missile;
        int id = CreateFromScript(inst.Server, inst.Connection, inst.Role, key, turret.X, turret.Y, rot, "drill-shot", null,
            null, now, log);
        if (id == 0) return;
        float speed = GetEnemyType(key) is EnemyType launched && launched.CruiseSpeed > 0f ? launched.CruiseSpeed : 1f;
        SetCruise(inst.Connection, id, speed);
    }

    // The guns with no damage of a type with "drawsHarmlessGuns", each at its own fire rate, straight out of its mount. Not
    // an attack: no target, no range and no AI state is needed (Fire leaves those guns alone).
    private static void DrawHarmlessGuns(Instance inst, Enemy enemy, double now)
    {
        if (enemy.Asleep || enemy.Arriving) return;
        foreach (GunState gun in enemy.Guns)
        {
            GameGun m = gun.Model;
            if (m.Damage > 0f || now < gun.NextShot) continue;
            SendShot(inst, enemy, m, m.Angle, now);
            gun.NextShot = now + 1.0 / Math.Max(0.5f, m.FireRate);
        }
    }

    // Guns: a charge (burst) fired at the fire rate (rof); after the charge, it waits for the reload (cooldown).
    // Same logic as the client's GunMountInfo.FireBullet/MaybeReload.
    private static void Fire(Instance inst, Enemy enemy, double now)
    {
        // Allies and idle objects do not shoot the player. A blast (a mine, a turret missile) explodes on contact instead,
        // and a turret that launches a missile does not also fire its muzzle marker at the pilot.
        if (enemy.Team != EnemyTeam || enemy.Behavior == "idle") return;
        if (string.Equals(enemy.Type.DrillThreat, "blast", StringComparison.OrdinalIgnoreCase)) return;
        if (enemy.Type.Missile.Length > 0) return;
        if (now < enemy.ActiveAt + FirstShotDelay(enemy)) return;
        // An AI file decides, state by state, whether the unit shoots, with which guns, how fast, how far and how it aims.
        AiOutput? brain = enemy.Ai?.Out;
        // Guns that take turns (fire.oneAtATime, AiGunTurns). It takes two guns to take turns.
        bool oneAtATime = brain != null && brain.OneAtATime &&
            enemy.Guns.Count(g => g.Model.Damage > 0f && GunAllowed(enemy, g.Model.Index)) > 1;
        // The mounts' own clocks run whether or not the unit shoots now (the client ticks every mount every frame). Guns that take
        // turns follow no clock but their own.
        if (!oneAtATime) TickMounts(enemy, now);
        bool canAim = enemy.Aggro && inst.HasPlayer && inst.PlayerAlive;
        float fireRateMult = Positive(enemy.Type.FireRateMultiplier);

        float aimLead = enemy.Type.AimLead;
        float rangeOverride = 0f;
        // fire.always: shoots with or without a player and ignores the range. A unit that is asleep (waiting for the script or
        // for a player to come near) still does not shoot.
        bool always = false;
        if (brain != null)
        {
            if (!brain.FireEnabled) return;
            fireRateMult *= brain.RateMult;
            rangeOverride = brain.Range;
            if (brain.AimLead >= 0f) aimLead = brain.AimLead;
            always = brain.AlwaysFire && !enemy.Asleep;
        }
        fireRateMult *= DungeonFireScale(inst, enemy, fireRateMult, oneAtATime);

        if (oneAtATime && !enemy.GunTurns.Ready(now)) return;
        for (int step = 0; step < enemy.Guns.Count; step++)
        {
            // Every gun in order, or (one at a time) from the gun that holds the turn until one takes it.
            int at = oneAtATime ? enemy.GunTurns.Gun(step, enemy.Guns.Count) : step;
            GunState gun = enemy.Guns[at];
            GameGun m = gun.Model;
            if (!GunAllowed(enemy, m.Index)) continue;
            if (m.Damage <= 0f) continue;
            // fire.sweep: this mount's start offset, counted from the beginning of the state.
            if (brain != null && brain.Sweep && m.Pattern != null && enemy.Ai!.StateTime(now) < m.Pattern.SyncOffset) continue;

            if (gun.Ammo <= 0 && now >= gun.ReloadUntil) gun.Ammo = Math.Max(1, m.Burst);
            if (gun.Ammo <= 0) continue;    // cooling down (with turns: the next gun may have it)
            // Between two shots of its burst, or nobody to shoot at: with turns, the others wait for it.
            if ((!canAim && !always) || now < gun.NextShot)
            {
                if (!oneAtATime) continue;
                enemy.GunTurns.Hold(at);
                return;
            }

            float tx = inst.PlayerX;
            float ty = inst.PlayerY;
            float dist = Distance(enemy.X, enemy.Y, tx, ty);
            float range = rangeOverride > 0f ? rangeOverride : enemy.Type.ShotRange > 0f ? enemy.Type.ShotRange : GunRange(m);
            // A bullet that does not travel (JustShootDammit, speed 0) is a marker left on the path, not a shot at the
            // player. The Worker Bee's trail is that gun: it is laid along the steps whether or not the player is in range.
            bool marker = m.Mode == 7 && m.Speed <= 0.05f;
            if (!marker && !always && dist > range) continue;

            float gunRotation;
            if (IsFixedGun(enemy) || marker)
            {
                // Fixed cannon, or a stationary marker: the burst goes straight out of the gun's mouth.
                gunRotation = m.Angle;
            }
            else
            {
                if (canAim && aimLead > 0f && m.Speed > 0.5f)
                {
                    float t = dist / m.Speed * aimLead;
                    tx += inst.PlayerVX * t;
                    ty += inst.PlayerVY * t;
                }

                // Always fire with no player to aim at: the gun aims along its own mount. A player outside the gun's arc:
                // the shot leaves out of its mouth anyway.
                float relative = canAim ? AngleDifference(enemy.Rot, Heading(enemy.X, enemy.Y, tx, ty)) : m.Angle;
                if (!AimGun(gun, enemy.Type.FreeAim, relative, now, out gunRotation))
                {
                    if (!always) continue;
                    gunRotation = m.Angle;
                }
            }

            SendShot(inst, enemy, m, gunRotation, now);
            gun.Aim = gunRotation;
            gun.AimAt = now;
            gun.Ammo--;

            float fireRate = (m.FireRate > 0.05f ? m.FireRate : 2f) * fireRateMult;
            double betweenShots = 1.0 / Math.Max(0.05f, fireRate);
            gun.NextShot = now + betweenShots;
            double reload = Math.Max(0f, m.Reload) / Math.Max(0.05f, fireRateMult);
            gun.ReloadUntil = now + Math.Max(reload, betweenShots);
            if (!oneAtATime) continue;
            enemy.GunTurns.Hold(at);
            if (enemy.GunTurns.Fired(m.Burst, gun.Ammo, fireRate, brain!.TurnSeconds, gun.NextShot)) gun.Ammo = 0;
            return;
        }
    }

    // Which mount follows which for this unit (null = none does, or "mountSync" is off in enemies.json). See SteambirdsAi.MountSyncPlan.
    private static SteambirdsAi.MountSyncPlan? SyncPlanOf(Enemy enemy)
    {
        if (!config.MountSync) return null;
        GameUnit model = enemy.Model;
        if (!model.SyncPlanBuilt)
        {
            model.SyncPlanBuilt = true;
            SteambirdsAi.MountSyncPlan plan = SteambirdsAi.MountSyncPlan.Build(
                model.Guns.Select(g => g.Name).ToList(), model.Guns.Select(g => g.Pattern).ToList());
            model.SyncPlan = plan.Any ? plan : null;
        }
        return model.SyncPlan;
    }

    // The mount clocks of the game (GunMountInfo.Sync / MaybeReload), for a unit whose mounts follow each other: when the unit wakes,
    // every mount starts empty and reloads its syncOffset later; whenever a mount reloads, the mounts that follow it are emptied and reload
    // their syncOffset later, so their bursts start in step with it. Units whose mounts follow nobody fire as before.
    private static void TickMounts(Enemy enemy, double now)
    {
        if (enemy.Asleep) return;
        SteambirdsAi.MountSyncPlan? plan = SyncPlanOf(enemy);
        if (plan == null || plan.Parent.Length != enemy.Guns.Count) return;

        if (!enemy.MountsSynced)
        {
            enemy.MountsSynced = true;
            for (int i = 0; i < enemy.Guns.Count; i++)
            {
                GunState g = enemy.Guns[i];
                g.Ammo = 0;
                g.NextShot = now;
                g.ReloadUntil = now + plan.Offset[i];
            }
        }
        for (int i = 0; i < enemy.Guns.Count; i++)
        {
            GunState g = enemy.Guns[i];
            if (g.Ammo > 0 || now < g.ReloadUntil) continue;
            g.Ammo = Math.Max(1, g.Model.Burst);
            foreach (int child in plan.Children[i])
            {
                GunState c = enemy.Guns[child];
                c.Ammo = 0;
                c.NextShot = now;
                c.ReloadUntil = now + plan.Offset[child];
            }
        }
    }

    // Dungeons only: the original units picked ONE gun pattern at a time with a state machine that is not in any client
    // build, while this server fires every gun of the template together (the Slicer has four guns and put out ~70 bullets
    // per second). Host settings (dungeons.json): "fireRateScale" multiplies every fire rate and "maxBulletsPerSecond" limits
    // what one unit puts out (the fire rate of all its active guns goes down together until it fits; 0 = no limit).
    private static float DungeonFireScale(Instance inst, Enemy enemy, float fireRateMult, bool oneAtATime = false)
    {
        if (!string.Equals(inst.Role.Trim('[', ']'), DungeonServer.Role, StringComparison.Ordinal)) return 1f;

        float scale = Positive(DungeonCatalog.FireRateScale);
        float cap = DungeonCatalog.MaxBulletsPerSecond;
        if (cap <= 0f || enemy.Type.IgnoreBulletLimit) return scale;

        float perSecond = 0f;
        foreach (GunState gun in enemy.Guns)
        {
            GameGun m = gun.Model;
            if (m.Damage <= 0f) continue;
            if (!GunAllowed(enemy, m.Index)) continue;
            float rate = (m.FireRate > 0.05f ? m.FireRate : 2f) * fireRateMult * scale;
            float bullets = rate * Math.Max(1, m.Multi);
            if (m.Burst > 1 && m.Burst < 1000 && m.Reload > 0f)
            {
                // A charge of "burst" shots and then the reload: the average over the whole cycle.
                float charge = m.Burst / Math.Max(0.05f, rate);
                float reload = m.Reload / Math.Max(0.05f, fireRateMult * scale);
                bullets *= charge / (charge + reload);
            }
            // Guns that take turns never put out more than one of them does.
            perSecond = oneAtATime ? Math.Max(perSecond, bullets) : perSecond + bullets;
        }
        return perSecond > cap ? scale * cap / perSecond : scale;
    }

    // Angle of the gun (relative to the unit's front) for this shot. False = the player is outside the arc.
    // The patterns live in Shared\EnemyAi\AiMath.cs (AiGunAim), shared with the launcher's simulator.
    private static bool AimGun(GunState gun, bool freeAim, float relative, double now, out float rotation)
    {
        GameGun m = gun.Model;
        return AiGunAim.TryAim(m.Mode, m.Angle, m.Arc, m.Burst, gun.Ammo, ref gun.Turn, ref gun.Reverse, freeAim, relative, now, out rotation,
            AiGunAim.IsAnyDirection(m.Mode, m.Arc, m.Name), m.Pattern, m.Multi);
    }

    private static float GunRange(GameGun m)
    {
        return AiGunAim.Range(m.Speed, m.Duration, m.Range);
    }

}
