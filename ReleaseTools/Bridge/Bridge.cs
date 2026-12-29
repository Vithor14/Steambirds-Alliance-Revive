using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace SteambirdsReleaseTools;

// Messages with the page: it sends { id, cmd, args } and gets { type: "reply", id, ok, data | error }; the program sends
// { type: "event", name, data } on its own. Only the commands of Bridge.Commands.cs exist.
internal sealed partial class Bridge : IDisposable
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly MainForm _form;
    private readonly CoreWebView2 _web;
    private readonly AppPaths _paths;
    private readonly AppSettings _settings;
    private readonly ScriptRunner _runner;
    private readonly RunHistory _history;
    private readonly Differences _differences;
    private readonly Setups _setups;
    private readonly Defaults _defaults;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 100 };
    private string _sentRun = "";
    private long _sentVersion = -1;
    private int _sentLines, _ticks;
    private readonly HashSet<IntPtr> _windowsShown = [];

    public Bridge(MainForm form, CoreWebView2 web, AppPaths paths, AppSettings settings, ScriptRunner runner, RunHistory history)
    {
        _form = form;
        _web = web;
        _paths = paths;
        _settings = settings;
        _runner = runner;
        _history = history;
        _setups = new Setups(paths);
        _differences = new Differences(paths, settings, new ContentEngine(paths, settings), _setups);
        _defaults = new Defaults(paths, _setups);
        StartVideos();
        StartPublishing();
        _web.WebMessageReceived += Received;
        _runner.Finished += OnFinished;
        _timer.Tick += (_, _) => Pump();
        _timer.Start();
    }

    private async void Received(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!e.Source.StartsWith("https://releasetools.local/", StringComparison.OrdinalIgnoreCase)) return;
        int id = 0;
        try
        {
            using var message = JsonDocument.Parse(e.WebMessageAsJson);
            var root = message.RootElement;
            id = root.GetProperty("id").GetInt32();
            var command = root.GetProperty("cmd").GetString() ?? "";
            var args = root.TryGetProperty("args", out var a) ? a.Clone() : default;
            var data = await Handle(command, args);
            Post(new { type = "reply", id, ok = true, data });
        }
        catch (Exception ex)
        {
            Post(new { type = "reply", id, ok = false, error = ex.Message });
        }
    }

    private void Post(object message)
    {
        try { _web.PostWebMessageAsJson(JsonSerializer.Serialize(message, Json)); }
        catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException) { }
    }

    private void Event(string name, object? data) => Post(new { type = "event", name, data });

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

    public void Dispose()
    {
        _timer.Dispose();
        _runner.Finished -= OnFinished;
        StopVideos();
        StopPublishing();
    }
}
