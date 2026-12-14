namespace SteambirdsAi;

// What the states of a formation (FormationFile.States) have done so far: which one it is in, when it began, and how far the ring
// and the pieces have turned. The server, the simulator and the Formation tab's preview all run this one, so they agree.
// Every method takes the file, so a file being edited is read as it is now.
public sealed class FormationClock
{
    public string StateId { get; private set; } = "";

    private double entered;
    // Degrees left by the states that already ended (the ring keeps its place from one state to the next).
    private float turned;
    private float spun;
    // Map units each role of ring pieces has been moved out by the states that already ended (FormationStateDef.Push).
    private readonly Dictionary<string, float> pushed = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

    public static FormationStateDef? Find(FormationFile file, string? id)
    {
        if (file.States == null || string.IsNullOrWhiteSpace(id)) return null;
        string wanted = id.Trim();
        return file.States.FirstOrDefault(s => s != null && wanted.Equals((s.Id ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
    }

    // The formation is born: the state named by Start (else the first one), with nothing turned yet.
    public void Start(FormationFile file, double age)
    {
        turned = 0f;
        spun = 0f;
        pushed.Clear();
        entered = age;
        FormationStateDef? first = Find(file, file.Start)
            ?? file.States?.FirstOrDefault(s => s != null && !string.IsNullOrWhiteSpace(s.Id));
        StateId = first == null ? "" : first.Id.Trim();
    }

    // Seconds since the state began (0 when the formation has no states).
    public double TimeIn(double age) => StateId.Length == 0 ? 0 : Math.Max(0, age - entered);

    // Moves on when the current state is over. True when the formation is in another state (or started one) after this call.
    public bool Step(FormationFile file, double age)
    {
        if (!file.HasStates)
        {
            bool had = StateId.Length > 0;
            StateId = "";
            turned = 0f;
            spun = 0f;
            pushed.Clear();
            return had;
        }
        FormationStateDef? current = Find(file, StateId);
        if (current == null)
        {
            Start(file, age);
            return true;
        }
        bool changed = false;
        // A long frame may cross more than one state. The guard stops a list of tiny states from looping.
        for (int i = 0; i < 64 && current.Duration > 0f && age - entered >= current.Duration; i++)
        {
            double end = entered + current.Duration;
            Keep(current, 1f);
            current = After(file, current);
            StateId = current.Id.Trim();
            entered = end;
            changed = true;
        }
        if (current.Duration > 0f && age - entered >= current.Duration) entered = age;
        return changed;
    }

    // A link sends the formation to a state: what the current one had turned so far stays.
    public bool GoTo(FormationFile file, string id, double age)
    {
        FormationStateDef? target = Find(file, id);
        if (target == null) return false;
        FormationStateDef? current = Find(file, StateId);
        if (current != null) Keep(current, Progress(current, age));
        StateId = target.Id.Trim();
        entered = age;
        return true;
    }

    // How far the ring and the pieces have turned at this moment, and how fast the ring is turning.
    public FormationDial At(FormationFile file, double age)
    {
        FormationStateDef? current = Find(file, StateId);
        if (current == null) return default;
        float progress = Progress(current, age);
        float done = Curve(current, progress);
        float rate = 0f;
        if (current.Duration > 0f && progress < 1f)
            rate = current.Turn * (current.Ease ? 6f * progress * (1f - progress) : 1f) / current.Duration;
        Dictionary<string, float>? push = null;
        Dictionary<string, float>? pushRate = null;
        if (pushed.Count > 0 || current.Push is { Count: > 0 })
        {
            push = new Dictionary<string, float>(pushed, StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, float> pair in current.Push ?? new Dictionary<string, float>())
            {
                push[pair.Key] = push.GetValueOrDefault(pair.Key) + pair.Value * done;
                if (current.Duration <= 0f || progress >= 1f) continue;
                pushRate ??= new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
                pushRate[pair.Key] = pair.Value * (current.Ease ? 6f * progress * (1f - progress) : 1f) / current.Duration;
            }
        }
        return new FormationDial(turned + current.Turn * done, spun + current.Spin * done, rate, 0f, push, pushRate);
    }

    private void Keep(FormationStateDef state, float progress)
    {
        float done = Curve(state, progress);
        turned = AiMath.NormalizeAngle(turned + state.Turn * done);
        spun = AiMath.NormalizeAngle(spun + state.Spin * done);
        if (state.Push == null) return;
        foreach (KeyValuePair<string, float> pair in state.Push)
            pushed[pair.Key] = pushed.GetValueOrDefault(pair.Key) + pair.Value * done;
    }

    private float Progress(FormationStateDef state, double age) =>
        state.Duration > 0f ? (float)Math.Clamp((age - entered) / state.Duration, 0.0, 1.0) : 1f;

    private static float Curve(FormationStateDef state, float progress) =>
        state.Ease ? progress * progress * (3f - 2f * progress) : progress;

    // Next when it names a state; else the one after this in the list, and the first one after the last.
    private static FormationStateDef After(FormationFile file, FormationStateDef current)
    {
        FormationStateDef? named = Find(file, current.Next);
        if (named != null) return named;
        List<FormationStateDef> list = file.States!.Where(s => s != null && !string.IsNullOrWhiteSpace(s.Id)).ToList();
        int index = list.IndexOf(current);
        return list[(index + 1) % list.Count];
    }
}

// What the states have turned: added to the places of the glued pieces (FormationMotion.Place).
public readonly struct FormationDial
{
    public FormationDial(float turn, float spin, float turnRate, float leaderTurnRate = 0f,
        IReadOnlyDictionary<string, float>? push = null, IReadOnlyDictionary<string, float>? pushRate = null)
    {
        Turn = turn;
        Spin = spin;
        TurnRate = turnRate;
        LeaderTurnRate = leaderTurnRate;
        this.push = push;
        this.pushRate = pushRate;
    }

    private readonly IReadOnlyDictionary<string, float>? push;
    private readonly IReadOnlyDictionary<string, float>? pushRate;

    // Map units the ring pieces of this role have been moved out, and how fast they are moving now.
    public float PushOf(string role) => Of(push, role);
    public float PushRateOf(string role) => Of(pushRate, role);

    private static float Of(IReadOnlyDictionary<string, float>? values, string role)
    {
        if (values == null) return 0f;
        float sum = values.TryGetValue("*", out float all) ? all : 0f;
        if (role.Length > 0 && role != "*" && values.TryGetValue(role, out float own)) sum += own;
        return sum;
    }

    // The same, for a leader turning "rate" degrees per second: a ring held to it goes round with it.
    public FormationDial WithLeaderTurning(float rate) => new FormationDial(Turn, Spin, TurnRate, rate, push, pushRate);

    // Degrees every ring piece has advanced around the leader.
    public readonly float Turn;
    // Degrees every glued piece has turned on itself.
    public readonly float Spin;
    // Degrees per second the ring is advancing now, for the speed the clients are told.
    public readonly float TurnRate;
    // Degrees per second the leader is turning now, for the velocity of a ring held to it.
    public readonly float LeaderTurnRate;
}
