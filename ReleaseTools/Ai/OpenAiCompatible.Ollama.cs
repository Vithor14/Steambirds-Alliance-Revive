using System.Drawing;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SteambirdsReleaseTools.Ai;

// Ollama, on this PC, through its own API: the one like OpenAI's cannot say how big the context is, and on a graphics card
// of 8 GB Ollama gives 4096 tokens, where a request with photo sheets and frames is cut without a word.
internal sealed partial class OpenAiCompatible
{
    // The context a request needs: its pictures (about a token for each square of 32 by 32 pixels), its words and room for
    // the answer, in steps of 4096 and never under 8192. No more than needed, since it takes the graphics card's memory.
    public static int ContextFor(string system, IReadOnlyList<AiPart> parts, int maxTokens)
    {
        var tokens = system.Length / 3 + Math.Min(maxTokens, 3000);
        foreach (var part in parts)
        {
            if (part.Picture == null) { tokens += part.Text.Length / 3; continue; }
            using var image = Image.FromStream(new MemoryStream(part.Picture), false, false);
            tokens += (image.Width + 31) / 32 * ((image.Height + 31) / 32);
        }
        return Math.Max(8192, (tokens + 4095) / 4096 * 4096);
    }

    public async Task<AiAnswer> AskOllama(string url, string model, string system, IReadOnlyList<AiPart> parts, int maxTokens,
        int context, CancellationToken stop)
    {
        var messages = new JsonArray(new JsonObject { ["role"] = "system", ["content"] = system });
        // Each text and each picture is a message of its own, in order, so a frame stays with its label.
        foreach (var part in parts)
            messages.Add((JsonNode)(part.Picture == null
                ? new JsonObject { ["role"] = "user", ["content"] = part.Text }
                : new JsonObject { ["role"] = "user", ["content"] = "", ["images"] = new JsonArray((JsonNode)Convert.ToBase64String(part.Picture)) }));
        var body = new JsonObject
        {
            ["model"] = model,
            ["messages"] = messages,
            ["stream"] = false,
            ["format"] = "json",
            ["think"] = false,          // a model that thinks first takes many times longer
            ["options"] = new JsonObject { ["temperature"] = 0, ["num_ctx"] = context, ["num_predict"] = maxTokens },
        };
        var address = OllamaRoot(url) + "/api/chat";
        int status;
        string text;
        TimeSpan? wait;
        try { (status, text, wait) = await Send(HttpMethod.Post, address, "", body.ToJsonString(), stop); }
        catch (AiException ex) when (ex.Problem == AiProblem.Network)
        {
            throw new AiException(AiProblem.Network, ex.Message + " " + Strings.T("Is Ollama open?"));
        }
        if (status == 400 && text.Contains("think", StringComparison.OrdinalIgnoreCase))
        {
            body.Remove("think");
            (status, text, wait) = await Send(HttpMethod.Post, address, "", body.ToJsonString(), stop);
        }
        if (status == 404 && text.Contains("not found", StringComparison.OrdinalIgnoreCase))
            throw new AiException(AiProblem.Request, string.Format(Strings.T("Ollama does not have {0}: download it with \"ollama pull {0}\"."), model));
        if (status is < 200 or > 299) throw Failure(status, text, wait);
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            var answer = root.TryGetProperty("message", out var message) && message.TryGetProperty("content", out var said)
                && said.ValueKind == JsonValueKind.String ? said.GetString()! : "";
            var cut = root.TryGetProperty("done_reason", out var reason) && reason.ValueKind == JsonValueKind.String && reason.GetString() == "length";
            return new AiAnswer(answer, Count(root, "prompt_eval_count"), Count(root, "eval_count"), cut);
        }
        catch (JsonException)
        {
            throw new AiException(AiProblem.Server, Strings.T("The service's answer is not the data that was asked."));
        }
    }

    // The models downloaded in Ollama, the ones that take pictures first.
    public async Task<List<ServiceModel>> OllamaModels(string url, CancellationToken stop)
    {
        var root = OllamaRoot(url);
        var (status, text, wait) = await Send(HttpMethod.Get, root + "/api/tags", "", null, stop);
        if (status is < 200 or > 299) throw Failure(status, text, wait);
        try
        {
            var list = new List<ServiceModel>();
            using var tags = JsonDocument.Parse(text);
            if (!tags.RootElement.TryGetProperty("models", out var models) || models.ValueKind != JsonValueKind.Array) return list;
            foreach (var model in models.EnumerateArray())
            {
                if (!model.TryGetProperty("name", out var name) || name.GetString() is not { Length: > 0 } id) continue;
                var shown = await Send(HttpMethod.Post, root + "/api/show", "", new JsonObject { ["model"] = id }.ToJsonString(), stop);
                bool? vision = null;
                if (shown.Status == 200)
                {
                    using var about = JsonDocument.Parse(shown.Text);
                    if (about.RootElement.TryGetProperty("capabilities", out var can) && can.ValueKind == JsonValueKind.Array)
                        vision = can.EnumerateArray().Any(c => c.ValueKind == JsonValueKind.String && c.GetString() == "vision");
                }
                list.Add(new ServiceModel(id, vision, Count(model, "size")));
            }
            return list.OrderByDescending(m => m.Vision == true).ThenBy(m => m.Id, StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch (JsonException)
        {
            throw new AiException(AiProblem.Server, Strings.T("The service's answer is not the data that was asked."));
        }
    }

    private static long Count(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt64() : 0;

    // The address of Ollama itself: the one of its OpenAI side, with /v1, is taken too.
    private static string OllamaRoot(string url)
    {
        url = url.TrimEnd('/');
        return url.EndsWith("/v1", StringComparison.OrdinalIgnoreCase) ? url[..^3] : url;
    }
}
