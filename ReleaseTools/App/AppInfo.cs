namespace SteambirdsReleaseTools;

// The same code makes two programs: the maintainer's Release Tools and, with VIDEOANALYSER (VideoAnalyser\), the
// Steambirds Video Analyser of the release.
internal static class AppInfo
{
#if VIDEOANALYSER
    public const bool Analyser = true;
    public const string Title = "Steambirds Video Analyser";
    // Its own folder under the temporary folder, so that both programs never work in the same frames.
    public const string TempFolder = "SteambirdsVideoAnalyser";
#else
    public const bool Analyser = false;
    public const string Title = "Release Tools";
    public const string TempFolder = "SteambirdsReleaseTools";
#endif
}
