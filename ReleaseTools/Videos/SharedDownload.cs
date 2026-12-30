using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos;

// "Get new analyses": the shared set as it is on GitHub, into a folder of your data. Only the files that differ from what
// you have are downloaded, and the index is written last, so a download cut short is not taken.
internal static class SharedDownload
{
    private const string Source = "https://raw.githubusercontent.com/Vithor14/Steambirds-Alliance-Revive/main/VideoData/";
    private const int MaxFiles = 20_000, MaxChars = 20_000_000;

    public static string Folder(string data) => Path.Combine(data, "videos", "shared-download");

    // False when GitHub has nothing newer than the set of the folder given.
    public static async Task<bool> Run(string data, string? current, CancellationToken stop = default)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = MaxChars * 2 };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("SteambirdsVideoAnalyser/1.0");
        var indexText = await http.GetStringAsync(Source + SharedCatalog.IndexFile, stop);
        var index = JsonSerializer.Deserialize<SharedIndex>(indexText, SharedCatalog.Format);
        if (index == null || index.Files.Count == 0 || index.Files.Count > MaxFiles)
            throw new InvalidOperationException(Strings.T("What GitHub sent is not the shared list."));
        var have = current == null ? null : SharedCatalog.Load<SharedIndex>(current, SharedCatalog.IndexFile);
        if (have != null && index.Written <= have.Written) return false;

        var folder = Folder(data);
        foreach (var (path, hash) in index.Files)
        {
            if (!SharedCatalog.IsFile(path)) continue;
            var target = SharedCatalog.Full(folder, path);
            if (File.Exists(target) && SharedCatalog.Hash(TextFiles.ReadShared(target)) == hash) continue;
            var local = current == null ? null : SharedCatalog.Full(current, path);
            var text = local != null && File.Exists(local) && TextFiles.ReadShared(local) is var kept && SharedCatalog.Hash(kept) == hash
                ? kept : await http.GetStringAsync(Source + path, stop);
            // GitHub keeps files a few minutes: the index may be ahead of one of them.
            if (SharedCatalog.Hash(text) != hash)
                throw new InvalidOperationException(Strings.T("GitHub is still putting the new files in place: try again in a few minutes."));
            TextFiles.WriteAtomic(target, text, withBom: false);
        }
        TextFiles.WriteAtomic(SharedCatalog.Full(folder, SharedCatalog.IndexFile), indexText, withBom: false);
        return true;
    }
}
