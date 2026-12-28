using System.Text.RegularExpressions;

namespace SteambirdsReleaseTools;

// One line of a script's output: its colour (from Write-Host) or, without one, what it looks like.
// Kinds: l plain, h heading, g good, w warning, e error, f faint, q question and answer, p command.
internal sealed class OutputClassifier
{
    private static readonly Regex Marker = new("\u0001(?<color>[^\u0001]*)\u0001", RegexOptions.Compiled);
    private static readonly Regex Ansi = new(@"\x1B\[[0-9;?]*[ -/]*[@-~]", RegexOptions.Compiled);
    private static readonly Regex Error = new(@"\b(error|erro)\s+(CS|MSB|NETSDK|NU)\d+\b|^\s*(ERROR|ERRO|FAILED):|^\s*(fatal|error):",
        RegexOptions.Compiled);
    private static readonly Regex Warning = new(@"\b(warning|aviso)\s+(CS|MSB|NETSDK|NU)\d+\b|^\s*(WARNING|AVISO):", RegexOptions.Compiled);
    // The first line of an error PowerShell writes by itself; the rest of its block follows on the error stream.
    private static readonly Regex PowerShellError = new(@"^[A-Za-z]+-[A-Za-z]+\s?: |\.ps1\s?: |\.ps1:\d+ (char|caractere):\d+",
        RegexOptions.Compiled);

    // Yellow lines of the project's scripts that only say what they are doing: they do not make a run "with warnings".
    private static readonly Regex Notice = new(
        @"^\s*(\(dry run|Dry run:|Switching from .+ to main\.|No new changes to commit|Uncommitted local changes detected)",
        RegexOptions.Compiled);

    private int _errorBlock;   // lines left of a PowerShell error block

    public static bool IsNotice(string text) => Notice.IsMatch(text);

    public (char Kind, string Text, bool Fatal, string? Question) Classify(string raw, bool fromErrorStream)
    {
        var question = raw.IndexOf("\u0001?\u0001", StringComparison.Ordinal);
        if (question >= 0)
            return ('q', "", false, Ansi.Replace(raw[(question + 3)..], ""));

        var color = Marker.Match(raw) is { Success: true } m ? m.Groups["color"].Value : null;
        var text = Ansi.Replace(Marker.Replace(raw, ""), "").TrimEnd();

        char kind;
        bool fatal = false;
        if (color != null)
        {
            kind = color switch
            {
                "Red" or "DarkRed" => 'e',
                "Yellow" or "DarkYellow" => 'w',
                "Green" or "DarkGreen" => 'g',
                "Cyan" or "DarkCyan" or "Blue" or "DarkBlue" => 'h',
                "Magenta" or "DarkMagenta" => 'q',
                "Gray" or "DarkGray" => 'f',
                _ => 'l',
            };
            fatal = kind == 'e';   // the project's scripts write in red only when something failed
        }
        else if (Error.IsMatch(text)) kind = 'e';
        else if (Warning.IsMatch(text)) kind = 'w';
        else kind = 'l';

        if (fromErrorStream && color == null)
        {
            if (PowerShellError.IsMatch(text)) _errorBlock = 15;
            if (_errorBlock > 0)
            {
                kind = 'e';
                _errorBlock = text.Length == 0 || text.Contains("FullyQualifiedErrorId", StringComparison.Ordinal) ? 0 : _errorBlock - 1;
            }
        }
        return (kind, text, fatal, null);
    }
}
