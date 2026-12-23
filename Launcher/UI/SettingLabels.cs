using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.UI;

// Names and descriptions of the known keys of the server config files, in English (translated through lang\*.json).
// In English the description below is shown; in another language its translation, or else the comment above the key
// in the file. Keys that are not listed show their own name and the
// comment of the file, so new server settings appear in the launcher without changing it.
internal static partial class SettingLabels
{
    // ValueNote: a number setting whose box holds a special value (the -1, or 0, that means "the game's value") says what it means in a
    // short caption beside the box while the box holds NoteValue (English here, translated through L.T when it is shown).
    public sealed record SettingInfo(string Title, string Description = "", string[]? Choices = null, string ValueNote = "", decimal NoteValue = -1m);

    // The labels of every known key. Each part file (SettingLabels.Progression.cs, .Network.cs, .World.cs, .Social.cs) adds the keys of its settings files, in this order.
    private static readonly Dictionary<string, SettingInfo> Known = Build();

    private static Dictionary<string, SettingInfo> Build()
    {
        var labels = new Dictionary<string, SettingInfo>(StringComparer.OrdinalIgnoreCase);
        AddProgression(labels);
        AddItems(labels);
        AddStores(labels);
        AddNetwork(labels);
        AddWorld(labels);
        AddSocial(labels);
        AddQuests(labels);
        AddEnemies(labels);
        return labels;
    }

    public static SettingInfo For(string key)
    {
        return Known.TryGetValue(key, out SettingInfo? info) ? info : new SettingInfo(key);
    }

    // The caption a number box shows beside itself while it holds `special` (see SettingInfo.ValueNote), in the launcher language.
    // "" when the setting declares none.
    public static string NoteFor(string key, out decimal special)
    {
        SettingInfo info = For(key);
        special = info.NoteValue;
        return info.ValueNote.Length > 0 ? L.T(info.ValueNote) : "";
    }

    // Title in the launcher language (keys the launcher does not know show their own name).
    public static string Title(string key) => Known.TryGetValue(key, out SettingInfo? info) ? L.T(info.Title) : key;

    // Description in the launcher language (see the comment at the top).
    public static string Description(string key, string fileComment)
    {
        SettingInfo info = For(key);
        if (L.IsEnglish) return info.Description.Length > 0 ? info.Description : fileComment;
        if (L.Has(info.Description)) return L.T(info.Description);
        return fileComment.Length > 0 ? fileComment : info.Description;
    }
}
