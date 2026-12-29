using System.Text.Json;

namespace SteambirdsReleaseTools;

// The window is in Portuguese (lang\pt-BR.json); the code is in English. A text with no translation is shown in English.
// The page does the translating; the few native dialogs use T here.
internal static class Strings
{
    private static Dictionary<string, string> _map = new();

    public static IReadOnlyDictionary<string, string> All => _map;

    // null: English, the texts as they are written.
    public static void Load(string? file)
    {
        try
        {
            if (file == null) _map = new();
            else if (File.Exists(file)) _map = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file)) ?? new();
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            _map = new();
        }
    }

    public static string T(string text) => _map.TryGetValue(text, out var translated) && translated.Length > 0 ? translated : text;
}
