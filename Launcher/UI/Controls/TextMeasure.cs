namespace SteambirdsLauncher.UI;

// TextRenderer.MeasureText with a memory. Windows Forms asks for the size of the same buttons, check boxes and labels again on every
// layout pass (a page lays out many times while it is built and every time its window changes size), and each answer creates a GDI font
// and measures the text again: about a third of the time the launcher took to open went there. The size of a text depends only on the
// text, the font, the room offered and the flags, so the answer is kept.
//
// Only the calls that name no device context are kept (those draw nothing and use the screen's own): a Graphics may have another
// resolution. A lock keeps it safe for the few pictures made off the UI thread. Each overload asks TextRenderer the same question the call it replaces asked.
internal static class TextMeasure
{
    private const int MaxEntries = 6000;
    private const int MaxTextLength = 240;

    private readonly record struct Key(int Overload, string Text, string Family, float Size, FontStyle Style, GraphicsUnit Unit, int Width, int Height, TextFormatFlags Flags);

    private static readonly Dictionary<Key, Size> Known = new Dictionary<Key, Size>();

    public static Size Measure(string? text, Font font)
    {
        text ??= "";
        if (text.Length > MaxTextLength) return TextRenderer.MeasureText(text, font);
        var key = new Key(2, text, font.Name, font.Size, font.Style, font.Unit, 0, 0, 0);
        if (TryGet(key, out Size size)) return size;
        return Remember(key, TextRenderer.MeasureText(text, font));
    }

    public static Size Measure(string? text, Font font, Size proposed)
    {
        text ??= "";
        if (text.Length > MaxTextLength) return TextRenderer.MeasureText(text, font, proposed);
        var key = new Key(3, text, font.Name, font.Size, font.Style, font.Unit, proposed.Width, proposed.Height, 0);
        if (TryGet(key, out Size size)) return size;
        return Remember(key, TextRenderer.MeasureText(text, font, proposed));
    }

    public static Size Measure(string? text, Font font, Size proposed, TextFormatFlags flags)
    {
        text ??= "";
        if (text.Length > MaxTextLength) return TextRenderer.MeasureText(text, font, proposed, flags);
        var key = new Key(4, text, font.Name, font.Size, font.Style, font.Unit, proposed.Width, proposed.Height, flags);
        if (TryGet(key, out Size size)) return size;
        return Remember(key, TextRenderer.MeasureText(text, font, proposed, flags));
    }

    private static bool TryGet(Key key, out Size size)
    {
        lock (Known) return Known.TryGetValue(key, out size);
    }

    private static Size Remember(Key key, Size size)
    {
        lock (Known)
        {
            if (Known.Count >= MaxEntries) Known.Clear();
            Known[key] = size;
        }
        return size;
    }
}
