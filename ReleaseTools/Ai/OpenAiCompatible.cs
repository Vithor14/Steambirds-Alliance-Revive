using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SteambirdsReleaseTools.Ai;

// A model a service offers, whether it takes pictures (null: the service does not say) and its size on this PC in bytes
// (0 for one online).
internal sealed record ServiceModel(string Id, bool? Vision, long Size = 0);

// The "chat completions" API that many services share, with the pictures sent inside the request. The address and the key
// come from the settings. Ollama has its own side (OpenAiCompatible.Ollama.cs).
internal sealed partial class OpenAiCompatible : IDisposable
{
    // A local model on a small graphics card may take minutes for one request.
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(15) };
    private readonly HashSet<(string Url, string Model)> _plain = [];   // refused "response_format": not sent again while open

    public async Task<AiAnswer> Ask(string url, string key, string model, string system, IReadOnlyList<AiPart> parts, int maxTokens,
        CancellationToken stop)
    {
        var content = new JsonArray(parts.Select(p => p.Picture == null
            ? (JsonNode)new JsonObject { ["type"] = "text", ["text"] = p.Text }
            : new JsonObject { ["type"] = "image_url", ["image_url"] = new JsonObject { ["url"] = $"data:{p.Mime};base64,{Convert.ToBase64String(p.Picture)}" } }).ToArray());
        var body = new JsonObject
        {
            ["model"] = model,
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = system },
                new JsonObject { ["role"] = "user", ["content"] = content }),
            ["temperature"] = 0,
            ["max_tokens"] = maxTokens,
        };
        if (!_plain.Contains((url, model))) body["response_format"] = new JsonObject { ["type"] = "json_object" };
        var (status, text, wait) = await Send(HttpMethod.Post, Join(url, "chat/completions"), key, body.ToJsonString(), stop);
        // Not every service or model knows it: the request goes again without it (it asks for JSON in words too).
        if (status == 400 && body.ContainsKey("response_format") && text.Contains("response_format", StringComparison.OrdinalIgnoreCase))
        {
            _plain.Add((url, model));
            body.Remove("response_format");
            (status, text, wait) = await Send(HttpMethod.Post, Join(url, "chat/completions"), key, body.ToJsonString(), stop);
        }
        if (status is < 200 or > 299) throw Failure(status, text, wait);

        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (!root.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
                throw new AiException(AiProblem.Server, ErrorOf(text) ?? Strings.T("The service answered nothing."));
            var choice = choices[0];
            var answer = new StringBuilder();
            if (choice.TryGetProperty("message", out var message) && message.TryGetProperty("content", out var said))
            {
                if (said.ValueKind == JsonValueKind.String) answer.Append(said.GetString());
                else if (said.ValueKind == JsonValueKind.Array)
                    foreach (var piece in said.EnumerateArray())
                        if (piece.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String) answer.Append(t.GetString());
            }
            long input = 0, output = 0;
            if (root.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
            {
                if (usage.TryGetProperty("prompt_tokens", out var i) && i.ValueKind == JsonValueKind.Number) input = i.GetInt64();
                if (usage.TryGetProperty("completion_tokens", out var o) && o.ValueKind == JsonValueKind.Number) output = o.GetInt64();
            }
            var cut = choice.TryGetProperty("finish_reason", out var reason) && reason.ValueKind == JsonValueKind.String && reason.GetString() == "length";
            return new AiAnswer(answer.ToString(), input, output, cut);
        }
        catch (JsonException)
        {
            throw new AiException(AiProblem.Server, Strings.T("The service's answer is not the data that was asked."));
        }
    }

    // The models of a service: this API only gives their names.
    public async Task<List<ServiceModel>> Models(string url, string key, CancellationToken stop)
    {
        var (status, text, wait) = await Send(HttpMethod.Get, Join(url, "models"), key, null, stop);
        if (status is < 200 or > 299) throw Failure(status, text, wait);
        try
        {
            using var doc = JsonDocument.Parse(text);
            var list = new List<ServiceModel>();
            if (doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
                foreach (var model in data.EnumerateArray())
                    if (model.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                        list.Add(new ServiceModel(id.GetString()!, null));
            return list.OrderBy(m => m.Id, StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch (JsonException)
        {
            throw new AiException(AiProblem.Server, Strings.T("The service's answer is not the data that was asked."));
        }
    }

    private async Task<(int Status, string Text, TimeSpan? Wait)> Send(HttpMethod method, string address, string key, string? body, CancellationToken stop)
    {
        try
        {
            using var request = new HttpRequestMessage(method, address);
            if (key.Length > 0) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            if (body != null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            using var response = await _http.SendAsync(request, stop);
            var text = await response.Content.ReadAsStringAsync(stop);
            var retry = response.Headers.RetryAfter;
            var wait = retry?.Delta ?? (retry?.Date is { } date ? date - DateTimeOffset.Now : (TimeSpan?)null);
            return ((int)response.StatusCode, text, wait);
        }
        catch (HttpRequestException ex)
        {
            throw new AiException(AiProblem.Network, string.Format(Strings.T("The service at {0} cannot be reached: {1}"), address, ex.Message));
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            throw new AiException(AiProblem.Network, string.Format(Strings.T("The service at {0} did not answer in time."), address));
        }
        catch (UriFormatException)
        {
            throw new AiException(AiProblem.Request, string.Format(Strings.T("This is not an address: {0}"), address));
        }
    }

    private static string Join(string url, string path) => url.TrimEnd('/') + "/" + path;

    private static AiException Failure(int status, string text, TimeSpan? wait)
    {
        var said = ErrorOf(text) ?? (text.Length > 300 ? text[..300] : text);
        var message = string.Format(Strings.T("The service answered {0}: {1}"), status, said);
        // Too many pictures for one request: by its size, by the model's context or by the tokens a minute of the plan.
        if (status == 413 || status is 400 or 429 && TooBig.Any(word => said.Contains(word, StringComparison.OrdinalIgnoreCase)))
            return new AiException(AiProblem.TooBig, message);
        return status switch
        {
            401 or 403 => new AiException(AiProblem.Key, message),
            429 => new AiException(AiProblem.Busy, message, wait ?? TimeSpan.FromSeconds(60)),
            >= 500 => new AiException(AiProblem.Server, message),
            _ => new AiException(AiProblem.Request, message),
        };
    }

    private static readonly string[] TooBig = ["too large", "reduce your message", "context length", "context_length", "maximum context"];

    // {"error": {"message": "..."}} or {"error": "..."}
    private static string? ErrorOf(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("error", out var error)) return null;
            if (error.ValueKind == JsonValueKind.String) return error.GetString();
            return error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
        }
        catch (JsonException) { return null; }
    }

    public void Dispose() => _http.Dispose();
}
