using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.EnemyAi;

// The rows of the Formation tab's lists: a colored chip for what each one is (where a member sits, what a link does, how long a
// state lasts) and the rest in plain words. The list items keep their text (screen readers).
internal static class FormationRows
{
    public static Color Place(string kind) => kind switch
    {
        "chain" => Color.FromArgb(76, 150, 232),
        "slot" => Color.FromArgb(52, 168, 126),
        "follow" => AiStateStyle.Look,
        "ring" => AiStateStyle.Shield,
        "points" => Theme.P.Ember,
        _ => Theme.P.Muted
    };

    public static string PlaceName(string kind) => kind switch
    {
        "chain" => L.T("chain"),
        "slot" => L.T("slot"),
        "follow" => L.T("follow"),
        "ring" => L.T("ring"),
        "points" => L.T("points"),
        "free" => L.T("free"),
        _ => kind
    };

    // ------------------------------------------------------------------ members

    public static void Member(Graphics g, Rectangle bounds, FormationMember member, bool selected, Font font)
    {
        var row = new RowPaint(g, bounds, selected, font);
        FormationPlace place = member.Place ?? new FormationPlace();
        string kind = (place.Kind ?? "slot").Trim().ToLowerInvariant();
        row.Bar(Place(kind));
        string ai = member.Ai.Length > 0 ? member.Ai : L.T("default AI");
        row.RightText(ai, row.Muted, 0.34f);
        row.Text(member.Id.Length > 0 ? member.Id : L.T("(no id)"), Ui.BoldFont, row.Ink, 54);
        row.Text(member.Unit.Length > 0 ? member.Unit : L.T("(no unit)"), font, member.Unit.Length > 0 ? row.Ink : Theme.P.Warn, 190);
        row.Chip(PlaceName(kind) + (place.Count > 1 && kind is "chain" or "ring" or "free" or "points" ? " ×" + place.Count : ""), Place(kind));
        if (member.Summoned) row.Chip(L.T("summoned"), Theme.P.Warn);
    }

    // ------------------------------------------------------------------ links

    public static void Link(Graphics g, Rectangle bounds, FormationLink link, bool selected, Font font)
    {
        var row = new RowPaint(g, bounds, selected, font);
        (string name, Color color) = LinkKind(link);
        row.Bar(color);
        if (link.InState is { Count: > 0 }) row.RightChip(L.F("in {0}", string.Join(", ", link.InState)), AiStateStyle.Running);
        row.Chip(name, color, 84);
        row.Text(Sentence(link), font, row.Ink);
    }

    public static (string Name, Color Color) LinkKind(FormationLink link)
    {
        if (link.Signal != null || link.To != null) return (L.T("Signal"), Color.FromArgb(196, 160, 40));
        if (link.Shield is { Count: > 0 }) return (L.T("Shield"), Color.FromArgb(76, 150, 232));
        return (link.Do?.Kind ?? "") switch
        {
            "killAll" => (L.T("Kill all"), Theme.P.Bad),
            "killBehind" => (L.T("Kill behind"), Theme.P.Bad),
            "unshield" => (L.T("Unshield"), Theme.P.Ember),
            "heal" => (L.T("Heal"), Theme.P.Good),
            "state" => (L.T("State"), AiStateStyle.Running),
            _ => (L.T("Link"), Theme.P.Muted)
        };
    }

    // What the link does, in words.
    public static string Sentence(FormationLink link)
    {
        if (link.Signal != null || link.To != null)
            return L.F("tells {0} \"{1}\" {2}", Names(link.To), link.Signal ?? "", While(link));
        if (link.Shield is { Count: > 0 })
        {
            string first = link.Shield[0].Trim();
            bool many = link.Shield.Count > 1 || first.StartsWith("role:", StringComparison.OrdinalIgnoreCase) || first.Equals("any", StringComparison.OrdinalIgnoreCase);
            return many ? L.F("{0} take no damage {1}", Names(link.Shield), While(link)) : L.F("{0} takes no damage {1}", Names(link.Shield), While(link));
        }
        FormationWhen when = link.When ?? new FormationWhen();
        FormationDo what = link.Do ?? new FormationDo();
        string died = Who(when.Died ?? "");
        switch (what.Kind)
        {
            case "killAll":
                return L.F("when {0} dies, every piece dies", died) + Delay(what);
            case "killBehind":
                return L.F("when {0} dies, the pieces behind it die", died) + Delay(what);
            case "unshield":
                return L.F("when {0} drops under {1}% health, the next one loses its shield", Who(when.Role ?? when.Member ?? ""), Percent(when.HealthBelow ?? 33f));
            case "heal":
                return L.F("when {0} dies, {1} heals {2}%", died, Who(what.Target.Length > 0 ? what.Target : "leader"), Percent(what.Amount > 0f ? what.Amount : 25f));
            case "state":
                string cause = !string.IsNullOrWhiteSpace(when.Died) ? L.F("when {0} dies", died)
                    : !string.IsNullOrWhiteSpace(when.LeaderState) ? L.F("when the leader's AI enters \"{0}\"", when.LeaderState!)
                    : L.F("when {0} drops under {1}% health", Who(when.Role ?? when.Member ?? "leader"), Percent(when.HealthBelow ?? 33f));
                return L.F("{0}, the formation goes to \"{1}\"", cause, what.Target);
            default:
                return what.Kind;
        }
    }

    private static string While(FormationLink link)
    {
        if (!string.IsNullOrWhiteSpace(link.WhileRole)) return L.F("while a {0} lives", link.WhileRole!);
        if (link.WhileAnyAlive is { Count: > 0 }) return L.F("while any of {0} lives", Names(link.WhileAnyAlive));
        if (!string.IsNullOrWhiteSpace(link.WhileAlive)) return L.F("while {0} lives", Who(link.WhileAlive!));
        return L.T("for the whole fight");
    }

    private static string Names(List<string>? ids) => ids == null || ids.Count == 0 ? L.T("nobody") : string.Join(", ", ids.Select(Who));

    private static string Who(string id)
    {
        id = (id ?? "").Trim();
        if (id.Equals("leader", StringComparison.OrdinalIgnoreCase)) return L.T("the leader");
        if (id.Equals("any", StringComparison.OrdinalIgnoreCase)) return L.T("any piece");
        if (id.StartsWith("role:", StringComparison.OrdinalIgnoreCase)) return L.F("the {0} pieces", id.Substring(5));
        return id.Length > 0 ? id : "?";
    }

    private static int Percent(float value) => (int)MathF.Round(value <= 1f ? value * 100f : value);

    private static string Delay(FormationDo what) =>
        what.DelayMax > what.Delay ? L.F(" after {0} to {1} s", what.Delay.ToString("0.##"), what.DelayMax.ToString("0.##"))
        : what.Delay > 0f ? L.F(" after {0} s", what.Delay.ToString("0.##")) : "";

    // ------------------------------------------------------------------ states

    public static void State(Graphics g, Rectangle bounds, FormationFile file, FormationStateDef state, bool selected, bool running, bool first, Font font)
    {
        var row = new RowPaint(g, bounds, selected, font);
        if (running) row.Bar(AiStateStyle.Running);
        row.Glyph(running ? AiStateStyle.RunningGlyph : first ? AiStateStyle.FirstGlyph : "", running ? AiStateStyle.Running : Theme.P.Accent);
        row.RightText(Then(file, state), row.Muted, 0.3f);
        row.Text(state.Id, Ui.BoldFont, row.Ink, 130);
        row.Chip(state.Duration > 0f ? state.Duration.ToString("0.##") + " s" : L.T("until a link"), AiStateStyle.Running);
        if (state.Turn != 0f) row.Text(L.F("turns {0}°", state.Turn.ToString("0")), font, row.Muted);
        if (state.Spin != 0f) row.Text(L.F("spins {0}°", state.Spin.ToString("0")), font, row.Muted);
        if (state.Push is { Count: > 0 }) row.Text(L.F("moves out {0}", StateEditor.PushText(state.Push)), font, row.Muted);
        row.Text(StateLinks(file, state), font, row.Muted);
    }

    // What the links limited to this state do while it lasts ("9 shielded · 2 told").
    public static string StateLinks(FormationFile file, FormationStateDef state)
    {
        var shielded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var told = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (FormationLink link in file.Links)
        {
            if (link.InState == null || !link.InState.Contains(state.Id, StringComparer.OrdinalIgnoreCase)) continue;
            if (link.Signal != null || link.To != null) told.UnionWith(link.To ?? new List<string>());
            else if (link.Shield != null) shielded.UnionWith(link.Shield);
        }
        var parts = new List<string>();
        if (shielded.Count > 0) parts.Add(L.F("{0} shielded", shielded.Count));
        if (told.Count > 0) parts.Add(L.F("{0} told", told.Count));
        return string.Join(" · ", parts);
    }

    // The state after this one, as the clock takes it ("" for a state that stays until a link sends the formation away).
    private static string Then(FormationFile file, FormationStateDef state)
    {
        if (state.Duration <= 0f) return "";
        FormationStateDef? named = FormationClock.Find(file, state.Next);
        if (named != null) return "→ " + named.Id;
        List<FormationStateDef> list = file.States?.Where(s => s != null && !string.IsNullOrWhiteSpace(s.Id)).ToList() ?? new List<FormationStateDef>();
        int index = list.IndexOf(state);
        return index < 0 || list.Count == 0 ? "" : "→ " + list[(index + 1) % list.Count].Id;
    }
}
