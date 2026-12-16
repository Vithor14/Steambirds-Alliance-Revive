using SteambirdsAi;
using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.EnemyAi;

// What the Formation tab's Problems list says about the open formation: things that load fine but will not do what the creator
// likely wants (a leader no map can place, a piece that is never born, an AI or a point that is not there). They are warnings:
// the server reads the file the same way.
internal static class FormationChecks
{
    // Page: where the editor goes when the problem is chosen ("leader", "members", "points"); Index: the row of that list (-1 none).
    public sealed record Finding(string Where, string Text, string Page, int Index);

    public static List<Finding> Check(FormationFile file, AiStore ai)
    {
        var found = new List<Finding>();
        string leaderUnit = file.Leader?.Unit ?? "";
        if (leaderUnit.Length == 0)
            found.Add(new Finding(L.T("Leader"), L.T("The leader has no unit, so no map, biome or dungeon can place this formation."), "leader", -1));
        if (file.LeaderAi.Length > 0 && ai.Find(AiKind.Brain, file.LeaderAi) == null)
            found.Add(new Finding(L.T("Leader"), L.F("The leader's AI \"{0}\" is not in the ai folder.", file.LeaderAi), "leader", -1));

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < file.Members.Count; i++)
        {
            FormationMember member = file.Members[i];
            string where = L.F("Member {0}", member.Id.Length > 0 ? member.Id : (i + 1).ToString());
            if (member.Id.Length > 0 && !ids.Add(member.Id))
                found.Add(new Finding(where, L.F("Another member has the id \"{0}\": links and summon places cannot tell them apart.", member.Id), "members", i));
            if (member.Unit.Length == 0)
                found.Add(new Finding(where, L.T("No unit: this piece is not born."), "members", i));
            string memberAi = member.Ai.Trim();
            if (memberAi.Length > 0 && ai.Find(AiKind.Brain, memberAi) == null)
                found.Add(new Finding(where, L.F("The AI \"{0}\" is not in the ai folder.", memberAi), "members", i));
            FormationPlace place = member.Place ?? new FormationPlace();
            if (!string.Equals(place.Kind, "points", StringComparison.OrdinalIgnoreCase)) continue;
            if (file.Points.Count == 0)
                found.Add(new Finding(where, L.T("It walks the points, but this formation has no points (Points tab)."), "members", i));
            else if (place.Point.Trim().Length > 0 && !file.Points.Any(p => p.Id.Equals(place.Point.Trim(), StringComparison.OrdinalIgnoreCase)))
                found.Add(new Finding(where, L.F("It uses the point \"{0}\", which this formation does not have.", place.Point.Trim()), "members", i));
        }
        foreach ((int link, string name, string hint) in file.UnknownLinkPieces())
            found.Add(new Finding(L.F("Link {0}", (link + 1).ToString()), hint.Length > 0
                ? L.F("It names the piece \"{0}\", which this formation does not have, so it never fires. A member with a count has the pieces {1}.", name, hint)
                : L.F("It names the piece \"{0}\", which this formation does not have, so it never fires.", name), "links", link));
        CheckStates(file, found);
        return found;
    }

    private static void CheckStates(FormationFile file, List<Finding> found)
    {
        List<FormationStateDef> states = file.States ?? new List<FormationStateDef>();
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < states.Count; i++)
            if (states[i].Id.Trim().Length > 0) known.Add(states[i].Id.Trim());
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool ring = file.Members.Any(m => string.Equals(m.Place?.Kind, "ring", StringComparison.OrdinalIgnoreCase));
        var ringRoles = new HashSet<string>(file.Expand().Where(s => s.Kind == "ring").Select(s => s.Role), StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < states.Count; i++)
        {
            FormationStateDef state = states[i];
            string where = L.F("State {0}", state.Id.Length > 0 ? state.Id : (i + 1).ToString());
            if (state.Id.Trim().Length == 0 || !ids.Add(state.Id.Trim()))
                found.Add(new Finding(where, L.T("The state has no id, or another state has the same one."), "states", i));
            string next = (state.Next ?? "").Trim();
            if (next.Length > 0 && !known.Contains(next))
                found.Add(new Finding(where, L.F("Then names the state \"{0}\", which this formation does not have.", next), "states", i));
            if (state.Turn != 0f && !ring)
                found.Add(new Finding(where, L.T("It turns the ring, but no member has place ring."), "states", i));
            foreach (string role in state.Push?.Keys ?? Enumerable.Empty<string>())
                if (role != "*" && !ringRoles.Contains(role))
                    found.Add(new Finding(where, L.F("It moves the role \"{0}\" out, but no ring piece has that role.", role), "states", i));
            if (state.Push is { Count: > 0 } && !ring)
                found.Add(new Finding(where, L.T("It moves the ring, but no member has place ring."), "states", i));
        }
        string start = (file.Start ?? "").Trim();
        if (start.Length > 0 && !known.Contains(start))
            found.Add(new Finding(L.T("Leader"), L.F("It starts in the state \"{0}\", which this formation does not have.", start), "leader", -1));
        for (int i = 0; i < file.Links.Count; i++)
        {
            FormationLink link = file.Links[i];
            string where = L.F("Link {0}", (i + 1).ToString());
            foreach (string named in link.InState ?? new List<string>())
                if (!known.Contains(named.Trim()))
                    found.Add(new Finding(where, L.F("It only counts in the state \"{0}\", which this formation does not have.", named.Trim()), "links", i));
            if (link.Signal != null || link.To != null)
            {
                if ((link.Signal ?? "").Trim().Length == 0)
                    found.Add(new Finding(where, L.T("It tells a signal, but Signal names none."), "links", i));
                if (link.To == null || link.To.Count == 0)
                    found.Add(new Finding(where, L.T("It tells a signal, but Told pieces names no piece."), "links", i));
            }
            if (link.Do == null || link.Do.Kind != "state") continue;
            string target = link.Do.Target.Trim();
            if (target.Length == 0)
                found.Add(new Finding(where, L.T("It changes the state, but Target names none."), "links", i));
            else if (!known.Contains(target))
                found.Add(new Finding(where, L.F("It changes to the state \"{0}\", which this formation does not have.", target), "links", i));
        }
    }
}
