using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.Editor;

// Several units selected at once. Shift or Ctrl + click adds a unit to the selection or takes it out; a drag from an empty
// place draws a rectangle that selects the units inside it (with Shift or Ctrl, added to the ones already selected). The
// selected units are dragged, nudged, turned, duplicated, deleted and given a room together. "selected" is the one of them
// that the pages show.
internal sealed partial class MapCanvas
{
    // The units of the selection, by the JSON object of their position (empty when the selection is not a unit).
    private readonly HashSet<JsonObject> picked = new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);
    // What a drag moves: the selected object, or every selected unit.
    private List<MapObject> dragTargets = new List<MapObject>();
    private Point bandFrom;
    private Point bandTo;
    private bool bandAdds;

    public IReadOnlyList<MapObject> SelectedUnits()
    {
        if (picked.Count == 0) return Array.Empty<MapObject>();
        return Objects().Where(o => o.Kind == ObjectKind.Unit && picked.Contains(o.Data)).ToList();
    }

    // What Delete, the arrows and the rest work on.
    private List<MapObject> Targets()
    {
        if (picked.Count > 1) return SelectedUnits().ToList();
        return selected == null ? new List<MapObject>() : new List<MapObject> { selected };
    }

    // The selection changed by something other than a click on one object.
    private void SetPicked(IEnumerable<MapObject> units, MapObject? primary)
    {
        picked.Clear();
        foreach (MapObject unit in units) picked.Add(unit.Data);
        selected = primary;
        SelectionChanged?.Invoke();
        SayPicked();
    }

    private void SayPicked()
    {
        if (picked.Count > 1) Say(L.F("{0} enemies selected: the Selection tab changes them together; drag or delete them on the map.", picked.Count));
    }

    // Selects these units (those of "Auto rooms" that stayed outside) and brings one into view when none of them is.
    public void SelectUnits(IReadOnlyList<MapObject> units)
    {
        if (units.Count == 0) return;
        SetPicked(units, units[0]);
        if (!units.Any(u => ClientRectangle.Contains(ScreenPoint(u))))
        {
            units[0].GetPosition(out double u, out double v);
            CenterOn(u, v);
        }
        Invalidate();
    }

    // Selects the units of these positions again, after a page moved them to other groups.
    public void ReselectUnits(IReadOnlyCollection<JsonObject> positions)
    {
        objects = null;
        List<MapObject> units = Objects().Where(o => o.Kind == ObjectKind.Unit && positions.Contains(o.Data, ReferenceEqualityComparer.Instance)).ToList();
        SetPicked(units, units.FirstOrDefault(u => selected != null && ReferenceEquals(u.Data, selected.Data)) ?? units.FirstOrDefault());
        Invalidate();
    }

    // Puts units in rooms (null = no room), one undo step. Returns how many changed.
    public int MoveUnitsToRooms(IReadOnlyList<(MapObject Unit, string? Room)> moves)
    {
        List<(MapObject Unit, string? Room)> changes = moves.Where(m => UnitRooms.Changes(Doc.Root, m.Unit, m.Room)).ToList();
        if (changes.Count == 0) return 0;
        session.Checkpoint();
        int count = changes.Count(m => UnitRooms.Move(Doc.Root, m.Unit, m.Room));
        session.Touch();
        objects = null;
        // The position objects are the same ones: the selection still holds them, only "selected" has to be found again.
        if (selected != null) selected = FindData(selected.Data) ?? selected;
        StructureChanged?.Invoke();
        SelectionChanged?.Invoke();
        Invalidate();
        return count;
    }

    // Puts a message in the status bar.
    public void Notify(string text) => Say(text);

    private void TogglePicked(MapObject unit)
    {
        if (!picked.Remove(unit.Data))
        {
            picked.Add(unit.Data);
            SetPicked(SelectedUnits(), unit);
            return;
        }
        List<MapObject> left = SelectedUnits().ToList();
        bool wasPrimary = selected != null && ReferenceEquals(selected.Data, unit.Data);
        SetPicked(left, wasPrimary ? left.FirstOrDefault() : selected);
    }

    private void StartBand(Point at, bool adds)
    {
        drag = DragMode.Band;
        bandFrom = bandTo = at;
        bandAdds = adds;
    }

    private Rectangle BandBox() => Rectangle.FromLTRB(Math.Min(bandFrom.X, bandTo.X), Math.Min(bandFrom.Y, bandTo.Y),
        Math.Max(bandFrom.X, bandTo.X), Math.Max(bandFrom.Y, bandTo.Y));

    private Point ScreenPoint(MapObject item)
    {
        item.GetPosition(out double u, out double v);
        return new Point((int)ScreenX(u), (int)ScreenY(v));
    }

    private void FinishBand()
    {
        Rectangle box = BandBox();
        if (box.Width < 4 && box.Height < 4) return;
        if (!IsKindVisible(ObjectKind.Unit)) return;
        List<MapObject> inside = Objects().Where(o => o.Kind == ObjectKind.Unit && box.Contains(ScreenPoint(o))).ToList();
        if (inside.Count == 0) return;
        List<MapObject> all = bandAdds ? SelectedUnits().Concat(inside.Where(o => !picked.Contains(o.Data))).ToList() : inside;
        SetPicked(all, all[0]);
    }

    private void DrawBand(Graphics g)
    {
        if (drag != DragMode.Band) return;
        Rectangle box = BandBox();
        using (var fill = new SolidBrush(Color.FromArgb(40, SelectionColor))) g.FillRectangle(fill, box);
        using var pen = new Pen(SelectionColor, 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
        g.DrawRectangle(pen, box);
    }

    // Ctrl+D with several units: a copy of each beside it, and the copies are selected.
    private void DuplicatePicked()
    {
        List<MapObject> units = SelectedUnits().ToList();
        if (units.Count == 0) return;
        session.Checkpoint();
        var copies = new List<JsonObject>();
        foreach (MapObject unit in units)
        {
            if (unit.Container == null || unit.Data.DeepClone() is not JsonObject clone) continue;
            clone["u"] = Json.Round(Json.Num(clone, "u") + MapCoords.Slot);
            unit.Container.Add(clone);
            copies.Add(clone);
        }
        session.Touch();
        objects = null;
        List<MapObject> made = Objects().Where(o => o.Kind == ObjectKind.Unit && copies.Contains(o.Data, ReferenceEqualityComparer.Instance)).ToList();
        SetPicked(made, made.FirstOrDefault());
        StructureChanged?.Invoke();
        Invalidate();
    }
}
