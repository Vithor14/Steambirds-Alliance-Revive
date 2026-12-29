using System.Diagnostics;
using System.Text;

namespace SteambirdsReleaseTools;

// "Open its AI" of a unit: the testing copy's launcher on that AI, where the editor and the simulator are
// (--open-ai, Launcher\Core\OpenRequest.cs). A launcher already open there takes the request.
internal sealed partial class Bridge
{
    private const string OpenAiSwitch = "--open-ai";

    private object OpenAiInLauncher(string id, string unit)
    {
        var dist = _paths.TestCopy;
        var exe = Path.Combine(dist, "SteambirdsLauncher.exe");
        if (!File.Exists(exe))
            throw new InvalidOperationException(Strings.T("Your testing copy has no launcher yet: build it first (Scripts > Build the test copy)."));
        if (!TakesOpenAi(dist))
            throw new InvalidOperationException(Strings.T("The launcher of your testing copy is older than this button: build the testing copy again."));
        var brains = Path.Combine(dist, "server", "ai", "brains");
        if (id.Length == 0 || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || !Directory.Exists(brains)
            || !Directory.EnumerateFiles(brains, id + ".json", SearchOption.AllDirectories).Any())
            throw new InvalidOperationException(string.Format(
                Strings.T("Your testing copy does not have {0} yet: build the testing copy, or bring the file over in Differences."), id));
        var start = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = dist };
        start.ArgumentList.Add(OpenAiSwitch);
        start.ArgumentList.Add(id);
        start.ArgumentList.Add("--unit");
        start.ArgumentList.Add(unit);
        Process.Start(start)?.Dispose();
        return true;
    }

    // Whether the launcher built into the testing copy knows the switch: its name is in the program, as .NET keeps texts
    // (UTF-16). The release publishes one large exe; a plain build has it in the dll.
    private static bool TakesOpenAi(string dist)
    {
        var mark = Encoding.Unicode.GetBytes(OpenAiSwitch);
        return new[] { "SteambirdsLauncher.dll", "SteambirdsLauncher.exe" }.Select(name => Path.Combine(dist, name))
            .Any(file => File.Exists(file) && Holds(file, mark));
    }

    private static bool Holds(string file, byte[] mark)
    {
        using var stream = File.OpenRead(file);
        var buffer = new byte[1 << 20];
        int kept = 0, read;
        while ((read = stream.Read(buffer, kept, buffer.Length - kept)) > 0)
        {
            var filled = kept + read;
            if (buffer.AsSpan(0, filled).IndexOf(mark) >= 0) return true;
            kept = Math.Min(mark.Length - 1, filled);           // a mark cut in two by the end of this block
            buffer.AsSpan(filled - kept, kept).CopyTo(buffer);
        }
        return false;
    }
}
