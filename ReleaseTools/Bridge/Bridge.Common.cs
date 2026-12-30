using System.Diagnostics;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace SteambirdsReleaseTools;

// What both programs do: the settings, opening a folder or a link, and reading the arguments of a command.
internal sealed partial class Bridge
{
    private object PageSettings() => new
    {
        theme = _settings.Theme,
        language = _settings.Language,
        powershell = _settings.PowerShell,
        answers = _settings.Answers,
        switches = _settings.Switches,
        lastScript = _settings.LastScript,
    };

    private void Set(JsonElement args)
    {
        if (args.TryGetProperty("theme", out var theme) && theme.GetString() is "dark" or "light" or "system")
            _settings.Theme = theme.GetString()!;
        // The page reloads itself after this, and asks for the texts again.
        if (args.TryGetProperty("language", out var language) && language.GetString() is { } code && Strings.Offered.Contains(code))
        {
            _settings.Language = code;
            Strings.Load(_paths.LanguageFile(code));
        }
        if (args.TryGetProperty("powershell", out var shell) && shell.GetString() is "windows" or "core")
            _settings.PowerShell = shell.GetString()!;
        if (args.TryGetProperty("lastScript", out var last)) _settings.LastScript = last.GetString();
        if (args.TryGetProperty("answers", out _)) _settings.Answers = Map<string>(args, "answers");
        if (args.TryGetProperty("switches", out _)) _settings.Switches = Map<bool>(args, "switches");
        _settings.Save();
    }

    // The folders only one of the programs can open (Bridge.Commands.Tools.cs).
    partial void ToolFolder(string what, string path, ref string? target);

    // Folders and files of the project (in the Video Analyser: of the data folder) only.
    private bool Open(string what, string path)
    {
        string? target = what switch
        {
            "test" => _paths.TestCopy,
            "data" => _paths.Data,
            "logs" => _paths.Logs,
            "pack" => _closePack.Folder(path),
            "file" => Path.GetFullPath(Path.Combine(_paths.Project, path)),
            _ => null,
        };
        if (target == null) ToolFolder(what, path, ref target);
        if (target == null) throw new InvalidOperationException("Unknown folder.");
        if (what == "file" && !target.StartsWith(_paths.Project + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Outside the project.");

        var info = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
        if (what is "file" or "publish" && File.Exists(target)) info.Arguments = "/select,\"" + target + "\"";
        else if (Directory.Exists(target)) info.Arguments = "\"" + target + "\"";
        else return false;
        Process.Start(info);
        return true;
    }

    private static object About() => new
    {
        webview = CoreWebView2Environment.GetAvailableBrowserVersionString(),
        dotnet = Environment.Version.ToString(),
    };

    private static string Text(JsonElement args, string name) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? "" : "";

    private static bool Flag(JsonElement args, string name) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static Dictionary<string, T> Map<T>(JsonElement args, string name) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object
            ? value.Deserialize<Dictionary<string, T>>() ?? [] : [];
}
