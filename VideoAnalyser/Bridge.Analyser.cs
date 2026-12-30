using System.Text.Json;
using SteambirdsVideoAnalyser;

namespace SteambirdsReleaseTools;

internal static class AnalyserContext
{
    public static AnalyserOptions Options { get; set; } = null!;
}

// The commands of the Video Analyser's window: the videos, without the maintainer's screens.
internal sealed partial class Bridge
{
    private async Task<object?> Handle(string command, JsonElement args)
    {
        switch (command)
        {
            case "init": return Init();
            case "set": Set(args); return true;
            case "theme": _form.ApplyTheme(Flag(args, "dark")); return true;
            case "open": return Open(Text(args, "what"), Text(args, "path"));
            case "link": MainForm.OpenLink(Text(args, "url")); return true;
            case "openAi": return OpenAiInLauncher(Text(args, "id"), Text(args, "unit"));
            case "sendInfo": return SendInfo();
            case "send": return await Send();
            case "showSent": return ShowSent();
            default: return await Videos(command, args);
        }
    }

    private object Init() => new
    {
        strings = Strings.All,
        settings = PageSettings(),
        scripts = Array.Empty<object>(),
        runs = new { },
        paths = new { project = _paths.Project, test = Path.Combine(_paths.TestCopy, "server"), data = _paths.Data },
        version = typeof(Bridge).Assembly.GetName().Version is { } v ? v.ToString(3) : "",
        setup = (string?)null,
        about = About(),
    };
}
