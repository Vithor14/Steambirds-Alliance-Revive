using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SteambirdsReleaseTools.Videos;

// The lines the game's characters say (Texts/<language>/bark of the game data), each tied to a unit by its key, as the
// dossiers of the plan do it. A line read on the screen tells who was there, without asking the AI anything more.
internal sealed class Barks
{
    // keys whose start does not spell the unit's id
    private static readonly (string Key, string Unit)[] Alias =
    [
        ("bos1_meowza", "meowza"), ("bosstrain", "bosstrain01"), ("prepharaoh", "pharaoh"), ("patient_0", "raildoc_patient"),
        ("thiefidol_key", "thiefidol1"), ("tutorialbossdeath", "tutorialattacker4"), ("newtutorialenemy1", "tutorialattacker"),
        ("newtutorial2enemy1", "tutorialattacker"), ("sp_5xhmt_iceentrance_frostgiant", "frostgiant"),
        ("sp_5xhmt_thiefentrance_thiefturretstrong", "thiefturretstrong"), ("3brothers", "3brothersmaster"),
        ("dq_ks_21mid_dogturret_t3_dogturretactive", "dq_ks_21mid_dogturretactive"),
        ("dq_ks_21mid_dogturret_t3_dogturretrepairdrone", "dq_ks_21mid_dogturretrepairdrone"),
        ("dq_ks_21mid_dogturret_t3_master", "dq_ks_21mid_master"),
    ];

    private readonly GameUnits _game;
    private readonly UnitCatalog _units;
    private object? _fromConfig, _fromUnits;
    private readonly Dictionary<string, HashSet<string>> _lines = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<string>> _answers = new(StringComparer.Ordinal);

    public Barks(GameUnits game, UnitCatalog units)
    {
        _game = game;
        _units = units;
    }

    // The units that say this text: empty when it is no line of the game, or one so common that many different units say it.
    public List<string> Speakers(string text)
    {
        Refresh();
        if (_answers.TryGetValue(text, out var known)) return known;
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var colon = text.IndexOf(':');   // a chat line may start with the speaker's name
        Find(Fold(text), found);
        if (found.Count == 0 && colon > 0 && colon < 40) Find(Fold(text[(colon + 1)..]), found);
        var units = found.Select(_units.Get).OfType<Unit>().ToList();
        var few = units.Select(u => u.Label).Distinct(StringComparer.OrdinalIgnoreCase).Count() <= 3;
        return _answers[text] = few ? units.Select(u => u.Id).Order(StringComparer.OrdinalIgnoreCase).ToList() : [];
    }

    // The lines of one unit, in English as the game writes them: for its game sheet.
    public List<string> LinesOf(string unit)
    {
        Refresh();
        var lines = new List<string>();
        if (!_game.Config.TryGetValue("Texts/en-US/bark", out var table)) return lines;
        var ids = _units.All.ToDictionary(u => u.Id, u => u.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var entry in table.Pairs)
        {
            if (!unit.Equals(UnitOf(entry.Key.ToLowerInvariant(), ids), StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var option in entry.Value["randomOptions"].Items)
            {
                var line = Regex.Replace(option["text"].AsString(""), "<[^>]*>", "").Trim();
                if (line.Length > 0 && !lines.Contains(line)) lines.Add(line);
            }
        }
        return lines;
    }

    private void Find(string said, HashSet<string> found)
    {
        var weight = Weight(said);
        if (weight < 10) return;   // "Go!" or "Yeah!" could be anybody
        if (_lines.TryGetValue(said, out var exact)) { found.UnionWith(exact); return; }
        if (weight < 15) return;
        // the screen showed only part of a line, or the line with something around it
        foreach (var (line, units) in _lines)
            if (Weight(line) >= 15 && (line.Contains(said, StringComparison.Ordinal) || said.Contains(line, StringComparison.Ordinal))) found.UnionWith(units);
        var words = said.Split(' ');
        if (found.Count > 0 || words.Length < 4) return;
        // a few letters read wrong: most words are still the same
        foreach (var (line, units) in _lines)
            if (Shared(words, line.Split(' ')) >= 0.8) found.UnionWith(units);
    }

    private static double Shared(string[] a, string[] b)
    {
        var left = b.ToList();
        var same = a.Count(left.Remove);
        return 2.0 * same / (a.Length + b.Length);
    }

    // Chinese writes a word in one or two signs, so each of them counts for three letters.
    private static int Weight(string text) => text.Sum(c => c >= 0x2E80 ? 3 : 1);

    // Lower case, no accents, no colour marks, and only letters and digits.
    private static string Fold(string text)
    {
        var plain = Regex.Replace(text, @"<[^>]*>|\{[^}]*\}", " ").Normalize(NormalizationForm.FormD);
        var result = new StringBuilder(plain.Length);
        foreach (var c in plain)
        {
            if (char.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c)) result.Append(char.ToLowerInvariant(c));
            else if (result.Length > 0 && result[^1] != ' ') result.Append(' ');
        }
        return result.ToString().TrimEnd();
    }

    private void Refresh()
    {
        object units = _units.All;   // a new collection when the units were read again
        if (ReferenceEquals(_fromConfig, _game.Config) && ReferenceEquals(_fromUnits, units)) return;
        _fromConfig = _game.Config;
        _fromUnits = units;
        _lines.Clear();
        _answers.Clear();

        var ids = _units.All.ToDictionary(u => u.Id, u => u.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var (file, table) in _game.Config)
        {
            if (!file.StartsWith("Texts/", StringComparison.Ordinal) || !file.EndsWith("/bark", StringComparison.Ordinal)
                || file.Contains("/qps-", StringComparison.Ordinal)) continue;   // qps: the test languages
            foreach (var entry in table.Pairs)
            {
                if (UnitOf(entry.Key.ToLowerInvariant(), ids) is not { } unit) continue;
                foreach (var option in entry.Value["randomOptions"].Items)
                {
                    var line = Fold(option["text"].AsString(""));
                    if (line.Length == 0) continue;
                    if (!_lines.TryGetValue(line, out var said)) _lines[line] = said = new(StringComparer.OrdinalIgnoreCase);
                    said.Add(unit);
                }
            }
        }
    }

    // "tut_05_centipede01_1_first" is said by centipede01: the end of the key is cut until a unit's id is left.
    private static string? UnitOf(string key, Dictionary<string, string> ids)
    {
        if (Regex.IsMatch(key, "timer|countdown|_wave_")) return null;
        var alias = Alias.FirstOrDefault(a => key.StartsWith(a.Key, StringComparison.Ordinal)).Unit;
        if (alias != null) return ids.GetValueOrDefault(alias);
        var name = Regex.Replace(key, @"^(bos\d?_|tut_\d+_)", "");
        while (name.Length > 0)
        {
            if (ids.TryGetValue(name, out var id)) return id;
            var shorter = Regex.Replace(name, @"(_?\d+[a-z]?|_[a-z0-9]+|death)$", "");
            if (shorter == name) break;
            name = shorter;
        }
        return null;
    }
}
