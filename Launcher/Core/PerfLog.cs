using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace SteambirdsLauncher.Core;

// Timings of the launcher's own start, for `SteambirdsLauncher.exe --startup-selftest --data <folder>` (Program.cs): it opens the main
// window, loads PLAY and CREATE, writes `logs\startup-timing.txt` and closes. Off (every other run) each call costs one check of a flag.
// Nested steps are indented under the step that contains them.
internal static class PerfLog
{
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static readonly List<string> Lines = new List<string>();
    private static int depth;

    public static bool Enabled { get; set; }

    // --idle <seconds> with --startup-selftest: how long the loaded launcher is left alone to count its idle processor time.
    public static double IdleSeconds { get; set; }

    // --tab <key> with --startup-selftest: the tab shown while the launcher idles (client, server, map, room, ai, formation, settings).
    public static string Tab { get; set; } = "";

    // --language <code> with --startup-selftest: after PLAY and CREATE are built, the language is switched the way Settings does it
    // (the tabs that were made are made again), so a page that does not survive that shows in the log.
    public static string Language { get; set; } = "";

    // --shots <folder> with --startup-selftest: a picture of every page goes there.
    public static string ShotsFolder { get; set; } = "";

    // Milliseconds since the launcher process started (the runtime start-up before Main is counted).
    public static double SinceProcessStart()
    {
        try
        {
            return (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;
        }
        catch
        {
            return Clock.Elapsed.TotalMilliseconds;
        }
    }

    public static void Mark(string what)
    {
        if (!Enabled) return;
        Lines.Add(Indent() + what + " at " + Format(SinceProcessStart()));
    }

    public static void Time(string what, Action work)
    {
        if (!Enabled)
        {
            work();
            return;
        }
        Stopwatch watch = Stopwatch.StartNew();
        int slot = Lines.Count;
        Lines.Add("");
        depth++;
        try
        {
            work();
        }
        finally
        {
            depth--;
            Lines[slot] = Indent() + what + ": " + Format(watch.Elapsed.TotalMilliseconds);
        }
    }

    public static T Time<T>(string what, Func<T> work)
    {
        T result = default!;
        Time(what, () => { result = work(); });
        return result;
    }

    public static void Write(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var text = new StringBuilder();
            foreach (string line in Lines) text.AppendLine(line);
            File.WriteAllText(path, text.ToString());
        }
        catch
        {
            // A timing file must never stop the launcher.
        }
    }

    private static string Indent() => new string(' ', depth * 2);

    private static string Format(double milliseconds) => milliseconds.ToString("0", CultureInfo.InvariantCulture) + " ms";
}
