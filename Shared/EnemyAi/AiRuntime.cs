namespace SteambirdsAi;

// What the AI of one unit sees this tick.
public struct AiSense
{
    public float X, Y, Rot, Vel;
    public float VelMin, VelMax;
    public float HomeX, HomeY;
    public float HealthFraction;
    public bool HasTarget;
    public float TargetX, TargetY, TargetVX, TargetVY;
    // The leader of the unit's group (open world: the leader of a group of enemies), when it has one that is alive.
    public bool HasLeader;
    public float LeaderX, LeaderY;
    public double Now;
    public float Dt;
    // Time of the last damage the unit took (negative = never).
    public double LastHitAt;
    // Time the unit last got health back, or gave health to another (0 or less = never): the recentlyHealed condition.
    public double LastHealedAt;
    // How many of the units this one summoned are still alive (every kind).
    public int SummonsAlive;
    // (unit, role) -> how many of those summons are alive. Empty unit and empty role means all of them.
    // Null when the caller did not count: a filtered condition then uses SummonsAlive.
    public Func<string, string, int>? CountMatching;
    // The unit that summoned this one, when it is still alive (orbit "around": "summoner").
    public bool HasSummoner;
    public float SummonerX, SummonerY, SummonerRot;
    // siblingsAtMost: other live units this unit's summoner summoned (argument: only that summon type; "" = any).
    public Func<string, int>? CountSiblings;
    // The id of the state the summoner's AI is in now ("" = it has none): the summonerInState condition.
    public string SummonerState;
    // The unit was summoned and its summoner is dead or gone (HasSummoner is false for that too, and for a unit nobody summoned):
    // the summonerDead condition.
    public bool SummonerDied;
    // Where the summon line that made the unit said it lands (AiSummonEntry.To): the spot the toss move flies to.
    public bool HasSpot;
    public float SpotX, SpotY;
    // The words the unit's formation is telling it now (signal links): the signaled condition. Null when it is in none.
    public ICollection<string>? Signals;
    // The room the unit was placed in: its middle and how far outside it the unit is (0 = inside). The outsideRoom condition and
    // the "out" turn of a course move. HasRoom false = no room (the open world).
    public bool HasRoom;
    public float RoomX, RoomY, RoomOutside;
    // The speed of the drill of the dungeon right now (0 while it stands), for a course move that keeps pace with it.
    public bool HasPace;
    public float PaceSpeed;
    // A route flown once has reached its last point and the unit has stopped there (the routeDone condition).
    public bool RouteDone;
}

// A summon the AI asks for: the caller creates "Count" units of the type near the summoner.
public sealed class AiSummonOrder
{
    public string Type = "";
    public int Count;
    public string Ai = "";
    public string Role = "";
    public string Place = "behind";
    // The formation point a thrown unit lands on ("" = none).
    public string To = "";
    public float Distance = 5f;
    public float Angle;
    // At most alive of the line: the slots of a ring (0 = none).
    public int Max;
    public string Facing = "";
    public float Turn;

    // The order a summon line gives (a state's line, or a line the unit leaves where it dies).
    public static AiSummonOrder From(AiSummonEntry line)
    {
        return new AiSummonOrder
        {
            Type = line.Unit,
            Count = line.Count,
            Ai = line.Ai,
            Role = line.Role,
            Place = line.Place.Length == 0 ? "behind" : line.Place,
            To = line.To ?? "",
            Distance = AiSummonEntry.LineDistance(line.Place, line.Distance),
            Angle = line.Angle,
            Max = line.Max,
            Facing = line.Facing ?? "",
            Turn = line.Turn
        };
    }
}

// What the AI decided this tick. The caller turns toward (TargetX, TargetY), speeds toward TargetVel (AiMotion.Steer) and
// shoots following the Fire* fields.
public sealed class AiOutput
{
    public float TargetX, TargetY, TargetVel;
    public bool Hold;

    public bool FireEnabled = true;
    public int[] Guns = Array.Empty<int>();
    public float RateMult = 1f;
    public float Range;
    // Shoots all the time: no player needed, Range is not read (AiFire.Always).
    public bool AlwaysFire;
    // Negative = use the aim lead of the unit type.
    public float AimLead = -1f;
    // The guns take turns (AiFire.OneAtATime, AiGunTurns); TurnSeconds is the longest turn, 0 = the whole burst.
    public bool OneAtATime;
    public float TurnSeconds;
    // AiFire.Sweep: every gun waits its own start offset from the beginning of the state.
    public bool Sweep;

    // The unit must blow up now (contact with the player, or a state with selfDestruct).
    public bool Explode;
    // A state with "despawn" was entered: the unit vanishes now.
    public bool Despawn;
    // A course move: nothing holds the unit (no room limit, walls or separation). Course is the heading it flies on.
    public bool Free;
    public float Course;
    // The body turns at least this fast (degrees per second), so it keeps up with the curve of a course move. 0 = as it can.
    public float MinTurn;
    // The contact circle of the state (0 = none), and the one for pilots of a unit that attacks another unit.
    public float ExplodeRadius, PilotRadius;

    public AiCompiledState State = null!;
    // The state changed this tick: PreviousState is the one it came from.
    public bool Entered;
    public AiCompiledState? PreviousState;
    // Every state entered this tick, in order (more than one when transitions chain: a big hit that crosses two health limits).
    // The caller applies the "on enter" parts of each (message, bark, look, homing bullets).
    public readonly List<AiCompiledState> EnteredStates = new List<AiCompiledState>();
    // The last state entered this tick that turns the unit into another unit (AiCompiledState.Becomes). The caller swaps the body
    // and starts the other AI; null most of the time. A state entered at birth with it makes the unit be born as the other one.
    public AiCompiledState? BecomeState;

    // The state asks for the unit's built-in flight (mode "builtin"): Builtin is its name ("" = the unit type's own).
    public bool UseBuiltin;
    public string Builtin = "";
    public float SpeedMult = 1f;
    public float TurnMult = 1f;
    // When set, replaces the unit's own top speed for this tick (a unit the game gives speed 0 can still move).
    public float TopSpeed;
    // Slide: moves straight to the destination while the body turns on its own (AiMotion.Slide).
    public bool Slide;
    public float SpinRate;
    // Absolute heading the body turns toward. NaN = spin at SpinRate instead.
    public float FaceRot = float.NaN;
    // toss: the unit is in the air. The caller puts it at (ThrowX, ThrowY) as it is, moving at ThrowSpeed along ThrowDir, with
    // no steering, separation or walls (AiMotion.Thrown).
    public bool Thrown;
    public float ThrowX, ThrowY, ThrowSpeed, ThrowDir;

    // The shield of the state is up now (ShieldEffect = the look while it lasts, "" = the default one).
    public bool ShieldOn;
    public string ShieldEffect = "";
    // Engine plume of the state that is running now ("" = none). Stays for the whole state.
    public string Trail = "";
    // The move of the state says a glued formation piece flies it itself instead of sitting in its place (AiMove.LeavePlace).
    public bool LeavePlace;

    // Units to summon this tick (empty most of the time).
    public readonly List<AiSummonOrder> Summons = new List<AiSummonOrder>();
}

// The running AI of one unit: the state it is in and what it needs to remember. Create one per unit.
public sealed class AiRuntime
{
    private const int MaxChainedTransitions = 8;
    private static readonly AiCompiledState EmptyState = new AiCompiledState();

    private readonly Random rng;
    private bool started;
    private int stateIndex = -1;
    private double enteredAt;
    private float[][] rolled = Array.Empty<float[]>();

    // wander: the destination is kept as an offset from the place it wanders around (home, the player, the summoner or the leader),
    // so it follows that place when it moves. With AiMove.Absolute it is an offset from where that place was when the point was
    // picked (patrolCX, patrolCY), so the point stays where it is on the map.
    private float patrolDX, patrolDY;
    private float patrolCX, patrolCY;
    private double nextPatrol;
    private bool needPatrol = true;

    // summons and shield of the current state (one clock per summon line)
    private double[] summonAt = Array.Empty<double>();
    // Next summon time of lines with KeepTimer, kept when the state is left. The value is an absolute time (AiSense.Now),
    // so time spent outside the state still counts. Keyed by state id.
    private readonly Dictionary<string, SummonMemory> summonMemory = new(AiCatalog.StateIdComparer);

    private sealed class SummonMemory
    {
        public readonly double[] Next;
        public readonly bool[] Started;
        public SummonMemory(int count)
        {
            Next = new double[count];
            Started = new bool[count];
        }
    }
    private double shieldUntil;
    private int pathIndex;
    // Zigzag dashes finished in this state, and the path points reached, for legsDone.
    private int legsDone;
    public int LegsDone => legsDone;
    private int legsEver;
    private bool needLeg = true;
    private bool pausing;
    private bool paused;
    private double pauseUntil;
    private double legDeadline;
    private float legX, legY, legHeading;
    private float zigSide = 1f;
    // steps: 0 pick the first step, 1 walking it, 2 stopped at the corner while the body turns.
    private int stepPhase;
    private float cornerX, cornerY;
    private float nextHeading;
    private double turnDeadline;
    private bool cornerDropped;
    // orbit lock: the slot on the circle, kept relative to the summoner's facing.
    private float lockAngle = float.NaN;
    private float lastSummonerRot = float.NaN;
    private float summonerTurn = 1f;
    // arc: the heading the unit is flying on, and the side it turns to. hold: the heading it turns to (NaN = none yet).
    private float arcHeading = float.NaN;
    private float arcSide = 1f;
    private float wantedHeading = float.NaN;
    // dash: the heading locked when the state started. NaN until then.
    private float dashHeading = float.NaN;
    // course: the heading flown now and the one it curves to (NaN = not on a course).
    private float courseNow = float.NaN;
    private float courseGoal = float.NaN;
    // toss: the flight chosen when the state started.
    private float tossFromX, tossFromY, tossToX, tossToY, tossHeading;

    // 1 clockwise, -1 counter-clockwise (when the move does not say).
    private readonly float defaultSpin;
    // The state the AI starts in when it is not the brain's first one (a unit that became another unit). Empty = the first.
    private readonly string startState;

    public AiRuntime(AiBrain brain, Random rng, string startState = "")
    {
        Brain = brain;
        this.rng = rng;
        this.startState = startState ?? "";
        defaultSpin = rng.Next(2) == 0 ? -1f : 1f;
        stateIndex = StartIndex();
        Out.State = State;
    }

    // The index of the state the AI starts in: the one asked for when the brain has it, else the brain's first.
    private int StartIndex()
    {
        if (startState.Length > 0)
        {
            int named = Array.FindIndex(Brain.States, st => st.Id == startState);
            if (named >= 0) return named;
        }
        return Brain.States.Length > 0 && Brain.Initial >= 0 && Brain.Initial < Brain.States.Length ? Brain.Initial : -1;
    }

    public AiBrain Brain { get; private set; }
    public AiOutput Out { get; } = new AiOutput();
    public AiCompiledState State => stateIndex >= 0 && stateIndex < Brain.States.Length ? Brain.States[stateIndex] : EmptyState;
    public double StateTime(double now) => now - enteredAt;

    // The number a condition of the current state is waiting for (the random time of a timeInState with a max was rolled when the
    // state started). 0 when there is no such condition.
    public float Rolled(int transition, int condition)
    {
        if (transition < 0 || transition >= rolled.Length || condition < 0 || condition >= rolled[transition].Length) return 0f;
        return rolled[transition][condition];
    }

    public AiOutput Step(in AiSense s)
    {
        AiOutput o = Out;
        o.Entered = false;
        o.PreviousState = null;
        o.EnteredStates.Clear();
        o.Summons.Clear();
        o.BecomeState = null;
        o.Despawn = false;

        if (stateIndex < 0 || stateIndex >= Brain.States.Length)
        {
            o.State = EmptyState;
            o.TargetX = s.X;
            o.TargetY = s.Y;
            o.TargetVel = 0f;
            o.Hold = true;
            o.FireEnabled = false;
            o.Guns = Array.Empty<int>();
            o.OneAtATime = false;
            o.Sweep = false;
            o.Explode = false;
            o.ExplodeRadius = 0f;
            o.PilotRadius = 0f;
            o.UseBuiltin = false;
            o.Slide = false;
            o.Thrown = false;
            o.TopSpeed = 0f;
            o.ShieldOn = false;
            o.Trail = "";
            o.LeavePlace = false;
            o.Free = false;
            o.MinTurn = 0f;
            return o;
        }

        if (!started)
        {
            started = true;
            Enter(stateIndex, s);
            o.Entered = true;
        }

        float dist = s.HasTarget ? AiMath.Distance(s.X, s.Y, s.TargetX, s.TargetY) : float.MaxValue;

        for (int guard = 0; guard < MaxChainedTransitions; guard++)
        {
            AiCompiledState state = Brain.States[stateIndex];
            int next = -1;
            for (int t = 0; t < state.Transitions.Length && next < 0; t++)
            {
                AiCompiledTransition tr = state.Transitions[t];
                bool all = true;
                for (int c = 0; c < tr.When.Length && all; c++)
                    all = Evaluate(tr.When[c], rolled[t][c], s, dist);
                if (all) next = tr.To;
            }
            if (next < 0) break;
            if (!o.Entered) o.PreviousState = state;
            Enter(next, s);
            o.Entered = true;
        }

        Compute(s, dist);
        return o;
    }

    private void Enter(int index, in AiSense s)
    {
        double now = s.Now;
        stateIndex = index;
        enteredAt = now;
        needPatrol = true;
        pathIndex = 0;
        legsDone = 0;
        legsEver = 0;
        needLeg = true;
        pausing = false;
        paused = false;
        stepPhase = 0;
        cornerDropped = false;
        lockAngle = float.NaN;
        lastSummonerRot = float.NaN;
        summonerTurn = 1f;
        arcHeading = float.NaN;
        wantedHeading = float.NaN;
        dashHeading = float.NaN;

        AiCompiledState state = Brain.States[index];
        Out.EnteredStates.Add(state);
        if (!string.IsNullOrEmpty(state.Becomes)) Out.BecomeState = state;
        if (state.Despawn) Out.Despawn = true;

        AiMove entering = state.Move;
        // course: the heading is chosen now. One course state after another goes on from the heading already flown.
        if (entering.Mode == "course") StartCourse(entering, s);
        else courseNow = courseGoal = float.NaN;
        // arc: the side it turns to (the move's spin, or a coin toss each time the state starts).
        arcSide = entering.Spin > 0 ? 1f : entering.Spin < 0 ? -1f : rng.Next(2) == 0 ? -1f : 1f;
        // hold facing "random": a new heading each time the state starts.
        if (entering.Mode == "hold" && string.Equals(entering.Facing, "random", StringComparison.OrdinalIgnoreCase))
            wantedHeading = AiMath.NormalizeAngle((float)(rng.NextDouble() * 360.0 - 180.0));
        // hold facing "away": the heading is known at once, so "turned" waits for that turn on the tick the state starts too,
        // instead of seeing a unit that still faces the player as already turned.
        if (entering.Mode == "hold" && string.Equals(entering.Facing, "away", StringComparison.OrdinalIgnoreCase) && s.HasTarget)
            wantedHeading = AiMath.Heading(s.TargetX, s.TargetY, s.X, s.Y);
        // dash: lock the heading now. A later transition back into this state locks it again.
        // wantedHeading is what the "turned" condition waits for, the same field a hold state uses.
        if (entering.Mode == "dash")
        {
            dashHeading = DashHeading(entering, s);
            wantedHeading = dashHeading;
        }
        if (entering.Mode == "toss")
        {
            StartToss(entering, s);
            wantedHeading = tossHeading;
        }

        // Shield: for a number of seconds, or for as long as the state lasts.
        shieldUntil = !state.Shield ? 0.0 : state.ShieldSeconds > 0f ? now + state.ShieldSeconds : double.MaxValue;

        // Summons: at once when the state starts, then every "every" seconds, each line on its own clock and its own cap.
        // A line with KeepTimer remembers that clock: leaving and coming back does not summon at once and does not start it over.
        ArmSummons(state, now, s);

        Roll(state);
    }

    private void QueueSummon(AiSummonEntry line, in AiSense s)
    {
        if ((line.Unit.Length == 0 && !AiSummonEntry.IsMemberPlace(line.Place)) || line.Count <= 0) return;
        if (line.Max > 0)
        {
            int alive = s.CountMatching != null ? s.CountMatching(line.Unit, line.Role) : s.SummonsAlive;
            if (alive >= line.Max) return;
        }
        Out.Summons.Add(AiSummonOrder.From(line));
    }

    // One clock per summon line. A line with KeepTimer keeps the time it already chose: coming back does not summon
    // until that time, and time spent in another state still counts. The first entry still summons at once.
    private void ArmSummons(AiCompiledState state, double now, in AiSense s)
    {
        summonAt = new double[state.Summons.Length];
        SummonMemory? memory = null;
        if (!HasKeptSummonClock(state)) summonMemory.Remove(state.Id);
        else if (!summonMemory.TryGetValue(state.Id, out memory) || memory.Next.Length != state.Summons.Length)
        {
            memory = new SummonMemory(state.Summons.Length);
            summonMemory[state.Id] = memory;
        }

        for (int i = 0; i < state.Summons.Length; i++)
        {
            AiSummonEntry line = state.Summons[i];
            // A corner line waits for a steps move to finish a straight step. It is not part of the state's clock.
            if (AiSummonEntry.IsCorner(line.On))
            {
                summonAt[i] = double.MaxValue;
                continue;
            }

            if (line.KeepTimer && memory != null && memory.Started[i])
            {
                summonAt[i] = memory.Next[i];
                // Already due, including a visit that ends before the next tick: summon once and start the interval again.
                if (line.Every > 0f && now + 0.001 >= summonAt[i])
                {
                    QueueSummon(line, s);
                    summonAt[i] = now + line.Every;
                }
            }
            else
            {
                QueueSummon(line, s);
                summonAt[i] = line.Every > 0f ? now + line.Every : double.MaxValue;
            }

            if (memory == null) continue;
            if (line.KeepTimer)
            {
                memory.Started[i] = true;
                memory.Next[i] = summonAt[i];
            }
            else memory.Started[i] = false;
        }
    }

    private static bool HasKeptSummonClock(AiCompiledState state)
    {
        for (int i = 0; i < state.Summons.Length; i++)
            if (state.Summons[i].KeepTimer && !AiSummonEntry.IsCorner(state.Summons[i].On)) return true;
        return false;
    }

    private void StoreSummonClock(AiCompiledState state, int index)
    {
        if (!state.Summons[index].KeepTimer || AiSummonEntry.IsCorner(state.Summons[index].On)) return;
        if (!summonMemory.TryGetValue(state.Id, out SummonMemory? memory) || index >= memory.Next.Length) return;
        memory.Started[index] = true;
        memory.Next[index] = summonAt[index];
    }

    // The numbers the conditions of a state wait for (a timeInState with a maximum is a random time between the two).
    private void Roll(AiCompiledState state)
    {
        rolled = new float[state.Transitions.Length][];
        for (int t = 0; t < state.Transitions.Length; t++)
        {
            AiCondition[] when = state.Transitions[t].When;
            rolled[t] = new float[when.Length];
            for (int c = 0; c < when.Length; c++)
            {
                AiCondition cond = when[c];
                rolled[t][c] = cond.Max.HasValue && cond.Max.Value > cond.Value
                    ? cond.Value + (float)rng.NextDouble() * (cond.Max.Value - cond.Value)
                    : cond.Value;
            }
        }
    }

    // The AI was edited while it runs (the simulator of the editor): the new version takes over without starting again.
    // The unit stays in the state it is in, and keeps the time it has been there, when the new version still has a state
    // with that id; the numbers its conditions wait for are rolled again. Without that state it starts from the initial one.
    public void Rebind(AiBrain next)
    {
        string id = started && stateIndex >= 0 && stateIndex < Brain.States.Length ? Brain.States[stateIndex].Id : "";
        Brain = next;
        rolled = Array.Empty<float[]>();
        summonAt = Array.Empty<double>();
        if (next.States.Length == 0)
        {
            started = false;
            stateIndex = -1;
            shieldUntil = 0.0;
            Out.State = EmptyState;
            return;
        }
        int index = id.Length == 0 ? -1 : Array.FindIndex(next.States, s => s.Id == id);
        if (index < 0)
        {
            started = false;
            shieldUntil = 0.0;
            stateIndex = next.Initial >= 0 && next.Initial < next.States.Length ? next.Initial : -1;
            Out.State = State;
            if (stateIndex >= 0) Roll(next.States[stateIndex]);
            return;
        }
        stateIndex = index;
        Out.State = next.States[index];
        Roll(next.States[index]);
        summonAt = new double[next.States[index].Summons.Length];
        for (int i = 0; i < summonAt.Length; i++) summonAt[i] = double.MaxValue;
        if (!next.States[index].Shield) shieldUntil = 0.0;
    }

    private void StartCourse(AiMove m, in AiSense s)
    {
        float from = float.IsNaN(courseNow) ? s.Rot : courseNow;
        float angle = m.Angle > 0f ? m.Angle : 90f;
        float turn = 0f;
        switch ((m.Side ?? "").Trim().ToLowerInvariant())
        {
            case "left":
                turn = -angle;
                break;
            case "right":
                turn = angle;
                break;
            case "out":
            {
                // The side that leads away from the middle of the room (of where it was born, with no room). Dead center: a coin toss.
                float cx = s.HasRoom ? s.RoomX : s.HomeX;
                float cy = s.HasRoom ? s.RoomY : s.HomeY;
                float right = (from + 90f) * AiMath.Rad;
                float dot = (s.X - cx) * MathF.Sin(right) + (s.Y - cy) * MathF.Cos(right);
                turn = Math.Abs(dot) < 0.5f ? arcSide * angle : dot > 0f ? angle : -angle;
                break;
            }
        }
        courseNow = from;
        courseGoal = AiMath.NormalizeAngle(from + turn);
    }

    private bool Evaluate(AiCondition c, float value, in AiSense s, float dist)
    {
        bool result;
        switch (c.Type)
        {
            case "always":
                result = true;
                break;
            case "timeInState":
                result = s.Now - enteredAt >= value - 0.001;
                break;
            case "playerWithin":
                result = s.HasTarget && dist <= value;
                break;
            case "playerBeyond":
                result = s.HasTarget && dist > value;
                break;
            case "outsideRoom":
                result = s.HasRoom && s.RoomOutside > Math.Max(0f, value);
                break;
            case "routeDone":
                result = s.RouteDone;
                break;
            case "hasTarget":
                result = s.HasTarget;
                break;
            case "healthBelow":
                result = s.HealthFraction <= value;
                break;
            case "healthAbove":
                result = s.HealthFraction >= value;
                break;
            case "recentlyHit":
                result = s.LastHitAt >= 0 && s.Now - s.LastHitAt <= value;
                break;
            case "recentlyHealed":
                result = s.LastHealedAt > 0 && s.Now - s.LastHealedAt <= value;
                break;
            case "hitInState":
                // Strictly after the state started, so the hit that caused this entry does not fire the transition again
                // on the same tick (LastHitAt and enteredAt are the same "now").
                result = s.LastHitAt > enteredAt;
                break;
            case "facingTarget":
                result = s.HasTarget &&
                    Math.Abs(AiMath.AngleDifference(s.Rot, AiMath.Heading(s.X, s.Y, s.TargetX, s.TargetY))) <= value;
                break;
            case "turned":
                // Pointing where the state wants it to point (a hold with a facing): the heading it picked, away from the player, or
                // the player. Without a heading of its own it is the same as facingTarget.
                if (!float.IsNaN(wantedHeading)) result = Math.Abs(AiMath.AngleDifference(s.Rot, wantedHeading)) <= value;
                else result = s.HasTarget && Math.Abs(AiMath.AngleDifference(s.Rot, AiMath.Heading(s.X, s.Y, s.TargetX, s.TargetY))) <= value;
                break;
            case "summonerInState":
                result = s.HasSummoner && c.State.Length > 0 && string.Equals(s.SummonerState ?? "", c.State, StringComparison.Ordinal);
                break;
            case "summonerDead":
                result = s.SummonerDied;
                break;
            case "signaled":
                result = c.Signal.Length > 0 && s.Signals != null && s.Signals.Contains(c.Signal);
                break;
            case "summonsAtMost":
            {
                int alive = s.SummonsAlive;
                if ((c.Unit.Length > 0 || c.Role.Length > 0) && s.CountMatching != null) alive = s.CountMatching(c.Unit, c.Role);
                result = alive <= value;
                break;
            }
            case "legsDone":
                result = legsDone >= value;
                break;
            case "siblingsAtMost":
                result = (s.CountSiblings?.Invoke((c.Unit ?? "").Trim()) ?? 0) <= value;
                break;
            case "chance":
                // Probability per second, whatever the tick length.
                result = rng.NextDouble() < 1.0 - Math.Exp(-Math.Max(0f, value) * Math.Max(0f, s.Dt));
                break;
            default:
                result = false;
                break;
        }
        return c.Not ? !result : result;
    }

    // ------------------------------------------------------------------ what the state does

    private static bool OrbitCenter(string around, in AiSense s, out float cx, out float cy)
    {
        switch ((around ?? "").Trim().ToLowerInvariant())
        {
            case "summoner":
                cx = s.SummonerX;
                cy = s.SummonerY;
                return s.HasSummoner;
            case "home":
                cx = s.HomeX;
                cy = s.HomeY;
                return true;
            case "leader":
                cx = s.LeaderX;
                cy = s.LeaderY;
                return s.HasLeader;
            default:
                cx = s.TargetX;
                cy = s.TargetY;
                return s.HasTarget;
        }
    }

    // The place a wander move wanders around: "player", "summoner", "leader" or "home". Empty (and anything else) is home, the way wander
    // always worked. When that place is not there this tick (no player, the summoner or the leader is gone) it is home too.
    private static void WanderCenter(string? around, in AiSense s, out float cx, out float cy)
    {
        string kind = (around ?? "").Trim().ToLowerInvariant();
        if ((kind == "player" && s.HasTarget) || (kind == "summoner" && s.HasSummoner) || (kind == "leader" && s.HasLeader))
        {
            if (kind == "player") { cx = s.TargetX; cy = s.TargetY; }
            else if (kind == "summoner") { cx = s.SummonerX; cy = s.SummonerY; }
            else { cx = s.LeaderX; cy = s.LeaderY; }
            return;
        }
        cx = s.HomeX;
        cy = s.HomeY;
    }

    // Flies to a circle of "radius" around (cx, cy) and goes around it; far from the circle it goes at "farSpeed".
    private void Orbit(in AiSense s, AiMove m, float cx, float cy, float radius, float distance, float speed, float top, AiOutput o)
    {
        float spin = m.Spin > 0 ? 1f : m.Spin < 0 ? -1f : defaultSpin;
        float heading = AiMath.Heading(cx, cy, s.X, s.Y);
        float a = (heading + spin * m.Deviation) * AiMath.Rad;
        o.TargetX = cx + MathF.Sin(a) * radius;
        o.TargetY = cy + MathF.Cos(a) * radius;
        float far = m.FarSpeed ?? speed;
        o.TargetVel = top * (distance > radius * Math.Max(1f, m.FarFactor) ? far : speed);
    }

    // Straight steps of a fixed length, then a turn by a fixed angle. The destination never uses the player.
    // The body stops at the corner and turns before the next step, so the path is the shape and not a rounded corner.
    private void Steps(in AiSense s, AiMove m, float top, float speed, AiOutput o)
    {
        float turn = StepAngle(m);
        float length = Math.Max(0.5f, m.Distance);
        float pace = Math.Max(0.1f, top * speed);
        o.Slide = true;

        if (stepPhase == 0)
        {
            cornerX = s.X;
            cornerY = s.Y;
            legHeading = SnapHeading(s.Rot, turn);
            zigSide = m.Spin < 0 ? -1f : 1f;
            SetStepEnd(length);
            stepPhase = 1;
        }

        if (stepPhase == 1)
        {
            float left = AiMath.Distance(s.X, s.Y, legX, legY);
            if (left >= 0.2f)
            {
                o.TargetX = legX;
                o.TargetY = legY;
                o.TargetVel = pace;
                o.FaceRot = legHeading;
                return;
            }
            legsDone++;
            stepPhase = 2;
            cornerDropped = false;
            nextHeading = NextStepHeading(m, turn);
            pauseUntil = s.Now + Math.Max(0f, m.Pause);
            turnDeadline = pauseUntil + 3.0;
        }

        float gap = AiMath.Distance(s.X, s.Y, legX, legY);
        if (gap > 0.08f)
        {
            o.TargetX = legX;
            o.TargetY = legY;
            o.TargetVel = Math.Min(pace, gap * 6f);
            o.FaceRot = nextHeading;
            return;
        }
        if (!cornerDropped)
        {
            cornerDropped = true;
            QueueCornerSummons(s);
        }
        bool facing = Math.Abs(AiMath.AngleDifference(s.Rot, nextHeading)) < 8f;
        bool waited = s.Now >= pauseUntil;
        if ((!facing && s.Now < turnDeadline) || (facing && !waited))
        {
            o.TargetX = legX;
            o.TargetY = legY;
            o.TargetVel = 0f;
            o.FaceRot = nextHeading;
            return;
        }
        cornerX = legX;
        cornerY = legY;
        legHeading = nextHeading;
        SetStepEnd(length);
        stepPhase = 1;
        o.TargetX = legX;
        o.TargetY = legY;
        o.TargetVel = pace;
        o.FaceRot = legHeading;
    }

    private void SetStepEnd(float length)
    {
        float rad = legHeading * AiMath.Rad;
        legX = cornerX + MathF.Sin(rad) * length;
        legY = cornerY + MathF.Cos(rad) * length;
    }

    private static float SnapHeading(float rot, float angle)
    {
        if (angle < 1f) return AiMath.NormalizeAngle(rot);
        return AiMath.NormalizeAngle(MathF.Round(rot / angle) * angle);
    }

    // Degrees turned at each corner. Grid and an empty shape are the 90 degree square; custom reads Angle.
    private static float StepAngle(AiMove m)
    {
        switch ((m.Shape ?? "").Trim().ToLowerInvariant())
        {
            case "hexagon": return 60f;
            case "triangle": return 120f;
            case "octagon": return 45f;
            case "custom":
                return m.Angle >= 1f && m.Angle <= 180f ? m.Angle : 90f;
            default:
                return 90f;
        }
    }

    private float NextStepHeading(AiMove m, float angle)
    {
        string shape = (m.Shape ?? "").Trim().ToLowerInvariant();
        float sign;
        if (shape == "grid") sign = rng.Next(2) == 0 ? -1f : 1f;
        else if (m.Spin < 0) sign = -1f;
        else if (m.Spin > 0 || shape != "custom") sign = 1f;
        else
        {
            zigSide = -zigSide;
            sign = zigSide;
        }
        return AiMath.NormalizeAngle(legHeading + sign * angle);
    }

    private void QueueCornerSummons(in AiSense s)
    {
        foreach (AiSummonEntry line in Brain.States[stateIndex].Summons)
            if (AiSummonEntry.IsCorner(line.On)) QueueSummon(line, s);
    }

    // The heading a dash locks when the state starts. Empty facing keeps the way the unit already points.
    private float DashHeading(AiMove m, in AiSense s)
    {
        string facing = (m.Facing ?? "").Trim().ToLowerInvariant();
        if (facing == "random")
            return AiMath.NormalizeAngle((float)(rng.NextDouble() * 360.0 - 180.0));
        if (facing == "away" && s.HasTarget)
            return AiMath.Heading(s.TargetX, s.TargetY, s.X, s.Y);
        if (facing == "player" && s.HasTarget)
            return AiMath.Heading(s.X, s.Y, s.TargetX, s.TargetY);
        return s.Rot;
    }

    // Where a toss starts and ends: the spot of the summon line, else Distance along the heading facing picks (as a dash does).
    private void StartToss(AiMove m, in AiSense s)
    {
        tossFromX = s.X;
        tossFromY = s.Y;
        if (s.HasSpot)
        {
            tossToX = s.SpotX;
            tossToY = s.SpotY;
            tossHeading = AiMath.Distance(s.X, s.Y, s.SpotX, s.SpotY) > 0.01f ? AiMath.Heading(s.X, s.Y, s.SpotX, s.SpotY) : s.Rot;
            return;
        }
        tossHeading = DashHeading(m, s);
        float distance = Math.Max(0f, m.Distance);
        tossToX = s.X + MathF.Sin(tossHeading * AiMath.Rad) * distance;
        tossToY = s.Y + MathF.Cos(tossHeading * AiMath.Rad) * distance;
    }

    // The moves that fly toward a point and can sway on the way (waveAngle).
    private static bool SwaysAlong(string mode)
    {
        switch (mode)
        {
            case "orbit":
            case "orbitLeader":
            case "approach":
            case "straight":
            case "wander":
            case "flee":
            case "home":
            case "path":
                return true;
            default:
                return false;
        }
    }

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
            // A millisecond of slack: with a fixed step (the simulator's 0.05 s) 3 steps of 0.05 s may add up to just under a
            // line's "every" of 0.15 s and make every summon wait one more step.
            if (state.Summons[i].Every <= 0f || s.Now + 0.001 < summonAt[i]) continue;
            summonAt[i] = s.Now + state.Summons[i].Every;
            StoreSummonClock(state, i);
            QueueSummon(state.Summons[i], s);
        }
        o.ShieldOn = s.Now < shieldUntil;
        o.ShieldEffect = state.ShieldEffect;
        o.Trail = state.Trail;

        o.TopSpeed = Math.Max(0f, m.TopSpeed);
        float top = o.TopSpeed > 0f ? o.TopSpeed : Math.Max(0f, s.VelMax);
        o.SpinRate = m.SpinRate;
        o.Slide = m.SpinRate != 0f;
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
                        float baseRot = m.Around.Equals("summoner", StringComparison.OrdinalIgnoreCase) && s.HasSummoner ? s.SummonerRot : 0f;
                        float radius = Math.Max(1f, m.Distance);
                        if (float.IsNaN(lockAngle)) lockAngle = AiMath.NormalizeAngle(AiMath.Heading(ox, oy, s.X, s.Y) - baseRot);
                        float slot = baseRot + lockAngle;
                        o.TargetX = ox + MathF.Sin(slot * AiMath.Rad) * radius;
                        o.TargetY = oy + MathF.Cos(slot * AiMath.Rad) * radius;
                        float gap = AiMath.Distance(s.X, s.Y, o.TargetX, o.TargetY);
                        o.TargetVel = Math.Min(top * Math.Max(0.1f, m.FarSpeed ?? Math.Max(speed, 0.6f)), gap * 4f);
                        o.Slide = true;
                        if (m.FaceForward)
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
                float px = s.HomeX + point.X;
                float py = s.HomeY + point.Y;
                float left = AiMath.Distance(s.X, s.Y, px, py);
                bool last = !m.Loop && pathIndex == count - 1;
                float reach = o.Slide ? 0.3f : Math.Max(1.5f, top * speed * 0.35f);
                if (!last && left < reach)
                {
                    legsDone++;
                    pathIndex = (pathIndex + 1) % count;
                    point = points[pathIndex];
                    px = s.HomeX + point.X;
                    py = s.HomeY + point.Y;
                    left = AiMath.Distance(s.X, s.Y, px, py);
                    last = !m.Loop && pathIndex == count - 1;
                }
                if (last && left < 1f)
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
                // A point well ahead on the locked heading, refreshed every tick, so the unit never arrives and stops.
                // Slide moves along that line at once; the body turns to face it at its own turn rate.
                float heading = float.IsNaN(dashHeading) ? s.Rot : dashHeading;
                o.TargetX = s.X + MathF.Sin(heading * AiMath.Rad) * 40f;
                o.TargetY = s.Y + MathF.Cos(heading * AiMath.Rad) * 40f;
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

        o.FireEnabled = f.Enabled;
        o.Guns = f.Guns is { Count: > 0 } ? f.Guns.ToArray() : Array.Empty<int>();
        o.RateMult = f.RateMult > 0f ? f.RateMult : 0f;
        o.Range = Math.Max(0f, f.Range);
        o.AlwaysFire = f.Always;
        o.AimLead = f.AimLead ?? -1f;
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
