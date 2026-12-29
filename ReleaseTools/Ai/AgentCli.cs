using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace SteambirdsReleaseTools.Ai;

// What a headless run of an agent said: its last message, the tokens it says it used (0 when it does not say) and what
// they would cost on the paid API (Claude Code says it).
internal sealed record AgentAnswer(string Text, long Input, long Output, double Cost);

// Claude Code and Grok Build run by the program, without a window, in a folder of their own: they may read the files in
// it and nothing else, and answer with the JSON as their last message. They use your subscription: an API key in the
// environment is taken out, so nothing is billed by surprise.
internal static class AgentCli
{
    // Short and without quotes: it also goes through a .cmd launcher unharmed.
    private const string ClaudeSystem = "You read pictures with the Read tool and answer with exactly the JSON that is asked, with no other text.";

    private static readonly string[] Removed =
        ["ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "XAI_API_KEY", "CLAUDECODE", "CLAUDE_CODE_ENTRYPOINT", "CLAUDE_CODE_SSE_PORT"];

    // The program of the agent on this PC, null when it is not there. RELEASE_TOOLS_CLAUDE and RELEASE_TOOLS_GROK name a
    // stand-in for testing.
    public static string? Find(string kind)
    {
        var name = kind == "grok" ? "grok" : "claude";
        var forced = Environment.GetEnvironmentVariable("RELEASE_TOOLS_" + name.ToUpperInvariant());
        if (!string.IsNullOrEmpty(forced)) return File.Exists(forced) ? forced : null;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var folders = new List<string> { Path.Combine(home, ".local", "bin"), Path.Combine(home, "." + name, "bin") };
        folders.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries));
        foreach (var folder in folders)
            foreach (var extension in new[] { ".exe", ".cmd" })
            {
                var file = Path.Combine(folder.Trim().Trim('"'), name + extension);
                if (File.Exists(file)) return file;
            }
        return null;
    }

    // onRead is told the name of each file the agent reads (Claude Code only: Grok answers in one piece).
    public static async Task<AgentAnswer> Run(string kind, string program, string model, string folder, string prompt,
        Action<string>? onRead, TimeSpan limit, CancellationToken stop)
    {
        var start = new ProcessStartInfo(program)
        {
            WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, StandardInputEncoding = new UTF8Encoding(false),
        };
        string[] arguments = kind == "claude"
            ? ["-p", "--restricted", "--strict-mcp-config", "--tools", "Read", "--disable-slash-commands", "--no-session-persistence",
               "--output-format", "stream-json", "--verbose", "--model", model, "--system-prompt", ClaudeSystem]
            : ["--cwd", folder, "--output-format", "json", "--no-auto-update", "--no-subagents", "--disable-web-search",
               "--allow", "Read(**)", "--deny", "Edit(**)", "--deny", "Bash(*)", "--deny", "WebFetch(*)", "--max-turns", "300", "-m", model, "-p", prompt];
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        foreach (var name in Removed) start.Environment.Remove(name);

        using var process = Process.Start(start) ?? throw new InvalidOperationException(string.Format(Strings.T("{0} cannot be started."), program));
        using var both = CancellationTokenSource.CreateLinkedTokenSource(stop);
        both.CancelAfter(limit);
        // Killed by the token itself: when the window closes, nothing that would run later is left to do it, and an agent
        // left alone would go on using your plan.
        using var kill = both.Token.Register(() => Kill(process));
        var errors = process.StandardError.ReadToEndAsync(CancellationToken.None);
        try
        {
            // Claude Code takes the prompt from its input; Grok has it among the arguments.
            if (kind == "claude") await process.StandardInput.WriteAsync(prompt.AsMemory(), both.Token);
            process.StandardInput.Close();

            AgentAnswer? answer = null;
            var all = new StringBuilder();
            while (await process.StandardOutput.ReadLineAsync(both.Token) is { } line)
            {
                if (kind != "claude") { all.AppendLine(line); continue; }
                answer = ClaudeLine(line, onRead) ?? answer;
            }
            await process.WaitForExitAsync(both.Token);
            both.Token.ThrowIfCancellationRequested();
            if (kind != "claude") answer = GrokAnswer(all.ToString());
            if (process.ExitCode == 0 && answer != null) return answer;
            var said = answer?.Text is { Length: > 0 } text ? text : (await errors).Trim();
            if (said.Length > 600) said = "..." + said[^600..];
            throw new InvalidOperationException(string.Format(Strings.T("{0} stopped with an error: {1}"), Name(kind),
                said.Length > 0 ? said : "exit " + process.ExitCode));
        }
        catch (OperationCanceledException)
        {
            Kill(process);
            if (stop.IsCancellationRequested) throw;
            throw new InvalidOperationException(string.Format(Strings.T("{0} did not finish in {1} minutes and was stopped."), Name(kind), (int)limit.TotalMinutes));
        }
        catch (IOException ex)
        {
            Kill(process);
            throw new InvalidOperationException(string.Format(Strings.T("{0} stopped with an error: {1}"), Name(kind), ex.Message));
        }
    }

    public static string Name(string kind) => kind == "grok" ? "Grok Build" : "Claude Code";

    // One line of "--output-format stream-json": the files it reads, and at the end its answer.
    private static AgentAnswer? ClaudeLine(string line, Action<string>? onRead)
    {
        if (line.Length == 0 || line[0] != '{') return null;
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            var type = TextOf(root, "type");
            if (type == "assistant" && root.TryGetProperty("message", out var message) && message.TryGetProperty("content", out var content)
                && content.ValueKind == JsonValueKind.Array)
            {
                foreach (var piece in content.EnumerateArray())
                    if (TextOf(piece, "type") == "tool_use" && piece.TryGetProperty("input", out var input) && TextOf(input, "file_path") is { Length: > 0 } path)
                        onRead?.Invoke(Path.GetFileName(path));
                return null;
            }
            if (type != "result") return null;
            long sent = 0, output = 0;
            if (root.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
            {
                // What was read again from the cache is not counted: it is not new.
                sent = NumberOf(usage, "input_tokens") + NumberOf(usage, "cache_creation_input_tokens");
                output = NumberOf(usage, "output_tokens");
            }
            var cost = root.TryGetProperty("total_cost_usd", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetDouble() : 0;
            var failed = root.TryGetProperty("is_error", out var error) && error.ValueKind == JsonValueKind.True;
            var text = TextOf(root, "result");
            if (failed) throw new InvalidOperationException(string.Format(Strings.T("{0} stopped with an error: {1}"), "Claude Code",
                text.Length > 0 ? text : TextOf(root, "subtype")));
            return new AgentAnswer(text, sent, output, cost);
        }
        catch (JsonException) { return null; }
    }

    // "--output-format json": one object with the text at the end. A plain text answer is taken as it is.
    private static AgentAnswer? GrokAnswer(string output)
    {
        var text = output.Trim();
        if (text.Length == 0) return null;
        try
        {
            var start = text.IndexOf('{');
            using var doc = JsonDocument.Parse(text[Math.Max(0, start)..]);
            if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("text", out var said) && said.ValueKind == JsonValueKind.String)
                return new AgentAnswer(said.GetString() ?? "", 0, 0, 0);
        }
        catch (JsonException) { }
        return new AgentAnswer(text, 0, 0, 0);
    }

    private static string TextOf(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? "" : "";

    private static long NumberOf(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt64() : 0;

    private static void Kill(Process process)
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }
}
