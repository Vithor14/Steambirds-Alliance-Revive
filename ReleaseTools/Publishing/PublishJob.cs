namespace SteambirdsReleaseTools.Publishing;

// One line of a job or of a proof. The texts are stored in English with their values apart, so the window can show them in its
// language even after the language changes.
internal sealed class JobItem
{
    public string Id { get; set; } = "";
    public string State { get; set; } = "todo";   // todo, run, ok, warn, fail, skip
    public string Label { get; set; } = "";
    public string Detail { get; set; } = "";      // "{0}" marks take the Args
    public List<string> Args { get; set; } = [];
    public string? Log { get; set; }              // the file with the whole output, in the program's data
    public double Seconds { get; set; }

    public JobItem Copy() => new() { Id = Id, State = State, Label = Label, Detail = Detail, Args = [.. Args], Log = Log, Seconds = Seconds };

    // Marks a text the window translates: it changes nothing, the list of texts to translate is read from these calls.
    public static string K(string text) => text;
}

// The one long thing the publish screen does at a time: the builds and self-tests, the proofs, a download or the publishing.
internal sealed class PublishJob(string kind) : IDisposable
{
    private readonly CancellationTokenSource _cancel = new();
    private readonly List<JobItem> _items = [];
    private long _version;
    private string? _error;

    public string Kind { get; } = kind;                    // checks, proofs, download, publish
    public bool Ended { get; private set; }
    public DateTime Started { get; } = DateTime.Now;
    public long Version => Interlocked.Read(ref _version);
    public CancellationToken Token => _cancel.Token;
    public Task Done { get; private set; } = Task.CompletedTask;

    public void Cancel() => _cancel.Cancel();

    private void Changed() => Interlocked.Increment(ref _version);

    public JobItem Add(string id, string label)
    {
        var item = new JobItem { Id = id, Label = label };
        lock (_items) _items.Add(item);
        Changed();
        return item;
    }

    public void Set(JobItem item, string state, string? detail = null, params string[] args)
    {
        lock (_items)
        {
            item.State = state;
            if (detail != null) { item.Detail = detail; item.Args = [.. args]; }
        }
        Changed();
    }

    public List<JobItem> Items()
    {
        lock (_items) return [.. _items.Select(i => i.Copy())];
    }

    public object Snapshot() => new { kind = Kind, running = !Ended, started = Started, error = _error, items = Items() };

    public void Start(Func<PublishJob, Task> work) => Done = Task.Run(async () =>
    {
        try { await work(this); }
        catch (OperationCanceledException) { _error = JobItem.K("Stopped by you."); }
        catch (Exception ex) { _error = ex.Message; }
        finally
        {
            lock (_items)
                foreach (var item in _items.Where(i => i.State is "run" or "todo")) item.State = _cancel.IsCancellationRequested ? "skip" : "fail";
            Ended = true;
            Changed();
        }
    });

    public void Dispose() => _cancel.Dispose();
}
