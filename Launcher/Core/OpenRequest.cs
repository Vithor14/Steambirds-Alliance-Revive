using System.Runtime.InteropServices;

namespace SteambirdsLauncher.Core;

// "--open-ai <id>" opens the launcher on that AI in the Enemy AI tab, on the game unit of "--unit <name>" when given (the
// maintainer's Release Tools use it). With the launcher of this folder already open, the new one leaves the request in
// logs\open-request.txt, signals the open one and closes without a word (UI\MainForm.OpenRequest.cs takes it).
internal static class OpenRequest
{
    public sealed record Ask(string Ai, string Unit);

    private static string RequestFile => Path.Combine(LauncherPaths.LogsFolder, "open-request.txt");
    private static string SignalName(string mutexName) => mutexName + "_open";

    // What the command line asks for, null when it asks for nothing.
    public static Ask? Read(string[] args)
    {
        string Value(string name)
        {
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1].Trim() : "";
        }

        string ai = Value("--open-ai");
        return ai.Length > 0 ? new Ask(ai, Value("--unit")) : null;
    }

    // What the open launcher waits on.
    public static EventWaitHandle Signal(string mutexName) => new(false, EventResetMode.AutoReset, SignalName(mutexName));

    // From a second start. False when the open launcher takes no requests (an older one, or it is closing).
    public static bool HandOver(string mutexName, Ask ask)
    {
        if (!EventWaitHandle.TryOpenExisting(SignalName(mutexName), out EventWaitHandle? signal)) return false;
        using (signal)
        {
            try
            {
                LauncherPaths.EnsureLogsFolder();
                File.WriteAllLines(RequestFile, [ask.Ai, ask.Unit]);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return false; }
            // This start was asked for by the window in front: let the open launcher come to the foreground.
            AllowSetForegroundWindow(-1);
            signal.Set();
        }
        return true;
    }

    // The request that was signaled, null when there is none. Reading it takes it.
    public static Ask? Take()
    {
        try
        {
            if (!File.Exists(RequestFile)) return null;
            string[] lines = File.ReadAllLines(RequestFile);
            File.Delete(RequestFile);
            return lines.Length > 0 && lines[0].Length > 0 ? new Ask(lines[0], lines.Length > 1 ? lines[1] : "") : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);
}
