using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Ai;

// The API keys, kept encrypted by Windows (DPAPI: only your account on this PC can read them) in data\keys.json.
// The page never gets a key back, only whether there is one and how it ends.
internal sealed class KeyStore
{
    public static readonly string[] Names = ["gemini", "youtube", "other"];

    private readonly string _file;

    public KeyStore(string dataFolder) => _file = Path.Combine(dataFolder, "keys.json");

    public string Get(string name)
    {
        var all = Load();
        if (!all.TryGetValue(name, out var stored)) return "";
        try { return Encoding.UTF8.GetString(Unprotect(Convert.FromBase64String(stored))); }
        catch (Exception ex) when (ex is FormatException or Win32Exception) { return ""; }
    }

    public bool Has(string name) => Get(name).Length > 0;

    // "…a1b2", or "" without a key.
    public string Hint(string name)
    {
        var key = Get(name);
        return key.Length == 0 ? "" : "…" + key[^Math.Min(4, key.Length)..];
    }

    public void Set(string name, string key)
    {
        if (!Names.Contains(name)) throw new InvalidOperationException("Unknown key.");
        var all = Load();
        key = key.Trim();
        if (key.Length == 0) all.Remove(name);
        else all[name] = Convert.ToBase64String(Protect(Encoding.UTF8.GetBytes(key)));
        TextFiles.WriteAtomic(_file, JsonSerializer.Serialize(all), withBom: false);
    }

    private Dictionary<string, string> Load()
    {
        if (!File.Exists(_file)) return [];
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(TextFiles.ReadShared(_file)) ?? []; }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob
    {
        public int Size;
        public IntPtr Data;
    }

    private const int UiForbidden = 0x1;

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(ref Blob input, string? description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, ref Blob output);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, ref Blob output);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    private static byte[] Protect(byte[] plain) => Call(plain, (ref Blob input, ref Blob output) =>
        CryptProtectData(ref input, "Steambirds Release Tools", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, UiForbidden, ref output));

    private static byte[] Unprotect(byte[] stored) => Call(stored, (ref Blob input, ref Blob output) =>
        CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, UiForbidden, ref output));

    private delegate bool Operation(ref Blob input, ref Blob output);

    private static byte[] Call(byte[] bytes, Operation run)
    {
        var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        var output = new Blob();
        try
        {
            var input = new Blob { Size = bytes.Length, Data = handle.AddrOfPinnedObject() };
            if (!run(ref input, ref output)) throw new Win32Exception(Marshal.GetLastWin32Error());
            var result = new byte[output.Size];
            Marshal.Copy(output.Data, result, 0, output.Size);
            return result;
        }
        finally
        {
            handle.Free();
            if (output.Data != IntPtr.Zero) LocalFree(output.Data);
        }
    }
}
