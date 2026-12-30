namespace SteambirdsReleaseTools;

// What only the maintainer's window has: the scripts and their console, and a question before closing on one that runs.
internal sealed partial class MainForm
{
    private RunHistory _history = null!;
    private ScriptRunner _runner = null!;

    partial void CreateTools()
    {
        _history = new RunHistory(_paths.RunHistory, _paths.Logs);
        _runner = new ScriptRunner(_paths, _settings, _history);
    }

    partial void BridgeCreated(Bridge bridge) => bridge.StartTools(_runner, _history);

    partial void ClosingQuestion(ref string? question)
    {
        question = _runner.Busy
            ? Strings.T("A script is still running: {0}. Closing stops it. Close anyway?").Replace("{0}", Strings.T(_runner.Current!.Script.Title))
            : _bridge?.JobRunning != true ? null
            : _bridge.JobKind == "publish"
                ? Strings.T("The release is being published. Closing now can leave it half done. Close anyway?")
                : Strings.T("The publish screen is still working. Closing stops it. Close anyway?");
    }

    partial void StopTools() => _runner.Stop();
}
