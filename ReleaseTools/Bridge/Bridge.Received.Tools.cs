using System.Net.NetworkInformation;
using System.Text.Json;
using SteambirdsLauncher.Core;
using SteambirdsReleaseTools.Videos;

namespace SteambirdsReleaseTools;

// Received: the analyses players sent (Videos\ReceivedInbox.Tools.cs), and the switch of your community server, the one of
// the testing copy (Launcher\dist), that takes them.
internal sealed partial class Bridge
{
    private readonly System.Windows.Forms.Timer _inboxTimer = new() { Interval = 10_000 };
    private ReceivedInbox? _inbox;
    private int _inboxCount;

    private ReceivedInbox Inbox => _inbox ??= new ReceivedInbox(Path.Combine(_paths.TestCopy, "server"), _paths.Data);
    private string ServerNetworkFile => Path.Combine(_paths.TestCopy, "server", "network.json");

    // What arrives while the program is open is told at once.
    private void StartReceived()
    {
        _inboxCount = Inbox.Count();
        _inboxTimer.Tick += (_, _) =>
        {
            var count = Inbox.Count();
            if (count == _inboxCount) return;
            _inboxCount = count;
            Event("received", new { count });
        };
        _inboxTimer.Start();
    }

    private async Task<object?> ReceivedCommand(string command, JsonElement args)
    {
        switch (command)
        {
            case "received":
                var retired = SharedCatalog.Load<SharedList>(_paths.SharedData, SharedCatalog.ListFile)?.Retired ?? [];
                return new { sends = Inbox.List(_videos, id => _units.Get(id)?.Label, retired.ToHashSet(StringComparer.Ordinal)), server = await ServerInbox() };
            case "receivedCount": return Inbox.Count();
            case "receivedAdd": return await Later(AddSends);
            case "receivedImport":
                var (videos, analyses) = Inbox.Import(Text(args, "file"), Strs(args, "keys"), _videos, _closeUps);
                _inboxCount = Inbox.Count();
                return new { videos, analyses, count = _inboxCount };
            case "receivedDiscard":
                Inbox.Discard(Text(args, "file"));
                return _inboxCount = Inbox.Count();
            case "receivedSwitch":
                SetVideoInbox(Flag(args, "on"));
                return await ServerInbox();
            default: throw new InvalidOperationException("Unknown command.");
        }
    }

    private object AddSends()
    {
        using var dialog = new OpenFileDialog
        {
            Title = Strings.T("Analyses somebody passed to you"),
            Filter = "ZIP|*.zip|" + Strings.T("All files") + "|*.*",
            Multiselect = true,
        };
        if (dialog.ShowDialog(_form) != DialogResult.OK) return new { added = 0, problems = new List<string>() };
        var (added, problems) = Inbox.Add(dialog.FileNames);
        _inboxCount = Inbox.Count();
        return new { added, problems };
    }

    // What the server of the testing copy does with a send: whether it has the switch, whether it is on, whether other PCs
    // reach it and whether it is running now.
    private async Task<object> ServerInbox()
    {
        bool? on = null;
        bool open = false, found = File.Exists(ServerNetworkFile), running = false;
        var port = 6443;
        try
        {
            if (found)
                foreach (var key in JsoncFile.ReadTopLevel(TextFiles.ReadShared(ServerNetworkFile)))
                {
                    if (key.Key.Equals("videoInbox", StringComparison.OrdinalIgnoreCase)) on = key.RawValue.Trim() == "true";
                    else if (key.Key.Equals("allowOtherPlayers", StringComparison.OrdinalIgnoreCase)) open = key.RawValue.Trim() == "true";
                    else if (key.Key.Equals("httpPort", StringComparison.OrdinalIgnoreCase) && int.TryParse(key.RawValue.Trim(), out var number)) port = number;
                }
        }
        catch (Exception ex) when (ex is IOException or FormatException or JsonException or UnauthorizedAccessException) { found = false; }
        // Asked only when something listens there: Windows takes seconds to give up on a port with nobody behind it.
        if (found && IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(l => l.Port == port))
        {
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(1.5) };
                using var info = JsonDocument.Parse(await http.GetStringAsync($"http://127.0.0.1:{port}/revive/info"));
                running = true;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or UriFormatException) { }
        }
        return new { found, hasSwitch = on != null, on = on == true, open, running };
    }

    // The rest of network.json stays as it is, comments included. A running server takes the change at once.
    private void SetVideoInbox(bool on)
    {
        var text = TextFiles.ReadKeepingBom(ServerNetworkFile, out var bom);
        var changed = JsoncFile.ApplyChanges(text, new Dictionary<string, string> { ["videoInbox"] = JsoncFile.FormatBool(on) }, out var missing);
        if (missing.Count > 0)
            throw new InvalidOperationException(Strings.T("The server of your testing copy does not have this setting yet: build it (Scripts, Build launcher) and start it once."));
        TextFiles.WriteAtomic(ServerNetworkFile, changed, bom);
    }
}
