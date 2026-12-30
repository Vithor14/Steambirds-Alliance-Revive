using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace SteambirdsReleaseTools;

// Messages with the page: it sends { id, cmd, args } and gets { type: "reply", id, ok, data | error }; the program sends
// { type: "event", name, data } on its own. Only the commands of its Handle exist: Bridge.Commands.Tools.cs in the Release
// Tools, VideoAnalyser\Bridge.Analyser.cs in the Video Analyser.
internal sealed partial class Bridge : IDisposable
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly MainForm _form;
    private readonly CoreWebView2 _web;
    private readonly AppPaths _paths;
    private readonly AppSettings _settings;

    public Bridge(MainForm form, CoreWebView2 web, AppPaths paths, AppSettings settings)
    {
        _form = form;
        _web = web;
        _paths = paths;
        _settings = settings;
        StartVideos();
        _web.WebMessageReceived += Received;
    }

    private async void Received(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!e.Source.StartsWith("https://releasetools.example/", StringComparison.OrdinalIgnoreCase)) return;
        int id = 0;
        try
        {
            using var message = JsonDocument.Parse(e.WebMessageAsJson);
            var root = message.RootElement;
            id = root.GetProperty("id").GetInt32();
            var command = root.GetProperty("cmd").GetString() ?? "";
            var args = root.TryGetProperty("args", out var a) ? a.Clone() : default;
            var data = await Handle(command, args);
            Post(new { type = "reply", id, ok = true, data });
        }
        catch (Exception ex)
        {
            Post(new { type = "reply", id, ok = false, error = ex.Message });
        }
    }

    private void Post(object message)
    {
        try { _web.PostWebMessageAsJson(JsonSerializer.Serialize(message, Json)); }
        catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException) { }
    }

    private void Event(string name, object? data) => Post(new { type = "event", name, data });

    partial void StopTools();

    public void Dispose()
    {
        StopTools();
        StopVideos();
    }
}
