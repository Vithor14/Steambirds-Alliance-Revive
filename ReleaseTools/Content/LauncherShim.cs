namespace SteambirdsLauncher.Core;

// JsoncFile.cs is compiled into this program as it is; its error texts go through L, which here keeps them in English.
internal static class L
{
    public static string T(string text) => text;
    public static string F(string format, params object[] args) => string.Format(format, args);
}
