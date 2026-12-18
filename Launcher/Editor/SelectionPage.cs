using System.Globalization;
using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// "Selection" page: the enemies selected on the map, one by one (not their unit type, which is the Units page). Which unit it
// is, its room, its exact position and heading, when it appears, its own bullet limit and a second unit created on the same
// spot. With several units selected a change goes to all of them; a field where they differ says so until one value is given
// to all. The tab of this page is there only while units are selected.
internal sealed class SelectionPage : EditorPage
{
    private readonly SectionStack stack = new SectionStack();
    private readonly AssetPickerBox typeBox;
    private readonly ThemedButton editType;
    private readonly Control roomRow;
    private readonly ThemedComboBox roomBox;
    private readonly ThemedButton selectAll;
    private readonly Label note;
    private readonly Control positionRow;
    private readonly NumberBox uBox, vBox, rotBox, stepBox;
    private readonly Label wakeText;
    private readonly ThemedTextBox delayBox;
    private readonly Label flyInText;
    private readonly BulletLimitBox bullets;
    private readonly AssetPickerBox alsoBox;
    private readonly Control alsoRow;
    private readonly NumberBox alsoRot;
    private readonly ThemedCheckBox alsoAtStart;

    private List<MapObject> units = new List<MapObject>();
    private bool loading;
    private bool writing;
    private bool severalDelays;
    // The last field written and when: a held spin button is one undo step.
    private string heldKey = "";
    private long heldAt;

    // Opens this unit type in the Units tab (set by the map editor).
    public Action<string>? EditType { get; set; }

    public SelectionPage(EditorContext context) : base(context)
    {
        // ---- which unit
        typeBox = new AssetPickerBox(context.MapTypeCatalogOnly) { AllowEmpty = false, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 6, 0) };
        typeBox.ValueChanged += () => ChangeType(typeBox.Value);
        Tip(typeBox, "Unit type of this unit (the types of this map, Units tab). Choosing another one changes only the selected units.");
        editType = Ui.Quiet(L.T("Edit type"), (_, _) => { if (units.Count > 0) EditType?.Invoke(units[0].Name); });
        editType.Compact = true;
        editType.Glyph = "\uE76C";
        editType.Anchor = AnchorStyles.Right;
        Tip(editType, "Opens this unit type in the Units tab: health, AI, damage, what it leaves when it dies.");

        roomBox = new ThemedComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, DropDownWidth = 260, Margin = new Padding(0, 1, 0, 1) };
        Tip(roomBox, "Room of the selected units. Choose another to move them all there.");
        roomBox.SelectionChangeCommitted += (_, _) => OnRoomPicked();

        selectAll = Ui.Quiet("", (_, _) => SelectEveryOfType());
        selectAll.Compact = true;
        selectAll.Margin = new Padding(0, 2, 0, 0);
        Tip(selectAll, "Selects all the units of this type on the map, so one change reaches all of them.");
        note = Ui.Wrapping("", 400, true);

        stack.Add(Row(0, typeBox, editType));
        roomRow = stack.Add(Row(1, Caption("Room"), roomBox));
        stack.Add(Ui.Flow(selectAll));
        stack.Add(note);

        // ---- position
        stack.Add(new SectionHeader(L.T("Position")));
        uBox = Number(2, -100000, 100000, 0.5m, 86);
        vBox = Number(2, -100000, 100000, 0.5m, 86);
        uBox.ValueChanged += (_, _) => Write("u", unit => unit.Data["u"] = Json.Round((double)uBox.Value), first: true);
        vBox.ValueChanged += (_, _) => Write("v", unit => unit.Data["v"] = Json.Round((double)vBox.Value), first: true);
        Tip(uBox, "Exact position of the unit, in map units (a tile is 12).");
        Tip(vBox, "Exact position of the unit, in map units (a tile is 12).");
        positionRow = stack.Add(Ui.Flow(Caption("u"), uBox, Caption("v"), vBox));

        rotBox = Number(0, -360, 360, 15m, 86);
        rotBox.ValueChanged += (_, _) => Write("rot", unit => unit.Data["rot"] = Json.Round((double)rotBox.Value));
        Tip(rotBox, "Where the unit faces when it appears, in degrees.");
        ThemedButton turnLeft = Arrow("↺", "Turns the selected units 15° to the left (Q on the map).", () => Canvas.RotateSelected(-15));
        ThemedButton turnRight = Arrow("↻", "Turns the selected units 15° to the right (E on the map).", () => Canvas.RotateSelected(15));
        stack.Add(Ui.Flow(Caption("Heading"), rotBox, turnLeft, turnRight));

        stepBox = Number(2, 0.05m, 12, 0.25m, 74);
        stepBox.Value = 0.5m;
        Tip(stepBox, "How far one press moves the selected units, in map units. The arrow keys on the map move them too.");
        stack.Add(Ui.WrapFlow(ArrowPad(), Ui.Flow(Caption("Step"), stepBox)));

        // ---- when it appears
        stack.Add(new SectionHeader(L.T("When it appears")));
        wakeText = Ui.Wrapping("", 400, false);
        stack.Add(wakeText);
        delayBox = new ThemedTextBox { Width = LogicalToDeviceUnits(96), Anchor = AnchorStyles.Left };
        delayBox.Leave += (_, _) => CommitDelay();
        delayBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            CommitDelay();
        };
        Tip(delayBox, "The unit appears this many seconds after that (the player comes in, the drill gets there, the wave arrives). Empty = at once. The room is not clear before it came.");
        stack.Add(Ui.Flow(Caption("Delay after that"), delayBox, Caption("s")));
        flyInText = Ui.Wrapping("", 400, true);
        Tip(flyInText, "How long this unit takes to reach its point after it appears. It covers the 100 units at its flying-in speed, then slows down over the last 30. A unit with no flying-in side is there at once.");
        stack.Add(flyInText);

        // ---- shots
        stack.Add(new SectionHeader(L.T("Bullet limit")));
        bullets = new BulletLimitBox();
        bullets.Chosen += value => Write("maxBulletsPerSecond", unit =>
        {
            if (value == null) unit.Data.Remove("maxBulletsPerSecond");
            else unit.Data["maxBulletsPerSecond"] = Json.Round(value.Value);
        });
        stack.Add(bullets);

        // ---- a second unit on the same spot
        stack.Add(new SectionHeader(L.T("Second unit on the same spot")));
        alsoBox = new AssetPickerBox(context.MapTypeCatalogOnly) { AllowEmpty = false };
        alsoBox.ValueChanged += () => ChangeAlso(alsoBox.Value);
        Tip(alsoBox, "A second unit created on the same spot, such as the stone tower under a turret.");
        stack.Add(alsoBox);
        alsoRot = Number(0, -360, 360, 15m, 86);
        alsoRot.ValueChanged += (_, _) => Write("also.rot", unit => { if (unit.Data["also"] is JsonObject also) also["rot"] = Json.Round((double)alsoRot.Value); });
        Tip(alsoRot, "Where the second unit faces, in degrees.");
        ThemedButton remove = Ui.Quiet(L.T("Remove"), (_, _) => ChangeAlso(""));
        remove.Compact = true;
        remove.Glyph = "\uE74D";
        remove.Margin = new Padding(12, 1, 0, 1);
        alsoRow = stack.Add(Ui.Flow(Caption("Heading"), alsoRot, remove));
        alsoAtStart = new ThemedCheckBox { Text = L.T("Already there when the dungeon starts"), AutoSize = true };
        alsoAtStart.CheckStateChanged += (_, _) =>
        {
            if (alsoAtStart.CheckState == CheckState.Indeterminate) return;
            bool on = alsoAtStart.Checked;
            Write("also.atStart", unit => { if (unit.Data["also"] is JsonObject also) also["atStart"] = on; });
        };
        Tip(alsoAtStart, "On: the second unit is on the map from the start. Off: it appears together with this unit.");
        stack.Add(alsoAtStart);

        Controls.Add(stack);
        Canvas.SelectionChanged += Sync;
        Session.Changed += () => { if (!writing) Sync(); };
        Sync();
    }

    public override void Reload() => Sync();

    public override bool ShowObject(MapObject item)
    {
        if (item.Kind != ObjectKind.Unit) return false;
        Sync();
        return true;
    }

    // ------------------------------------------------------------------ building

    private void Tip(Control control, string english) => Context.Tip.SetToolTip(control, L.T(english));

    private static Label Caption(string english)
    {
        Label label = Ui.Text(L.T(english));
        label.Margin = new Padding(0, 0, 6, 0);
        return label;
    }

    private NumberBox Number(int decimals, decimal minimum, decimal maximum, decimal increment, int width) => new NumberBox
    {
        DecimalPlaces = decimals,
        Minimum = minimum,
        Maximum = maximum,
        Increment = increment,
        Width = LogicalToDeviceUnits(width),
        ThousandsSeparator = false,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 1, 10, 1)
    };

    // One line of two controls: column "grows" takes the space the other leaves.
    private static Control Row(int grows, Control left, Control right)
    {
        var table = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 2, 0, 2) };
        for (int i = 0; i < 2; i++) table.ColumnStyles.Add(i == grows ? new ColumnStyle(SizeType.Percent, 100) : new ColumnStyle(SizeType.AutoSize));
        table.Controls.Add(left, 0, 0);
        table.Controls.Add(right, 1, 0);
        return table;
    }

    private ThemedButton Arrow(string text, string help, Action action)
    {
        var button = new ThemedButton { Text = text, Compact = true, AutoSize = false, Size = new Size(LogicalToDeviceUnits(34), LogicalToDeviceUnits(28)), Margin = new Padding(1) };
        button.Click += (_, _) => action();
        Tip(button, help);
        return button;
    }

    // The four arrows laid out as they point.
    private Control ArrowPad()
    {
        var pad = new TableLayoutPanel { ColumnCount = 3, RowCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 4, 16, 2) };
        const string help = "Moves the selected units one step.";
        pad.Controls.Add(Arrow("▲", help, () => MoveBy(0, 1)), 1, 0);
        pad.Controls.Add(Arrow("◀", help, () => MoveBy(-1, 0)), 0, 1);
        pad.Controls.Add(Arrow("▼", help, () => MoveBy(0, -1)), 1, 1);
        pad.Controls.Add(Arrow("▶", help, () => MoveBy(1, 0)), 2, 1);
        return pad;
    }

    // ------------------------------------------------------------------ showing

    // The selected units, the one picked last first: its values are the ones a field starts from.
    private List<MapObject> Selection()
    {
        List<MapObject> picked = Canvas.SelectedUnits().ToList();
        MapObject? one = Canvas.Selected;
        if (one != null) picked = picked.OrderByDescending(u => ReferenceEquals(u.Data, one.Data)).ToList();
        return picked;
    }

    private bool Differ<T>(Func<MapObject, T> value) => units.Select(value).Distinct().Count() > 1;

    private double Heading(MapObject unit) => Json.Has(unit.Data, "rot") ? Json.Num(unit.Data, "rot") : Context.FacingOfType(unit.Name);

    private static double? Limit(MapObject unit) => Json.Has(unit.Data, "maxBulletsPerSecond") ? Json.Num(unit.Data, "maxBulletsPerSecond") : null;

    private static JsonObject? Also(MapObject unit) => unit.Data["also"] as JsonObject;

    private void Sync()
    {
        units = Selection();
        if (units.Count == 0) return;
        loading = true;
        stack.BeginUpdate();
        try
        {
            MapObject first = units[0];
            bool several = units.Count > 1;
            string mixed = L.T("(several)");

            bool types = Differ(u => u.Name);
            typeBox.EmptyText = L.T("(several types)");
            typeBox.Value = types ? "" : first.Name;
            typeBox.Invalidate();
            editType.Visible = !types;
            int same = types ? 0 : MapObjects.All(Document).Count(o => o.Kind == ObjectKind.Unit && o.Name == first.Name);
            selectAll.Visible = same > units.Count;
            selectAll.Text = L.F("Select all {0} of this type", same);
            FillRooms();
            note.Text = several ? L.F("A change applies to all {0} selected units.", units.Count) : L.T("Only this unit changes.");

            positionRow.Visible = !several;
            uBox.Value = (decimal)Json.Num(first.Data, "u");
            vBox.Value = (decimal)Json.Num(first.Data, "v");
            rotBox.MixedText = Differ(Heading) ? mixed : "";
            rotBox.Value = (decimal)Math.Clamp(Heading(first), -360, 360);

            wakeText.Text = Differ(WakeText) ? L.T("Different for each: they are in different rooms or waves.") : WakeText(first);
            severalDelays = Differ(u => Json.Num(u.Data, "delay"));
            double delay = Json.Num(first.Data, "delay");
            delayBox.PlaceholderText = severalDelays ? mixed : L.T("at once");
            delayBox.Text = severalDelays || delay <= 0 ? "" : delay.ToString("0.##", CultureInfo.InvariantCulture);
            flyInText.Text = FlyInText();

            bool severalLimits = Differ(Limit);
            bullets.Show(InheritedLimit(), severalLimits ? null : Limit(first), severalLimits);

            bool severalAlso = Differ(u => Json.Str(Also(u), "type"));
            alsoBox.EmptyText = severalAlso ? mixed : L.T("+ Add a unit here…");
            alsoBox.Value = severalAlso ? "" : Json.Str(Also(first), "type");
            alsoBox.Invalidate();
            List<MapObject> with = units.Where(u => Json.Str(Also(u), "type").Length > 0).ToList();
            alsoRow.Visible = alsoAtStart.Visible = with.Count > 0;
            if (with.Count > 0)
            {
                alsoRot.MixedText = with.Select(u => Json.Num(Also(u), "rot")).Distinct().Count() > 1 ? mixed : "";
                alsoRot.Value = (decimal)Math.Clamp(Json.Num(Also(with[0]), "rot"), -360, 360);
                bool mixedStart = with.Select(u => Json.Bool(Also(u), "atStart")).Distinct().Count() > 1;
                alsoAtStart.CheckState = mixedStart ? CheckState.Indeterminate : Json.Bool(Also(with[0]), "atStart") ? CheckState.Checked : CheckState.Unchecked;
            }
        }
        finally
        {
            stack.EndUpdate();
            loading = false;
        }
    }

    private void FillRooms()
    {
        var choices = Context.RoomNames().Distinct(StringComparer.OrdinalIgnoreCase).Select(n => new RoomChoice(n, n)).ToList();
        if (UnitRooms.CanBeFree(Document)) choices.Add(new RoomChoice(null, L.T("No room (free)")));
        roomRow.Visible = choices.Count > 0;

        MapObject first = units[0];
        int index = -1;
        if (units.All(u => u.Free == first.Free && u.Owner.Equals(first.Owner, StringComparison.OrdinalIgnoreCase)))
            index = choices.FindIndex(c => c.Room == null ? first.Free : !first.Free && first.Owner.Equals(c.Room, StringComparison.OrdinalIgnoreCase));
        else
        {
            // Selected units in different rooms: an entry that says so, which changes nothing (its room is "").
            choices.Insert(0, new RoomChoice("", L.T("(several rooms)")));
            index = 0;
        }

        bool same = roomBox.Items.Count == choices.Count;
        for (int i = 0; same && i < choices.Count; i++) same = choices[i].Equals(roomBox.Items[i] as RoomChoice);
        if (!same)
        {
            roomBox.BeginUpdate();
            roomBox.Items.Clear();
            foreach (RoomChoice choice in choices) roomBox.Items.Add(choice);
            roomBox.EndUpdate();
        }

        roomBox.SelectedIndex = index;
    }

    // How long a flying-in unit takes to reach its point, from its flying-in speed and its own speed (ArriveDirections.SecondsToPoint).
    private string FlyInText()
    {
        var rows = units.Select(u => (Seconds: FlyInSeconds(u), Speed: FlyInSpeed(u))).ToList();
        if (rows.All(r => r.Seconds == null)) return L.T("It appears at its point (it does not fly in).");
        var flying = rows.Where(r => r.Seconds != null).Select(r => (Math.Round(r.Seconds!.Value, 1), Math.Round(r.Speed, 2))).Distinct().ToList();
        if (rows.Any(r => r.Seconds == null) || flying.Count != 1)
            return L.T("Flying in takes a different time for each selected unit.");
        (double seconds, double speed) = flying[0];
        return L.F("Reaches its point {0} s after it appears (flying in at {1}).",
            seconds.ToString("0.0", CultureInfo.InvariantCulture), speed.ToString("0.##", CultureInfo.InvariantCulture));
    }

    // Null when this unit does not fly in. Otherwise the seconds until it is at its point.
    private double? FlyInSeconds(MapObject unit)
    {
        double? speed = FlyInSpeedOf(unit, out double own);
        if (speed == null) return null;
        return SteambirdsShared.ArriveDirections.SecondsToPoint((float)speed.Value, (float)own);
    }

    private double FlyInSpeed(MapObject unit) => FlyInSpeedOf(unit, out _) ?? 0;

    // The flying-in speed, and the unit's own top speed. Null when the type does not fly in.
    private double? FlyInSpeedOf(MapObject unit, out double own)
    {
        own = 0;
        JsonObject? type = Json.ObjOrNull(Json.ObjOrNull(Root, "types"), unit.Name);
        if (type == null || !SteambirdsShared.ArriveDirections.TryOffset(Json.Str(type, "arrive"), out _, out _)) return null;
        double fast = Json.Num(type, "arriveSpeed");
        if (fast <= 0)
        {
            JsonObject? values = Json.ObjOrNull(Root, "values");
            fast = values != null && Json.Has(values, "flyInSpeed") && Json.Num(values, "flyInSpeed") > 0
                ? Json.Num(values, "flyInSpeed") : SteambirdsShared.ArriveDirections.DefaultSpeed;
        }
        string template = Json.Str(type, "template");
        GameUnit? game = EditorAssets.Current.FindUnit(template.Length > 0 ? template : unit.Name);
        if (game != null) own = game.VelMax;
        double mult = Json.Has(type, "speedMultiplier") ? Json.Num(type, "speedMultiplier") : 0;
        if (mult > 0) own *= mult;
        return fast;
    }

    // What the unit waits for before it appears: its group's own rule, its wave, or what wakes its room.
    private string WakeText(MapObject unit)
    {
        const string death = "death:";
        string group = Json.Str(unit.Group, "wakes");
        if (group.StartsWith(death, StringComparison.OrdinalIgnoreCase)) return L.F("When a {0} dies.", group.Substring(death.Length));
        if (unit.Free) return L.T("When a player gets close (it belongs to no room).");
        if (unit.InWave) return L.F("With its wave, after the room {0} wakes up.", unit.Owner);

        JsonObject? room = Json.Objects(Json.ArrOrNull(Root, "encounters"))
            .FirstOrDefault(r => Json.Str(r, "room").Equals(unit.Owner, StringComparison.OrdinalIgnoreCase));
        string wakes = Json.Str(room, "wakes");
        if (wakes.StartsWith(death, StringComparison.OrdinalIgnoreCase))
            return L.F("The room {0} wakes up when a {1} dies.", unit.Owner, wakes.Substring(death.Length));
        if (wakes.Equals("drill", StringComparison.OrdinalIgnoreCase)) return L.F("The room {0} wakes up when the drill gets there.", unit.Owner);
        return L.F("The room {0} wakes up when a player comes in.", unit.Owner);
    }

    private JsonObject Root => Context.Root;

    // What applies to the selected units with no limit of their own: their type's, else the map's, else the host's.
    private string InheritedLimit()
    {
        List<double> ofType = units.Select(u => Json.Num(Json.ObjOrNull(Json.ObjOrNull(Root, "types"), u.Name), "maxBulletsPerSecond")).Distinct().ToList();
        if (ofType.Count > 1) return L.T("each one's type or map");
        if (ofType[0] != 0) return L.F("{0} (unit type)", BulletLimitBox.Describe(ofType[0]));
        return MapLimit(Root, Document.Room != null);
    }

    // The limit a map gives every unit, or who decides when it gives none.
    public static string MapLimit(JsonObject root, bool room)
    {
        JsonObject? values = Json.ObjOrNull(root, "values");
        if (Json.Has(values, "maxBulletsPerSecond")) return L.F("{0} (map)", BulletLimitBox.Describe(Json.Num(values, "maxBulletsPerSecond")));
        return room ? L.T("the dungeon's setting") : L.T("the host's setting");
    }

    // ------------------------------------------------------------------ changing

    // A change to every selected unit ("first": only to the one shown), as one undo step.
    private void Write(string key, Action<MapObject> change, bool first = false)
    {
        if (loading || units.Count == 0) return;
        long now = Environment.TickCount64;
        bool sameGesture = key == heldKey && now - heldAt < 700 && SettledRefresh.Editing;
        heldKey = key;
        heldAt = now;
        if (!sameGesture) Session.Checkpoint();
        writing = true;
        try
        {
            if (first) change(units[0]);
            else foreach (MapObject unit in units) change(unit);
            Session.Touch();
        }
        finally
        {
            writing = false;
        }
        // Later: the change comes from inside the event of a control that reading the map again fills.
        if (IsHandleCreated) BeginInvoke(new Action(Sync));
        else Sync();
    }

    private void CommitDelay()
    {
        if (loading || units.Count == 0) return;
        string text = delayBox.Text.Trim().Replace(',', '.');
        double seconds = 0;
        if (text.Length == 0)
        {
            if (severalDelays) return;
        }
        else if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds))
        {
            Sync();
            return;
        }
        if (!severalDelays && Math.Abs(Json.Num(units[0].Data, "delay") - Math.Max(0, seconds)) < 1e-9) return;
        Write("delay", unit =>
        {
            if (seconds > 0) unit.Data["delay"] = Json.Round(seconds);
            else unit.Data.Remove("delay");
        });
    }

    private void MoveBy(double du, double dv)
    {
        double step = (double)stepBox.Value;
        Write("move", unit => unit.MoveBy(du * step, dv * step));
    }

    private void OnRoomPicked()
    {
        if (roomBox.SelectedItem is not RoomChoice choice || choice.Room == "") return;
        // Later: the change fills this list again, which must not happen inside its own event.
        BeginInvoke(() =>
        {
            List<(MapObject, string?)> moves = Canvas.SelectedUnits().Select(u => (u, choice.Room)).ToList();
            int moved = Canvas.MoveUnitsToRooms(moves);
            if (moved > 0)
                Canvas.Notify(choice.Room == null
                    ? L.F("{0} enemy(ies) now belong to no room.", moved)
                    : L.F("{0} enemy(ies) moved to the room {1}.", moved, choice.Room));
        });
    }

    // The selected positions go to a group of the new type, with the same settings of the group they leave (wave, wake rule...).
    private void ChangeType(string type)
    {
        if (loading || type.Length == 0 || units.Count == 0) return;
        Session.Checkpoint();
        writing = true;
        try
        {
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
            Session.Touch();
        }
        finally
        {
            writing = false;
        }
        Reselect();
    }

    // The second unit of every selected position. An empty type takes it away.
    private void ChangeAlso(string type)
    {
        if (loading || units.Count == 0) return;
        // A type already used this way somewhere on the map gives its heading and timing to the new ones.
        JsonObject? model = MapObjects.All(Document)
            .Where(o => o.Kind == ObjectKind.Unit)
            .Select(o => o.Data["also"] as JsonObject)
            .FirstOrDefault(a => a != null && type.Length > 0 && Json.Str(a, "type") == type && Json.Has(a, "rot"));
        Write("also.type", unit =>
        {
            if (type.Length == 0)
            {
                unit.Data.Remove("also");
                return;
            }
            if (unit.Data["also"] is not JsonObject also)
                unit.Data["also"] = also = model != null ? (JsonObject)model.DeepClone() : new JsonObject { ["rot"] = 0, ["atStart"] = false };
            also["type"] = type;
        });
    }

    private void Reselect()
    {
        if (!IsHandleCreated) return;
        List<JsonObject> positions = units.Select(u => u.Data).ToList();
        BeginInvoke(new Action(() =>
        {
            Canvas.ReselectUnits(positions);
            Sync();
        }));
    }

    private void SelectEveryOfType()
    {
        if (units.Count == 0) return;
        string type = units[0].Name;
        Canvas.SelectUnits(MapObjects.All(Document).Where(o => o.Kind == ObjectKind.Unit && o.Name == type).ToList());
    }
}
