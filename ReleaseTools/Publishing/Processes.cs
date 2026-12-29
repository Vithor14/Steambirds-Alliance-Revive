using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace SteambirdsReleaseTools.Publishing;

// Runs the programs the publish screen needs (dotnet, python, gh, and the launcher and server under test): no window, the output
// read, killed with what it started when it takes too long or is cancelled.
internal static class Processes
{
    public sealed record Result(int Code, string Output, bool TimedOut)
    {
        public bool Ok => Code == 0 && !TimedOut;
    }

    // environment: variables to set; a null value takes the variable away.
    public static Process? Start(string exe, IEnumerable<string> arguments, string folder, IReadOnlyDictionary<string, string?>? environment = null)
    {
        var info = new ProcessStartInfo(exe)
        {
            WorkingDirectory = folder,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        if (environment != null)
            foreach (var (name, value) in environment)
                if (value == null) info.Environment.Remove(name);
                else info.Environment[name] = value;
        var process = Process.Start(info);
        process?.StandardInput.Close();   // nothing asked here waits for an answer
        return process;
    }

    // Collects the lines of both output streams; "line" hears each one as it comes.
    public static Task Read(Process process, StringBuilder output, Action<string>? line = null) =>
        Task.WhenAll(Read(process.StandardOutput, output, line), Read(process.StandardError, output, line));

    private static async Task Read(StreamReader reader, StringBuilder output, Action<string>? line)
    {
        try
        {
            while (await reader.ReadLineAsync().ConfigureAwait(false) is { } text)
            {
                lock (output) output.AppendLine(text);
                line?.Invoke(text);
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException) { }
    }

    public static async Task<Result> Run(string exe, IEnumerable<string> arguments, string folder, TimeSpan timeout,
        CancellationToken cancel = default, IReadOnlyDictionary<string, string?>? environment = null, Action<string>? line = null)
    {
        Process? process;
        try { process = Start(exe, arguments, folder, environment); }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException) { return new Result(-1, ex.Message, false); }
        if (process == null) return new Result(-1, "The program did not start.", false);
        using (process)
        {
            var output = new StringBuilder();
            var readers = Read(process, output, line);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            limit.CancelAfter(timeout);
            var timedOut = false;
            try { await process.WaitForExitAsync(limit.Token).ConfigureAwait(false); }
            catch (OperationCanceledException)
            {
                Kill(process);
                cancel.ThrowIfCancellationRequested();
                timedOut = true;
            }
            // Something the program started (a build server, a launcher) can keep the pipes open: do not wait for it.
            await Task.WhenAny(readers, Task.Delay(1500, CancellationToken.None)).ConfigureAwait(false);
            lock (output) return new Result(timedOut ? -1 : process.ExitCode, output.ToString(), timedOut);
        }
    }

    public static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit(5000);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or AggregateException or NotSupportedException) { }
    }
}
