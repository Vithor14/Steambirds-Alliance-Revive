using System.Security.Cryptography;
using System.Text;

namespace SteambirdsReleaseTools;

// One program per project folder: a second start wakes the first one (which comes to the front) and leaves.
// Two windows could otherwise run two builds over the same files.
internal sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _wake;
    private RegisteredWaitHandle? _waiting;

    private SingleInstance(Mutex mutex, EventWaitHandle wake) { _mutex = mutex; _wake = wake; }

    public static SingleInstance? Claim(string project)
    {
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(project.ToLowerInvariant())), 0, 8);
        var mutex = new Mutex(true, "SteambirdsReleaseTools-" + key, out bool first);
        var wake = new EventWaitHandle(false, EventResetMode.AutoReset, "SteambirdsReleaseTools-wake-" + key);
        if (first) return new SingleInstance(mutex, wake);

        Native.AllowForeground();   // the first one may come to the front: this process has the right to give
        wake.Set();
        wake.Dispose();
        mutex.Dispose();
        return null;
    }

    public void OnWake(Action action) =>
        _waiting = ThreadPool.RegisterWaitForSingleObject(_wake, (_, _) => action(), null, Timeout.Infinite, executeOnlyOnce: false);

    public void Dispose()
    {
        _waiting?.Unregister(null);
        _wake.Dispose();
        _mutex.Dispose();
    }
}
