using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// "Rooms" page: the encounters of a dungeon. Each room has an area (where the enemy AI stays), a line that wakes it,
// the enemies that wait in it and, for arenas and ambushes, the waves.
internal sealed class RoomsPage : EditorPage
{
    private readonly CollectionPanel rooms;
    private readonly CollectionPanel groups;
    private readonly CollectionPanel waves;
    private readonly CollectionPanel waveGroups;
    private readonly ThemedTabControl inner;
    private readonly TabPage unitsPage;
    private readonly TabPage wavesPage;

    public RoomsPage(EditorContext context) : base(context)
    {
        groups = new CollectionPanel(Session,
            new UnitGroupSource(
                () => Json.ArrOrNull(CurrentRoom, "enemies"),
                () => CurrentRoom == null ? null : Json.Arr(CurrentRoom, "enemies"),
                Context.DefaultUnitType),
            GroupFields(), "", listHeight: 80, picture: GroupPicture) { SizeKey = "room enemies" };

        waveGroups = new CollectionPanel(Session,
            new UnitGroupSource(
                () => Json.ArrOrNull(CurrentWave, "groups"),
                () => CurrentWave == null ? null : Json.Arr(CurrentWave, "groups"),
                Context.DefaultUnitType),
            GroupFields(), "", listHeight: 70, picture: GroupPicture) { SizeKey = "wave enemies" };

        waves = new CollectionPanel(Session,
            new ObjectArraySource(
                () => Json.ArrOrNull(CurrentRoom, "waves"),
                () => CurrentRoom == null ? new JsonArray() : Json.Arr(CurrentRoom, "waves"),
                "name",
                name => new JsonObject { ["name"] = name, ["delayBeforeSeconds"] = 5, ["groups"] = new JsonArray() },
                orderMatters: true),
            WaveFields(), "wave", listHeight: 60, extra: waveGroups, formHeight: 90) { SizeKey = "waves" };

        unitsPage = new TabPage(L.T("Enemies")) { Padding = new Padding(2) };
        unitsPage.Controls.Add(groups);
        wavesPage = new TabPage(L.T("Waves")) { Padding = new Padding(2) };
        wavesPage.Controls.Add(waves);
        inner = new ThemedTabControl { Dock = DockStyle.Fill, Padding = new Point(10, 3) };
        inner.TabPages.AddRange(new[] { unitsPage, wavesPage });

        rooms = new CollectionPanel(Session,
            new ObjectArraySource(
                () => Json.ArrOrNull(Document.Root, "encounters"),
                () => Json.Arr(Document.Root, "encounters"),
                "room",
                name => new JsonObject
                {
                    ["room"] = name,
                    ["area"] = Context.AreaNames().FirstOrDefault() ?? "",
                    ["wakes"] = "onEnter",
                    ["enemies"] = new JsonArray()
                },
                orderMatters: true),
            RoomFields(), "room", listHeight: 138,
            fieldRenamed: (oldName, newName) => MapRefactor.Rename(Document, NameKind.Room, oldName, newName),
            extra: inner, formHeight: 242) { SizeKey = "rooms" };

        rooms.ItemSelected += _ =>
        {
            ReloadInner();
            if (rooms.Current != null) Canvas.Invalidate();
        };
        waves.ItemSelected += _ => waveGroups.Reload();
        rooms.ListChanged += () => Canvas.Invalidate();
        groups.ListChanged += () => Canvas.Invalidate();
        waveGroups.ListChanged += () => Canvas.Invalidate();
        waves.ListChanged += () => Canvas.Invalidate();

        rooms.UseRows(MapRows.Room);
        waves.UseRows(MapRows.Wave);
        // the rows of rooms and waves count their enemies
        foreach (CollectionPanel panel in new[] { groups, waveGroups })
        {
            panel.ListChanged += () => { rooms.Repaint(); waves.Repaint(); };
            panel.FieldChanged += (_, _) => { rooms.Repaint(); waves.Repaint(); };
        }
        waves.ListChanged += () => rooms.Repaint();
        rooms.EmptyText = L.T("No rooms yet. Add makes one, on an area you drew.");
        groups.EmptyText = L.T("No enemies in this room yet. Add one here, or place them with the Enemy tool.");
        waves.EmptyText = L.T("No waves. A wave sends more enemies into the room after a delay: add one for an arena or an ambush.");
        waveGroups.EmptyText = L.T("No enemies in this wave yet. Add one here.");

        Controls.Add(rooms);
        Reload();
    }

    private JsonObject? CurrentRoom => rooms?.Current?.Data;
    private JsonObject? CurrentWave => waves?.Current?.Data;

    public override void Reload()
    {
        rooms.Reload();
    }

    private void ReloadInner()
    {
        bool has = CurrentRoom != null;
        inner.Enabled = has;
        groups.Reload();
        waves.Reload();
        waveGroups.Reload();
    }

    public override bool ShowObject(MapObject item)
    {
        if (item.Kind != ObjectKind.Unit) return false;
        if (!rooms.SelectText(item.Owner)) return false;
        ReloadInner();
        if (!item.InWave)
        {
            inner.SelectedTab = unitsPage;
            if (item.Group != null) groups.SelectData(item.Group);
            return true;
        }

        inner.SelectedTab = wavesPage;
        foreach (JsonObject wave in Json.Objects(Json.ArrOrNull(CurrentRoom, "waves")))
        {
            if (!ReferenceEquals(wave["groups"], item.GroupContainer)) continue;
            waves.SelectData(wave);
            if (item.Group != null) waveGroups.SelectData(item.Group);
            break;
        }
        return true;
    }

    // Fields of a room.
    // The picture of the unit type of a group of enemies of the list.
    private AssetPicture? GroupPicture(ListItem item) => Context.PictureOfType(Json.Str(item.Data, "type"));

    private IEnumerable<FieldSpec> RoomFields()
    {
        yield return new FieldSpec("room", "Room", FieldKind.Text) { Help = "Name of the room. Gates and conditions refer to it (cleared:<room>)." };
        yield return new FieldSpec("area", "Area", FieldKind.EditableChoice)
        {
            Choices = Context.AreaNames,
            Help = "Area where the enemy AI of this room stays. Required."
        };
        yield return new FieldSpec("line", "Wake-up line", FieldKind.EditableChoice)
        {
            Choices = Context.LineNames,
            Help = "The room wakes up when the player passes this line (v)."
        };
        yield return new FieldSpec("wakes", "Wakes up", FieldKind.Condition)
        {
            Condition = new ConditionSpec(false,
                new ConditionKind("", "By default (the player enters its area)"),
                new ConditionKind("onEnter", "The player enters its area", null, true),
                new ConditionKind("death", "A unit type dies", Context.TypeNames),
                new ConditionKind("script", "A script wakes it (same as entering for now)", null, true),
                new ConditionKind("drill", "The drill wakes it (when it gets inside the room)", null, true)),
            Help = "What makes the room wake up: its enemies start to fight."
        };
        yield return new FieldSpec("boss", "Boss room", FieldKind.Bool) { Paired = true, Help = "The dungeon ends when every boss room is cleared (when the exit has no condition)." };
        yield return new FieldSpec("miniboss", "Mini-boss room", FieldKind.Bool) { Paired = true, Help = "Marks the room as a mini-boss room (the dungeon shows it as an optional fight)." };
        yield return new FieldSpec("closesOnEnter", "Closes its gates when entered", FieldKind.Bool)
        {
            Paired = true,
            Help = "The gates that lead to this room close behind the player and open when the room is cleared."
        };
        yield return new FieldSpec("altarRoom", "Altar room (not used yet)", FieldKind.Bool) { Paired = true, Help = "Reserved for altar rooms of the original dungeons. The server does not use it yet." };
        yield return new FieldSpec("note", "Note", FieldKind.MultiText) { Help = "Free text for you. The server ignores it." };
    }

    // Fields of a group of enemies (the same for a room and for a wave).
    private IEnumerable<FieldSpec> GroupFields()
    {
        yield return new FieldSpec("type", "Unit type", FieldKind.Asset)
        {
            Catalog = Context.TypeCatalog,
            AllowEmpty = false,
            Help = "A type of the \"Unit types\" page. Click to pick it from pictures."
        };
        yield return new FieldSpec("pos", "Positions (u, v, rotation)", FieldKind.Positions)
        {
            Help = "One enemy per line: u, v, rotation. You can also place them with the Enemy tool on the map.",
            DefaultRotation = group => Context.FacingOfType(Json.Str(group, "type"))
        };
        yield return new FieldSpec("wakes", "Appears when", FieldKind.Condition)
        {
            Condition = new ConditionSpec(false,
                new ConditionKind("", "At the start"),
                new ConditionKind("death", "A unit type dies", Context.TypeNames)),
            Help = "When the units of this group are born: at the start, or when a unit type dies."
        };
        yield return new FieldSpec("route", "Route", FieldKind.EditableChoice) { Choices = Context.RouteNames, Help = "Route (Objects tab) the units of this group follow." };
        yield return new FieldSpec("miniboss", "Mini-boss", FieldKind.Bool) { Help = "The units of this group are mini-bosses." };
        yield return new FieldSpec("note", "Note", FieldKind.Text) { Help = "Free text for you. The server ignores it." };
    }

    private static IEnumerable<FieldSpec> WaveFields()
    {
        yield return new FieldSpec("name", "Wave", FieldKind.Text) { Help = "Name of the wave, only to tell it apart in the list." };
        yield return new FieldSpec("delayBeforeSeconds", "Seconds before", FieldKind.OptionalNumber)
        {
            Help = "The first wave comes this long after the player enters. The others come when the one before is dead."
        };
        yield return new FieldSpec("message", "Message", FieldKind.Text) { Help = "Chat message shown when the wave starts." };
    }
}
