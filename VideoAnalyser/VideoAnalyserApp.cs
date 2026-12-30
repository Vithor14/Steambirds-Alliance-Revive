using SteambirdsReleaseTools;

namespace SteambirdsVideoAnalyser;

// What the launcher tells the analyser: its data folder, its install (where video-analyser\ is), the exe that opens an AI in
// the editor, the language its own window uses ("" when the player never chose one), the player's name, the community
// server that takes analyses and the project's repository.
public sealed record AnalyserOptions(
    string DataFolder, string Install, string Launcher, string Language, string PlayerName, string Server, string Repository);

// The one entry of the program: the launcher calls it for --video-analyser, on its own STA thread.
public static class AnalyserApp
{
    // Held while the program runs, so the launcher's updater knows the files of this install are in use.
    public static string InstallMutex(string install) => "SteambirdsVideoAnalyser-install-" + SingleInstance.Key(install);

    public static void Run(AnalyserOptions options)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var paths = AppPaths.ForAnalyser(options.DataFolder, options.Install, options.Launcher);
        var settings = AppSettings.Load(paths.Settings);
        // The first time: the launcher's language, else Windows'. A language the window does not have is shown in English.
        if (!File.Exists(paths.Settings))
        {
            var language = options.Language.Length > 0 ? options.Language : System.Globalization.CultureInfo.CurrentUICulture.Name;
            var two = language.Split('-')[0].ToLowerInvariant();
            settings.Language = Strings.Offered.FirstOrDefault(code => code.Split('-')[0] == two) ?? "en";
            settings.Save();
        }
        Strings.Load(paths.LanguageFile(settings.Language));
        AnalyserContext.Options = options;

        // One window per data folder: two would write the same list.
        using var instance = SingleInstance.Claim(paths.Data, "SteambirdsVideoAnalyser");
        if (instance == null) return;
        using var held = new Mutex(false, InstallMutex(options.Install));

        Directory.CreateDirectory(paths.Data);
        Application.Run(new MainForm(paths, instance));
    }
}
