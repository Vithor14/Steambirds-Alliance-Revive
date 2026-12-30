using System.Collections.Concurrent;

namespace SteambirdsReleaseTools;

// What was worked out from a file, kept while its size and time stand: a comparison asks about hundreds of files and most
// did not change since the last one.
internal sealed class FileCache<T> where T : class
{
    private readonly ConcurrentDictionary<string, (long Length, long Written, T Value)> _kept = new(StringComparer.OrdinalIgnoreCase);

    // Null when the file is not there. What "work" throws (a file that cannot be read now) is not kept.
    public T? Get(string file, Func<string, T> work)
    {
        var info = new FileInfo(file);
        if (!info.Exists) return null;
        long length = info.Length, written = info.LastWriteTimeUtc.Ticks;
        if (_kept.TryGetValue(file, out var known) && known.Length == length && known.Written == written) return known.Value;
        var value = work(file);
        _kept[file] = (length, written, value);
        return value;
    }
}
