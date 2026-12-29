using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace SteambirdsReleaseTools;

// Read-only git commands (and "fetch", which only adds tags and what GitHub holds). --no-optional-locks: they never take the
// index lock another program may need.
internal static class GitCli
{
    public static async Task<(int Code, string Output)> Run(string project, params string[] arguments)
    {
        var info = new ProcessStartInfo("git")
        {
            WorkingDirectory = project,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in new[] { "--no-optional-locks", "-c", "core.quotepath=false" }.Concat(arguments))
            info.ArgumentList.Add(argument);
        info.Environment["GIT_TERMINAL_PROMPT"] = "0";
        info.Environment["GCM_INTERACTIVE"] = "never";   // no sign-in window of the credential manager

        try
        {
            using var process = Process.Start(info) ?? throw new InvalidOperationException("git did not start");
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            try { await process.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException) { process.Kill(entireProcessTree: true); throw; }
            return (process.ExitCode, process.ExitCode == 0 ? await output : await errors);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or OperationCanceledException or IOException)
        {
            return (-1, ex.Message);
        }
    }

    // The trimmed output, or null when the command failed.
    public static async Task<string?> Text(string project, params string[] arguments)
    {
        var (code, output) = await Run(project, arguments);
        return code == 0 ? output.Trim() : null;
    }
}
