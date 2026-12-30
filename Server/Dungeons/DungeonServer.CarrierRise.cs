using Lidgren.Network;

// A carrier made while pilots are in the run comes up first: the client's "appear" animation (a Portal with its power off), then the
// open one takes its place. They are two entities because the options of a living entity cannot change (KeyCarriers.cs).
// How long it takes: dungeons.json "portalRiseSeconds".
public static partial class DungeonServer
{
    // rising(member, id, opensAt) shows the carrier coming up to one pilot; open(time) makes the carrier that can be entered.
    // Returns the id of the rising entity, 0 when there is no animation and `open` already ran.
    private static int RaiseCarrier(Session s, float x, float y, double now, Action<NetConnection, int, double> rising,
        Action<double> open)
    {
        float seconds = DungeonCatalog.PortalRiseSeconds;
        if (seconds <= 0f)
        {
            open(now);
            return 0;
        }
        int id = WorldObjects.NewShortId();
        double opensAt = now + seconds;
        foreach (NetConnection member in Connected(s)) rising(member, id, opensAt);
        s.Objects.Add((id, x, y));
        Schedule(s, opensAt, "carrier " + id + " opens", time =>
        {
            if (s.Left) return;
            open(time);
            foreach (NetConnection member in Connected(s))
                WorldObjects.SendRemoval(s.Server, member, id, x, y, WorldObjects.ReasonFizzled, time + WorldObjects.PortalSwapOverlap);
            s.Objects.RemoveAll(o => o.Id == id);
        });
        return id;
    }
}
