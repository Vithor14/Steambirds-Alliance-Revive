using System.Text.Json;

namespace SteambirdsReleaseTools;

// The code is in English; the window shows lang\<code>.json. A text with no translation is shown in English.
// The page does the translating; the few native dialogs use T here.
internal static class Strings
{
    private static Dictionary<string, string> _map = new();
    private static string _code = "en";

    // The languages the window can be set to: the game's in the players' program, two in the maintainer's.
    public static string[] Offered => AppInfo.Analyser ? ["pt-BR", "en", "es", "fr", "zh-CN"] : ["pt-BR", "en"];

    // How the language of the window is named to an AI that writes for the person.
    public static string AiName => _code switch
    {
        "pt-BR" => "Brazilian Portuguese", "es" => "Spanish", "fr" => "French", "zh-CN" => "Simplified Chinese", _ => "English",
    };

    public static IReadOnlyDictionary<string, string> All => _map;

    // null: English, the texts as they are written.
    public static void Load(string? file)
    {
        _map = new();
        _code = "en";
        if (file == null || !File.Exists(file)) return;
        try
        {
            _map = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file)) ?? new();
            _code = Path.GetFileNameWithoutExtension(file);
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
        }
    }

    public static string T(string text) => _map.TryGetValue(text, out var translated) && translated.Length > 0 ? translated : text;
}
