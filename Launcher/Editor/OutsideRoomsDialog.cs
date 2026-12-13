using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// The warning of "Auto rooms" for the enemies that stand outside the area of every room. Yes = they belong to no room from
// now on; No = they stay as they are (the user moves them); Cancel = nothing is changed at all.
internal sealed class OutsideRoomsDialog : Form
{
    public OutsideRoomsDialog(UnitRooms.Plan plan, bool canBeFree)
    {
        Text = L.T("Enemies outside every room");
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Padding = new Padding(8);
        ClientSize = new Size(640, 420);
        MinimumSize = new Size(520, 300);

        string summary = canBeFree
            ? L.F("{0} enemy(ies) stand outside the area of every room. Make them free (they belong to no room and never hold a room back), or ignore them and move them into a room yourself.", plan.Outside.Count)
            : L.F("{0} enemy(ies) stand outside the area of every room. Ignore them and move them into a room yourself.", plan.Outside.Count);
        if (plan.Moves.Count > 0)
            summary += " " + L.F("{0} other(s) will move to the room they stand in.", plan.Moves.Count);
        Label top = Ui.Wrapping(summary, 600, false);
        top.Dock = DockStyle.Top;
        top.Padding = new Padding(0, 0, 0, 6);

        ListView list = Ui.Grid((L.T("Enemy"), 280), (L.T("Room"), 160), (L.T("Position (u, v)"), 160));
        foreach (MapObject unit in plan.Outside)
        {
            unit.GetPosition(out double u, out double v);
            var item = new ListViewItem(unit.Name);
            item.SubItems.Add(unit.Owner);
            item.SubItems.Add(L.F("u {0:0.0}, v {1:0.0}", u, v));
            list.Items.Add(item);
        }

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        Button cancel = Ui.Button(L.T("Cancel"), (_, _) => DialogResult = DialogResult.Cancel);
        Button ignore = Ui.Button(L.T("Ignore (I will move them)"), (_, _) => DialogResult = DialogResult.No);
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ignore);
        if (canBeFree) buttons.Controls.Add(Ui.Primary(L.T("Make them free"), (_, _) => DialogResult = DialogResult.Yes));
        CancelButton = cancel;

        Controls.Add(list);
        Controls.Add(buttons);
        Controls.Add(top);
        Theme.AttachWindow(this);
    }
}
