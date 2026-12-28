using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.EnemyAi;

// The formation mode of the simulator, used by the Formation tab: the unit in the test is the leader of the formation being edited
// and is born with its pieces, which run their own AIs. On top of what the Enemy AI simulator does: the leader can be flown by
// the view (in a circle, to a click) instead of by its AI, the view follows it, the points are drawn and edited with the mouse, a
// click on a piece selects its member, summoned pieces that are not born yet are drawn faded and the signals of the links show.
internal sealed partial class AiSimView
{
    private const float FormationZoom = 12f;

    // The formation being edited (the object itself: the arena reads it as it changes).
    private FormationFile? formation;
    private ComboBox leaderMotionBox = null!;
    private bool editPoints;
    private bool followLeader = true;
    private float circleX, circleY, circleAngle;
    private float goalLeaderX, goalLeaderY;
    private (string Id, double Time) reportedState = ("", -1);

    // The member whose pieces are ringed ("leader" = the leader), and the point drawn bigger.
    public string SelectedMember { get; set; } = "";
    public int SelectedPoint { get; set; } = -1;

    // Points were added, moved or removed with the mouse.
    public event Action? PointsChanged;
    // A piece was clicked: "leader" or the id of the piece ("m#3").
    public event Action<string>? PieceClicked;
    // The formation state the test is in ("" = the formation has none) and the seconds spent in it.
    public event Action<string, double>? FormationStateChanged;

    private void AddFormationTools()
    {
        toolbar.AddLayer(L.T("Follow"), L.T("The view follows the leader, so the formation stays in the middle."), true, SetFollow);
        toolbar.AddEditToggle(L.T("Edit points"), L.T("Click the grid to add a point. Drag a point to move it. Right click a point to remove it."),
            false, on =>
            {
                editPoints = on;
                canvas.Invalidate();
            });
    }

    private void AddFormationPanel()
    {
        leaderMotionBox = Combo(new[] { L.T("As its AI flies it"), L.T("In a circle"), L.T("Stands still"), L.T("Where I Ctrl+click") },
            Math.Clamp(LayoutMemory.Get("formation.sim.leader", 0), 0, 3), 180);
        leaderMotionBox.SelectedIndexChanged += (_, _) =>
        {
            LayoutMemory.Set("formation.sim.leader", leaderMotionBox.SelectedIndex);
            ApplyLeaderMotion();
        };
        context.ToolTip.SetToolTip(leaderMotionBox, L.T("How the leader moves in the test. Its AI is what the game runs; the others move it for you, to see how the pieces follow."));
        context.ToolTip.SetToolTip(drain, L.T("The leader and the pieces lose this percent of their health every second, to try shields and links."));
        context.ToolTip.SetToolTip(respawn, L.T("A dead piece comes back after a moment, so the same link can fire again."));
        toolbar.AddPanel(() => L.T("Leader and pieces"), L.T("How the leader moves, the health the leader and the pieces lose, what a right click takes and whether they come back."),
            SimToolbar.Fields(SimToolbar.Pair(L.T("Leader moves"), leaderMotionBox), SimToolbar.Pair(L.T("Health lost %/s"), drain),
                SimToolbar.Pair(L.T("Right click takes %"), clickDamage), respawn));
    }

    // ------------------------------------------------------------------ what is shown

    // The formation to show, its leader unit and the AI the leader runs: a formation just opened, or another leader. The test
    // starts again. leader null = there is no leader unit yet.
    public void ShowFormation(FormationFile? file, AiUnitChoice? leader, AiBrain? leaderBrain, FormationLibrary? known)
    {
        formation = file;
        SelectedMember = "";
        SelectedPoint = -1;
        sim.Formation = leader == null || leaderBrain == null ? null : file;
        sim.KnownFormations = known;
        brain = leader == null ? null : leaderBrain;
        title = file?.Id ?? "";
        SetUnit(leader);
        sim.SetBrain(brain);
        ApplyLeaderMotion();
        log.Clear();
        canvas.FitTo(Extent(file));
        UpdateTimer();
        UpdateStatus();
        canvas.Invalidate();
    }

    // The formation was edited: the pieces follow at once and the test goes on. Dragging a point of the arena edits it at
    // every move of the mouse.
    public void RefreshFormation()
    {
        sim.SyncFormation();
        canvas.Redraw();
    }

    // The states (or the start state) changed: they run again from the start.
    public void RestartFormationStates()
    {
        sim.RestartFormationStates();
        sim.SyncFormation();
        canvas.Invalidate();
    }

    // How far from the leader the pieces and points of the formation reach (map units): the first zoom fits it.
    private static float Extent(FormationFile? file)
    {
        float extent = 3f;
        if (file == null) return extent;
        float Reach(float x, float y) => MathF.Sqrt(x * x + y * y);
        float points = file.Points.Count == 0 ? 0f : file.Points.Max(p => Reach(p.X, p.Y));
        foreach (FormationSlot slot in file.Expand())
        {
            extent = Math.Max(extent, slot.Kind switch
            {
                "chain" => slot.ChainDistance > 0f ? slot.ChainDistance : (slot.ChainIndex + 1) * file.Spacing,
                "ring" => slot.Radius,
                "points" => points + slot.OrbitRadius,
                _ => Reach(slot.X, slot.Y)
            });
        }
        return Math.Max(extent, points);
    }

    // ------------------------------------------------------------------ the leader

    // 0 = its AI, 1 = in a circle, 2 = stands still, 3 = where the user Ctrl+clicks.
    private int LeaderMotion => leaderMotionBox.SelectedIndex;

    private void ApplyLeaderMotion()
    {
        AiSimUnit leader = sim.Main;
        leader.Control = LeaderMotion switch { 0 => AiSimControl.Ai, 2 => AiSimControl.Still, _ => AiSimControl.Driven };
        circleAngle = 0f;
        circleX = leader.X;
        circleY = leader.Y - 7f;
        goalLeaderX = leader.X;
        goalLeaderY = leader.Y;
    }

    // Before each step: the health the pieces lose, and the leader when the view flies it.
    private void DriveLeader(float dt)
    {
        float lost = (float)drain.Value / 100f;
        foreach (AiSimUnit u in sim.Units)
            if (u.Role == AiSimUnit.RolePart) u.HealthDrainPerSecond = lost;

        AiSimUnit leader = sim.Main;
        if (leader.Dead || leader.Control != AiSimControl.Driven) return;
        if (LeaderMotion == 1)
        {
            circleAngle += 28f * dt;
            float a = circleAngle * AiMath.Rad;
            leader.X = circleX + MathF.Sin(a) * 10f;
            leader.Y = circleY + MathF.Cos(a) * 7f;
            leader.Rot = AiMath.NormalizeAngle(circleAngle + 90f);
            leader.Vel = 4f;
            return;
        }
        float dx = goalLeaderX - leader.X;
        float dy = goalLeaderY - leader.Y;
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        if (distance < 0.2f)
        {
            leader.Vel = 0f;
            return;
        }
        const float pace = 6f;
        float step = Math.Min(distance, pace * dt);
        leader.X += dx / distance * step;
        leader.Y += dy / distance * step;
        leader.Rot = AiMath.Heading(0f, 0f, dx, dy);
        leader.Vel = pace;
    }

    private void SetFollow(bool on)
    {
        followLeader = on;
        canvas.Follow(on);
    }

    private void ReportFormationState()
    {
        string id = brain == null ? "" : sim.FormationStateId;
        double time = Math.Round(sim.FormationStateTime, 1);
        if (reportedState == (id, time)) return;
        reportedState = (id, time);
        FormationStateChanged?.Invoke(id, time);
    }

    // ------------------------------------------------------------------ canvas

    private sealed partial class SimCanvas
    {
        private int draggedPoint = -1;
        private bool aimingFormationLeader;
        private float fitExtent;
        // The names drawn after all the units (the leader and the chosen pieces first), so they do not pile up.
        private readonly List<(string Text, PointF At, Color Color, bool Bold, int Priority)> names = new List<(string, PointF, Color, bool, int)>();

        // The first zoom shows the whole formation, also when the canvas gets its real size later.
        public void FitTo(float extent)
        {
            fitExtent = extent;
            FitZoom();
            ResetCamera();
        }

        private void FitZoom()
        {
            float side = Math.Min(Width, Height);
            // Small formations (a squad at the leader's side) come closer than the unit view, up to 32 pixels a unit.
            float zoomThatFits = side < 200 ? FormationZoom : Math.Clamp(0.4f * side / (fitExtent + 3f), 8f, 32f);
            bool atDefault = zoom == defaultZoom;
            defaultZoom = zoomThatFits;
            if (atDefault) zoom = defaultZoom;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (fitExtent > 0f) FitZoom();
        }

        private void AddName(string text, PointF bottomCenter, Color color, bool bold, int priority) =>
            names.Add((text, bottomCenter, color, bold, priority));

        private void DrawNames(Graphics g)
        {
            var taken = new List<Rectangle>();
            using var small = new Font(Font.FontFamily, 7.5f);
            using var strong = new Font(Font.FontFamily, 7.5f, FontStyle.Bold);
            foreach (var name in names.OrderBy(n => n.Priority))
            {
                Font font = name.Bold ? strong : small;
                Size size = TextMeasure.Measure(name.Text, font);
                var box = new Rectangle((int)(name.At.X - size.Width / 2f), (int)(name.At.Y - size.Height), size.Width, size.Height);
                // One that would cover another is left out (a chosen piece shows its name anyway).
                if (name.Priority > 1 && taken.Any(t => Rectangle.Inflate(t, -3, -3).IntersectsWith(box))) continue;
                taken.Add(box);
                TextRenderer.DrawText(g, name.Text, font, box.Location, name.Color);
            }
            names.Clear();
        }

        private bool Chosen(AiSimUnit u) =>
            view.SelectedMember.Length > 0 && (u.IsMain
                ? view.SelectedMember.Equals("leader", StringComparison.OrdinalIgnoreCase)
                : u.Slot != null && u.Slot.MemberId.Equals(view.SelectedMember, StringComparison.OrdinalIgnoreCase));

        // Following again centers on the leader; letting go keeps what is on the screen where it is.
        public void Follow(bool on)
        {
            if (on)
            {
                panX = 0f;
                panY = 0f;
            }
            else
            {
                panX -= camX * zoom;
                panY += camY * zoom;
                camX = 0f;
                camY = 0f;
            }
            Invalidate();
        }

        private void FollowLeader()
        {
            if (!view.followLeader || view.brain == null) return;
            camX = view.sim.X;
            camY = view.sim.Y;
        }

        // Ctrl+click flies the leader, Edit points draws them, a click on a piece selects it. False = the usual click.
        private bool FormationMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || view.formation == null || view.brain == null) return false;
            if ((ModifierKeys & Keys.Control) != 0)
            {
                aimingFormationLeader = true;
                AimLeader(e.Location);
                return true;
            }
            if (view.editPoints)
            {
                draggedPoint = PointAt(e.Location);
                if (draggedPoint < 0) draggedPoint = AddPointAt(e.Location);
                view.SelectedPoint = draggedPoint;
                view.PointsChanged?.Invoke();
                return true;
            }
            AiSimUnit? hit = UnitAt(e.Location);
            if (hit == null || (hit.Role != AiSimUnit.RolePart && !hit.IsMain)) return false;
            view.PieceClicked?.Invoke(hit.IsMain ? "leader" : hit.SlotId);
            return true;
        }

        private void FormationMouseMove(MouseEventArgs e)
        {
            if (aimingFormationLeader)
            {
                AimLeader(e.Location);
                return;
            }
            if (draggedPoint < 0 || view.formation == null || draggedPoint >= view.formation.Points.Count) return;
            (float x, float y) = ToLeader(e.Location);
            view.formation.Points[draggedPoint].X = x;
            view.formation.Points[draggedPoint].Y = y;
            view.PointsChanged?.Invoke();
        }

        private void AimLeader(Point at)
        {
            if (view.LeaderMotion != 3) view.leaderMotionBox.SelectedIndex = 3;
            PointF world = ToWorld(at.X, at.Y);
            view.goalLeaderX = world.X;
            view.goalLeaderY = world.Y;
        }

        // The unit under the mouse (the nearest one), or null.
        private AiSimUnit? UnitAt(Point at)
        {
            PointF world = ToWorld(at.X, at.Y);
            AiSimUnit? best = null;
            float bestDistance = float.MaxValue;
            foreach (AiSimUnit u in view.sim.Units)
            {
                if (u.Dead) continue;
                float reach = Math.Max(1.2f, u.Unit.Radius) + 4f / zoom;
                float d = AiMath.Distance(u.X, u.Y, world.X, world.Y);
                if (d <= reach && d < bestDistance)
                {
                    best = u;
                    bestDistance = d;
                }
            }
            return best;
        }

        // ---- points

        // The heading the points are drawn and edited with: the leader's, as a summon measures a point from its summoner. Pieces
        // that walk the points keep them fixed to the map in the game (FormationMotion.Place), and so does the preview.
        private float PointTurn() =>
            view.formation != null && view.formation.Expand().Any(slot => slot.Kind == "points") ? 0f : view.sim.Rot;

        private PointF PointOnScreen(FormationPoint point, float turn)
        {
            FormationMotion.Pose at = FormationMotion.Slot(view.sim.X, view.sim.Y, turn, 0f, point.X, point.Y);
            return ToScreen(at.X, at.Y);
        }

        // A place of the screen in leader space (x to the right, y in front), to two decimals.
        private (float X, float Y) ToLeader(Point at)
        {
            PointF world = ToWorld(at.X, at.Y);
            FormationMotion.ToLocal(view.sim.X, view.sim.Y, PointTurn(), world.X, world.Y, out float x, out float y);
            return (MathF.Round(x, 2), MathF.Round(y, 2));
        }

        private int PointAt(Point at)
        {
            if (view.formation == null) return -1;
            float turn = PointTurn();
            int best = -1;
            float bestDistance = 12f;
            for (int i = 0; i < view.formation.Points.Count; i++)
            {
                PointF p = PointOnScreen(view.formation.Points[i], turn);
                float d = MathF.Sqrt((p.X - at.X) * (p.X - at.X) + (p.Y - at.Y) * (p.Y - at.Y));
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            return best;
        }

        private int AddPointAt(Point at)
        {
            List<FormationPoint> points = view.formation!.Points;
            (float x, float y) = ToLeader(at);
            int n = points.Count + 1;
            while (points.Any(p => p.Id == "p" + n)) n++;
            points.Add(new FormationPoint { Id = "p" + n, X = x, Y = y });
            return points.Count - 1;
        }

        // A right click with Edit points on removes the point under the mouse (true = there was one).
        private bool RemovePointAt(Point at)
        {
            if (!view.editPoints || view.formation == null) return false;
            int hit = PointAt(at);
            if (hit < 0) return false;
            view.formation.Points.RemoveAt(hit);
            view.SelectedPoint = -1;
            view.PointsChanged?.Invoke();
            return true;
        }

        // ---- drawing

        private void DrawPoints(Graphics g, Theme.Palette p)
        {
            if (view.formation == null || view.formation.Points.Count == 0) return;
            float turn = PointTurn();
            PointF[] spots = view.formation.Points.Select(point => PointOnScreen(point, turn)).ToArray();
            int alpha = view.editPoints ? 210 : 130;
            if (spots.Length >= 2)
            {
                using var pen = new Pen(Color.FromArgb(alpha, p.Accent), 1.5f) { DashStyle = DashStyle.Dash };
                g.DrawPolygon(pen, spots);
            }
            using var brush = new SolidBrush(Color.FromArgb(Math.Min(255, alpha + 45), p.Accent));
            using var ring = new Pen(p.Accent, 2f);
            for (int i = 0; i < spots.Length; i++)
            {
                bool selected = i == view.SelectedPoint;
                float half = selected || view.editPoints ? 5f : 4f;
                g.FillRectangle(brush, spots[i].X - half, spots[i].Y - half, half * 2, half * 2);
                if (selected) g.DrawEllipse(ring, spots[i].X - 10, spots[i].Y - 10, 20, 20);
                TextRenderer.DrawText(g, view.formation.Points[i].Id, Font, new Point((int)spots[i].X + 7, (int)spots[i].Y - 8), selected ? p.Text : p.Muted);
            }
        }

        // The summoned pieces the leader's AI has not summoned yet, faded at their places, so their spots and links can be seen.
        private void DrawUnbornPieces(Graphics g, Theme.Palette p)
        {
            if (view.formation == null) return;
            var born = new HashSet<string>(view.sim.Units.Where(u => u.Role == AiSimUnit.RolePart).Select(u => u.SlotId), StringComparer.OrdinalIgnoreCase);
            using var small = new Font(Font.FontFamily, 7.5f);
            foreach (FormationSlot slot in view.formation.Expand())
            {
                if (!slot.Summoned || born.Contains(slot.Id)) continue;
                if (!view.sim.TryPlace(slot, out float x, out float y, out float rot)) continue;
                // One whose place is on the leader itself (born there, pushed out later by a state) would only pile up on it.
                if (AiMath.Distance(x, y, view.sim.X, view.sim.Y) < 0.5f) continue;
                PointF at = ToScreen(x, y);
                AssetPicture? picture = EditorAssets.Current.PictureOfUnit(slot.Unit);
                float half = picture == null ? 9f : Math.Max(8f, (float)(picture.Half * zoom));
                if (picture != null)
                {
                    GraphicsState state = g.Save();
                    g.TranslateTransform(at.X, at.Y);
                    g.RotateTransform(rot);
                    using var attributes = new ImageAttributes();
                    attributes.SetColorMatrix(new ColorMatrix { Matrix33 = 0.35f });
                    g.DrawImage(picture.Image, new[] { new PointF(-half, -half), new PointF(half, -half), new PointF(-half, half) },
                        new RectangleF(0, 0, picture.Image.Width, picture.Image.Height), GraphicsUnit.Pixel, attributes);
                    g.Restore(state);
                }
                else
                {
                    using var dashed = new Pen(Color.FromArgb(150, p.Muted), 1.5f) { DashStyle = DashStyle.Dash };
                    g.DrawEllipse(dashed, at.X - half, at.Y - half, half * 2, half * 2);
                }
                if (slot.MemberId.Equals(view.SelectedMember, StringComparison.OrdinalIgnoreCase)) SelectionRing(g, p, at, half);
                string name = slot.Id + "  (" + L.T("summoned") + ")";
                Size size = TextMeasure.Measure(name, small);
                TextRenderer.DrawText(g, name, small, new Point((int)(at.X - size.Width / 2f), (int)(at.Y - half - size.Height)), p.Muted);
            }
        }

        // The pieces of the member chosen in the list are ringed.
        private void DrawSelection(Graphics g, Theme.Palette p, AiSimUnit u, PointF at, float r)
        {
            if (Chosen(u)) SelectionRing(g, p, at, r);
        }

        private static void SelectionRing(Graphics g, Theme.Palette p, PointF at, float r)
        {
            float ring = r * 1.3f + 7f;
            using var pen = new Pen(p.Accent, 2f) { DashStyle = DashStyle.Dash };
            g.DrawEllipse(pen, at.X - ring, at.Y - ring, ring * 2, ring * 2);
        }

        // Under the leader's state: the formation's own state and how many pieces live.
        private int DrawFormationHud(Graphics g, Theme.Palette p, Font big, int y)
        {
            string id = view.sim.FormationStateId;
            if (id.Length > 0 && view.formation != null)
            {
                FormationStateDef? state = FormationClock.Find(view.formation, id);
                string time = view.sim.FormationStateTime.ToString("0.0") + (state is { Duration: > 0f } ? " / " + state.Duration.ToString("0.#") : "");
                Color violet = Theme.Dark ? Color.FromArgb(182, 156, 246) : AiStateStyle.Running;
                TextRenderer.DrawText(g, L.F("Formation state: {0}  ({1}s)", id, time), big, new Point(10, y), violet);
                y += 22;
            }
            List<AiSimUnit> pieces = view.sim.Units.Where(u => u.Role == AiSimUnit.RolePart).ToList();
            TextRenderer.DrawText(g, L.F("Pieces alive: {0} of {1}", pieces.Count(u => !u.Dead), pieces.Count), Font, new Point(10, y), p.Muted);
            return y + 18;
        }

        private void DrawFormationEmpty(Graphics g, Theme.Palette p)
        {
            string text = view.formation == null ? L.T("Pick a formation.") : L.T("Choose the leader unit (Leader tab) to see the formation here.");
            TextRenderer.DrawText(g, text, Font, ClientRectangle, p.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }

        // The zoom and a reminder of how to get back, while the view is not the first one.
        private void DrawCameraNote(Graphics g, Theme.Palette p)
        {
            if (zoom == defaultZoom && panX == 0f && panY == 0f) return;
            string text = L.F("Zoom {0}%  (Reset view puts it back)", (int)MathF.Round(zoom / defaultZoom * 100f));
            Size size = TextMeasure.Measure(text, Font);
            TextRenderer.DrawText(g, text, Font, new Point(Math.Max(4, Width - size.Width - 8), 8), p.Muted);
        }
    }
}
