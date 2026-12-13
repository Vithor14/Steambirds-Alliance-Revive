using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// Which room the enemies belong to: the list "Room of the selection" (the Select tool with enemies selected) and the button
// "Auto rooms", which gives each enemy the room whose area it stands in (UnitRooms.cs).
internal sealed partial class MapEditorTab
{
    // One entry of the list: a room, or null for no room.
    private sealed record RoomChoice(string? Room, string Text)
    {
        public override string ToString() => Text;
    }

    private ComboBox pickBox = null!;
    private Button autoRoomsButton = null!;

    // A room of a procedural dungeon and a map that is not a dungeon have no enemies of no room.
    private bool CanBeFree => !InRoomMode && IsDungeonDocument();

    private void FillPickBox(IReadOnlyList<MapObject> units)
    {
        var choices = editor.RoomNames().Distinct(StringComparer.OrdinalIgnoreCase).Select(n => new RoomChoice(n, n)).ToList();
        if (CanBeFree) choices.Add(new RoomChoice(null, L.T("No room (free)")));

        bool same = pickBox.Items.Count == choices.Count;
        for (int i = 0; same && i < choices.Count; i++) same = choices[i].Equals(pickBox.Items[i] as RoomChoice);
        if (!same)
        {
            pickBox.BeginUpdate();
            pickBox.Items.Clear();
            foreach (RoomChoice choice in choices) pickBox.Items.Add(choice);
            pickBox.EndUpdate();
        }

        // Blank when the selected enemies are in different rooms.
        int index = -1;
        if (units.Count > 0)
        {
            MapObject first = units[0];
            if (units.All(u => u.Free == first.Free && u.Owner.Equals(first.Owner, StringComparison.OrdinalIgnoreCase)))
                index = choices.FindIndex(c => c.Room == null ? first.Free : !first.Free && c.Room.Equals(first.Owner, StringComparison.OrdinalIgnoreCase));
        }
        pickBox.SelectedIndex = index;

        if (pickBox.Parent?.Controls[0] is Label caption)
            caption.Text = units.Count == 1 ? L.T("Room of the enemy") : L.F("Room of {0} enemies", units.Count);
    }

    private void OnRoomPicked()
    {
        if (pickBox.SelectedItem is not RoomChoice choice) return;
        // Later: the change fills this list again, which must not happen inside its own event.
        BeginInvoke(() =>
        {
            List<(MapObject, string?)> moves = canvas.SelectedUnits().Select(u => (u, choice.Room)).ToList();
            int moved = canvas.MoveUnitsToRooms(moves);
            if (moved > 0)
                canvas.Notify(choice.Room == null
                    ? L.F("{0} enemy(ies) now belong to no room.", moved)
                    : L.F("{0} enemy(ies) moved to the room {1}.", moved, choice.Room));
            canvas.Focus();
        });
    }

    private void AutoSetRooms()
    {
        if (!IsDungeonDocument()) return;
        if (!editor.RoomNames().Any())
        {
            MessageBox.Show(FindForm(), L.T("Needs a room: make one in the Rooms tab first (that tab needs an area)."), L.T("Auto rooms"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        UnitRooms.Plan plan = UnitRooms.PlanByPosition(session.Document);
        string noArea = plan.NoArea > 0 ? L.F("{0} enemy(ies) are in a room with no area and stay as they are.", plan.NoArea) : "";
        if (plan.Moves.Count == 0 && plan.Outside.Count == 0)
        {
            MessageBox.Show(FindForm(), (L.T("No enemy is outside the area of its room.") + "\n" + noArea).Trim(), L.T("Auto rooms"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        bool free = false;
        if (plan.Outside.Count > 0)
        {
            using var dialog = new OutsideRoomsDialog(plan, CanBeFree);
            DialogResult answer = dialog.ShowDialog(FindForm());
            if (answer == DialogResult.Cancel) return;
            free = answer == DialogResult.Yes;
        }

        List<(MapObject, string?)> moves = plan.Moves.Select(m => (m.Unit, (string?)m.Room)).ToList();
        if (free) moves.AddRange(plan.Outside.Select(u => (u, (string?)null)));
        int changed = canvas.MoveUnitsToRooms(moves);

        var said = new List<string>();
        if (plan.Moves.Count > 0) said.Add(L.F("{0} enemy(ies) moved to the room they stand in.", plan.Moves.Count));
        if (free) said.Add(L.F("{0} enemy(ies) now belong to no room.", plan.Outside.Count));
        else if (plan.Outside.Count > 0)
        {
            canvas.Tool = EditorTool.Select;
            canvas.SelectUnits(plan.Outside);
            said.Add(L.F("{0} outside every room are selected for you to move.", plan.Outside.Count));
        }
        if (noArea.Length > 0) said.Add(noArea);
        if (changed > 0) said.Add(L.T("Ctrl+Z undoes it."));
        canvas.Notify(string.Join(" ", said));
        canvas.Focus();
    }
}
