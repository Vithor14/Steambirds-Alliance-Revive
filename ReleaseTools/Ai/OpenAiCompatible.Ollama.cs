using System.Drawing;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SteambirdsReleaseTools.Ai;

// Ollama, on this PC, through its own API: the one like OpenAI's cannot say how big the context is, and on a graphics card
// of 8 GB Ollama gives 4096 tokens, where a request with photo sheets and frames is cut without a word.
internal sealed partial class OpenAiCompatible
{
    // The context of every request. On a card of 8 GB all of qwen3-vl 8b fits it (with 12288, part of the model runs on the
    // processor, several times slower), so it is never grown: a request too big for it has to carry less.
    private const int LocalContext = 8192;
    // The most an answer takes, plus as much for each picture of the request: a small model sometimes runs in circles, and
    // this stops it. A real answer about one frame takes well under this.
    private const int LocalAnswer = 300;
    // How long the model stays on the graphics card after a request.
    private const string LocalKeep = "2m";

    // "usable": whether an answer is one the caller can take; null takes any.
    public async Task<AiAnswer> AskOllama(string url, string model, string system, IReadOnlyList<AiPart> parts, int maxTokens,
        CancellationToken stop, Func<string, bool>? usable = null)
    {
        var room = LocalContext - TokensOf(system, parts) - 200;
        if (room < 600) throw new AiException(AiProblem.TooBig, Strings.T("This request does not fit the model's context: use fewer pictures in a request."));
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
            ["keep_alive"] = LocalKeep,
        };
        var root = OllamaRoot(url);
        var most = Math.Min(Math.Min(maxTokens, room), LocalAnswer * (1 + parts.Count(p => p.Picture != null)));

        // Not a temperature of 0: there a small model goes round in circles far more often.
        var answer = await Chat(root, model, body, 0.6, most, stop);
        // It went on until the end of its room, or said what cannot be used: asked once more, it usually answers.
        if (answer.Cut || usable?.Invoke(answer.Text) == false)
        {
            var again = await Chat(root, model, body, 1.0, most, stop);
            answer = again with { Input = answer.Input + again.Input, Output = answer.Output + again.Output };
        }
        var share = await OffTheCard(root, model, stop);
        return share.Length > 0 ? answer with { Note = answer.Note.Length > 0 ? answer.Note + " " + share : share } : answer;
    }

    private async Task<AiAnswer> Chat(string root, string model, JsonObject body, double temperature, int most, CancellationToken stop)
    {
        body["options"] = new JsonObject { ["temperature"] = temperature, ["top_p"] = 0.8, ["num_ctx"] = LocalContext, ["num_predict"] = most };
        var address = root + "/api/chat";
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
            var reply = doc.RootElement;
            string Said(string name) => reply.TryGetProperty("message", out var message) && message.TryGetProperty(name, out var said)
                && said.ValueKind == JsonValueKind.String ? said.GetString()! : "";
            var answer = Said("content");
            var thought = Said("thinking").Length > 0;     // it thought although it was asked not to
            if (thought && answer.Trim().Length == 0)
                throw new AiException(AiProblem.Request, string.Format(Strings.T("{0} thinks before it answers and had no room left to answer: use a version that does not think, such as qwen3-vl:8b-instruct."), model));
            var cut = reply.TryGetProperty("done_reason", out var reason) && reason.ValueKind == JsonValueKind.String && reason.GetString() == "length";
            return new AiAnswer(answer, Count(reply, "prompt_eval_count"), Count(reply, "eval_count"), cut,
                thought ? string.Format(Strings.T("{0} thinks before it answers, which is many times slower: use a version that does not think, such as qwen3-vl:8b-instruct."), model) : "");
        }
        catch (JsonException)
        {
            throw new AiException(AiProblem.Server, Strings.T("The service's answer is not the data that was asked."));
        }
    }

    // The tokens a request takes: its words and its pictures. The models of the Qwen family take 1024 for a picture at least.
    private static int TokensOf(string system, IReadOnlyList<AiPart> parts)
    {
        var tokens = system.Length / 3;
        foreach (var part in parts)
        {
            if (part.Picture == null) { tokens += part.Text.Length / 3; continue; }
            using var image = Image.FromStream(new MemoryStream(part.Picture), false, false);
            tokens += Math.Max(1024, (image.Width + 31) / 32 * ((image.Height + 31) / 32));
        }
        return tokens;
    }

    // What to tell when the model does not fit the graphics card: the rest of it runs on the processor. Empty when it all
    // fits, or Ollama does not say.
    private async Task<string> OffTheCard(string root, string model, CancellationToken stop)
    {
        try
        {
            var (status, text, _) = await Send(HttpMethod.Get, root + "/api/ps", "", null, stop);
            if (status != 200) return "";
            using var doc = JsonDocument.Parse(text);
            if (!doc.RootElement.TryGetProperty("models", out var loaded) || loaded.ValueKind != JsonValueKind.Array) return "";
            foreach (var one in loaded.EnumerateArray())
            {
                if (!one.TryGetProperty("name", out var name) || (name.GetString() != model && name.GetString() != model + ":latest")) continue;
                long size = Count(one, "size"), card = Count(one, "size_vram");
                return size <= 0 || card >= size * 0.98 ? ""
                    : string.Format(Strings.T("Only {1}% of {0} is on the graphics card: the rest runs on the processor, several times slower. Use a smaller model."), model, card * 100 / size);
            }
        }
        catch (Exception ex) when (ex is JsonException or AiException) { }     // only something to tell: the answer counts
        return "";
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
