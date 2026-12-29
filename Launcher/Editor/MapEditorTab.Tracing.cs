using System.Globalization;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.EnemyAi;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// View > Tracing image: a picture under the walls to trace over (MapCanvas.Tracing.cs, TracingImage.cs). Each map file keeps
// its own; a map not saved yet has it until another map is opened.
internal sealed partial class MapEditorTab
{
    private MapDocument? tracedMap;
    private string tracedFile = "";

    private void BuildTracing()
    {
        canvas.TracingChanged += KeepTracing;
        session.Changed += SyncTracing;
        session.Replaced += SyncTracing;
        SyncTracing();
    }

    private void DisposeTracing()
    {
        session.Changed -= SyncTracing;
        session.Replaced -= SyncTracing;
    }

    // Another map brings its own picture; a map saved under a new name takes the picture with it.
    private void SyncTracing()
    {
        MapDocument map = session.Document;
        string file = map.FilePath ?? "";
        if (!ReferenceEquals(map, tracedMap))
        {
            tracedMap = map;
            tracedFile = file;
            canvas.Tracing = TracingImage.Of(file);
        }
        else if (file != tracedFile)
        {
            tracedFile = file;
            if (canvas.Tracing != null) TracingImage.Keep(file, canvas.Tracing);
        }
    }

    private void KeepTracing() => TracingImage.Keep(tracedFile, canvas.Tracing);

    private ToolStripMenuItem BuildTracingMenu()
    {
        var menu = new ToolStripMenuItem(L.T("Tracing image"));
        ToolStripMenuItem choose = Item(L.T("Choose a picture..."), ChooseTracing);
        var missing = new ToolStripMenuItem(L.T("The picture is no longer there")) { Enabled = false };
        ToolStripMenuItem shown = Item(L.T("Show it"), () =>
        {
            if (canvas.Tracing is not { } image) return;
            image.Shown = !image.Shown;
            if (!image.Shown) canvas.MovingTracing = false;
            canvas.Invalidate();
            KeepTracing();
        });
        ToolStripMenuItem move = Item(L.T("Move it (drag or arrows)"), () =>
        {
            canvas.MovingTracing = !canvas.MovingTracing;
            canvas.Focus();
        });
        ToolStripMenuItem middle = Item(L.T("Bring it to the middle of the view"), canvas.CenterTracing);
        ToolStripMenuItem width = Item(L.T("Its width in the map..."), AskTracingWidth);
        ToolStripMenuItem paint = Item(L.T("Paint its floor and walls into the map..."), PaintTracing);
        paint.ToolTipText = L.T("For an outline made by the Release Tools: adds the floor and the walls it shows where the picture is, to fix by hand afterwards.");
        ToolStripMenuItem remove = Item(L.T("Remove it"), () =>
        {
            canvas.Tracing = null;
            KeepTracing();
        });

        var strength = new ValueSlider { Minimum = 10, Maximum = 100, Format = v => v + "%", WidestText = "100%", Size = new Size(Dpi.Px(this, 180), Dpi.Px(this, 26)) };
        var label = new Label { Text = L.T("Strength"), AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Size = new Size(Dpi.Px(this, 80), Dpi.Px(this, 26)), ForeColor = Theme.P.Text };
        var row = new Panel { BackColor = Theme.P.Input, Size = new Size(label.Width + strength.Width + Dpi.Px(this, 16), Dpi.Px(this, 30)) };
        label.Location = new Point(Dpi.Px(this, 8), Dpi.Px(this, 2));
        strength.Location = new Point(label.Right, Dpi.Px(this, 2));
        row.Controls.Add(label);
        row.Controls.Add(strength);
        bool loading = false;
        strength.ValueChanged += () =>
        {
            if (loading || canvas.Tracing is not { } image) return;
            image.Opacity = strength.Value;
            canvas.Invalidate();
        };
        strength.Released += KeepTracing;

        menu.DropDownItems.AddRange(new ToolStripItem[]
        {
            choose, missing, new ToolStripSeparator(), shown, move, middle, width,
            new ToolStripControlHost(row) { AutoSize = false, Size = row.Size, Margin = Padding.Empty, Padding = Padding.Empty },
            new ToolStripSeparator(), paint, remove,
        });
        menu.DropDownOpening += (_, _) =>
        {
            canvas.LoadTracing();                                  // an outline made again
            TracingImage? image = canvas.Tracing;
            bool has = image != null && canvas.HasTracingPicture;
            missing.Visible = image != null && !has;
            shown.Enabled = has;
            shown.Checked = image?.Shown == true;
            move.Enabled = has && image!.Shown;
            move.Checked = canvas.MovingTracing;
            middle.Enabled = width.Enabled = strength.Enabled = has;
            paint.Enabled = has && TracingOutline.Beside(image!.File) is { } outline && Math.Abs(outline.UnitsPerPixel - image.UnitsPerPixel) < 1e-6;
            remove.Enabled = image != null;
            loading = true;
            strength.Value = image?.Opacity ?? 70;
            loading = false;
        };
        return menu;
    }

    private void ChooseTracing()
    {
        using var dialog = new OpenFileDialog
        {
            Title = L.T("Tracing image"),
            Filter = L.T("Pictures") + "|*.png;*.jpg;*.jpeg;*.bmp;*.gif|" + L.T("All files") + "|*.*",
        };
        if (canvas.Tracing?.File is { Length: > 0 } last && Path.GetDirectoryName(last) is { } folder && Directory.Exists(folder)) dialog.InitialDirectory = folder;
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        var image = new TracingImage { File = dialog.FileName, Opacity = canvas.Tracing?.Opacity ?? 70 };
        canvas.PlaceTracing(image, TracingOutline.Beside(dialog.FileName)?.UnitsPerPixel);
        if (!canvas.HasTracingPicture)
        {
            canvas.Tracing = null;
            Ui.ShowInfo(this, L.T("This picture cannot be read."));
        }
        KeepTracing();
        canvas.Focus();
    }

    private void AskTracingWidth()
    {
        if (canvas.Tracing is not { } image || !canvas.HasTracingPicture) return;
        int pixels = canvas.TracingPixels.Width;
        string? text = AiPrompt.Ask(this, L.T("Tracing image"), L.T("Width in map units (a tile is 12):"), (pixels * image.UnitsPerPixel).ToString("0.##", CultureInfo.InvariantCulture));
        if (text == null) return;
        if (!double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double width) || width < 1 || width > 20000)
        {
            Ui.ShowInfo(this, L.T("Give a width from 1 to 20000 units."));
            return;
        }
        image.UnitsPerPixel = width / pixels;
        canvas.Invalidate();
        KeepTracing();
    }

    private void PaintTracing()
    {
        if (canvas.Tracing is not { } image || TracingOutline.Beside(image.File) is not { } outline) return;
        if (!Ui.Confirm(this, L.T("Paint the floor and the walls of this outline into the map, where the picture is? What the map has stays; Ctrl+Z takes it back."))) return;
        (int tiles, int walls) = canvas.PaintOutline(outline);
        statusLabel.Text = L.F("Painted {0} tiles and {1} walls from the outline.", tiles, walls);
    }
}
