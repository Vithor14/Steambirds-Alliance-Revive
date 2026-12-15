using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// "Placed unit" page: the enemies selected on the map, one by one (not their unit type, which is the Units page). Which unit it
// is, its exact position, small moves, how long after its room's trigger it appears, its own bullet limit and a second unit
// created on the same spot. With several units selected, a change goes to all of them (the position stays per unit).
//
// The form shows "view", a copy of those values: a change in it is written to every selected position of the map.
internal sealed class PlacedUnitPage : EditorPage
{
    private readonly JsonObject view = new JsonObject();
    private readonly JsonForm form;
    private readonly Label title;
    private readonly Label note;
    private readonly ThemedButton selectAll;
    private List<MapObject> units = new List<MapObject>();
    private NumberBox? step;
    private bool writing;

    public PlacedUnitPage(EditorContext context) : base(context)
    {
        title = Ui.Bold("");
        note = Ui.Wrapping("", 400, true);
        form = new JsonForm(Fields(), Session.Checkpoint, Changed);
        selectAll = Ui.Button(L.T("Select every unit of this type"), (_, _) => SelectEveryOfType());
        Context.Tip.SetToolTip(selectAll, L.T("Selects all the units of this type on the map, so one change in this page reaches all of them."));

        Controls.Add(Stack((title, false), (note, false), (form, true), (Ui.Flow(selectAll), false)));

        Canvas.SelectionChanged += Sync;
        Session.Changed += () => { if (!writing) Sync(); };
        Sync();
    }

    public override void Reload()
    {
        Sync();
        form.RefreshValues();
    }

    public override bool ShowObject(MapObject item)
    {
        if (item.Kind != ObjectKind.Unit) return false;
        Sync();
        return true;
    }

    private IEnumerable<FieldSpec> Fields()
    {
        yield return new FieldSpec("type", "Unit", FieldKind.Asset)
        {
            Catalog = Context.MapTypeCatalogOnly, AllowEmpty = false,
            Help = "Unit type of this one unit (the types of this map, Units tab). Choosing another one changes only the selected units."
        };
        bool Single(JsonObject data) => !Json.Bool(data, "many");
        yield return new FieldSpec("u", "Position u", FieldKind.Number) { EnabledWhen = Single, Help = "Exact position of the unit, in map units (a tile is 12)." };
        yield return new FieldSpec("v", "Position v", FieldKind.Number) { EnabledWhen = Single, Help = "Exact position of the unit, in map units (a tile is 12)." };
        yield return new FieldSpec("rot", "Heading (degrees)", FieldKind.Number)
        {
            Min = -360, Max = 360, Increment = 15, Help = "Where the unit faces when it appears."
        };
        yield return new FieldSpec("", "Move", FieldKind.Custom) { Create = MoveButtons };

        yield return FieldSpec.Header("When it appears");
        yield return new FieldSpec("delay", "Delay after the trigger (s)", FieldKind.OptionalNumber)
        {
            Help = "The unit appears this many seconds after its room wakes up (the player comes in, the drill gets there, the wave arrives). Empty = at once. The room is not clear before it came."
        };

        yield return FieldSpec.Header("Shots");
        yield return new FieldSpec("maxBulletsPerSecond", "Bullets per second", FieldKind.OptionalNumber)
        {
            Help = "The most bullets this unit puts out in a second. Empty = the one of its unit type, else of the map (Script tab, variables). -1 = no limit."
        };

        yield return FieldSpec.Header("Create another unit on this spawn point");
        yield return new FieldSpec("also.type", "Unit", FieldKind.Asset)
        {
            Catalog = Context.MapTypeCatalogOnly, AllowEmpty = true,
            Help = "A second unit created on the same spot, such as the stone tower under a turret. Empty = none."
        };
        bool HasAlso(JsonObject data) => Json.Str(Json.ObjOrNull(data, "also"), "type").Length > 0;
        yield return new FieldSpec("also.rot", "Heading (degrees)", FieldKind.Number) { Min = -360, Max = 360, Increment = 15, EnabledWhen = HasAlso };
        yield return new FieldSpec("also.atStart", "Already there when the dungeon starts", FieldKind.Bool)
        {
            EnabledWhen = HasAlso,
            Help = "On: the second unit is on the map from the start. Off: it appears together with this unit."
        };
    }

    private Control MoveButtons()
    {
        step = new NumberBox { DecimalPlaces = 2, Minimum = 0.05m, Maximum = 12m, Increment = 0.25m, Value = 0.5m, Width = 70, ThousandsSeparator = false };
        Context.Tip.SetToolTip(step, L.T("How far one press moves the selected units, in map units. The arrow keys on the map move them too."));
        ThemedButton Arrow(string text, double du, double dv)
        {
            var button = new ThemedButton { Text = text, Compact = true, Margin = new Padding(0, 0, 4, 0) };
            button.Click += (_, _) => MoveBy(du * (double)step.Value, dv * (double)step.Value);
            return button;
        }
        return Ui.Flow(Arrow("◀", -1, 0), Arrow("▲", 0, 1), Arrow("▼", 0, -1), Arrow("▶", 1, 0), step);
    }

    // The units of the selection: every selected one, or the one object picked.
    private List<MapObject> Selection()
    {
        List<MapObject> picked = Canvas.SelectedUnits().ToList();
        MapObject? one = Canvas.Selected;
        if (one is { Kind: ObjectKind.Unit } && !picked.Any(u => ReferenceEquals(u.Data, one.Data))) picked = new List<MapObject> { one };
        // the primary first: its values are the ones shown
        if (one != null) picked = picked.OrderByDescending(u => ReferenceEquals(u.Data, one.Data)).ToList();
        return picked;
    }

    private void Sync()
    {
        units = Selection();
        view.Clear();
        selectAll.Enabled = units.Count > 0;
        if (units.Count == 0)
        {
            title.Text = L.T("No unit selected");
            note.Text = L.T("Click an enemy on the map to edit that one unit. Shift or Ctrl + click selects more.");
            form.Bind(null);
            return;
        }

        MapObject first = units[0];
        JsonObject data = first.Data;
        view["many"] = units.Count > 1;
        view["type"] = first.Name;
        view["u"] = Json.Num(data, "u");
        view["v"] = Json.Num(data, "v");
        view["rot"] = Json.Has(data, "rot") ? Json.Num(data, "rot") : Context.FacingOfType(first.Name);
        foreach (string key in new[] { "delay", "maxBulletsPerSecond", "also" })
            if (data[key] is JsonNode value) view[key] = value.DeepClone();

        string room = first.Free ? L.T("no room") : first.Owner + (first.InWave ? "  (" + L.T("wave") + ")" : "");
        title.Text = units.Count > 1 ? L.F("{0} units selected", units.Count) : first.Name + "  —  " + room;
        note.Text = units.Count > 1
            ? L.T("A change applies to all of them. The boxes show the values of one; the position is edited with the arrows or one unit at a time.")
            : L.T("Only this unit changes. Its unit type (health, AI, damage) is in the Units tab.");
        if (!ReferenceEquals(form.Data, view)) form.Bind(view);
        else form.RefreshValues();
    }

    // A field of the form changed "view": the same change on the map.
    private void Changed(FieldSpec spec)
    {
        if (units.Count == 0) return;
        writing = true;
        try
        {
            switch (spec.Key)
            {
                case "type":
                    ChangeType(Json.Str(view, "type"));
                    break;
                case "u":
                case "v":
                    units[0].Data[spec.Key] = Json.Round(Json.Num(view, spec.Key));
                    break;
                case "rot":
                case "delay":
                case "maxBulletsPerSecond":
                    foreach (MapObject unit in units) CopyValue(view, unit.Data, spec.Key);
                    break;
                case "also.type":
                    ChangeAlso(Json.Str(Json.ObjOrNull(view, "also"), "type"));
                    break;
                case "also.rot":
                case "also.atStart":
                    string name = spec.Key.Substring("also.".Length);
                    foreach (MapObject unit in units)
                        if (unit.Data["also"] is JsonObject also && Json.ObjOrNull(view, "also") is JsonObject shown) CopyValue(shown, also, name);
                    break;
            }
            Session.Touch();
        }
        finally
        {
            writing = false;
        }
        // The form is in the middle of its own change: read the map again after it.
        if (spec.Key is "type" or "also.type" && IsHandleCreated) BeginInvoke(new Action(Reselect));
    }

    private static void CopyValue(JsonObject from, JsonObject to, string key)
    {
        if (from[key] is JsonNode value) to[key] = value.DeepClone();
        else to.Remove(key);
    }

    private void Reselect()
    {
        Canvas.ReselectUnits(units.Select(u => u.Data).ToList());
        Sync();
    }

    // The selected positions go to a group of the new type, with the same settings of the group they leave (wave, wake rule...).
    private void ChangeType(string type)
    {
        if (type.Length == 0) return;
        foreach (MapObject unit in units)
        {
            if (unit.Group == null || unit.GroupContainer == null || unit.Container == null || Json.Str(unit.Group, "type") == type) continue;
            var wanted = (JsonObject)unit.Group.DeepClone();
            wanted["type"] = type;
            wanted.Remove("pos");
            string signature = wanted.ToJsonString();
            JsonObject? target = Json.Objects(unit.GroupContainer).FirstOrDefault(group =>
            {
                var other = (JsonObject)group.DeepClone();
                other.Remove("pos");
                return other.ToJsonString() == signature;
            });
            if (target == null)
            {
                wanted["pos"] = new JsonArray();
                unit.GroupContainer.Insert(unit.GroupContainer.IndexOf(unit.Group) + 1, wanted);
                target = wanted;
            }
            unit.Container.Remove(unit.Data);
            Json.Arr(target, "pos").Add(unit.Data);
            if (unit.Container.Count == 0) unit.GroupContainer.Remove(unit.Group);
        }
    }

    private void ChangeAlso(string type)
    {
        // A type already used this way somewhere on the map gives its heading and timing to the new ones.
        JsonObject? model = MapObjects.All(Document)
            .Where(o => o.Kind == ObjectKind.Unit)
            .Select(o => o.Data["also"] as JsonObject)
            .FirstOrDefault(a => a != null && type.Length > 0 && Json.Str(a, "type") == type && Json.Has(a, "rot"));
        foreach (MapObject unit in units)
        {
            if (type.Length == 0)
            {
                unit.Data.Remove("also");
                continue;
            }
            if (unit.Data["also"] is not JsonObject also)
            {
                unit.Data["also"] = also = model != null ? (JsonObject)model.DeepClone() : new JsonObject { ["rot"] = 0, ["atStart"] = false };
            }
            also["type"] = type;
        }
    }

    private void MoveBy(double du, double dv)
    {
        if (units.Count == 0) return;
        Session.Checkpoint();
        writing = true;
        try
        {
            foreach (MapObject unit in units) unit.MoveBy(du, dv);
            Session.Touch();
        }
        finally
        {
            writing = false;
        }
        Sync();
    }

    private void SelectEveryOfType()
    {
        if (units.Count == 0) return;
        string type = units[0].Name;
        Canvas.SelectUnits(MapObjects.All(Document).Where(o => o.Kind == ObjectKind.Unit && o.Name == type).ToList());
    }
}
