using System.Globalization;
using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// The rows of the lists of the map editor: the name of each thing, and at a glance what matters about it (what opens a gate, how
// many enemies wait in a room, what fires a rule, where a point is).
internal static class MapRows
{
    // ------------------------------------------------------------------ gates and rooms

    public static void Gate(RowPaint row, ListItem item)
    {
        Color tone = ToolIcons.Tone(ToolGroup.Gates);
        row.Bar(tone);
        // a row runs along u (drawn lying), a column along v (standing)
        row.Mark(14, (g, box) =>
        {
            using var brush = new SolidBrush(tone);
            int thick = Math.Max(3, box.Width / 3);
            Rectangle shape = item.Column
                ? new Rectangle(box.X + (box.Width - thick) / 2, box.Y, thick, box.Height)
                : new Rectangle(box.X, box.Y + (box.Height - thick) / 2, box.Width, thick);
            g.FillRectangle(brush, shape);
        });
        string opens = Json.Str(item.Data, "opensWhen");
        if (opens.Length > 0) row.RightText(L.F("opens: {0}", Condition(opens)), row.Muted, 0.45f);
        string name = Json.Str(item.Data, "name");
        row.Text(name.Length > 0 ? name : "(" + L.T("no name") + ")", Ui.BoldFont, row.Ink, 130);
        if (Json.Bool(item.Data, "shielded")) row.Chip(L.T("shielded"), EnemyAi.AiStateStyle.Shield);
        else if (Json.Bool(item.Data, "damageable", true)) row.Chip(L.T("breakable"), tone);
        else row.Chip(L.T("locked"), Theme.P.Muted);
    }

    public static void Room(RowPaint row, ListItem item)
    {
        row.Bar(ToolIcons.Tone(ToolGroup.Content));
        string wakes = Json.Str(item.Data, "wakes");
        if (wakes.Length > 0) row.RightText(L.F("wakes: {0}", Condition(wakes)), row.Muted, 0.4f);
        row.Text(item.Text, Ui.BoldFont, row.Ink, 130);
        row.Chip(Enemies(Count(item.Data, "enemies")), ToolIcons.Tone(ToolGroup.Content));
        int waves = Json.ArrOrNull(item.Data, "waves")?.Count ?? 0;
        if (waves > 0) row.Chip(HowMany(waves, "1 wave", "{0} waves"), ToolIcons.Tone(ToolGroup.Markers));
    }

    public static void Wave(RowPaint row, ListItem item)
    {
        double delay = Json.Num(item.Data, "delayBeforeSeconds");
        row.RightText(L.F("after {0} s", Number(delay)), row.Muted, 0.4f);
        row.Text(item.Text, Ui.BoldFont, row.Ink, 130);
        row.Chip(Enemies(Count(item.Data, "groups")), ToolIcons.Tone(ToolGroup.Content));
    }

    // ------------------------------------------------------------------ unit types

    public static void UnitType(RowPaint row, ListItem item)
    {
        row.Text(item.Key, Ui.BoldFont, row.Ink);
        if (Json.Bool(item.Data, "boss")) row.Chip(L.T("boss"), Theme.P.Warn);
        if (Json.Bool(item.Data, "miniboss")) row.Chip(L.T("mini-boss"), Theme.P.Ember);
        if (Json.Bool(item.Data, "invulnerable")) row.Chip(L.T("invulnerable"), EnemyAi.AiStateStyle.Shield);
        string display = Json.Str(item.Data, "name");
        if (display.Length > 0 && !display.Equals(item.Key, StringComparison.OrdinalIgnoreCase)) row.Text(display, Control.DefaultFont, row.Muted);
    }

    // ------------------------------------------------------------------ markers

    public static void Point(RowPaint row, ListItem item) => Named(row, item, At(item.Data));

    public static void Places(RowPaint row, ListItem item) =>
        Named(row, item, HowMany(Json.ArrOrNull(item.Data, "pos")?.Count ?? 0, "1 place", "{0} places"));

    public static void Route(RowPaint row, ListItem item) =>
        Named(row, item, HowMany(Json.ArrOrNull(item.Data, "pos")?.Count ?? 0, "1 point", "{0} points"));

    // An area or an invisible wall: its size in map units.
    public static void Box(RowPaint row, ListItem item)
    {
        double width = Json.Num(item.Data, "maxU") - Json.Num(item.Data, "minU");
        double height = Json.Num(item.Data, "maxV") - Json.Num(item.Data, "minV");
        Named(row, item, L.F("{0} × {1} u", Number(width), Number(height)));
    }

    public static void Line(RowPaint row, ListItem item) => Named(row, item, "v " + Number(Json.Num(item.Data, "value")));

    public static void Value(RowPaint row, ListItem item) => Named(row, item, "= " + Number(Json.Num(item.Data, "value")));

    public static void Sign(RowPaint row, ListItem item) => Named(row, item, At(item.Data));

    public static void Building(RowPaint row, ListItem item) => Named(row, item, L.F("prefab {0}", Json.Int(item.Data, "prefab")) + " · " + At(item.Data));

    // ------------------------------------------------------------------ script

    public static void Rule(RowPaint row, ListItem item)
    {
        row.Bar(ToolIcons.Tone(ToolGroup.Markers));
        int actions = Json.ArrOrNull(item.Data, "do")?.Count ?? 0;
        row.RightText(HowMany(actions, "1 action", "{0} actions"), row.Muted, 0.25f);
        row.Text(item.Text, Ui.BoldFont, row.Ink, 130);
        row.Text(RuleWhen(item.Data["when"] as JsonObject), Control.DefaultFont, row.Muted);
    }

    public static void Spawn(RowPaint row, ListItem item)
    {
        JsonObject spawn = item.Data;
        row.Bar(ToolIcons.Tone(ToolGroup.Content));
        string place = spawn.ContainsKey("points") ? Json.Str(spawn, "points")
            : spawn["ellipse"] is JsonObject ring ? L.F("ring at {0}", Json.Str(ring, "center"))
            : Json.Str(spawn, "point");
        if (place.Length > 0) row.RightText(place, row.Muted, 0.35f);
        string name = Json.Str(spawn, "name");
        if (name.Length == 0) name = Json.Str(spawn, "group");
        if (name.Length == 0) name = Json.Str(spawn, "id");
        row.Text(name.Length > 0 ? name : "(" + L.T("no name") + ")", Ui.BoldFont, row.Ink, 110);
        row.Text(Json.Str(spawn, "type"), Control.DefaultFont, row.Ink);
        if (Json.Bool(spawn, "asleep")) row.Chip(L.T("asleep"), ToolIcons.Tone(ToolGroup.Markers));
    }

    // ------------------------------------------------------------------ words

    // "cleared:foreman_room+death:boss" as words.
    public static string Condition(string text)
    {
        return string.Join(" + ", text.Split('+', StringSplitOptions.RemoveEmptyEntries).Select(raw =>
        {
            string piece = raw.Trim();
            int colon = piece.IndexOf(':');
            if (colon < 0) return piece == "onEnter" ? L.T("on enter") : piece;
            string prefix = piece.Substring(0, colon).Trim().ToLowerInvariant();
            string argument = piece.Substring(colon + 1).Trim();
            return prefix switch
            {
                "cleared" => L.F("{0} cleared", argument),
                "death" => L.F("{0} dies", argument),
                "quest" => L.F("quest {0}", argument),
                _ => piece
            };
        }));
    }

    // What fires a rule, in a few words: the tests of its condition.
    private static string RuleWhen(JsonObject? when)
    {
        if (when == null || when.Count == 0) return L.T("on the first tick");
        var parts = new List<string>();
        foreach (ScriptTerm term in ScriptTerm.All.Where(t => when.ContainsKey(t.Key)))
        {
            string value = !term.Nested && term.Args.Length > 0 ? ValueAt(when, term.Args[0].Path) : "";
            parts.Add(value.Length > 0 ? L.T(term.Label) + ": " + value : L.T(term.Label));
        }
        return string.Join(" + ", parts);
    }

    private static string ValueAt(JsonObject root, string path)
    {
        JsonNode? node = root;
        foreach (string key in path.Split('.'))
        {
            node = node is JsonObject obj && obj.TryGetPropertyValue(key, out JsonNode? next) ? next : null;
        }
        return node is JsonValue value ? value.ToString() : "";
    }

    private static void Named(RowPaint row, ListItem item, string detail)
    {
        row.RightText(detail, row.Muted, 0.55f);
        row.Text(item.Key.Length > 0 ? item.Key : item.Text, Ui.BoldFont, row.Ink);
    }

    private static string At(JsonObject data) => "u " + Number(Json.Num(data, "u")) + " · v " + Number(Json.Num(data, "v"));

    private static string Enemies(int count) => HowMany(count, "1 enemy", "{0} enemies");

    private static string HowMany(int count, string one, string many) => count == 1 ? L.T(one) : L.F(many, count);

    // The units of the groups under "key": each has its places ("pos").
    private static int Count(JsonObject data, string key) =>
        Json.Objects(Json.ArrOrNull(data, key)).Sum(g => Json.ArrOrNull(g, "pos")?.Count ?? 0);

    private static string Number(double value) => Math.Round(value, 2).ToString("0.##", CultureInfo.CurrentCulture);
}
