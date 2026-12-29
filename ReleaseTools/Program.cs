namespace SteambirdsReleaseTools;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        AppPaths paths;
        try { paths = AppPaths.Resolve(args); }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Release Tools", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        Strings.Load(AppSettings.Load(paths.Settings).Language == "en" ? null : paths.LanguageFile);

        // One window per project: a second start brings the first one to the front.
        using var instance = SingleInstance.Claim(paths.Project);
        if (instance == null) return;

        Directory.CreateDirectory(paths.Data);
        Application.Run(new MainForm(paths, instance));
    }
}
