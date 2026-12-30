// Analyses that players of the Steambirds Video Analyser send with its Send button: one zip each, kept as it came in
// video-inbox\ for the host to review in the Release Tools (Received). The server checks its size and that it is a zip,
// and opens nothing. Off unless network.json "videoInbox" is true.
public static class VideoInbox
{
    public const string Route = "/revive/videoanalyser";
    public const string Folder = "video-inbox";

    private const long MaxBytes = 20 * 1024 * 1024;
    private const long MaxFolderBytes = 300L * 1024 * 1024;
    private const int MaxFiles = 300;
    private static readonly TimeSpan Between = TimeSpan.FromSeconds(30);     // between two sends of one address
    private static readonly Dictionary<string, DateTime> LastSent = new();
    private static readonly object Gate = new();

    public static string FolderPath => Path.Combine(Directory.GetCurrentDirectory(), Folder);

    // The answer is the HTTP status and a small JSON: 200 kept, 405 not a POST, 413 too big, 415 not a zip, 429 too soon,
    // 503 the host does not take analyses, 507 the inbox is full.
    public static async Task<(int Status, object Answer)> ReceiveAsync(HttpContext context, Action<string, string> log)
    {
        if (!ServerNetworkSettingsFile.Current.VideoInbox) return Refused(503, "disabled");
        HttpRequest request = context.Request;
        if (!HttpMethods.IsPost(request.Method)) return Refused(405, "post_only");
        if (request.ContentLength > MaxBytes) return Refused(413, "too_big");
        if (!MayNow(context.Connection.RemoteIpAddress?.ToString() ?? "")) return Refused(429, "too_soon");

        string folder = FolderPath;
        Directory.CreateDirectory(folder);
        FileInfo[] kept = new DirectoryInfo(folder).GetFiles("*.zip");
        if (kept.Length >= MaxFiles || kept.Sum(f => f.Length) >= MaxFolderBytes) return Refused(507, "full");

        string name = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..8];
        string part = Path.Combine(folder, name + ".part");
        try
        {
            long total = 0;
            var head = new byte[4];
            int headLength = 0;
            await using (FileStream file = File.Create(part))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await request.Body.ReadAsync(buffer.AsMemory())) > 0)
                {
                    for (int i = 0; i < read && headLength < head.Length; i++) head[headLength++] = buffer[i];
                    if ((total += read) > MaxBytes) break;
                    await file.WriteAsync(buffer.AsMemory(0, read));
                }
            }
            bool zip = headLength == 4 && head[0] == 'P' && head[1] == 'K' && head[2] == 3 && head[3] == 4;
            if (total > MaxBytes || !zip)
            {
                File.Delete(part);
                return total > MaxBytes ? Refused(413, "too_big") : Refused(415, "not_zip");
            }
            string target = Path.Combine(folder, name + ".zip");
            File.Move(part, target);
            log("VIDEOINBOX", "received analyses (" + total / 1024 + " KB): " + target);
            return (200, new { ok = true });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or BadHttpRequestException or OperationCanceledException)
        {
            log("VIDEOINBOX", "could not keep the analyses sent: " + e.Message);
            try { File.Delete(part); } catch (IOException) { }
            return Refused(500, "failed");
        }
    }

    private static (int, object) Refused(int status, string error) => (status, new { ok = false, error });

    // One send per address in a while, so a program gone wrong cannot fill the disk.
    private static bool MayNow(string address)
    {
        lock (Gate)
        {
            DateTime now = DateTime.UtcNow;
            if (LastSent.TryGetValue(address, out DateTime last) && now - last < Between) return false;
            if (LastSent.Count > 1000) LastSent.Clear();
            LastSent[address] = now;
            return true;
        }
    }
}
