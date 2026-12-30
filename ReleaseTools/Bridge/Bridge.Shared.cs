using System.Text.Json;
using SteambirdsReleaseTools.Videos;

namespace SteambirdsReleaseTools;

// The videos and analyses everybody gets (Videos\SharedCatalog.cs): brought into yours when the program opens and when
// new ones are downloaded, and written to VideoData\ by the maintainer's own program.
internal sealed partial class Bridge
{
    private SharedSync _sharedSync = null!;
    private SharedExport? _export;
    private System.Threading.Timer? _exportSoon;
    private readonly object _exporting = new();
    private bool _downloadingShared;

    private void StartShared()
    {
        _sharedSync = new SharedSync(_videos, _paths.Data);
        BringShared();
        // Only the program of the maintainer, with its own data, writes the shared set.
        if (AppInfo.Analyser || !_paths.OwnData) return;
        _export = new SharedExport(_paths.SharedData, _paths.Data);
        _exportSoon = new System.Threading.Timer(_ => Export());
        _videos.Saved += ExportSoon;
        _closeUps.Saved += ExportSoon;
        ExportSoon();
    }

    // The newest set this program has: the one it came with, or one downloaded after.
    private string? SharedSource() => SharedCatalog.Newest([_paths.SharedData, SharedDownload.Folder(_paths.Data)]);

    private SharedSync.Result? BringShared()
    {
        try { return _sharedSync.Run(SharedSource()); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    private void ExportSoon() => _exportSoon?.Change(5000, Timeout.Infinite);

    private void Export()
    {
        lock (_exporting)
        {
            // Another program may hold a file (git, an editor): it is written at the next change.
            try { _export?.Run(_videos.Videos); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        }
    }

    private void StopShared()
    {
        _exportSoon?.Dispose();
        Export();
    }

    // "Get new analyses": the set on GitHub, when it is newer than what you have.
    private async Task<object?> GetShared()
    {
        if (_downloadingShared) throw new InvalidOperationException(Strings.T("It is being downloaded already."));
        _downloadingShared = true;
        try
        {
            if (!await SharedDownload.Run(_paths.Data, SharedSource())) return new { newer = false };
            var brought = BringShared();
            return new { newer = true, videos = brought?.Videos ?? 0, analyses = brought?.Analyses ?? 0 };
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException(ex.StatusCode == System.Net.HttpStatusCode.NotFound
                ? Strings.T("Nothing is published on GitHub yet.")
                : Strings.T("GitHub did not answer: check the internet connection."));
        }
        catch (TaskCanceledException) { throw new InvalidOperationException(Strings.T("GitHub did not answer: check the internet connection.")); }
        finally { _downloadingShared = false; }
    }
}
