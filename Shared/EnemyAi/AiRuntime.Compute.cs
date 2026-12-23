namespace SteambirdsAi;

// The running AI: Compute, which works out the motion and the guns of the current state at each step.
public sealed partial class AiRuntime
{
    private void Compute(in AiSense s, float dist)
    {
        AiOutput o = Out;
        if (stateIndex < 0 || stateIndex >= Brain.States.Length)
        {
            o.State = EmptyState;
            o.Hold = true;
            return;
        }
        AiCompiledState state = Brain.States[stateIndex];
        AiMove m = state.Move;
        AiFire f = state.Fire;

        o.State = state;
        o.Hold = false;
        o.LeavePlace = m.LeavePlace;
        o.Thrown = false;
        o.UseBuiltin = false;
        o.Builtin = "";
        o.SpeedMult = 1f;
        o.Free = false;
        o.MinTurn = 0f;

        // Periodic summons of the state, one clock per line.
        for (int i = 0; i < state.Summons.Length && i < summonAt.Length; i++)
        {
            if (AiSummonEntry.IsCorner(state.Summons[i].On)) continue;
            // Counted from the last one gone: while a unit of the line lives, the next summon stays "every" seconds away.
            AiSummonEntry repeat = state.Summons[i];
            if (repeat.AfterGone && s.CountMatching != null && s.CountMatching(repeat.Unit, repeat.Role) > 0)
            {
                if (summonAt[i] < s.Now + repeat.Every)
                {
                    summonAt[i] = s.Now + repeat.Every;
                    StoreSummonClock(state, i);
                }
                continue;
            }
            // A millisecond of slack: with a fixed step (the simulator's 0.05 s) 3 steps of 0.05 s may add up to just under a
            // line's "every" of 0.15 s and make every summon wait one more step.
            // A line with no "every" waits at double.MaxValue after its one summon; a delayed one waits for its first.
            if (s.Now + 0.001 < summonAt[i]) continue;
            if (!QueueSummon(state.Summons[i], s)) continue;
            summonAt[i] = state.Summons[i].Every > 0f ? s.Now + state.Summons[i].Every : double.MaxValue;
            StoreSummonClock(state, i);
        }
        o.ShieldOn = s.Now < shieldUntil;
        o.ShieldEffect = state.ShieldEffect;
        o.Trail = state.Trail;

        o.Warning = "";
        if (state.Warning.Length > 0 && s.Now + 0.001 >= warnAt)
        {
            o.Warning = state.Warning;
                // At each corner instead of on a timer: after the start, CornerWarning plays it.
            warnAt = state.WarningEvery > 0f && !state.WarningOnCorner ? s.Now + state.WarningEvery : double.MaxValue;
        }

        o.LoopEffect = "";
        if (Brain.LoopEffect.Length > 0 && s.Now + 0.001 >= loopEffectAt)
        {
            o.LoopEffect = Brain.LoopEffect;
            // Counted from when it was due, not from this tick: at 0.1 s a late tick would stretch every gap. After a long pause it starts over.
            loopEffectAt += Brain.LoopEffectEvery;
            if (loopEffectAt <= s.Now) loopEffectAt = s.Now + Brain.LoopEffectEvery;
        }

        o.TopSpeed = Math.Max(0f, m.TopSpeed);
        o.Accel = Math.Max(0f, m.Accel);
        float top = o.TopSpeed > 0f ? o.TopSpeed : Math.Max(0f, s.VelMax);
        // spinBelow: the body spins only once health is down to that fraction (Kai from 50% on); above it the move runs without the spin.
        o.SpinRate = m.SpinBelow > 0f && s.HealthFraction > m.SpinBelow ? 0f : m.SpinRate;
        o.Slide = o.SpinRate != 0f;
        o.FaceRot = float.NaN;
        float speed = Math.Max(0f, m.Speed);
        float ahead = 8f;
        float forwardX = s.X + MathF.Sin(s.Rot * AiMath.Rad) * ahead;
        float forwardY = s.Y + MathF.Cos(s.Rot * AiMath.Rad) * ahead;

        switch (m.Mode)
        {
            case "orbit":
                if (OrbitCenter(m.Around, s, out float ox, out float oy))
                {
                    if (m.Lock && m.Around.Length > 0 && !m.Around.Equals("player", StringComparison.OrdinalIgnoreCase))
                    {
                        // A fixed place on the circle, turning with the summoner's body.
                        bool revolves = m.Revolve > 0f;
                        float side = m.Spin < 0 ? -1f : 1f;
                        float baseRot = !revolves && m.Around.Equals("summoner", StringComparison.OrdinalIgnoreCase) && s.HasSummoner ? s.SummonerRot : 0f;
                        float radius = Math.Max(1f, m.Distance);
                        if (float.IsNaN(lockAngle))
                        {
                            lockAngle = AiMath.NormalizeAngle(AiMath.Heading(ox, oy, s.X, s.Y) - baseRot);
                            lockRadius = AiMath.Distance(s.X, s.Y, ox, oy);
                            lockedAt = s.Now;
                        }
                        // The speed below is four times the gap, so a moving place is aimed at a quarter of a second ahead of itself: the
                        // unit then flies right on it. An even pace (steady) aims one tick ahead instead, so the unit does not slow down
                        // before the end of the spiral and goes on into the next move without a stop.
                        bool steady = m.Steady && m.CloseSeconds > 0f;
                        float lead = steady ? SteadyLead : 0.25f;
                        float elapsed = (float)(s.Now - lockedAt) + (revolves || m.CloseSeconds > 0f ? lead : 0f);
                        float slot;
                        if (steady)
                        {
                            // One speed all along the spiral: the share of its length gone is the share of CloseSeconds gone.
                            float sweep = revolves ? side * m.Revolve * m.CloseSeconds : 0f;
                            float along = AiMath.SpiralAt(lockRadius, radius, sweep, Math.Min(1f, elapsed / m.CloseSeconds));
                            radius = lockRadius + (radius - lockRadius) * along;
                            slot = baseRot + lockAngle + sweep * along;
                        }
                        else
                        {
                            if (m.CloseSeconds > 0f) radius = lockRadius + (radius - lockRadius) * Math.Min(1f, elapsed / m.CloseSeconds);
                            slot = baseRot + lockAngle + (revolves ? side * m.Revolve * elapsed : 0f);
                        }
                        o.TargetX = ox + MathF.Sin(slot * AiMath.Rad) * radius;
                        o.TargetY = oy + MathF.Cos(slot * AiMath.Rad) * radius;
                        float gap = AiMath.Distance(s.X, s.Y, o.TargetX, o.TargetY);
                        o.TargetVel = Math.Min(top * Math.Max(0.1f, m.FarSpeed ?? Math.Max(speed, 0.6f)), gap / lead);
                        o.Slide = true;
                        if (revolves)
                        {
                            // Along the circle, the way it goes (faceForward), or with faceOffset from the line out of the center.
                            float at = slot - side * m.Revolve * 0.25f;
                            o.FaceRot = AiMath.NormalizeAngle(at + (m.FaceForward || m.FaceOffset == 0f ? 90f * side : m.FaceOffset));
                        }
                        else if (m.FaceForward)
                        {
                            if (!float.IsNaN(lastSummonerRot))
                            {
                                float turned = AiMath.AngleDifference(lastSummonerRot, baseRot);
                                if (Math.Abs(turned) > 0.001f) summonerTurn = turned > 0f ? 1f : -1f;
                            }
                            lastSummonerRot = baseRot;
                            o.FaceRot = AiMath.NormalizeAngle(slot + 90f * summonerTurn);
                        }
                        else o.FaceRot = AiMath.NormalizeAngle(slot + (m.FaceOffset == 0f ? 90f : m.FaceOffset));
                    }
                    else Orbit(s, m, ox, oy, Math.Max(2f, m.Distance), AiMath.Distance(s.X, s.Y, ox, oy), speed, top, o);
                }
                else
                {
                    o.TargetX = forwardX;
                    o.TargetY = forwardY;
                    o.TargetVel = top * speed;
                }
                break;

            case "path":
            {
                // A heading (facing) makes the unit slide along the path with its body held that way, as a spin does but steady.
                string pathFacing = (m.Facing ?? "").Trim().ToLowerInvariant();
                if (pathFacing.Length > 0)
                {
                    o.Slide = true;
                    o.FaceRot = PathFace(pathFacing, s);
                }
                List<AiPoint>? points = m.Points;
                int count = points?.Count ?? 0;
                if (count == 0)
                {
                    o.Hold = true;
                    o.TargetX = forwardX;
                    o.TargetY = forwardY;
                    o.TargetVel = 0f;
                    break;
                }
                if (pathIndex >= count) pathIndex = m.Loop ? 0 : count - 1;
                AiPoint point = points![pathIndex];
                PathPoint(m, point, s, out float px, out float py);
                float left = AiMath.Distance(s.X, s.Y, px, py);
                bool last = !m.Loop && pathIndex == count - 1;
                float reach = o.Slide ? 0.3f : Math.Max(1.5f, top * speed * 0.35f);
                float pace = Math.Max(0.5f, top * speed);
                if (pathLegIndex != pathIndex)
                {
                    pathLegIndex = pathIndex;
                    pathLegDeadline = s.Now + left / pace * 2f + 0.75f;
                }
                bool gaveUp = s.Now >= pathLegDeadline;
                if (!last && (left < reach || gaveUp))
                {
                    legsDone++;
                    CornerWarning(state, o);
                    pathIndex = (pathIndex + 1) % count;
                    point = points[pathIndex];
                    PathPoint(m, point, s, out px, out py);
                    left = AiMath.Distance(s.X, s.Y, px, py);
                    last = !m.Loop && pathIndex == count - 1;
                    pathLegIndex = pathIndex;
                    pathLegDeadline = s.Now + left / pace * 2f + 0.75f;
                    gaveUp = false;
                }
                if (last && (left < 1f || gaveUp))
                {
                    o.Hold = true;
                    o.TargetX = s.HasTarget ? s.TargetX : forwardX;
                    o.TargetY = s.HasTarget ? s.TargetY : forwardY;
                    o.TargetVel = 0f;
                    break;
                }
                o.TargetX = px;
                o.TargetY = py;
                o.TargetVel = top * speed * (last ? Math.Clamp(left / 4f, 0.25f, 1f) : 1f);
                break;
            }

            case "zigzag":
            {
                // Straight dashes of "distance" units, each "deviation" degrees off the line to the player, then the other side.
                float legLength = Math.Max(0.5f, m.Distance);
                float pace = Math.Max(0.1f, top * speed);
                bool arrived = !needLeg && AiMath.Distance(s.X, s.Y, legX, legY) < 0.3f;
                if (!needLeg && (arrived || s.Now >= legDeadline))
                {
                    legsDone++;
                    CornerWarning(state, o);
                    legsEver++;
                    needLeg = true;
                    paused = false;
                }
                if (needLeg && m.Pause > 0f && legsEver > 0 && !paused)
                {
                    if (!pausing)
                    {
                        pausing = true;
                        pauseUntil = s.Now + m.Pause;
                    }
                    float faceTo = s.HasTarget ? AiMath.Heading(s.X, s.Y, s.TargetX, s.TargetY) : s.Rot;
                    bool facing = Math.Abs(AiMath.AngleDifference(s.Rot, faceTo)) < 12f;
                    if (s.Now < pauseUntil || (!facing && s.Now < pauseUntil + 1.0))
                    {
                        o.TargetX = s.X;
                        o.TargetY = s.Y;
                        o.TargetVel = 0f;
                        o.Slide = true;
                        o.FaceRot = faceTo;
                        break;
                    }
                    pausing = false;
                    paused = true;
                }
                if (needLeg)
                {
                    needLeg = false;
                    float toward = s.HasTarget ? AiMath.Heading(s.X, s.Y, s.TargetX, s.TargetY) : s.Rot;
                    float jitter = Math.Max(0f, m.Jitter);
                    float off = Math.Clamp(m.Deviation + (float)(rng.NextDouble() * 2.0 - 1.0) * jitter, 0f, 170f);
                    if (s.HasTarget && dist < legLength * 1.5f)
                    {
                        toward += 90f * defaultSpin;
                        off = Math.Min(off, 35f);
                    }
                    legHeading = AiMath.NormalizeAngle(toward + zigSide * off);
                    zigSide = -zigSide;
                    legX = s.X + MathF.Sin(legHeading * AiMath.Rad) * legLength;
                    legY = s.Y + MathF.Cos(legHeading * AiMath.Rad) * legLength;
                    legDeadline = s.Now + legLength / pace * 2.0 + 0.5;
                }
                o.TargetX = legX;
                o.TargetY = legY;
                o.TargetVel = pace;
                o.Slide = true;
                o.FaceRot = legHeading;
                break;
            }

            case "orbitLeader":
                if (s.HasLeader)
                {
                    // Circles the leader of its group (the escorts of a group in the open world).
                    Orbit(s, m, s.LeaderX, s.LeaderY, Math.Max(2f, m.Distance), AiMath.Distance(s.X, s.Y, s.LeaderX, s.LeaderY), speed, top, o);
                }
                else if (s.HasTarget)
                {
                    // No leader (it died, or the unit has none): goes for the player, on a wider circle than the leader's.
                    Orbit(s, m, s.TargetX, s.TargetY, Math.Max(14f, m.Distance * 2f), dist, speed, top, o);
                }
                else
                {
                    o.TargetX = forwardX;
                    o.TargetY = forwardY;
                    o.TargetVel = top * speed;
                }
                break;

            case "approach":
                if (s.HasTarget)
                {
                    o.TargetX = s.TargetX + s.TargetVX * m.Lead;
                    o.TargetY = s.TargetY + s.TargetVY * m.Lead;
                }
                else
                {
                    o.TargetX = forwardX;
                    o.TargetY = forwardY;
                }
                o.TargetVel = top * speed;
                break;

            case "straight":
                o.TargetX = s.X + MathF.Sin(s.Rot * AiMath.Rad) * 20f;
                o.TargetY = s.Y + MathF.Cos(s.Rot * AiMath.Rad) * 20f;
                o.TargetVel = top * speed;
                break;

            case "wander":
            {
                // Around home unless the move says another place. A place that is not there (no player, the summoner died, no leader)
                // is replaced by home, so the unit never stops wandering.
                WanderCenter(m.Around, s, out float wx, out float wy);
                // The point follows the place, unless the move asks for fixed points: then it is measured from where the place was when
                // the point was picked.
                float baseX = m.Absolute ? patrolCX : wx, baseY = m.Absolute ? patrolCY : wy;
                if (needPatrol || s.Now >= nextPatrol || AiMath.Distance(s.X, s.Y, baseX + patrolDX, baseY + patrolDY) < 3f)
                {
                    float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                    float r = Math.Max(1f, m.Distance) * (0.35f + 0.65f * (float)rng.NextDouble());
                    patrolDX = MathF.Sin(angle) * r;
                    patrolDY = MathF.Cos(angle) * r;
                    patrolCX = baseX = wx;
                    patrolCY = baseY = wy;
                    float interval = Math.Max(0.5f, m.Interval);
                    nextPatrol = s.Now + interval * (0.8 + 0.4 * rng.NextDouble());
                    needPatrol = false;
                }
                o.TargetX = baseX + patrolDX;
                o.TargetY = baseY + patrolDY;
                o.TargetVel = top * speed;
                break;
            }

            case "hold":
            {
                o.Hold = true;
                string facing = (m.Facing ?? "").Trim().ToLowerInvariant();
                if (facing == "random" && !float.IsNaN(wantedHeading))
                {
                    o.TargetX = s.X + MathF.Sin(wantedHeading * AiMath.Rad) * ahead;
                    o.TargetY = s.Y + MathF.Cos(wantedHeading * AiMath.Rad) * ahead;
                }
                else if (facing == "away" && s.HasTarget)
                {
                    wantedHeading = AiMath.Heading(s.TargetX, s.TargetY, s.X, s.Y);
                    o.TargetX = s.X + MathF.Sin(wantedHeading * AiMath.Rad) * ahead;
                    o.TargetY = s.Y + MathF.Cos(wantedHeading * AiMath.Rad) * ahead;
                }
                else if ((facing == "player" || facing.Length == 0 && m.Face) && s.HasTarget)
                {
                    wantedHeading = float.NaN;
                    o.TargetX = s.TargetX;
                    o.TargetY = s.TargetY;
                }
                else
                {
                    o.TargetX = forwardX;
                    o.TargetY = forwardY;
                }
                o.TargetVel = 0f;
                break;
            }

            case "arc":
            {
                // Flies on a heading that keeps turning (a curve of "curve" degrees per second to the side the state picked), from the
                // heading it has when the state starts. The body follows the heading.
                if (float.IsNaN(arcHeading)) arcHeading = s.Rot;
                arcHeading = AiMath.NormalizeAngle(arcHeading + arcSide * Math.Clamp(m.Curve, 0f, 360f) * s.Dt);
                o.TargetX = s.X + MathF.Sin(arcHeading * AiMath.Rad) * 20f;
                o.TargetY = s.Y + MathF.Cos(arcHeading * AiMath.Rad) * 20f;
                o.TargetVel = top * speed;
                o.Slide = true;
                o.FaceRot = arcHeading;
                break;
            }

            case "course":
            {
                if (float.IsNaN(courseNow)) StartCourse(m, s);
                float curve = Math.Clamp(m.Curve, 0f, 360f);
                if (curve <= 0f) courseNow = courseGoal;
                else
                {
                    float step = curve * s.Dt;
                    courseNow = AiMath.NormalizeAngle(courseNow + Math.Clamp(AiMath.AngleDifference(courseNow, courseGoal), -step, step));
                }
                o.TargetX = s.X + MathF.Sin(courseNow * AiMath.Rad) * 40f;
                o.TargetY = s.Y + MathF.Cos(courseNow * AiMath.Rad) * 40f;
                o.TargetVel = m.KeepPace && s.HasPace ? Math.Max(0f, s.PaceSpeed) : top * speed;
                o.Slide = true;
                o.FaceRot = courseNow;
                o.Course = courseNow;
                o.MinTurn = curve <= 0f ? 360f : curve;
                o.Free = true;
                break;
            }

            case "flee":
                if (s.HasTarget)
                {
                    float away = AiMath.Heading(s.TargetX, s.TargetY, s.X, s.Y) * AiMath.Rad;
                    o.TargetX = s.X + MathF.Sin(away) * 20f;
                    o.TargetY = s.Y + MathF.Cos(away) * 20f;
                }
                else
                {
                    o.TargetX = forwardX;
                    o.TargetY = forwardY;
                }
                o.TargetVel = top * speed;
                break;

            case "dash":
            {
                // A point ahead on the locked heading, refreshed every tick, so the unit never arrives and stops. Not too far ahead:
                // the server keeps the destination inside the room, and a point past the wall would bend the dash toward the middle.
                // Slide moves along that line at once; the body turns to face it at its own turn rate.
                float heading = float.IsNaN(dashHeading) ? s.Rot : dashHeading;
                o.TargetX = s.X + MathF.Sin(heading * AiMath.Rad) * 8f;
                o.TargetY = s.Y + MathF.Cos(heading * AiMath.Rad) * 8f;
                o.TargetVel = top * speed;
                o.Slide = true;
                o.FaceRot = heading;
                break;
            }

            case "toss":
            {
                // Ease out: it leaves at twice the average speed and stops on the spot after Duration seconds.
                float duration = Math.Max(0.05f, m.Duration);
                float left = 1f - Math.Clamp((float)(s.Now - enteredAt) / duration, 0f, 1f);
                float done = 1f - left * left;
                o.Thrown = true;
                o.ThrowX = tossFromX + (tossToX - tossFromX) * done;
                o.ThrowY = tossFromY + (tossToY - tossFromY) * done;
                o.ThrowSpeed = AiMath.Distance(tossFromX, tossFromY, tossToX, tossToY) * 2f * left / duration;
                o.ThrowDir = tossHeading;
                o.TargetX = tossToX;
                o.TargetY = tossToY;
                o.TargetVel = o.ThrowSpeed;
                break;
            }

            case "home":
            {
                float toHome = AiMath.Distance(s.X, s.Y, s.HomeX, s.HomeY);
                if (toHome > 3f)
                {
                    o.TargetX = s.HomeX;
                    o.TargetY = s.HomeY;
                }
                else
                {
                    float around = (float)(s.Now * 90.0) * AiMath.Rad;
                    o.TargetX = s.HomeX + MathF.Sin(around) * 3f;
                    o.TargetY = s.HomeY + MathF.Cos(around) * 3f;
                }
                o.TargetVel = top * speed;
                break;
            }

            case "toMarker":
                MarkerMove(s, m, top, speed, o);
                break;

            case "steps":
                Steps(s, m, top, speed, o);
                break;

            case "builtin":
                // The server flies it with its own code (Enemies.Think); the values below only say where to look.
                o.UseBuiltin = true;
                o.Builtin = (m.Builtin ?? "").Trim().ToLowerInvariant();
                o.SpeedMult = m.SpeedMult > 0f ? m.SpeedMult : 1f;
                o.TargetX = s.HasTarget ? s.TargetX : forwardX;
                o.TargetY = s.HasTarget ? s.TargetY : forwardY;
                o.TargetVel = top * 0.7f * o.SpeedMult;
                break;

            default: // "hold" is what a broken state falls back to
                o.Hold = true;
                o.TargetX = forwardX;
                o.TargetY = forwardY;
                o.TargetVel = 0f;
                break;
        }

        if (m.WaveAngle > 0.5f && !o.Hold && !o.UseBuiltin && SwaysAlong(m.Mode))
        {
            // Sway: the line to the destination is swung to one side and the other, so the unit flies a snake.
            float period = Math.Max(0.5f, m.WavePeriod);
            float swing = Math.Min(80f, m.WaveAngle) * MathF.Sin((float)((s.Now - enteredAt) * (Math.PI * 2.0) / period)) * AiMath.Rad;
            float dx = o.TargetX - s.X;
            float dy = o.TargetY - s.Y;
            float length = MathF.Sqrt(dx * dx + dy * dy);
            if (length < 0.001f)
            {
                dx = MathF.Sin(s.Rot * AiMath.Rad);
                dy = MathF.Cos(s.Rot * AiMath.Rad);
                length = 1f;
            }
            // Close to the destination the swing would make the unit circle it: keep the line at least this long.
            float scale = Math.Max(length, 6f) / length;
            dx *= scale;
            dy *= scale;
            float cos = MathF.Cos(swing);
            float sin = MathF.Sin(swing);
            o.TargetX = s.X + dx * cos + dy * sin;
            o.TargetY = s.Y + dy * cos - dx * sin;
        }

        if (m.Mode != "zigzag" && m.Mode != "steps")
        {
            if (m.Pause > 0f && (s.Now % (m.Pause * 2f)) < m.Pause) o.TargetVel = 0f;
            if (m.Jitter > 0f)
            {
                float j = m.Jitter;
                o.TargetX += (float)(rng.NextDouble() * 2.0 - 1.0) * j;
                o.TargetY += (float)(rng.NextDouble() * 2.0 - 1.0) * j;
            }
        }
        o.TurnMult = m.TurnMult > 0f ? m.TurnMult : 1f;
        o.SpeedMult = m.SpeedMult > 0f ? m.SpeedMult : o.SpeedMult;
        CombatOutput(state, m, top, s, dist);
        LookOutput(state, f);

        o.FireEnabled = f.Enabled;
        o.Guns = f.Guns is { Count: > 0 } ? f.Guns.ToArray() : Array.Empty<int>();
        o.RateMult = f.RateMult > 0f ? f.RateMult : 0f;
        o.Range = Math.Max(0f, f.Range);
        o.AlwaysFire = f.Always;
        o.AimLead = f.AimLead ?? -1f;
        o.ReloadGuns = o.Entered && f.Reload;
        o.TracerGuns = f.TracerGuns is { Count: > 0 } ? f.TracerGuns.ToArray() : Array.Empty<int>();
        o.HarmlessGuns = f.HarmlessGuns is { Count: > 0 } ? f.HarmlessGuns.ToArray() : Array.Empty<int>();
        o.Burst = Math.Max(0, f.Burst);
        o.BurstGuns = f.BurstGuns is { Count: > 0 } ? f.BurstGuns.ToArray() : Array.Empty<int>();
        o.OneAtATime = f.OneAtATime;
        o.TurnSeconds = Math.Max(0f, f.TurnSeconds);
        o.Sweep = f.Sweep;

        float radiusExplode = state.Contact.ExplodeRadius;
        o.ExplodeRadius = radiusExplode;
        o.PilotRadius = state.Contact.PilotRadius;
        o.Explode = state.SelfDestruct && o.Entered ||
                    (radiusExplode > 0f && s.HasTarget && dist <= radiusExplode);
    }
}
