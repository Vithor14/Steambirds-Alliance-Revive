using System.Text.Json;
using System.Text.Json.Nodes;
using SteambirdsReleaseTools.Ai;

namespace SteambirdsReleaseTools.Videos;

// The look for cuts, before a video is read: its first minutes, with what is said in them. A video edited together from
// cuts (a guide, a montage, highlights) tells nothing that can be relied on, so it is left out. What is said goes as a
// transcript (text, cheap); where Google takes none, the sound itself goes instead.
internal sealed partial class Reader
{
    public const int CheckSeconds = 300;    // the first five minutes tell
    public const int CheckEvery = 5;        // a frame this often

    private StepResult Leave(VideoEntry video)
    {
        _store.Update(video.Id, v => v.Off = VideoEntry.Edited);
        return StepResult.LeftOut;
    }

    private async Task<CutCheck> CheckCuts(VideoEntry video, string key, VideoConfig config, CancellationToken stop)
    {
        Progress("check", 0);
        var to = Math.Min(video.Duration, CheckSeconds);
        var layer = _store.Hearing == "audio" ? "audio" : "transcript";
        CutCheck found;
        try { found = await AskCuts(video, key, config, to, layer, stop); }
        catch (GeminiException ex) when (ex.Problem == GeminiProblem.Request && layer == "transcript")
        {
            // This model, or a video like this one, takes no transcript: the sound goes instead.
            found = await AskCuts(video, key, config, to, "audio", stop);
            Hearing("audio");
            return found;
        }
        if (layer != "transcript" || _store.Hearing == "transcript") return found;
        if (found.Talk != "none") Hearing("transcript");
        else
        {
            // A transcript that never arrived looks like silence: until one has come back with words, the sound settles it.
            var heard = await AskCuts(video, key, config, to, "audio", stop);
            heard.Tokens += found.Tokens;
            if (heard.Talk != "none") Hearing("audio");
            found = heard;
        }
        return found;
    }

    private void Hearing(string how) => _store.Change(lib => lib.Hearing = how);

    private async Task<CutCheck> AskCuts(VideoEntry video, string key, VideoConfig config, double to, string layer, CancellationToken stop)
    {
        CheckLimits(video, to, config);
        var input = new JsonArray();
        input.Add(await VideoPart(video, key, 0, to, CheckEvery, "low", stop, "frames", layer));
        var prompt = Prompts.Cuts(video.Title, to, CheckEvery, Strings.All.Count > 0 ? "Brazilian Portuguese" : "English");
        input.Add(TextPart(prompt));
        var frames = (int)Math.Ceiling(to / CheckEvery);
        var said = (long)(to * (layer == "audio" ? 32 : 3));
        var expected = new Expected(frames * FrameTokens("low") + said + (Prompts.CutSystem.Length + prompt.Length) / 4, 200);
        Pace(expected.Input, config);
        var sent = DateTime.UtcNow;
        var answer = await _gemini.Ask(key, ModelId(config.Model), Prompts.CutSystem, input, Prompts.CutSchema(), 4000, "low", stop);
        Spend(video, null, to, answer, config, expected, sent);

        using var doc = Parse(answer);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("cuts", out var cuts) || cuts.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new InvalidOperationException(Strings.T("Google did not say whether the video has cuts."));
        return new CutCheck
        {
            Cuts = cuts.GetBoolean(),
            Talk = TextOf(root, "talk") is "live" or "narration" ? TextOf(root, "talk") : "none",
            Why = TextOf(root, "why").Trim(),
            Quotes = LinesOf(root, "quotes").Take(4).ToList(),
            At = DateTime.Now,
            Tokens = answer.Usage.Input + answer.Usage.Output,
        };
    }
}
