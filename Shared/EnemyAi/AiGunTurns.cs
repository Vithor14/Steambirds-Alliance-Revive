namespace SteambirdsAi;

// "One gun at a time" (fire.oneAtATime), for the server (Enemies.Fire) and the simulator (AiSimUnit.Fire). The guns of the unit take
// turns in mount order. The gun that holds the turn fires its burst; when the burst is over it is cooling down, and the next gun may
// start, one shot interval after that last shot. So two guns never fire at the same time.
//   - A gun that cannot shoot now (still cooling down, not listed by the state, no damage, the player out of its range or arc)
//     passes the turn to the next one, so the unit does not stand silent while another gun is ready. When none can, it waits.
//   - A gun that never cools down (a burst of EndlessBurst or more) would keep the turn for ever: it has EndlessTurnSeconds, or
//     fire.turnSeconds, and then goes into its cooldown. fire.turnSeconds does the same to any gun whose burst lasts longer.
public sealed class AiGunTurns
{
    // The game writes an endless stream as a huge burst (10000, 2000000); the dungeon bullet cap reads it the same way.
    public const int EndlessBurst = 1000;
    public const float EndlessTurnSeconds = 3f;

    private int turn;           // index (in the unit's gun list) of the gun that holds the turn
    private int shots;          // shots it has fired in this turn
    private double readyAt;     // no gun may start before this

    public void Reset()
    {
        turn = 0;
        shots = 0;
        readyAt = 0;
    }

    // False while the shot interval of the gun that just gave up the turn still runs.
    public bool Ready(double now) => now >= readyAt;

    // The gun to try, "step" places after the one that holds the turn.
    public int Gun(int step, int count) => (turn + step) % count;

    // This gun holds the turn now: it fires, or it is between two shots of its burst.
    public void Hold(int index)
    {
        if (index == turn) return;
        turn = index;
        shots = 0;
    }

    // The gun that holds the turn fired. True when its turn is over (the burst is finished, or it had its time): the caller empties
    // it, so that it cools down, and the next gun waits until nextShot.
    public bool Fired(int burst, int ammoLeft, double shotsPerSecond, float turnSeconds, double nextShot)
    {
        shots++;
        float seconds = turnSeconds > 0f ? turnSeconds : burst >= EndlessBurst ? EndlessTurnSeconds : 0f;
        bool over = ammoLeft <= 0 || seconds > 0f && shots >= Math.Max(1.0, Math.Round(seconds * shotsPerSecond));
        if (!over) return false;
        turn++;
        shots = 0;
        readyAt = nextShot;
        return true;
    }
}
