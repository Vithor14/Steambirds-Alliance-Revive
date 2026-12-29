using System.Text.RegularExpressions;

namespace SteambirdsReleaseTools.Videos;

// The game points at a boss or goal off the screen with a round portrait and "Target <name>", and an AI often lists that
// portrait as the enemy. An enemy really on screen has its own label ("Lobbyist L20"), so a frame with the signpost and
// without the label does not show it. Readings are tidied as they are loaded, so those made before count too; what you
// put there yourself stays.
internal static partial class Signposts
{
    // "Target Lobbyist", also with the distance after it. "Target" alone is the mark of an enemy on screen.
    [GeneratedRegex(@"^\W*Target\b\W*(?<name>\p{L}.*?)(\W+\d+)?\W*$", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Sign();

    public static void Drop(Reading reading, UnitCatalog units)
    {
        foreach (var frame in reading.Frames)
        {
            if (frame.X == null || frame.U.Count == 0) continue;
            foreach (var text in frame.X)
            {
                var sign = Sign().Match(text);
                if (!sign.Success) continue;
                var name = sign.Groups["name"].Value;
                var label = @"^\W*" + Regex.Escape(name) + @"\W*L\s?\d";
                if (frame.X.Any(x => Regex.IsMatch(x, label, RegexOptions.IgnoreCase))) continue;
                var off = units.Named(name, []).Select(u => u.Id).ToList();
                frame.U.RemoveAll(u => u.H != "voce" && off.Contains(u.I, StringComparer.OrdinalIgnoreCase));
            }
        }
    }
}
