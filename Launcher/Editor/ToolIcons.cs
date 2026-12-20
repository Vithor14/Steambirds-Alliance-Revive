using System.Drawing.Drawing2D;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// The groups of the tool palette and their colors, and the small icon of each tool (drawn here on a 16 x 16 grid). Logic is
// the group of the Script tab: it has no tool, only categories.
internal enum ToolGroup { Select, Terrain, Access, Gates, Content, Markers, Logic }

// Icons of the categories of the right panel that no tool puts on the map.
internal enum Mark { Decoration, Building, Rules, Variables, Settings, Steps }

internal static class ToolIcons
{
    public static ToolGroup GroupOf(EditorTool tool) => tool switch
    {
        EditorTool.Floor or EditorTool.Walls or EditorTool.Collision or EditorTool.Door => ToolGroup.Terrain,
        EditorTool.Entrance or EditorTool.Exit or EditorTool.Checkpoint => ToolGroup.Access,
        EditorTool.DestroyableBox or EditorTool.ShieldedBox or EditorTool.Gate or EditorTool.ShieldedGate => ToolGroup.Gates,
        EditorTool.Unit or EditorTool.StorageCarrier => ToolGroup.Content,
        EditorTool.Point or EditorTool.GroupPoint or EditorTool.Area or EditorTool.Line or EditorTool.Route or EditorTool.Sign => ToolGroup.Markers,
        _ => ToolGroup.Select
    };

    // The color of a group, darker on the light theme so it reads.
    public static Color Tone(ToolGroup group)
    {
        Color tone = group switch
        {
            ToolGroup.Terrain => Color.FromArgb(214, 150, 78),
            ToolGroup.Access => Color.FromArgb(82, 184, 112),
            ToolGroup.Gates => Color.FromArgb(226, 110, 96),
            ToolGroup.Content => Color.FromArgb(176, 134, 232),
            ToolGroup.Markers => Color.FromArgb(98, 162, 236),
            ToolGroup.Logic => Color.FromArgb(76, 190, 180),
            _ => Theme.P.Accent
        };
        return Theme.Dark ? tone : Theme.Blend(tone, Color.Black, 0.2f);
    }

    public static void Draw(Graphics g, Mark mark, Rectangle box, Color color)
    {
        GraphicsState state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(box.X, box.Y);
        g.ScaleTransform(box.Width / 16f, box.Height / 16f);
        using var pen = new Pen(color, 1.5f) { LineJoin = LineJoin.Round };
        using var thin = new Pen(color, 1.1f);
        using var fill = new SolidBrush(color);
        using var soft = new SolidBrush(Color.FromArgb(90, color));

        switch (mark)
        {
            case Mark.Decoration:                                   // a picture: sun and hills
                g.DrawRectangle(pen, 1.5f, 2.5f, 13, 11);
                g.FillEllipse(fill, 9.5f, 4.5f, 3, 3);
                g.DrawLines(pen, Points(1.5f, 12, 5.5f, 7.5f, 9, 11, 11, 9.5f, 14.5f, 13));
                break;
            case Mark.Building:
                g.FillRectangle(soft, 3, 7, 10, 7.5f);
                g.DrawRectangle(pen, 3, 7, 10, 7.5f);
                g.DrawLines(pen, Points(1, 8, 8, 1.5f, 15, 8));
                g.FillRectangle(fill, 6.6f, 10, 2.8f, 4.5f);
                break;
            case Mark.Rules:                                        // a bolt: when this, do that
                g.FillPolygon(fill, Points(9.5f, 0.5f, 3, 9, 7.4f, 9, 6, 15.5f, 13, 6.5f, 8.4f, 6.5f));
                break;
            case Mark.Variables:                                    // x =
                g.DrawLine(pen, 1.5f, 4.5f, 7, 11.5f);
                g.DrawLine(pen, 7, 4.5f, 1.5f, 11.5f);
                g.DrawLine(pen, 9.5f, 6.3f, 15, 6.3f);
                g.DrawLine(pen, 9.5f, 9.7f, 15, 9.7f);
                break;
            case Mark.Settings:                                     // three sliders
                foreach ((float y, float knob) in new[] { (3.5f, 10f), (8f, 5f), (12.5f, 8.5f) })
                {
                    g.DrawLine(thin, 1.5f, y, 14.5f, y);
                    g.FillEllipse(fill, knob - 2.2f, y - 2.2f, 4.4f, 4.4f);
                }
                break;
            case Mark.Steps:
                g.FillPolygon(soft, Points(1.5f, 14.5f, 1.5f, 11, 6, 11, 6, 7.2f, 10.5f, 7.2f, 10.5f, 3.4f, 14.5f, 3.4f, 14.5f, 14.5f));
                g.DrawLines(pen, Points(1.5f, 11, 6, 11, 6, 7.2f, 10.5f, 7.2f, 10.5f, 3.4f, 14.5f, 3.4f));
                break;
        }
        g.Restore(state);
    }

    // Draws the icon of a tool in "box" (any size; the drawing is on a 16 x 16 grid).
    public static void Draw(Graphics g, EditorTool tool, Rectangle box, Color color)
    {
        GraphicsState state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(box.X, box.Y);
        g.ScaleTransform(box.Width / 16f, box.Height / 16f);
        using var pen = new Pen(color, 1.5f) { LineJoin = LineJoin.Round };
        using var thin = new Pen(color, 1.1f);
        using var dashed = new Pen(color, 1.3f) { DashStyle = DashStyle.Dash, DashPattern = new[] { 2f, 1.5f } };
        using var fill = new SolidBrush(color);
        using var soft = new SolidBrush(Color.FromArgb(90, color));

        switch (tool)
        {
            case EditorTool.Select:
                g.FillPolygon(fill, Points(3, 1, 3, 13, 6, 10.2f, 8.2f, 15, 10.4f, 14, 8.2f, 9.3f, 12.4f, 9.3f));
                break;
            case EditorTool.Measure:                                // a ruler laid across, with its marks
                g.FillPolygon(soft, Points(1, 11.5f, 11.5f, 1, 15, 4.5f, 4.5f, 15));
                g.DrawPolygon(thin, Points(1, 11.5f, 11.5f, 1, 15, 4.5f, 4.5f, 15));
                g.DrawLine(thin, 4, 8.5f, 5.8f, 10.3f);
                g.DrawLine(thin, 6.5f, 6, 9.4f, 8.9f);
                g.DrawLine(thin, 9, 3.5f, 10.8f, 5.3f);
                break;
            case EditorTool.Floor:
                g.FillRectangle(fill, 1.5f, 1.5f, 6, 6);
                g.FillRectangle(soft, 8.5f, 1.5f, 6, 6);
                g.FillRectangle(soft, 1.5f, 8.5f, 6, 6);
                g.FillRectangle(fill, 8.5f, 8.5f, 6, 6);
                break;
            case EditorTool.Walls:
                foreach (RectangleF brick in new[]
                         {
                             new RectangleF(1, 2, 6.4f, 3.2f), new RectangleF(8.4f, 2, 6.6f, 3.2f),
                             new RectangleF(1, 6.4f, 3, 3.2f), new RectangleF(5, 6.4f, 6, 3.2f), new RectangleF(12, 6.4f, 3, 3.2f),
                             new RectangleF(1, 10.8f, 6.4f, 3.2f), new RectangleF(8.4f, 10.8f, 6.6f, 3.2f)
                         })
                    g.FillRectangle(fill, brick);
                break;
            case EditorTool.Collision:
                g.DrawRectangle(dashed, 2, 2, 12, 12);
                g.DrawLine(thin, 4, 12, 12, 4);
                break;
            case EditorTool.Door:
                g.DrawLine(pen, 1, 9, 4.5f, 9);
                g.DrawLine(pen, 11.5f, 9, 15, 9);
                g.DrawLine(pen, 4.5f, 3, 4.5f, 13);
                g.DrawLine(pen, 11.5f, 3, 11.5f, 13);
                break;
            case EditorTool.Entrance:
                g.FillPolygon(fill, Points(8, 1.5f, 14, 11, 2, 11));
                g.DrawLine(pen, 2, 14, 14, 14);
                break;
            case EditorTool.Exit:
                g.FillPolygon(soft, Points(8, 1, 15, 8, 8, 15, 1, 8));
                g.DrawPolygon(pen, Points(8, 1, 15, 8, 8, 15, 1, 8));
                g.FillEllipse(fill, 6, 6, 4, 4);
                break;
            case EditorTool.Checkpoint:
                g.DrawLine(pen, 4, 1.5f, 4, 15);
                g.FillPolygon(fill, Points(4.5f, 2, 14, 4.8f, 4.5f, 8.6f));
                break;
            case EditorTool.DestroyableBox:
                g.DrawRectangle(pen, 2, 2, 12, 12);
                g.DrawLines(pen, Points(8.5f, 2, 6, 6.5f, 10, 9, 7.5f, 14));
                break;
            case EditorTool.ShieldedBox:
                g.DrawRectangle(pen, 1.5f, 6, 8, 8.5f);
                Shield(g, fill, 11.5f, 1, 7, 9);
                break;
            case EditorTool.Gate:
                g.DrawLine(pen, 2, 2.5f, 2, 13.5f);
                g.DrawLine(pen, 14, 2.5f, 14, 13.5f);
                g.FillRectangle(fill, 2, 5, 12, 2.4f);
                g.FillRectangle(fill, 2, 9.4f, 12, 2.4f);
                break;
            case EditorTool.ShieldedGate:
                // The gate, smaller, with the same shield badge as the shielded box.
                g.DrawLine(pen, 1.5f, 5.5f, 1.5f, 15);
                g.DrawLine(pen, 9.5f, 5.5f, 9.5f, 15);
                g.FillRectangle(fill, 1.5f, 8, 8, 2);
                g.FillRectangle(fill, 1.5f, 11.5f, 8, 2);
                Shield(g, fill, 11.5f, 1, 7, 9);
                break;
            case EditorTool.Unit:
                g.DrawEllipse(pen, 3, 3, 10, 10);
                g.DrawLine(pen, 8, 0.5f, 8, 5);
                g.DrawLine(pen, 8, 11, 8, 15.5f);
                g.DrawLine(pen, 0.5f, 8, 5, 8);
                g.DrawLine(pen, 11, 8, 15.5f, 8);
                break;
            case EditorTool.StorageCarrier:
                g.FillRectangle(soft, 2, 6.5f, 12, 8);
                g.DrawRectangle(pen, 2, 6.5f, 12, 8);
                g.DrawLines(pen, Points(4, 6.5f, 5.5f, 2.5f, 10.5f, 2.5f, 12, 6.5f));
                g.DrawLine(pen, 6, 10.5f, 10, 10.5f);
                break;
            case EditorTool.Point:
                g.DrawEllipse(pen, 3, 3, 10, 10);
                g.FillEllipse(fill, 6, 6, 4, 4);
                break;
            case EditorTool.GroupPoint:
                g.DrawLines(thin, Points(8, 3.5f, 4, 11.5f, 12, 11.5f, 8, 3.5f));
                g.FillEllipse(fill, 5.5f, 1, 5, 5);
                g.FillEllipse(fill, 1.5f, 9, 5, 5);
                g.FillEllipse(fill, 9.5f, 9, 5, 5);
                break;
            case EditorTool.Area:
                g.FillRectangle(soft, 2, 3, 12, 10);
                g.DrawRectangle(dashed, 2, 3, 12, 10);
                foreach ((float x, float y) in new[] { (2f, 3f), (14f, 3f), (2f, 13f), (14f, 13f) })
                    g.FillRectangle(fill, x - 1.6f, y - 1.6f, 3.2f, 3.2f);
                break;
            case EditorTool.Line:
                using (var dashDot = new Pen(color, 1.8f) { DashStyle = DashStyle.DashDot })
                    g.DrawLine(dashDot, 0.5f, 8, 15.5f, 8);
                g.DrawLine(pen, 2, 4.5f, 2, 11.5f);
                g.DrawLine(pen, 14, 4.5f, 14, 11.5f);
                break;
            case EditorTool.Route:
                g.DrawLines(pen, Points(2.5f, 13, 6, 5, 10.5f, 10.5f, 13.5f, 3));
                foreach ((float x, float y) in new[] { (2.5f, 13f), (6f, 5f), (10.5f, 10.5f), (13.5f, 3f) })
                    g.FillEllipse(fill, x - 1.8f, y - 1.8f, 3.6f, 3.6f);
                break;
            case EditorTool.Sign:
                g.FillRectangle(soft, 2, 2, 12, 7.5f);
                g.DrawRectangle(pen, 2, 2, 12, 7.5f);
                g.DrawLine(pen, 8, 9.5f, 8, 15);
                g.DrawLine(thin, 4.5f, 4.8f, 11.5f, 4.8f);
                g.DrawLine(thin, 4.5f, 7, 9.5f, 7);
                break;
        }
        g.Restore(state);
    }

    private static void Shield(Graphics g, Brush fill, float middle, float top, float width, float height)
    {
        float half = width / 2f;
        PointF[] shape = Points(middle, top, middle + half, top + height * 0.18f, middle + half, top + height * 0.55f,
            middle, top + height, middle - half, top + height * 0.55f, middle - half, top + height * 0.18f);
        g.FillPolygon(fill, shape);
    }

    private static PointF[] Points(params float[] xy)
    {
        var points = new PointF[xy.Length / 2];
        for (int i = 0; i < points.Length; i++) points[i] = new PointF(xy[2 * i], xy[2 * i + 1]);
        return points;
    }
}
