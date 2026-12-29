using System.Globalization;
using System.Text.Json;
using Lidgren.Network;

// The ground truth of a recorded video (the maintainer's Release Tools, docs\release-tools.md): while a player of the
// host's PC has it on ("/truth on"), a line every half second says where that player looks and which enemies their game
// shows around there, so a recording of the screen can be compared with what an AI says it saw in it. It is off until
// asked, starts off again with the server and writes only to truth\ in the server's folder. Nothing is sent anywhere.
public static class TruthRecorder
{
    public const string Folder = "truth";
    private const double MaxHours = 3.0;

    private sealed class Recording
    {
        public StreamWriter Out = null!;
        public string File = "";
        public DateTime Started;
        public int Lines;
    }

    private static readonly object gate = new object();
    // By account: the player keeps being recorded from the Nexus to the world to a dungeon, one connection each.
    private static readonly Dictionary<string, Recording> recordings = new Dictionary<string, Recording>(StringComparer.Ordinal);

    public static bool Any
    {
        get { lock (gate) return recordings.Count > 0; }
    }

    public static bool Wants(string account)
    {
        lock (gate) return recordings.ContainsKey(account);
    }

    // The path of the file, or null with the reason in `problem`.
    public static string? Start(NetConnection connection, out string problem)
    {
        problem = "";
        string? account = PlayerSessions.AccountOf(connection)?.Key;
        if (account == null) { problem = "Your player has no account on this server."; return null; }
        lock (gate)
        {
            if (recordings.TryGetValue(account, out Recording? already)) return already.File;
            try
            {
                string folder = Path.Combine(Directory.GetCurrentDirectory(), Folder);
                Directory.CreateDirectory(folder);
                DateTime now = DateTime.Now;
                string name = "truth-" + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                string file = Path.Combine(folder, name + ".jsonl");
                for (int n = 2; File.Exists(file); n++) file = Path.Combine(folder, name + "-" + n + ".jsonl");
                var writer = new StreamWriter(new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
                writer.WriteLine("{\"truth\":1,\"started\":" + new DateTimeOffset(now).ToUnixTimeMilliseconds() + "}");
                recordings[account] = new Recording { Out = writer, File = file, Started = now };
                return file;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                problem = e.Message;
                return null;
            }
        }
    }

    // What was written, for the answer in the chat; null when nothing was being recorded.
    public static string? Stop(NetConnection connection)
    {
        string? account = PlayerSessions.AccountOf(connection)?.Key;
        if (account == null) return null;
        lock (gate)
        {
            if (!recordings.Remove(account, out Recording? recording)) return null;
            recording.Out.Dispose();
            return Summary(recording);
        }
    }

    public static string? Describe(NetConnection connection)
    {
        string? account = PlayerSessions.AccountOf(connection)?.Key;
        if (account == null) return null;
        lock (gate) return recordings.TryGetValue(account, out Recording? recording) ? Summary(recording) : null;
    }

    private static string Summary(Recording recording) =>
        Path.GetFileName(recording.File) + ": " + (DateTime.Now - recording.Started).ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture) +
        ", " + recording.Lines + " samples";

    // One sample of a recorded player (Enemies.Truth.cs): the place they look at and the enemies around it.
    public static void Write(string account, string role, float x, float y, bool alive, IEnumerable<(int Id, string Unit, float X, float Y, int Flags)> enemies)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteNumber("t", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            json.WriteString("role", role);
            json.WriteNumber("x", Math.Round(x, 2));
            json.WriteNumber("y", Math.Round(y, 2));
            if (!alive) json.WriteBoolean("dead", true);
            json.WriteStartArray("e");
            foreach (var enemy in enemies)
            {
                json.WriteStartArray();
                json.WriteNumberValue(enemy.Id);
                json.WriteStringValue(enemy.Unit);
                json.WriteNumberValue(Math.Round(enemy.X, 2));
                json.WriteNumberValue(Math.Round(enemy.Y, 2));
                json.WriteNumberValue(enemy.Flags);
                json.WriteEndArray();
            }
            json.WriteEndArray();
            json.WriteEndObject();
        }
        lock (gate)
        {
            if (!recordings.TryGetValue(account, out Recording? recording)) return;
            try
            {
                recording.Out.WriteLine(System.Text.Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length));
                recording.Lines++;
                if ((DateTime.Now - recording.Started).TotalHours < MaxHours) return;
            }
            catch (IOException)
            {
                // The disk is full or the file is gone: the recording ends.
            }
            recording.Out.Dispose();
            recordings.Remove(account);
        }
    }
}
