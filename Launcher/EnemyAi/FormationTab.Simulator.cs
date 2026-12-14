using System.Text.Json.Nodes;
using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.EnemyAi;

// The simulator of the formation: the Enemy AI simulator in formation mode (AiSimView.Formation.cs), so it runs the leader's and
// the pieces' real AIs against a player. This part tells it what to show: the open formation, its leader unit and AI, what is
// chosen in the lists, and it answers what the arena asks (how a piece or a summoned unit is made).
internal sealed partial class FormationTab
{
    // What the simulator was last given whole: another file, leader unit or leader AI starts the test again.
    private (FormationFile? File, string Unit, string Ai) shown;
    // The enemy types and the default AI of the open world, read once per visit of the tab.
    private List<AiUnitChoice>? unitTypes;
    private Func<string, string>? defaultAi;

    private Control BuildPreview()
    {
        var preview = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4, 0, 8, 0) };
        simView.BrainResolver = BrainOf;
        simView.SummonResolver = ResolveUnit;
        simView.PointsChanged += OnCanvasChanged;
        simView.PieceClicked += OnPieceClicked;
        simView.FormationStateChanged += OnFormationState;
        preview.Controls.Add(simView);
        return preview;
    }

    // The open formation goes to the simulator: whole when the file, the leader unit or its AI are others, else the pieces
    // follow the edit while the test goes on.
    private void RefreshCanvas()
    {
        string unit = current?.Leader?.Unit?.Trim() ?? "";
        string ai = current?.LeaderAi ?? "";
        if (ReferenceEquals(shown.File, current) && shown.Unit == unit && shown.Ai == ai)
        {
            simView.RefreshFormation();
            UpdateSimSelection();
            return;
        }
        shown = (current, unit, ai);
        AiUnitChoice? leader = current == null || unit.Length == 0 ? null : ChoiceFor(unit);
        AiBrain? brain = leader == null
            ? null
            : (ai.Length > 0 ? BrainOf(AiCatalog.IdOfReference(ai)) : null) ?? BrainOf(AiSimSetups.AiIdOf(leader)) ?? StandingBrain();
        FormationLibrary library = FormationLibrary.Load(LauncherPaths.AiFolder);
        if (current != null) library.Add(current);
        simView.ShowFormation(current, leader, brain, library);
        UpdateSimSelection();
    }

    // The tab is shown again: what the Enemy AI tab or the settings changed meanwhile is read anew.
    private void ReloadSimulator()
    {
        unitTypes = null;
        defaultAi = null;
        shown = default;
        RefreshCanvas();
    }

    // The members' pieces chosen in the list are ringed in the arena, and the chosen point drawn bigger.
    private void UpdateSimSelection()
    {
        bool member = current != null && tabs.SelectedIndex == 1 && members.SelectedIndex >= 0 && members.SelectedIndex < current.Members.Count;
        simView.SelectedMember = member ? current!.Members[members.SelectedIndex].Id : "";
        simView.SelectedPoint = tabs.SelectedIndex == 3 ? pointList.SelectedIndex : -1;
    }

    // A piece clicked in the simulator: its member is chosen on the Members tab (the leader shows the Leader tab).
    private void OnPieceClicked(string id)
    {
        if (current == null) return;
        if (id == "leader")
        {
            tabs.SelectedIndex = 0;
            leaderSection.Reveal();
            return;
        }
        int cut = id.IndexOf('#');
        string member = cut < 0 ? id : id.Substring(0, cut);
        int index = current.Members.FindIndex(m => m.Id.Equals(member, StringComparison.OrdinalIgnoreCase));
        if (index < 0) return;
        tabs.SelectedIndex = 1;
        members.SelectedIndex = index;
        UpdateSimSelection();
    }

    // The compiled AI with this id (null when there is no such file or it does not compile).
    private AiBrain? BrainOf(string id)
    {
        AiDoc? doc = aiStore.Find(AiKind.Brain, id);
        return doc == null || doc.LoadError != null ? null : aiStore.Compile(doc, new List<AiProblem>());
    }

    // A leader with no AI at all (even the generic ones are missing): it holds still, so the formation can still be seen.
    private AiBrain? StandingBrain()
    {
        var root = new JsonObject
        {
            ["initial"] = "main",
            ["states"] = new JsonArray(new JsonObject { ["id"] = "main", ["move"] = new JsonObject { ["mode"] = "hold" } })
        };
        return aiStore.Compile(new AiDoc(AiKind.Brain, "preview_hold", root), new List<AiProblem>());
    }

    // How a piece or a summoned unit is made: a type of enemies.json or a game unit of that name; null when neither.
    private AiSimSetup? ResolveUnit(string name)
    {
        if (name.Length == 0) return null;
        bool known = EditorAssets.Current.Units.ContainsKey(name) ||
                     Types().Any(t => t.TypeId.Equals(name, StringComparison.OrdinalIgnoreCase));
        return known ? AiSimSetups.Build(ChoiceFor(name), BrainOf) : null;
    }

    // A unit as the simulator flies it: its type of enemies.json, else the game unit with the AI the open world gives it.
    private AiUnitChoice ChoiceFor(string unit)
    {
        AiUnitChoice? type = Types().FirstOrDefault(c => c.TypeId.Equals(unit, StringComparison.OrdinalIgnoreCase));
        if (type != null) return type;
        defaultAi ??= WorldEnemyFiles.DefaultAiResolver();
        var body = new JsonObject { ["name"] = unit, ["template"] = unit, [EnemyAiEditors.AiField] = defaultAi(unit) };
        return AiUnits.FromType(unit, body, L.T("unit"));
    }

    private List<AiUnitChoice> Types() =>
        unitTypes ??= AiUnits.EnemyTypes(Path.Combine(LauncherPaths.ServerFolder, "enemies.json")).ToList();
}
