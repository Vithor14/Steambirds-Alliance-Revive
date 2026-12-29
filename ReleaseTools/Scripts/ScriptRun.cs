using System.Diagnostics;
using System.Text;

namespace SteambirdsReleaseTools;

// One run of one script: the process, its output line by line, the questions it asks and how it ended.
internal sealed class ScriptRun
{
    private const int KeptLines = 6000;
    private static readonly UTF8Encoding Utf8 = new(false);

    private readonly object _gate = new();
    private readonly List<(char Kind, string Text)> _lines = [];
    private readonly StringBuilder _kinds = new();
    private readonly OutputClassifier _outClassifier = new(), _errClassifier = new();
    private readonly IReadOnlyDictionary<string, string> _ahead;
    private readonly RunHistory _history;
    private StreamWriter? _log;
    private Process? _process;
    private int _dropped;
    private bool _stopped, _fatal;
    private string? _prompt, _window, _default;
    private ScriptQuestion? _question;

    public ScriptInfo Script { get; }
    public string Id { get; }
    public DateTime Started { get; } = DateTime.Now;
    public double? Expected { get; }
    public string State { get; private set; } = "running";   // running, asking, window, ok, warn, fail, stopped
    public string Step { get; private set; } = "";
    public int Errors { get; private set; }
    public int Warnings { get; private set; }
    public int FirstError { get; private set; } = -1;
    public bool Ended { get; private set; }
    public DateTime? EndedAt { get; private set; }
    public long Version { get; private set; }                  // grows with every change the window should show

    public event Action<ScriptRun>? Finished;

    public ScriptRun(ScriptInfo script, RunHistory history, IReadOnlyDictionary<string, string> answersAhead)
    {
        Script = script;
        _history = history;
        _ahead = answersAhead;
        Id = Started.ToString("yyyyMMdd-HHmmss") + "-" + script.Id;
        Expected = history.Expected(script.Id);
    }

    public int ProcessId => _process is { HasExited: false } p ? p.Id : 0;

    public void Start(string shell, string wrapper, string project, Dictionary<string, object> arguments, string command)
    {
        _log = new StreamWriter(_history.LogPath(Id + ".log"), false, Utf8) { AutoFlush = true };
        Add('p', command);

        var info = new ProcessStartInfo(shell)
        {
            WorkingDirectory = project,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Utf8,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
        };
        foreach (var argument in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", wrapper, "-Script", Path.Combine(project, ScriptCatalog.Folder, Script.File) })
            info.ArgumentList.Add(argument);
        info.Environment["RT_ARGS"] = System.Text.Json.JsonSerializer.Serialize(arguments);
        info.Environment["GIT_TERMINAL_PROMPT"] = "0";   // git asking for a password would wait forever

        try
        {
            _process = Process.Start(info) ?? throw new InvalidOperationException("The process did not start.");
        }
        catch (Exception ex)
        {
            Add('e', "ERROR: " + ex.Message);
            End(1);
            return;
        }
        Native.AllowForeground(_process.Id);   // the windows the script opens may come to the front
        var output = ReadLines(_process.StandardOutput.BaseStream, false);
        var errors = ReadLines(_process.StandardError.BaseStream, true);
        _ = Watch(_process, output, errors);
    }

    private async Task Watch(Process process, Task output, Task errors)
    {
        await process.WaitForExitAsync().ConfigureAwait(false);
        // A program the script leaves running (a build server, the launcher) can keep the pipes open: do not wait for it.
        await Task.WhenAny(Task.WhenAll(output, errors), Task.Delay(1500)).ConfigureAwait(false);
        End(process.ExitCode);
    }

    private async Task ReadLines(Stream stream, bool fromErrorStream)
    {
        var decoder = Utf8.GetDecoder();
        var bytes = new byte[4096];
        var chars = new char[Utf8.GetMaxCharCount(bytes.Length)];
        var line = new StringBuilder();
        try
        {
            while (true)
            {
                int read = await stream.ReadAsync(bytes).ConfigureAwait(false);
                if (read == 0) break;
                int count = decoder.GetChars(bytes, 0, read, chars, 0);
                for (int i = 0; i < count; i++)
                {
                    if (chars[i] != '\n') { line.Append(chars[i]); continue; }
                    Line(line.ToString().TrimEnd('\r'), fromErrorStream);
                    line.Clear();
                }
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException) { }
        if (line.Length > 0) Line(line.ToString().TrimEnd('\r'), fromErrorStream);
    }

    private void Line(string raw, bool fromErrorStream)
    {
        var (kind, text, fatal, question) = (fromErrorStream ? _errClassifier : _outClassifier).Classify(raw, fromErrorStream);
        if (question != null) { Ask(question); return; }
        lock (_gate)
        {
            if (Ended) return;
            if (fatal) _fatal = true;
            if (kind == 'h' && text.Trim(' ', '=', '.').Length > 0) Step = text.Trim(' ', '=', '.');
            Add(kind, text);
        }
    }

    private void Add(char kind, string text)
    {
        lock (_gate)
        {
            if (kind == 'e')
            {
                Errors++;
                if (FirstError < 0) FirstError = _dropped + _lines.Count;
            }
            if (kind == 'w' && !OutputClassifier.IsNotice(text)) Warnings++;
            _lines.Add((kind, text));
            _kinds.Append(kind);
            if (_lines.Count > KeptLines) { _lines.RemoveRange(0, 500); _dropped += 500; }
            try { _log?.WriteLine(text); } catch (IOException) { }
            Version++;
        }
    }

    private void Ask(string prompt)
    {
        var question = Script.Match(prompt);
        if (question?.Auto != null) { Send(question.Auto); return; }
        if (question?.Ahead != null && _ahead.TryGetValue(Script.Id + "." + question.Id, out var answer) && answer is "Y" or "N")
        {
            Add('q', $"{prompt}: {answer}   ({Strings.T("answered ahead by you")})");
            Send(answer);
            return;
        }
        lock (_gate)
        {
            if (Ended) return;
            _prompt = prompt;
            _question = question;
            _default = question?.Prompt.Match(prompt) is { Success: true } m && m.Groups["default"].Success ? m.Groups["default"].Value : null;
            State = "asking";
            Version++;
        }
    }

    // The person's answer to the open question.
    public bool Answer(string value)
    {
        lock (_gate)
        {
            if (_prompt == null || Ended) return false;
            Add('q', $"{_prompt}: {(value.Length == 0 ? "(Enter)" : value)}");
            _prompt = null;
            _question = null;
            State = "running";
            Version++;
        }
        Send(value);
        return true;
    }

    private void Send(string value)
    {
        try
        {
            _process?.StandardInput.WriteLine(value);
            _process?.StandardInput.Flush();
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException) { }
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (Ended || _stopped) return;
            _stopped = true;
            _prompt = null;
            Add('w', Strings.T("Stopped by you."));
        }
        try { _process?.Kill(entireProcessTree: true); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException) { }
    }

    // A window the script opened (the content window, a message box) while it waits.
    public string? Window => _window;

    public void SetWindow(string? title)
    {
        lock (_gate)
        {
            if (Ended || title == _window) return;
            _window = title;
            if (State != "asking") State = title == null ? "running" : "window";
            Version++;
        }
    }

    private void End(int exitCode)
    {
        RunRecord record;
        lock (_gate)
        {
            if (Ended) return;
            Ended = true;
            EndedAt = DateTime.Now;
            _prompt = null;
            _window = null;
            State = _stopped ? "stopped" : exitCode != 0 || _fatal ? "fail" : Errors > 0 || Warnings > 0 ? "warn" : "ok";
            Version++;
            try { _log?.Dispose(); } catch (IOException) { }
            _log = null;
            record = new RunRecord
            {
                Id = Id,
                Script = Script.Id,
                Started = Started,
                Seconds = (EndedAt.Value - Started).TotalSeconds,
                State = State,
                Errors = Errors,
                Warnings = Warnings,
                Log = Id + ".log",
                Kinds = _kinds.ToString(),
            };
        }
        _history.Add(record);
        Finished?.Invoke(this);
    }

    // What changed since line "from", for the window.
    public RunUpdate Snapshot(int from)
    {
        lock (_gate)
        {
            int first = Math.Clamp(from, _dropped, _dropped + _lines.Count);
            var yesNo = _prompt != null && _prompt.TrimEnd().EndsWith("(Y/N)", StringComparison.OrdinalIgnoreCase);
            return new RunUpdate
            {
                RunId = Id,
                Script = Script.Id,
                Title = Script.Title,
                State = State,
                Ended = Ended,
                Step = Step,
                Seconds = ((EndedAt ?? DateTime.Now) - Started).TotalSeconds,
                Expected = Expected,
                Started = Started,
                Prompt = _prompt,
                Ask = _question?.Ask,
                AskKind = _question?.Kind ?? (yesNo ? "yesno" : "text"),
                AskDefault = _default,
                Window = _window,
                Errors = Errors,
                Warnings = Warnings,
                FirstError = FirstError >= _dropped && FirstError - _dropped < _lines.Count ? FirstError : null,
                FirstErrorText = FirstError >= _dropped && FirstError - _dropped < _lines.Count ? _lines[FirstError - _dropped].Text : null,
                From = first,
                Total = _dropped + _lines.Count,
                Lines = _lines.Skip(first - _dropped).Select(l => new[] { l.Kind.ToString(), l.Text }).ToArray(),
            };
        }
    }
}

// A run as the window shows it.
internal sealed class RunUpdate
{
    public string RunId { get; init; } = "";
    public string Script { get; init; } = "";
    public string Title { get; init; } = "";
    public string State { get; init; } = "";
    public bool Ended { get; init; }
    public string Step { get; init; } = "";
    public double Seconds { get; init; }
    public double? Expected { get; init; }
    public DateTime Started { get; init; }
    public string? Prompt { get; init; }
    public string? Ask { get; init; }
    public string AskKind { get; init; } = "text";
    public string? AskDefault { get; init; }
    public string? Window { get; init; }
    public int Errors { get; init; }
    public int Warnings { get; init; }
    public int? FirstError { get; init; }
    public string? FirstErrorText { get; init; }
    public int From { get; init; }
    public int Total { get; init; }
    public string[][] Lines { get; init; } = [];
}
