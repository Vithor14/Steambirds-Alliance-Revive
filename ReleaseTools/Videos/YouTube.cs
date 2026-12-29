using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using SteambirdsReleaseTools.Ai;

namespace SteambirdsReleaseTools.Videos;

internal sealed record FoundVideo(string Id, string Title, string Channel, int Duration, long Views, DateTime? Published);

// The YouTube side: the ids of links, a video's title and channel without any key (oEmbed), and the official search,
// which needs a YouTube Data key.
internal sealed class YouTube : IDisposable
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly string _web, _api;

    public YouTube()
    {
        var test = Gemini.LocalOverride("RELEASE_TOOLS_YOUTUBE");
        _web = test ?? "https://www.youtube.com";
        _api = test ?? "https://www.googleapis.com";
    }

    public static string? Id(string text)
    {
        var match = Regex.Match(text, @"(?:[?&]v=|youtu\.be/|/shorts/|/embed/|/live/)([\w-]{11})(?![\w-])");
        if (match.Success) return match.Groups[1].Value;
        match = Regex.Match(text, @"^\s*([\w-]{11})\s*$");
        return match.Success ? match.Groups[1].Value : null;
    }

    // Title and channel of a public video, or null when YouTube does not give them (private, removed).
    public async Task<(string Title, string Channel)?> Card(string id)
    {
        try
        {
            using var response = await _http.GetAsync(_web + "/oembed?format=json&url=" + Uri.EscapeDataString("https://www.youtube.com/watch?v=" + id));
            if (!response.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return (Text(doc.RootElement, "title"), Text(doc.RootElement, "author_name"));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException) { return null; }
    }

    public async Task<List<FoundVideo>> Search(string query, string key)
    {
        using var found = await Get("/youtube/v3/search?part=snippet&type=video&maxResults=25&q=" + Uri.EscapeDataString(query), key);
        var ids = found.RootElement.TryGetProperty("items", out var items)
            ? items.EnumerateArray().Select(i => i.TryGetProperty("id", out var id) ? Text(id, "videoId") : "").Where(i => i.Length > 0).ToList()
            : [];
        return ids.Count == 0 ? [] : await Details(ids, key);
    }

    // Duration, views and date of up to 50 videos at once.
    public async Task<List<FoundVideo>> Details(IReadOnlyList<string> ids, string key)
    {
        var result = new List<FoundVideo>();
        for (int i = 0; i < ids.Count; i += 50)
        {
            using var doc = await Get("/youtube/v3/videos?part=snippet,contentDetails,statistics,status&id=" + string.Join(",", ids.Skip(i).Take(50)), key);
            if (!doc.RootElement.TryGetProperty("items", out var items)) continue;
            foreach (var item in items.EnumerateArray())
            {
                // Only public videos can be read by Gemini.
                if (item.TryGetProperty("status", out var status) && Text(status, "privacyStatus") is { Length: > 0 } privacy && privacy != "public") continue;
                item.TryGetProperty("snippet", out var snippet);
                var duration = item.TryGetProperty("contentDetails", out var content) ? Seconds(Text(content, "duration")) : 0;
                long views = item.TryGetProperty("statistics", out var stats) && long.TryParse(Text(stats, "viewCount"), out var v) ? v : 0;
                DateTime? published = DateTime.TryParse(Text(snippet, "publishedAt"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var d) ? d : null;
                result.Add(new FoundVideo(Text(item, "id"), WebUtility.HtmlDecode(Text(snippet, "title")), WebUtility.HtmlDecode(Text(snippet, "channelTitle")), duration, views, published));
            }
        }
        return result;
    }

    public void Dispose() => _http.Dispose();

    // The key goes in a header, never in the address.
    private async Task<JsonDocument> Get(string path, string key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, _api + path);
        request.Headers.Add("x-goog-api-key", key);
        using var response = await _http.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        if (response.IsSuccessStatusCode) return JsonDocument.Parse(text);
        var message = "HTTP " + (int)response.StatusCode;
        try
        {
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.TryGetProperty("error", out var error) && Text(error, "message") is { Length: > 0 } m) message = m;
        }
        catch (JsonException) { }
        throw new InvalidOperationException(message);
    }

    private static int Seconds(string iso)
    {
        try { return iso.Length > 0 ? (int)XmlConvert.ToTimeSpan(iso).TotalSeconds : 0; }
        catch (FormatException) { return 0; }
    }

    private static string Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? "" : "";
}
