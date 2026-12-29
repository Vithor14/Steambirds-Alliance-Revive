namespace SteambirdsReleaseTools.Ai;

// Why a request to an AI other than Gemini failed, which decides what happens next: a key refused or missing, too fast
// (wait and go on), a server or network problem (try again), or a request refused as it is (a model that cannot see
// pictures, a request too big): the test stops with the message.
internal enum AiProblem { Key, Busy, Server, Network, Request, TooBig }

internal sealed class AiException(AiProblem problem, string message, TimeSpan? wait = null) : Exception(message)
{
    public AiProblem Problem { get; } = problem;
    public TimeSpan? Wait { get; } = wait;
}

// One piece of a question: text, or a picture (then Text is empty).
internal sealed record AiPart(string Text, byte[]? Picture = null, string Mime = "image/jpeg");

// The text of the answer; Cut when it stopped at the size limit; Note: something to tell you about how it was answered.
internal sealed record AiAnswer(string Text, long Input, long Output, bool Cut, string Note = "");
