using SteambirdsLauncher.Core;
using SteambirdsShared;

namespace SteambirdsLauncher.Editor;

// The "Wall" option of the "Destroyable gate" and "Shielded gate" tools: the destroyable walls of the dungeon of the map or room (Shared\Maps\DungeonWalls.cs).
internal sealed partial class MapEditorTab
{
    // One entry of the list: the wall unit and what the list says.
    private sealed record WallChoice(string Unit, string Text)
    {
        public override string ToString() => Text;
    }

    // The walls of the dungeon whose terrain the document uses; a terrain of no dungeon with walls lists all of them, each with its dungeon.
    private List<WallChoice> WallChoices()
    {
        DungeonWalls.Set? own = DungeonWalls.OfTerrain(Json.Str(session.Document.Root, "terrain"));
        IEnumerable<DungeonWalls.Set> sets = own != null ? new[] { own } : DungeonWalls.All;
        var choices = new List<WallChoice>();
        foreach (DungeonWalls.Set set in sets)
        {
            foreach (DungeonWalls.Wall wall in set.Walls)
            {
                if (choices.Any(c => c.Unit == wall.Unit)) continue;
                string text = L.T(wall.Label);
                if (own == null) text += " - " + set.Dungeon;
                choices.Add(new WallChoice(wall.Unit, text));
            }
        }
        return choices;
    }

    private void FillWalls()
    {
        List<WallChoice> choices = WallChoices();
        bool same = wallBox.Items.Count == choices.Count;
        for (int i = 0; same && i < choices.Count; i++) same = choices[i].Equals(wallBox.Items[i] as WallChoice);
        if (!same)
        {
            wallBox.BeginUpdate();
            wallBox.Items.Clear();
            foreach (WallChoice choice in choices) wallBox.Items.Add(choice);
            wallBox.EndUpdate();
        }
        int index = choices.FindIndex(c => c.Unit == canvas.WallType);
        wallBox.SelectedIndex = index >= 0 ? index : choices.Count > 0 ? 0 : -1;
    }

    private string ChosenWall() => (wallBox.SelectedItem as WallChoice)?.Unit ?? "";

    // The line under the list: the health of the chosen wall, which a shielded gate never loses.
    private void UpdateWallNote()
    {
        double health = EditorAssets.Current.Units.GetValueOrDefault(ChosenWall())?.MaxHealth ?? 0;
        wallNote.Text = canvas.Tool == EditorTool.ShieldedGate ? L.T("Takes no damage") : health > 0 ? L.F("{0} HP", health.ToString("0")) : "";
    }

    // The Nexus and the tutorial are not dungeons: the server builds no gates of these tools there.
    private bool IsDungeonDocument()
    {
        string terrain = Json.Str(session.Document.Root, "terrain");
        return !terrain.Equals("Nexus", StringComparison.OrdinalIgnoreCase) && !terrain.StartsWith("DungeonTutorial", StringComparison.OrdinalIgnoreCase);
    }
}
