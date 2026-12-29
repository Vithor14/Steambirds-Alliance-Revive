using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SteambirdsReleaseTools.Ai;

// Why a request failed, which decides what the queue does next: wrong key (stop), too fast (wait a little), the day's
// quota (wait for the next day), a server or network problem (try again), or a request Google refused (give up on it).
internal enum GeminiProblem { Key, Minute, Day, Server, Network, Request }

internal sealed class GeminiException(GeminiProblem problem, string message, TimeSpan? wait = null) : Exception(message)
{
    public GeminiProblem Problem { get; } = problem;
    public TimeSpan? Wait { get; } = wait;
}

internal sealed record GeminiUsage(long Input, long Output, long VideoInput);

// The JSON text of the answer; Cut when it stopped at the size limit.
internal sealed record GeminiAnswer(string Text, GeminiUsage Usage, bool Cut);

// The Gemini API (Interactions) and its file upload, over plain HTTP. Requests ask Google not to keep them ("store": false).
internal sealed class Gemini : IDisposable
{
    public const string DefaultBase = "https://generativelanguage.googleapis.com";

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(10) };

    public Gemini() => Base = LocalOverride("RELEASE_TOOLS_GEMINI") ?? DefaultBase;

    public string Base { get; }

    // For testing with a stand-in server: only an address on this PC is accepted, so a key can never go anywhere else.
    public static string? LocalOverride(string variable)
    {
        var value = Environment.GetEnvironmentVariable(variable);
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.IsLoopback && uri.Scheme is "http" or "https"
            ? uri.GetLeftPart(UriPartial.Authority)
            : null;
    }

    public async Task<GeminiAnswer> Ask(string key, string model, string system, JsonArray input, JsonNode schema,
        int maxTokens, string thinking, CancellationToken stop)
    {
        var body = new JsonObject
        {
            ["model"] = model,
            ["system_instruction"] = system,
            ["input"] = input.DeepClone(),
            ["response_format"] = new JsonObject { ["type"] = "text", ["mime_type"] = "application/json", ["schema"] = schema.DeepClone() },
            ["generation_config"] = new JsonObject { ["max_output_tokens"] = maxTokens, ["thinking_level"] = thinking },
            ["store"] = false,
        };
        using var request = Request(HttpMethod.Post, Base + "/v1beta/interactions", key);
        request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        var (response, text) = await Send(request, stop);
        using (response)
        {
            if (!response.IsSuccessStatusCode) throw Failure(response, text);
        }

        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;
        var status = TextOf(root, "status");
        if (status is "failed" or "cancelled")
            throw new GeminiException(GeminiProblem.Request, FirstError(root) ?? string.Format(Strings.T("Google did not finish the request ({0})."), status));

        var answer = new StringBuilder();
        if (root.TryGetProperty("steps", out var steps) && steps.ValueKind == JsonValueKind.Array)
            foreach (var step in steps.EnumerateArray())
            {
                if (TextOf(step, "type") != "model_output" || !step.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array) continue;
                foreach (var part in content.EnumerateArray())
                    if (TextOf(part, "type") == "text") answer.Append(TextOf(part, "text"));
            }

        long sent = 0, output = 0, video = 0;
        if (root.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
        {
            sent = Number(usage, "total_input_tokens");
            output = Number(usage, "total_output_tokens") + Number(usage, "total_thought_tokens");
            if (usage.TryGetProperty("input_tokens_by_modality", out var by) && by.ValueKind == JsonValueKind.Array)
                foreach (var item in by.EnumerateArray())
                    if (TextOf(item, "modality").Equals("video", StringComparison.OrdinalIgnoreCase)) video += Number(item, "tokens");
        }
        return new GeminiAnswer(Unfence(answer.ToString()), new GeminiUsage(sent, output, video), status == "incomplete");
    }

    // Asks for the model's description: free, and it says whether the key is good.
    public async Task Check(string key, string model, CancellationToken stop)
    {
        using var request = Request(HttpMethod.Get, Base + "/v1beta/models/" + model, key);
        var (response, text) = await Send(request, stop);
        using (response)
        {
            if (!response.IsSuccessStatusCode) throw Failure(response, text);
        }
    }

    // --- your own video files ---------------------------------------------------------------------------

    public async Task<(string Name, string Uri, string Mime)> Upload(string key, string file, CancellationToken stop)
    {
        var mime = Path.GetExtension(file).ToLowerInvariant() switch
        {
            ".mp4" or ".m4v" => "video/mp4",
            ".mkv" => "video/x-matroska",
            ".webm" => "video/webm",
            ".mov" => "video/quicktime",
            ".avi" => "video/x-msvideo",
            _ => throw new GeminiException(GeminiProblem.Request, Strings.T("This kind of video file cannot be sent: use mp4, mkv, webm, mov or avi.")),
        };
        var length = new FileInfo(file).Length;
        string uploadUrl;
        using (var start = Request(HttpMethod.Post, Base + "/upload/v1beta/files", key))
        {
            start.Headers.Add("X-Goog-Upload-Protocol", "resumable");
            start.Headers.Add("X-Goog-Upload-Command", "start");
            start.Headers.Add("X-Goog-Upload-Header-Content-Length", length.ToString());
            start.Headers.Add("X-Goog-Upload-Header-Content-Type", mime);
            start.Content = new StringContent(new JsonObject { ["file"] = new JsonObject { ["display_name"] = Path.GetFileName(file) } }.ToJsonString(), Encoding.UTF8, "application/json");
            var (response, text) = await Send(start, stop);
            using (response)
            {
                if (!response.IsSuccessStatusCode) throw Failure(response, text);
                uploadUrl = response.Headers.TryGetValues("x-goog-upload-url", out var values) ? values.First() : "";
            }
        }
        if (!Uri.TryCreate(uploadUrl, UriKind.Absolute, out var target) || !target.AbsoluteUri.StartsWith(Base, StringComparison.OrdinalIgnoreCase))
            throw new GeminiException(GeminiProblem.Server, Strings.T("Google did not say where to send the file."));

        JsonElement info;
        await using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (var send = new HttpRequestMessage(HttpMethod.Post, target))
        {
            send.Headers.Add("X-Goog-Upload-Offset", "0");
            send.Headers.Add("X-Goog-Upload-Command", "upload, finalize");
            send.Content = new StreamContent(stream);
            send.Content.Headers.ContentLength = length;
            var (response, text) = await Send(send, stop);
            using (response)
            {
                if (!response.IsSuccessStatusCode) throw Failure(response, text);
            }
            using var doc = JsonDocument.Parse(text);
            info = doc.RootElement.GetProperty("file").Clone();
        }

        var name = TextOf(info, "name");
        // Google prepares the video before it can be read.
        for (int attempt = 0; TextOf(info, "state") == "PROCESSING" && attempt < 360; attempt++)
        {
            await Task.Delay(TimeSpan.FromSeconds(5), stop);
            using var request = Request(HttpMethod.Get, Base + "/v1beta/" + name, key);
            var (response, text) = await Send(request, stop);
            using (response)
            {
                if (!response.IsSuccessStatusCode) throw Failure(response, text);
            }
            using var doc = JsonDocument.Parse(text);
            info = doc.RootElement.Clone();
        }
        if (TextOf(info, "state") != "ACTIVE") throw new GeminiException(GeminiProblem.Request, Strings.T("Google could not prepare the video file."));
        return (name, TextOf(info, "uri"), mime);
    }

    public async Task Delete(string key, string name, CancellationToken stop)
    {
        using var request = Request(HttpMethod.Delete, Base + "/v1beta/" + name, key);
        var (response, _) = await Send(request, stop);
        response.Dispose();
    }

    public void Dispose() => _http.Dispose();

    private static HttpRequestMessage Request(HttpMethod method, string url, string key)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Add("x-goog-api-key", key);
        return request;
    }

    private async Task<(HttpResponseMessage Response, string Text)> Send(HttpRequestMessage request, CancellationToken stop)
    {
        try
        {
            var response = await _http.SendAsync(request, stop);
            return (response, await response.Content.ReadAsStringAsync(stop));
        }
        catch (HttpRequestException ex)
        {
            throw new GeminiException(GeminiProblem.Network, ex.InnerException?.Message ?? ex.Message);
        }
        catch (TaskCanceledException) when (!stop.IsCancellationRequested)
        {
            throw new GeminiException(GeminiProblem.Network, Strings.T("Google took too long to answer."));
        }
    }

    private static GeminiException Failure(HttpResponseMessage response, string body)
    {
        var status = (int)response.StatusCode;
        string code = "", message = "", name = "";
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement[0] : doc.RootElement;
            if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
            {
                code = error.TryGetProperty("code", out var c) ? c.ToString() : "";
                message = TextOf(error, "message");
                name = TextOf(error, "status");
            }
        }
        catch (JsonException) { }
        if (message.Length == 0) message = "HTTP " + status;

        var all = code + " " + name + " " + message;
        var wait = response.Headers.RetryAfter?.Delta;
        if (status is 401 or 403 || all.Contains("API key not valid", StringComparison.OrdinalIgnoreCase) || all.Contains("API_KEY_INVALID", StringComparison.OrdinalIgnoreCase))
            return new GeminiException(GeminiProblem.Key, message);
        if (status == (int)HttpStatusCode.TooManyRequests)
        {
            var daily = new[] { "quota_exceeded", "per day", "PerDay", "per_day", "daily" }.Any(word => all.Contains(word, StringComparison.OrdinalIgnoreCase));
            return new GeminiException(daily ? GeminiProblem.Day : GeminiProblem.Minute, message, wait);
        }
        if (status >= 500) return new GeminiException(GeminiProblem.Server, message, wait);
        return new GeminiException(GeminiProblem.Request, message);
    }

    private static string? FirstError(JsonElement root) =>
        root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Array && errors.GetArrayLength() > 0
            ? TextOf(errors[0], "message") is { Length: > 0 } message ? message : null
            : null;

    private static string Unfence(string text)
    {
        var trimmed = text.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal)) return trimmed;
        var start = trimmed.IndexOf('\n') + 1;
        var end = trimmed.LastIndexOf("```", StringComparison.Ordinal);
        return start > 0 && end > start ? trimmed[start..end].Trim() : trimmed;
    }

    private static string TextOf(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? "" : "";

    private static long Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var n) ? n : 0;
}
