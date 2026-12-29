using System.Security.Cryptography;
using System.Text;
using Microsoft.Web.WebView2.Core;

namespace SteambirdsReleaseTools;

// Your own video files, played in the page under an address only this program knows, straight from where they are. Only
// the files the program hands out are served. (A virtual folder of WebView2 would not do: one set after the page loaded is
// not seen by it.)
internal sealed class LocalMedia
{
    private const int Chunk = 4 * 1024 * 1024;   // what one request gets at most; the player asks again for the rest
    private readonly CoreWebView2 _web;
    private readonly string[] _hosts;
    private readonly Dictionary<string, string> _files = new(StringComparer.Ordinal);   // key in the address -> file

    public LocalMedia(CoreWebView2 web, params string[] hosts)
    {
        _web = web;
        _hosts = hosts;
        foreach (var host in hosts) web.AddWebResourceRequestedFilter("https://" + host + "/*", CoreWebView2WebResourceContext.All);
        web.WebResourceRequested += Requested;
    }

    public string? Url(string file, string host)
    {
        if (!File.Exists(file)) return null;
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(file)))[..16];
        _files[key] = file;
        return "https://" + host + "/" + key + "/" + Uri.EscapeDataString(Path.GetFileName(file));
    }

    private void Requested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        if (!Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var uri) || !_hosts.Contains(uri.Host)) return;
        var key = uri.Segments.Length > 1 ? uri.Segments[1].TrimEnd('/') : "";
        try
        {
            if (!_files.TryGetValue(key, out var file) || !File.Exists(file))
            {
                e.Response = Reply(Stream.Null, 404, "Not Found", "");
                return;
            }
            // The file may be a recording still being written: it is read the way that lets the writer go on.
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var total = stream.Length;
            var (from, to) = Range(e.Request.Headers.Contains("Range") ? e.Request.Headers.GetHeader("Range") : "", total);
            if (from >= total)
            {
                e.Response = Reply(Stream.Null, 416, "Range Not Satisfiable", "Content-Range: bytes */" + total);
                return;
            }
            to = Math.Min(to, from + Chunk - 1);
            var bytes = new byte[to - from + 1];
            stream.Position = from;
            stream.ReadExactly(bytes);
            var type = Path.GetExtension(file).ToLowerInvariant() switch
            {
                ".webm" => "video/webm",
                ".mkv" => "video/x-matroska",
                _ => "video/mp4",
            };
            e.Response = Reply(new MemoryStream(bytes), 206, "Partial Content",
                $"Content-Type: {type}\r\nContent-Length: {bytes.Length}\r\nContent-Range: bytes {from}-{to}/{total}\r\nAccept-Ranges: bytes\r\nCache-Control: no-store");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            e.Response = Reply(Stream.Null, 500, "Read Error", "");
        }
    }

    private CoreWebView2WebResourceResponse Reply(Stream body, int status, string reason, string headers) =>
        _web.Environment.CreateWebResourceResponse(body, status, reason, headers);

    // "bytes=100-199", "bytes=100-" or "bytes=-500"; anything else is the whole file.
    private static (long From, long To) Range(string header, long total)
    {
        var last = total - 1;
        if (!header.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase)) return (0, last);
        var parts = header["bytes=".Length..].Split(',')[0].Split('-');
        if (parts.Length != 2) return (0, last);
        if (long.TryParse(parts[0], out var from)) return (from, long.TryParse(parts[1], out var to) ? Math.Min(to, last) : last);
        return long.TryParse(parts[1], out var tail) ? (Math.Max(0, total - tail), last) : (0, last);
    }
}
