using System.Text.Json.Nodes;
using SteambirdsReleaseTools.Ai;

namespace SteambirdsReleaseTools.Videos;

// The close looks asked for (CloseLook.cs): one request for each part, at several frames a second, with the unit's game
// sheet and photos and, when the project has one, the original script of the game.
internal sealed partial class Reader
{
    private CloseStore _closeUps = null!;
    private Dossiers _dossiers = null!;
    private volatile string? _asking;   // the unit whose request is out

    public event Action<string>? CloseUpDone;   // unit id

    public void UseCloseUps(CloseStore store, Dossiers dossiers)
    {
        _closeUps = store;
        _dossiers = dossiers;
    }

    public void LookClose(CloseLook look)
    {
        Unhalt();
        _closeUps.Save(look);
        _store.Change(lib =>
        {
            lib.CloseUps.Remove(look.Unit);
            lib.CloseUps.Add(look.Unit);
            lib.ClosingUp = true;
        });
        Wake();
    }

    // The request being read is left to finish (its tokens are spent anyway); what it brings is kept.
    public void CancelCloseUp(string unit)
    {
        _store.Change(lib => lib.CloseUps.Remove(unit));
        if (_asking != unit) KeepEarlier(unit, "");
        Wake();
    }

    // The video of the next request of a close look, else null when the job has nothing left to do.
    private VideoEntry? CloseVideo(CloseLook look) => look.Next is { } next ? _store.Find(next.Video) : null;

    private async Task<StepResult> StepCloseUp(CloseLook look, VideoEntry video, string key, CancellationToken stop)
    {
        var part = look.Next!;
        var config = _store.Config;
        config.Model = look.Model;          // a copy: the settings stay as they are
        Progress("closeup", (double)look.Results.Count / look.Parts.Count);
        CheckLimits(video, part.B - part.A, config);

        var dossier = _dossiers.Of(look.Unit);
        var input = new JsonArray();
        var photos = 0;
        foreach (var (unit, what) in dossier.Summons.Take(4).Select(u => (u, "It can summon")).Prepend((dossier.Unit, "The enemy to watch")))
        {
            var file = _units.PictureFile(unit.Art);
            if (!File.Exists(file)) continue;
            input.Add(TextPart($"{what}: {unit.Label} ({unit.Id}), seen from above pointing up:"));
            input.Add(new JsonObject { ["type"] = "image", ["data"] = Convert.ToBase64String(File.ReadAllBytes(file)), ["mime_type"] = "image/png", ["resolution"] = "medium" });
            photos++;
        }
        var sheet = _dossiers.Sheet(dossier);
        input.Add(TextPart(sheet));
        var script = dossier.Originals.FirstOrDefault() is { } original ? File.ReadAllText(original.Path) : null;
        if (script != null) input.Add(TextPart("The original server script of an older version of the game, to compare with:\n" + script));
        input.Add(await VideoPart(video, key, part.A, part.B, 1.0 / look.Fps, "high", stop));
        var prompt = Prompts.Close(dossier.Unit.Label, part.A, part.B, look.Fps, look.Language, script != null);
        input.Add(TextPart(prompt));

        var expect = new Expected(CloseLook.Tokens(part.B - part.A, look.Fps) + photos * 560 + (sheet.Length + (script?.Length ?? 0) + prompt.Length) / 4, 5000);
        Pace(expect.Input, config);
        var sent = DateTime.UtcNow;
        GeminiAnswer answer;
        _asking = look.Unit;
        try { answer = await _gemini.Ask(key, ModelId(config.Model), Prompts.CloseSystem, input, Prompts.CloseSchema(script != null), 32768, "low", stop); }
        finally { _asking = null; }
        Spend(video, null, part.B - part.A, answer, config, expect, sent);

        // The job may have been deleted while the request was out: then nothing comes back.
        var kept = _closeUps.Load(look.Unit);
        if (kept == null || kept.Asked != look.Asked) return StepResult.Read;
        look = kept;
        look.Usage.VideoSeconds += part.B - part.A;
        look.Usage.InputTokens += answer.Usage.Input;
        look.Usage.OutputTokens += answer.Usage.Output;
        look.Usage.Requests++;
        if (config.Plan != "free")
        {
            var (priceIn, priceOut) = Price(config.Model);
            look.Usage.Spend += (answer.Usage.Input * priceIn + answer.Usage.Output * priceOut) / 1_000_000;
        }
        if (answer.Cut) throw new InvalidOperationException(Strings.T("Google's answer was cut at the size limit."));
        look.Results.Add(CloseLook.Parse(answer.Text, part));
        look.Earlier = null;
        look.Error = "";
        if (look.Complete) look.Finished = DateTime.Now;
        _closeUps.Save(look);
        Progress("closeup", (double)look.Results.Count / look.Parts.Count);
        return look.Complete ? StepResult.Read : StepResult.More;
    }

    // Done, or given up: it leaves the list, and an error stays with the job to be shown.
    private void FinishCloseUp(string unit, string problem)
    {
        _store.Change(lib => lib.CloseUps.Remove(unit));
        if (problem.Length == 0) CloseUpDone?.Invoke(unit);
        else if (!KeepEarlier(unit, problem) && _closeUps.Load(unit) is { } look)
        {
            look.Error = problem;
            _closeUps.Save(look);
        }
    }

    // A run that watched nothing gives way to the report before it.
    private bool KeepEarlier(string unit, string problem)
    {
        if (_closeUps.Load(unit) is not { Results.Count: 0, Earlier: { } earlier }) return false;
        earlier.Error = problem;
        _closeUps.Save(earlier);
        return true;
    }
}
