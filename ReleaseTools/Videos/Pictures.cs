using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace SteambirdsReleaseTools.Videos;

// The pictures sent to services that take few of them: several frames as one grid, the photo sheets as one column.
internal static class Pictures
{
    // Up to four frames in a 2 x 2 grid, each with its time written in the corner. Each keeps its own size, so nothing
    // gets smaller unless the service shrinks the whole picture; "frame" makes each one that wide (a triage needs no more).
    public static byte[] Grid(IReadOnlyList<(string Label, string File)> frames, int frame = 0)
    {
        var sizes = frames.Select(f => { using var image = Image.FromFile(f.File); return frame > 0 && image.Width > frame ? new Size(frame, image.Height * frame / image.Width) : image.Size; }).ToList();
        int width = sizes.Max(s => s.Width), height = sizes.Max(s => s.Height);
        using var grid = new Bitmap(width * 2, height * (frames.Count > 2 ? 2 : 1), PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(grid);
        g.Clear(Color.Black);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var font = new Font("Segoe UI", Math.Max(14, height / 20), FontStyle.Bold, GraphicsUnit.Pixel);
        using var back = new SolidBrush(Color.FromArgb(200, 0, 0, 0));
        using var ink = new SolidBrush(Color.FromArgb(255, 210, 40));
        for (var i = 0; i < frames.Count; i++)
        {
            int x = i % 2 * width, y = i / 2 * height;
            using var image = Image.FromFile(frames[i].File);
            g.DrawImage(image, x, y, sizes[i].Width, sizes[i].Height);
            var size = g.MeasureString(frames[i].Label, font);
            g.FillRectangle(back, x, y, size.Width + 8, size.Height + 4);
            g.DrawString(frames[i].Label, font, ink, x + 4, y + 2);
        }
        // A line between the frames, so that none runs into the next.
        using var line = new Pen(Color.FromArgb(255, 210, 40), 3);
        g.DrawLine(line, width, 0, width, grid.Height);
        if (frames.Count > 2) g.DrawLine(line, 0, height, grid.Width, height);
        return Jpeg(grid);
    }

    // One picture no wider than "width", as a JPEG.
    public static byte[] Shrunk(string file, int width)
    {
        using var image = Image.FromFile(file);
        if (image.Width <= width) return File.ReadAllBytes(file);
        using var small = new Bitmap(width, image.Height * width / image.Width, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(small);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(image, 0, 0, small.Width, small.Height);
        return Jpeg(small);
    }

    // A picture of no more than this many pixels, as a JPEG.
    public static byte[] Fit(byte[] picture, int pixels)
    {
        using var stream = new MemoryStream(picture);
        using var image = Image.FromStream(stream);
        if ((long)image.Width * image.Height <= pixels) return picture;
        var scale = Math.Sqrt((double)pixels / image.Width / image.Height);
        using var small = new Bitmap((int)(image.Width * scale), (int)(image.Height * scale), PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(small);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(image, 0, 0, small.Width, small.Height);
        return Jpeg(small);
    }

    // Pictures one under the other, at the same width.
    public static byte[] Column(IReadOnlyList<byte[]> pictures)
    {
        var streams = pictures.Select(p => new MemoryStream(p)).ToList();
        var images = streams.Select(s => Image.FromStream(s)).ToList();
        try
        {
            var width = images.Max(i => i.Width);
            using var column = new Bitmap(width, images.Sum(i => i.Height * width / i.Width), PixelFormat.Format24bppRgb);
            using var g = Graphics.FromImage(column);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            var y = 0;
            foreach (var image in images)
            {
                var tall = image.Height * width / image.Width;
                g.DrawImage(image, 0, y, width, tall);
                y += tall;
            }
            return Jpeg(column);
        }
        finally
        {
            foreach (var image in images) image.Dispose();
            foreach (var stream in streams) stream.Dispose();
        }
    }

    // A number to be read, to see whether an AI takes pictures.
    public static byte[] Number(int number)
    {
        using var image = new Bitmap(360, 220, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(image);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.FromArgb(40, 30, 50));
        using var font = new Font("Segoe UI", 110, FontStyle.Bold, GraphicsUnit.Pixel);
        using var ink = new SolidBrush(Color.FromArgb(255, 210, 40));
        using var middle = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(number.ToString(), font, ink, new RectangleF(0, 0, image.Width, image.Height), middle);
        using var output = new MemoryStream();
        image.Save(output, ImageFormat.Png);
        return output.ToArray();
    }

    public static byte[] Jpeg(byte[] picture)
    {
        using var stream = new MemoryStream(picture);
        using var image = Image.FromStream(stream);
        return Jpeg(image);
    }

    private static byte[] Jpeg(Image image)
    {
        var encoder = ImageCodecInfo.GetImageEncoders().First(e => e.FormatID == ImageFormat.Jpeg.Guid);
        using var settings = new EncoderParameters(1);
        settings.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 88L);
        using var output = new MemoryStream();
        image.Save(output, encoder, settings);
        return output.ToArray();
    }
}
