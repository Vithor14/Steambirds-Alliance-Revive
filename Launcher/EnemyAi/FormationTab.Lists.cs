using System.Text.Json.Nodes;
using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.EnemyAi;

// The members, links and points of the open formation: their rows, the selected one in its editor, and Add, Repeat, Create AI,
// Delete, Rename (F2) and Make polygon.
internal sealed partial class FormationTab
{
    private FormationLink? shownLink;

    private void ShowMember()
    {
        memberEditor.Show(current != null && members.SelectedIndex >= 0 && members.SelectedIndex < current.Members.Count
            ? current.Members[members.SelectedIndex] : null);
    }

    private void ShowPoint()
    {
        pointEditor.Show(current != null && pointList.SelectedIndex >= 0 && pointList.SelectedIndex < current.Points.Count
            ? current.Points[pointList.SelectedIndex] : null);
    }

    private static string MemberText(FormationMember member)
    {
        FormationPlace place = member.Place ?? new FormationPlace();
        return member.Id + "  " + member.Unit + "  " + place.Kind + (place.Count > 1 ? " x" + place.Count : "") +
               (member.Ai.Length > 0 ? "  " + member.Ai : "") + (member.Summoned ? "  [" + L.T("summoned") + "]" : "");
    }

    private static string LinkText(FormationLink link)
    {
        if (link.Signal != null || link.To != null)
            return L.T("Signal") + " " + (link.Signal ?? "") + " -> " + string.Join(", ", link.To ?? new List<string>());
        if (link.Shield != null && link.Shield.Count > 0)
        {
            string whileWhat = link.WhileAlive ?? link.WhileRole ?? "";
            return L.T("Shield") + " " + string.Join(", ", link.Shield) + (whileWhat.Length > 0 ? " / " + whileWhat : "");
        }
        if (link.When != null && link.Do != null)
        {
            string when = !string.IsNullOrWhiteSpace(link.When.LeaderState)
                ? L.F("AI state {0}", link.When.LeaderState!)
                : link.When.Died ?? link.When.Member ?? link.When.Role ?? "";
            string wait = link.Do.DelayMax > link.Do.Delay
                ? "  " + link.Do.Delay.ToString("0.##") + "-" + link.Do.DelayMax.ToString("0.##") + " s"
                : link.Do.Delay > 0f ? "  " + link.Do.Delay.ToString("0.##") + " s" : "";
            return when + " -> " + link.Do.Kind + " " + link.Do.Target + wait;
        }
        return L.T("Link");
    }

    // The states a link is limited to, as they show after its text.
    private static string LinkStates(FormationLink link) =>
        link.InState == null || link.InState.Count == 0 ? "" : "  [" + string.Join(", ", link.InState) + "]";

    private static string StateText(FormationStateDef state)
    {
        string text = state.Id + "   " + (state.Duration > 0f ? state.Duration.ToString("0.##") + " s" : L.T("no time limit"));
        if (state.Turn != 0f) text += "   " + L.F("turns {0}°", state.Turn.ToString("0"));
        if (state.Spin != 0f) text += "   " + L.F("spins {0}°", state.Spin.ToString("0"));
        if (state.Push is { Count: > 0 }) text += "   " + L.F("moves out {0}", StateEditor.PushText(state.Push));
        if (!string.IsNullOrWhiteSpace(state.Next)) text += "   -> " + state.Next;
        return text;
    }

    private static string PointText(FormationPoint point) =>
        point.Id + "   " + point.X.ToString("0.##") + ", " + point.Y.ToString("0.##");

    private void OnPieceEdited(ListBox box, int index, string text)
    {
        if (filling || current == null || index < 0) return;
        ReplaceItem(box, index, text);
        if (box == members) linkEditor.Show(LinkOf(links), MemberIds(), StateIds());
        Touch();
        RefreshCanvas();
    }

    private void OnCanvasChanged()
    {
        if (current == null || filling) return;
        // A point added or dragged with the mouse is the chosen one.
        int keep = simView.SelectedPoint >= 0 ? simView.SelectedPoint : pointList.SelectedIndex;
        filling = true;
        pointList.Items.Clear();
        foreach (FormationPoint point in current.Points) pointList.Items.Add(PointText(point));
        if (keep >= 0 && keep < pointList.Items.Count) pointList.SelectedIndex = keep;
        filling = false;
        if (keep >= 0 && keep < current.Points.Count) pointEditor.Show(current.Points[keep]);
        else ShowPoint();
        UpdateListButtons();
        Touch();
    }

    private void ReplaceItem(ListBox box, int index, string text)
    {
        if (index < 0 || index >= box.Items.Count || Equals(box.Items[index], text)) return;
        bool was = filling;
        filling = true;
        int keep = box.SelectedIndex;
        box.Items[index] = text;
        if (keep >= 0 && keep < box.Items.Count && box.SelectedIndex != keep) box.SelectedIndex = keep;
        filling = was;
    }

    // ------------------------------------------------------------------ members

    private void AddMember()
    {
        if (current == null) return;
        string id = "m" + (current.Members.Count + 1);
        current.Members.Add(new FormationMember
        {
            Id = id,
            Unit = "pod",
            Ai = "world_formation_turret",
            Role = id,
            Place = new FormationPlace { Kind = "slot", Y = -4 }
        });
        Show(current);
        members.SelectedIndex = current.Members.Count - 1;
        Touch();
    }

    // More copies of the selected piece, each after the last (a clock face: twelve numbers around the center).
    private void RepeatMember()
    {
        if (current == null || members.SelectedIndex < 0 || members.SelectedIndex >= current.Members.Count) return;
        FormationMember source = current.Members[members.SelectedIndex];
        bool ring = string.Equals(source.Place?.Kind, "ring", StringComparison.OrdinalIgnoreCase);
        (int Copies, float Step, bool CountUp)? answer = AiPrompt.AskRepeat(FindForm()!, L.T("Repeat this piece"),
            L.T("Makes more copies of the selected piece, each one after the last. A clock face: a ring piece with Count 1, 11 copies, 30 degrees between them."),
            11, ring && (source.Place?.Count ?? 1) <= 1 ? 30f : 0f);
        if (answer == null) return;

        FormationMember last = source;
        for (int i = 0; i < answer.Value.Copies; i++)
        {
            FormationPlace place = last.Place ?? new FormationPlace();
            var copy = new FormationMember
            {
                Id = last.Id, Unit = last.Unit, Ai = last.Ai, Role = last.Role, Summoned = last.Summoned,
                Place = new FormationPlace
                {
                    Kind = place.Kind, X = place.X, Y = place.Y, Radius = place.Radius, Spin = place.Spin, Angle = place.Angle,
                    Count = place.Count, Distance = place.Distance, Motion = place.Motion, Point = place.Point, Pause = place.Pause,
                    Speed = place.Speed, OrbitRadius = place.OrbitRadius, Relative = place.Relative
                }
            };
            if (answer.Value.CountUp)
            {
                string unit = FormationNames.CountedUp(last.Unit);
                if (EditorAssets.Current.Units.ContainsKey(unit)) copy.Unit = unit;
                copy.Id = FormationNames.CountedUp(last.Id);
                if (last.Role.Equals(last.Id, StringComparison.OrdinalIgnoreCase)) copy.Role = copy.Id;
            }
            while (current.Members.Any(m => m.Id.Equals(copy.Id, StringComparison.OrdinalIgnoreCase))) copy.Id = FormationNames.CountedUp(copy.Id);
            if (ring) copy.Place.Angle = FormationNames.TurnAngle(place.Angle, answer.Value.Step);
            current.Members.Add(copy);
            last = copy;
        }
        Show(current);
        members.SelectedIndex = current.Members.Count - 1;
        Touch();
    }

    private void RemoveMember()
    {
        if (current == null || members.SelectedIndex < 0 || members.SelectedIndex >= current.Members.Count) return;
        int at = members.SelectedIndex;
        current.Members.RemoveAt(at);
        Show(current);
        if (members.Items.Count > 0) members.SelectedIndex = Math.Min(at, members.Items.Count - 1);
        Touch();
    }

    // F2 on the members list: a new id for the selected piece (the same as typing it in its Id field).
    private void RenameMember()
    {
        if (current == null || members.SelectedIndex < 0 || members.SelectedIndex >= current.Members.Count) return;
        FormationMember member = current.Members[members.SelectedIndex];
        string? typed = AiPrompt.Ask(FindForm()!, L.T("Rename member"), L.T("New id of the piece:"), member.Id);
        if (string.IsNullOrWhiteSpace(typed) || typed.Trim() == member.Id) return;
        member.Id = typed.Trim();
        memberEditor.Show(member);
        OnPieceEdited(members, members.SelectedIndex, MemberText(member));
    }

    private void CreateMemberAi()
    {
        if (current == null || members.SelectedIndex < 0 || members.SelectedIndex >= current.Members.Count) return;
        FormationMember member = current.Members[members.SelectedIndex];
        string wanted = "formation_" + current.Id + "_" + (member.Id.Length > 0 ? member.Id : member.Unit);
        var root = new JsonObject
        {
            ["name"] = (member.Unit.Length > 0 ? member.Unit : wanted),
            ["author"] = context.Settings.CreatorName,
            ["madeBy"] = AiCredits.Hand,
            ["description"] = L.T("Created from the formation editor. It holds still and shoots; the formation places it."),
            ["initial"] = "main",
            ["units"] = new JsonArray(member.Unit),
            ["states"] = new JsonArray(new JsonObject
            {
                ["id"] = "main",
                ["move"] = new JsonObject { ["mode"] = "builtin", ["builtin"] = "turret" },
                ["fire"] = new JsonObject { ["enabled"] = true }
            })
        };
        try
        {
            // A stub the editor writes by itself, a piece of this formation: no window.
            AiDoc doc = aiStore.Add(AiKind.Brain, wanted, root, true, "world", false);
            member.Ai = doc.Id;
            Show(current);
            members.SelectedIndex = current.Members.FindIndex(m => ReferenceEquals(m, member));
            Touch();
        }
        catch (Exception e)
        {
            Ui.ShowError(FindForm(), e.Message);
        }
    }

    private IEnumerable<string> MemberIds()
    {
        yield return "leader";
        if (current == null) yield break;
        foreach (FormationMember member in current.Members)
            if (member.Id.Length > 0) yield return member.Id;
    }

    // ------------------------------------------------------------------ links

    private sealed class LinkItem
    {
        public LinkItem(FormationLink link) { Link = link; }
        public FormationLink Link { get; }
        public override string ToString() => LinkText(Link) + LinkStates(Link);
    }

    private static FormationLink? LinkOf(ListBox box) => (box.SelectedItem as LinkItem)?.Link;

    // Rebuilds the one list. The editor is reloaded only when the selected link object changes, so typing and
    // changing Kind do not wipe the row or move the caret.
    private void RefreshLinks(FormationLink? keep)
    {
        filling = true;
        links.Items.Clear();
        if (current != null)
            foreach (FormationLink link in current.Links) links.Items.Add(new LinkItem(link));
        int index = IndexOf(links, keep);
        if (index < 0 && keep == null && links.Items.Count > 0) index = 0;
        links.SelectedIndex = index;
        filling = false;
        if (LinkOf(links) != shownLink) ShowLink();
        UpdateListButtons();
    }

    private void ShowLink()
    {
        shownLink = LinkOf(links);
        linkEditor.Show(shownLink, MemberIds(), StateIds());
    }

    private static int IndexOf(ListBox box, FormationLink? link)
    {
        if (link == null) return -1;
        for (int i = 0; i < box.Items.Count; i++)
            if (box.Items[i] is LinkItem item && ReferenceEquals(item.Link, link)) return i;
        return -1;
    }

    private void AddLink()
    {
        if (current == null) return;
        var link = new FormationLink { When = new FormationWhen { Died = "leader" }, Do = new FormationDo { Kind = "killAll" } };
        current.Links.Add(link);
        RefreshLinks(link);
        Touch();
    }

    private void RemoveLink()
    {
        if (current == null || LinkOf(links) is not FormationLink link) return;
        current.Links.Remove(link);
        RefreshLinks(null);
        Touch();
    }

    // ------------------------------------------------------------------ states

    private List<string> StateIds() =>
        current?.States == null ? new List<string>() : current.States.Where(s => s != null && !string.IsNullOrWhiteSpace(s.Id)).Select(s => s.Id).ToList();

    private FormationStateDef? SelectedState() =>
        current?.States != null && stateList.SelectedIndex >= 0 && stateList.SelectedIndex < current.States.Count
            ? current.States[stateList.SelectedIndex] : null;

    private void ShowState()
    {
        stateEditor.Show(SelectedState(), StateIds());
        stateGraph.Bind(current);
        stateGraph.Select(SelectedState()?.Id ?? "");
    }

    private void FillStates()
    {
        stateList.Items.Clear();
        if (current?.States != null)
            foreach (FormationStateDef state in current.States) stateList.Items.Add(StateText(state));
    }

    // Shows the list again with the row "at" selected, after the states were added, removed, moved or renamed.
    private void RefreshStates(int at)
    {
        filling = true;
        FillStates();
        stateList.SelectedIndex = stateList.Items.Count == 0 ? -1 : Math.Clamp(at, 0, stateList.Items.Count - 1);
        filling = false;
        ShowState();
        FillStartState();
        ShowLink();
        UpdateListButtons();
        Touch();
        simView.RestartFormationStates();
    }

    private void AddState()
    {
        if (current == null) return;
        current.States ??= new List<FormationStateDef>();
        int n = current.States.Count + 1;
        while (current.States.Any(s => s.Id.Equals("state" + n, StringComparison.OrdinalIgnoreCase))) n++;
        current.States.Add(new FormationStateDef { Id = "state" + n, Duration = 5f });
        RefreshStates(current.States.Count - 1);
    }

    private void RemoveState()
    {
        if (current?.States == null || SelectedState() is not FormationStateDef state) return;
        int at = stateList.SelectedIndex;
        current.States.Remove(state);
        if (current.States.Count == 0)
        {
            // A formation without states behaves as before there were states.
            current.States = null;
            current.Start = null;
        }
        RefreshStates(at);
    }

    private void MoveState(int by)
    {
        if (current?.States == null || SelectedState() == null) return;
        int from = stateList.SelectedIndex;
        int to = from + by;
        if (to < 0 || to >= current.States.Count) return;
        (current.States[from], current.States[to]) = (current.States[to], current.States[from]);
        RefreshStates(to);
    }

    // F2 on the states list: a new id for the selected state.
    private void RenameState()
    {
        if (current == null || SelectedState() is not FormationStateDef state) return;
        string? typed = AiPrompt.Ask(FindForm()!, L.T("Rename state"), L.T("New id of the state:"), state.Id);
        if (string.IsNullOrWhiteSpace(typed) || typed.Trim() == state.Id) return;
        string next = typed.Trim();
        if (StateIds().Any(s => !s.Equals(state.Id, StringComparison.OrdinalIgnoreCase) && s.Equals(next, StringComparison.OrdinalIgnoreCase)))
        {
            Ui.ShowError(FindForm(), L.F("There is already a state called \"{0}\".", next));
            return;
        }
        string old = state.Id;
        state.Id = next;
        OnStateRenamed(old, next);
    }

    // A state changed its id: everything that named the old one follows.
    private void OnStateRenamed(string old, string next)
    {
        if (current == null) return;
        bool Same(string? value) => old.Equals((value ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        foreach (FormationStateDef state in current.States ?? new List<FormationStateDef>())
            if (Same(state.Next)) state.Next = next;
        if (Same(current.Start)) current.Start = next;
        foreach (FormationLink link in current.Links)
        {
            if (link.InState != null)
                for (int i = 0; i < link.InState.Count; i++)
                    if (Same(link.InState[i])) link.InState[i] = next;
            if (link.Do != null && link.Do.Kind == "state" && Same(link.Do.Target)) link.Do.Target = next;
        }
        RefreshStates(stateList.SelectedIndex);
        RefreshLinks(LinkOf(links));
    }

    // ------------------------------------------------------------------ points

    private void AddPoint()
    {
        if (current == null) return;
        current.Points.Add(new FormationPoint { Id = "p" + (current.Points.Count + 1), X = 0, Y = 6 });
        Show(current);
        pointList.SelectedIndex = current.Points.Count - 1;
        Touch();
    }

    private void RemovePoint()
    {
        if (current == null || pointList.SelectedIndex < 0 || pointList.SelectedIndex >= current.Points.Count) return;
        int at = pointList.SelectedIndex;
        current.Points.RemoveAt(at);
        Show(current);
        if (pointList.Items.Count > 0) pointList.SelectedIndex = Math.Min(at, pointList.Items.Count - 1);
        Touch();
    }

    // F2 on the points list: a new id for the selected point (the same as typing it in its Point id field).
    private void RenamePoint()
    {
        if (current == null || pointList.SelectedIndex < 0 || pointList.SelectedIndex >= current.Points.Count) return;
        FormationPoint point = current.Points[pointList.SelectedIndex];
        string? typed = AiPrompt.Ask(FindForm()!, L.T("Rename point"), L.T("New id of the point:"), point.Id);
        if (string.IsNullOrWhiteSpace(typed) || typed.Trim() == point.Id) return;
        point.Id = typed.Trim();
        pointEditor.Show(point);
        OnPieceEdited(pointList, pointList.SelectedIndex, PointText(point));
    }

    private void MakePolygon()
    {
        if (current == null) return;
        if (current.Points.Count > 0 && !Ui.Confirm(FindForm(), L.T("Replace the points with this polygon?"))) return;
        int count = (int)polygonCount.Value;
        float radius = (float)polygonRadius.Value;
        current.Points.Clear();
        for (int i = 0; i < count; i++)
        {
            float turn = i * 360f / count * MathF.PI / 180f;
            current.Points.Add(new FormationPoint
            {
                Id = "p" + (i + 1),
                X = MathF.Round(MathF.Sin(turn) * radius, 2),
                Y = MathF.Round(MathF.Cos(turn) * radius, 2)
            });
        }
        Show(current);
        Touch();
    }
}
