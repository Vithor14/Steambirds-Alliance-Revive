using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// The button "Auto rooms", which gives each enemy the room whose area it stands in (UnitRooms.cs). The room of the selected
// enemies is chosen in the Selection tab (SelectionPage.cs).
internal sealed partial class MapEditorTab
{
    private Button autoRoomsButton = null!;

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
            using var dialog = new OutsideRoomsDialog(plan, UnitRooms.CanBeFree(session.Document));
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
