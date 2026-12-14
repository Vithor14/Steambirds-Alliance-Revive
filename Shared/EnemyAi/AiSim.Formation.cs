namespace SteambirdsAi;

// What a preview of one formation needs from the simulator beyond the fight: the formation edited while it runs, where a piece
// that is not born yet would stand, the time in the formation state and healing everything. The server does not use it.
public sealed partial class AiSim
{
    // Seconds the formation has been in its state.
    public double FormationStateTime => formationClock.TimeIn(Time);

    // The formation was edited while it runs: a piece that is still the same unit with the same AI moves to its new place, the
    // others leave or are born. The states and the links go on (RespawnFormation starts them again).
    public void SyncFormation()
    {
        FormationFile? file = Formation;
        var slots = new Dictionary<string, FormationSlot>(StringComparer.OrdinalIgnoreCase);
        if (file != null)
            foreach (FormationSlot slot in file.Expand()) slots.TryAdd(slot.Id, slot);
        foreach (AiSimUnit part in units.Where(u => u.Role == AiSimUnit.RolePart).ToList())
        {
            if (part.Slot != null && slots.TryGetValue(part.SlotId, out FormationSlot? slot) && SamePiece(part.Slot, slot))
            {
                part.Slot = slot;
                part.Glued = slot.Glued;
                part.SummonRole = slot.Role;
                continue;
            }
            formationDying.Remove(part);
            units.Remove(part);
        }
        if (file == null) return;
        foreach (FormationSlot slot in slots.Values)
        {
            if (slot.Summoned || units.Any(u => u.Role == AiSimUnit.RolePart && u.SlotId == slot.Id)) continue;
            SpawnPart(file, slot);
        }
        PlaceRigid(file);
    }

    // Every unit of the arena is whole again (a dead piece comes back at its place) and the links run again.
    public void HealAll()
    {
        foreach (AiSimUnit u in units.ToList())
        {
            u.ShieldSuppressed = false;
            if (!u.Dead) u.Damage(-1f);
            else if (u.Role != AiSimUnit.RoleSummon) u.Spawn(u.SpawnX, u.SpawnY);
        }
        formationSeen.Clear();
        formationFired.Clear();
        formationDying.Clear();
        if (Formation is { } file) PlaceRigid(file);
    }

    // The states of the formation changed (or the first one did): they run again from the start.
    public void RestartFormationStates()
    {
        if (Formation is { } file) formationClock.Start(file, Time);
    }

    // Where a slot of the formation would be now: a summoned piece that is not born yet is drawn there.
    public bool TryPlace(FormationSlot slot, out float x, out float y, out float rot)
    {
        x = 0f;
        y = 0f;
        rot = 0f;
        if (Formation is not { } file) return false;
        FormationMotion.Pose pose = PoseOf(file, slot);
        x = pose.X;
        y = pose.Y;
        rot = pose.Rot;
        return true;
    }

    private static bool SamePiece(FormationSlot was, FormationSlot now) =>
        was.Summoned == now.Summoned &&
        // A summon line may have given a summoned piece another unit or AI: it stays what it is.
        (now.Summoned || (string.Equals(was.Unit, now.Unit, StringComparison.OrdinalIgnoreCase) &&
                          string.Equals(was.Ai, now.Ai, StringComparison.OrdinalIgnoreCase)));

    private FormationMotion.Pose PoseOf(FormationFile file, FormationSlot slot) =>
        FormationMotion.Place(slot, Main.X, Main.Y, Main.Rot, Main.Vel, file.Spacing, formationTrail, file.Points, (float)Time,
            formationClock.At(file, Time));

    // Pieces bolted to the leader stand at their places at once, also while the test is paused.
    private void PlaceRigid(FormationFile file)
    {
        foreach (AiSimUnit part in units)
        {
            if (part.Role != AiSimUnit.RolePart || part.Dead || part.LeftPlace || part.Slot is not { Rigid: true } rigid) continue;
            FormationMotion.Pose pose = PoseOf(file, rigid);
            part.X = pose.X;
            part.Y = pose.Y;
            part.Rot = AiMath.NormalizeAngle(pose.Rot + part.SpinAngle);
        }
    }
}
