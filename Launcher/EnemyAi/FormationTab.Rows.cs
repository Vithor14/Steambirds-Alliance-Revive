using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.EnemyAi;

// The lists of the Formation tab draw their rows with chips and words (FormationRows), the running state marked as in the graph.
internal sealed partial class FormationTab
{
    // The formation state the simulator is in ("" = none).
    private string runningState = "";

    private void AttachRows()
    {
        RowPaint.Attach(members, (g, bounds, index, selected) =>
        {
            if (current != null && index < current.Members.Count) FormationRows.Member(g, bounds, current.Members[index], selected, members.Font);
        });
        RowPaint.Attach(links, (g, bounds, index, selected) =>
        {
            if (links.Items[index] is LinkItem item) FormationRows.Link(g, bounds, item.Link, selected, links.Font);
        });
        RowPaint.Attach(stateList, (g, bounds, index, selected) =>
        {
            if (current?.States == null || index >= current.States.Count) return;
            FormationStateDef state = current.States[index];
            bool first = (current.Start?.Length > 0 ? current.Start : current.States[0].Id).Equals(state.Id, StringComparison.OrdinalIgnoreCase);
            FormationRows.State(g, bounds, current, state, selected, runningState.Length > 0 && state.Id.Equals(runningState, StringComparison.OrdinalIgnoreCase),
                first, stateList.Font);
        });
    }

    // Each tab says how many rows it has, so what a formation is made of shows without opening them.
    private void UpdateTabTitles()
    {
        if (tabs == null || tabs.TabCount < 6) return;
        Title(1, L.T("Members"), current?.Members.Count ?? 0);
        Title(2, L.T("Links"), current?.Links.Count ?? 0);
        Title(3, L.T("Points"), current?.Points.Count ?? 0);
        Title(4, L.T("States"), current?.States?.Count ?? 0);
        Title(5, L.T("Summons"), current == null ? 0 : summonLines);

        void Title(int page, string name, int count)
        {
            string text = count > 0 ? name + " (" + count + ")" : name;
            if (tabs.TabPages[page].Text != text) tabs.TabPages[page].Text = text;
        }
    }

    private void OnFormationState(string id, double seconds)
    {
        stateGraph.SetRunning(id, seconds);
        if (runningState == id) return;
        runningState = id;
        stateList.Invalidate();
    }
}
