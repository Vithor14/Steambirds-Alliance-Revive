using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools;

// data\settings.json: what the person chose in this program, on this PC.
internal sealed class AppSettings
{
    public string Theme { get; set; } = "dark";               // dark, light or system
    public string Language { get; set; } = "pt-BR";           // pt-BR (lang\pt-BR.json) or en (the texts as written)
    public string PowerShell { get; set; } = "windows";       // windows (5.1, what "Run with PowerShell" uses) or core (7)
    public int[]? Window { get; set; }                       // x, y, width, height when not maximized
    public bool Maximized { get; set; } = true;
    public Dictionary<string, string> Answers { get; set; } = new();   // "build.newest" -> "Y", answered before running
    public Dictionary<string, bool> Switches { get; set; } = new();    // "clean.DryRun" -> true
    public string? LastScript { get; set; }
    public Dictionary<string, string> DiffKept { get; set; } = new(StringComparer.OrdinalIgnoreCase);   // Differences: rows set aside

    private string _file = "";

    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true };

    public static AppSettings Load(string file)
    {
        AppSettings? settings = null;
        try
        {
            if (File.Exists(file)) settings = JsonSerializer.Deserialize<AppSettings>(TextFiles.ReadShared(file), Format);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // A broken file is kept aside and the defaults are used.
            try { File.Move(file, file + ".broken", overwrite: true); } catch (IOException) { }
        }
        settings ??= new AppSettings();
        settings._file = file;
        return settings;
    }

    public void Save()
    {
        try { TextFiles.WriteAtomic(_file, JsonSerializer.Serialize(this, Format), withBom: false); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
