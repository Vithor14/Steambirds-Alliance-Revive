namespace SteambirdsReleaseTools;

// The maintainer's screens: the scripts (their output and windows), the differences, the defaults and publishing.
internal sealed partial class Bridge
{
    private ScriptRunner _runner = null!;
    private RunHistory _history = null!;
    private Differences _differences = null!;
    private ContentEngine _content = null!;
    private Setups _setups = null!;
    private Defaults _defaults = null!;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 100 };
    private string _sentRun = "";
    private long _sentVersion = -1;
    private int _sentLines, _ticks;
    private readonly HashSet<IntPtr> _windowsShown = [];

    public void StartTools(ScriptRunner runner, RunHistory history)
    {
        _runner = runner;
        _history = history;
        _setups = new Setups(_paths);
        _content = new ContentEngine(_paths, _settings);
        _differences = new Differences(_paths, _settings, _content, _setups);
        _defaults = new Defaults(_paths, _setups);
        StartPublishing();
        StartReceived();
        _runner.Finished += OnFinished;
        _timer.Tick += (_, _) => Pump();
        _timer.Start();
    }

    // Sends the new output of the running script and watches for the windows it opens; also the publish screen's job.
    private void Pump()
    {
        PumpJob();
        var run = _runner.Current;
        if (run == null) return;

        if (!run.Ended && ++_ticks % 5 == 0) WatchWindows(run);

        if (run.Id != _sentRun)
        {
            _sentRun = run.Id;
            _sentLines = 0;
            _sentVersion = -1;
            _windowsShown.Clear();
        }
        var version = run.Version;
        if (version == _sentVersion) return;
        _sentVersion = version;
        var update = run.Snapshot(_sentLines);
        _sentLines = update.Total;
        Event("run", update);
    }

    private void WatchWindows(ScriptRun run)
    {
        var process = run.ProcessId;
        var windows = process == 0 ? [] : Native.WindowsOf(process);
        run.SetWindow(windows.Count > 0 ? windows[0].Title : null);
        foreach (var window in windows)
        {
            if (!_windowsShown.Add(window.Handle)) continue;
            if (Native.GetForegroundWindow() == _form.Handle) Native.BringToFront(window.Handle);
            else Native.Flash(_form.Handle);
        }
    }

    private void OnFinished(ScriptRun run)
    {
        if (_form.IsDisposed || !_form.IsHandleCreated) return;
        try
        {
            _form.BeginInvoke(() =>
            {
                Pump();
                Native.Flash(_form.Handle);
                Event("history", LastRuns());
            });
        }
        catch (InvalidOperationException) { }
    }

    partial void StopTools()
    {
        _timer.Dispose();
        _inboxTimer.Dispose();
        _runner.Finished -= OnFinished;
        _content.Dispose();
        StopPublishing();
    }
}
