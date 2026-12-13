using System.Drawing.Drawing2D;
using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;
using SteambirdsShared;

namespace SteambirdsLauncher.Editor;

// The "Destroyable gate" and "Shielded gate" tools: one click puts one box of a destroyable wall of the dungeon (a gate of one sub-cell), the right
// button takes it away. The walls of each dungeon are in Shared\Maps\DungeonWalls.cs. The boxes of a shielded gate take no damage and wear the enemy
// shield, drawn here as a ring around them.
internal sealed partial class MapCanvas
{
    private static readonly Color ShieldColor = Color.FromArgb(235, 105, 205);

    // The wall unit the two tools build with (the palette's "Wall" option).
    public string WallType { get; set; } = "";

    private static bool IsBlockTool(EditorTool tool) => tool is EditorTool.DestroyableGate or EditorTool.ShieldedGate;

    private MapObject? PlaceBlock(double u, double v, bool shielded)
    {
        if (WallType.Length == 0)
        {
            Say(L.T("Choose a wall in the toolbar first."));
            return null;
        }
        int si = MapCoords.SubOf(u), sj = MapCoords.SubOf(v);
        if (!Doc.Floor.IsFreeSub(si, sj))
        {
            Say(L.T("A box needs a free cell: floor that is not a wall."));
            return null;
        }
        if (GateOnSub(si, sj))
        {
            Say(L.T("There is already a gate on this cell."));
            return null;
        }

        session.Checkpoint();
        var gate = new JsonObject
        {
            ["name"] = Json.UniqueName(GateNames(), shielded ? "shielded gate" : "destroyable gate"),
            ["type"] = EnsureWallType(WallType),
            ["sj"] = sj,
            ["siFrom"] = si,
            ["siTo"] = si,
            ["damageable"] = !shielded
        };
        if (shielded) gate["shielded"] = true;
        Json.Arr(Doc.Root, "gates").Add(gate);
        objects = null;
        return FindData(gate);
    }

    // The right button on a gate of one box takes it away. False: there is none under the cursor.
    private bool RemoveBlock(Point at)
    {
        MapObject? hit = HitTest(at, ObjectKind.Gate);
        if (hit == null || !IsOneBox(hit)) return false;
        SetSelected(hit);
        DeleteSelected();
        return true;
    }

    private static bool IsOneBox(MapObject gate) =>
        Json.Int(gate.Data, gate.Vertical ? "sjFrom" : "siFrom") == Json.Int(gate.Data, gate.Vertical ? "sjTo" : "siTo");

    private bool GateOnSub(int si, int sj) =>
        Json.Objects(Json.ArrOrNull(Doc.Root, "gates")).Any(g => Json.Int(g, "sj") == sj && Json.Int(g, "siFrom") <= si && si <= Json.Int(g, "siTo")) ||
        Json.Objects(Json.ArrOrNull(Doc.Root, "sideGates")).Any(g => Json.Int(g, "si") == si && Json.Int(g, "sjFrom") <= sj && sj <= Json.Int(g, "sjTo"));

    // The unit type a box of this wall is made of: one of the document that already uses the wall and can be hurt, else a new one. A room uses the unit types
    // of its dungeon and saves no new ones: with none for the wall, the gate names the wall itself and the server makes its unit.
    private string EnsureWallType(string unit)
    {
        JsonObject? types = Json.ObjOrNull(Doc.Root, "types");
        if (types != null)
        {
            foreach (KeyValuePair<string, JsonObject> pair in Json.ObjectProperties(types))
            {
                if (string.Equals(Json.Str(pair.Value, "template"), unit, StringComparison.OrdinalIgnoreCase) && !Json.Bool(pair.Value, "invulnerable"))
                    return pair.Key;
            }
        }
        if (Doc.Room != null) return unit;
        JsonObject own = Json.Obj(Doc.Root, "types");
        string name = Json.UniqueName(own.Select(p => p.Key), unit);
        own[name] = new JsonObject { ["name"] = DungeonWalls.LabelOf(unit), ["template"] = unit, ["ai"] = "generic_idle" };
        return name;
    }

    // Where the box would go: red when it cannot.
    private void DrawBlockPreview(Graphics g)
    {
        int si = MapCoords.SubOf(hoverU), sj = MapCoords.SubOf(hoverV);
        Rectangle cell = CellRect(si * MapCoords.Sub, sj * MapCoords.Sub, MapCoords.Sub);
        bool free = Doc.Floor.IsFreeSub(si, sj) && !GateOnSub(si, sj);
        Color color = !free ? Color.FromArgb(230, 80, 80) : tool == EditorTool.ShieldedGate ? ShieldColor : SelectionColor;
        using (var fill = new SolidBrush(Color.FromArgb(60, color))) g.FillRectangle(fill, cell);
        using var pen = new Pen(color, 1.5f);
        g.DrawRectangle(pen, cell);
    }

    // The shield over one box of a shielded gate, centered on it. "size" is the side of a sub-cell in pixels.
    private static void DrawShield(Graphics g, float x, float y, float size)
    {
        float radius = size * 0.62f;
        SmoothingMode before = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var fill = new SolidBrush(Color.FromArgb(70, ShieldColor))) g.FillEllipse(fill, x - radius, y - radius, radius * 2, radius * 2);
        using (var pen = new Pen(Color.FromArgb(230, ShieldColor), Math.Max(1f, size * 0.07f))) g.DrawEllipse(pen, x - radius, y - radius, radius * 2, radius * 2);
        g.SmoothingMode = before;
    }
}
