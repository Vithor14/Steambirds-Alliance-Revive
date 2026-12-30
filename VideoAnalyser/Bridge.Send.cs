using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;
using SteambirdsReleaseTools.Videos;

namespace SteambirdsReleaseTools;

// "Send my analyses": what you read that the shared set does not have (Videos\Contribution.cs) goes to the community
// server, where the maintainer looks at it. When the server does not take it, it is saved as a file for you to pass on.
internal sealed partial class Bridge
{
    private const string Route = "/revive/videoanalyser";
    private string? _sentFile;

    private object SendInfo()
    {
        var found = Contribution.Gather(_videos, _paths.Data, SharedSource());
        return new { analyses = found.Files.Count, videos = found.Videos.Count, name = PilotName(), server = AnalyserContext.Options.Server };
    }

    private async Task<object?> Send()
    {
        var found = Contribution.Gather(_videos, _paths.Data, SharedSource());
        if (found.Files.Count == 0 && found.Videos.Count == 0) throw new InvalidOperationException(Strings.T("There is nothing new to send."));
        var zip = found.Zip(PilotName(), typeof(Bridge).Assembly.GetName().Version?.ToString(3) ?? "");
        var why = await Post(zip);
        if (why == null) return new { sent = true };

        var folder = Path.Combine(_paths.Data, "to-send");
        Directory.CreateDirectory(folder);
        _sentFile = Path.Combine(folder, $"steambirds-analyses-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
        await File.WriteAllBytesAsync(_sentFile, zip);
        return new { sent = false, why, file = Path.GetFileName(_sentFile) };
    }

    // Null when the server kept it, else why not.
    private static async Task<string?> Post(byte[] zip)
    {
        var server = "http://" + AnalyserContext.Options.Server;
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("SteambirdsVideoAnalyser/1.0");
            // A server without the inbox answers any address with an empty 200: it is asked first.
            using (var info = JsonDocument.Parse(await http.GetStringAsync(server + "/revive/info")))
                if (!info.RootElement.TryGetProperty("videoInbox", out var on) || on.ValueKind != JsonValueKind.True)
                    return Strings.T("The community server is not taking analyses now.");
            using var content = new ByteArrayContent(zip);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
            using var response = await http.PostAsync(server + Route, content);
            if (response.IsSuccessStatusCode) return null;
            return (int)response.StatusCode switch
            {
                429 => Strings.T("The server took one a moment ago: try again in half a minute."),
                413 => Strings.T("There is too much for one send."),
                507 => Strings.T("The server has no room for more until they are reviewed."),
                _ => Strings.T("The community server is not taking analyses now."),
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or UriFormatException)
        {
            return Strings.T("The community server did not answer.");
        }
    }

    private static string PilotName()
    {
        var name = new string(AnalyserContext.Options.PlayerName.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return name.Length > 40 ? name[..40] : name;
    }

    private bool ShowSent()
    {
        if (_sentFile == null || !File.Exists(_sentFile)) return false;
        Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = false, Arguments = "/select,\"" + _sentFile + "\"" });
        return true;
    }
}
