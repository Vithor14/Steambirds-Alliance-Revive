using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace SteambirdsReleaseTools;

// The window: one web view showing web\, which talks to the program through the bridge.
internal sealed class MainForm : Form
{
    private const string Home = "https://releasetools.local/";
    private static readonly Color DarkBack = Color.FromArgb(0x18, 0x13, 0x20), LightBack = Color.FromArgb(0xF2, 0xED, 0xE1);

    private readonly AppPaths _paths;
    private readonly AppSettings _settings;
    private readonly RunHistory _history;
    private readonly ScriptRunner _runner;
    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };
    private Bridge? _bridge;
    private bool _dark;

    public MainForm(AppPaths paths, SingleInstance instance)
    {
        _paths = paths;
        _settings = AppSettings.Load(paths.Settings);
        _history = new RunHistory(paths.RunHistory, paths.Logs);
        _runner = new ScriptRunner(paths, _settings, _history);
        _dark = _settings.Theme != "light";

        Text = "Release Tools";
        if (Environment.ProcessPath is { } exe) Icon = Icon.ExtractAssociatedIcon(exe);
        AutoScaleMode = AutoScaleMode.Dpi;
        MinimumSize = new Size(720, 500);
        BackColor = _dark ? DarkBack : LightBack;
        _web.DefaultBackgroundColor = BackColor;
        Controls.Add(_web);
        PlaceWindow();

        instance.OnWake(() => { if (IsHandleCreated) BeginInvoke(() => Native.BringToFront(Handle)); });
        Load += async (_, _) => await StartWeb();
        FormClosing += CloseWindow;
    }

    public void ApplyTheme(bool dark)
    {
        _dark = dark;
        BackColor = dark ? DarkBack : LightBack;
        if (IsHandleCreated) Native.TitleBar(Handle, dark, dark ? Color.FromArgb(0x0E, 0x0A, 0x13) : LightBack);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyTheme(_dark);
    }

    private void PlaceWindow()
    {
        StartPosition = FormStartPosition.CenterScreen;
        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
        Size = new Size(Math.Min(1500, area.Width - 40), Math.Min(940, area.Height - 40));
        if (_settings.Window is { Length: 4 } w)
        {
            var saved = new Rectangle(w[0], w[1], w[2], w[3]);
            if (Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(saved)))
            {
                StartPosition = FormStartPosition.Manual;
                Bounds = saved;
            }
        }
        if (_settings.Maximized) WindowState = FormWindowState.Maximized;
    }

    private async Task StartWeb()
    {
        try
        {
            var environment = await CoreWebView2Environment.CreateAsync(null, _paths.WebViewData);
            await _web.EnsureCoreWebView2Async(environment);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, Strings.T("The window needs the Microsoft Edge WebView2 Runtime.") +
                                  "\n\nhttps://developer.microsoft.com/microsoft-edge/webview2/\n\n" + ex.Message,
                "Release Tools", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
            return;
        }

        var core = _web.CoreWebView2;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsPasswordAutosaveEnabled = false;
        core.Settings.IsGeneralAutofillEnabled = false;
        core.Settings.IsSwipeNavigationEnabled = false;
        core.Settings.AreDevToolsEnabled = Environment.GetEnvironmentVariable("RELEASE_TOOLS_DEVTOOLS") == "1";
        core.SetVirtualHostNameToFolderMapping("releasetools.local", _paths.Web, CoreWebView2HostResourceAccessKind.Allow);
        // The game's unit pictures, drawn on this PC by the game export (never part of the project).
        var pictures = GameUnits.PicturesFolder(_paths);
        if (Directory.Exists(pictures))
            core.SetVirtualHostNameToFolderMapping(GameUnits.PictureHost, pictures, CoreWebView2HostResourceAccessKind.DenyCors);
        // The backgrounds of the places, drawn on this PC into the program's data.
        var backgrounds = Videos.Backgrounds.Folder(_paths);
        Directory.CreateDirectory(backgrounds);
        core.SetVirtualHostNameToFolderMapping(Videos.Backgrounds.Host, backgrounds, CoreWebView2HostResourceAccessKind.DenyCors);
        // YouTube's player lives in a page of its own, so that the window's page loads no code from outside.
        core.SetVirtualHostNameToFolderMapping("player.releasetools.local", Path.Combine(_paths.Web, "player"), CoreWebView2HostResourceAccessKind.DenyCors);
        core.NavigationStarting += (_, e) =>
        {
            if (e.Uri.StartsWith(Home, StringComparison.OrdinalIgnoreCase)) return;
            e.Cancel = true;
            OpenLink(e.Uri);
        };
        core.NewWindowRequested += (_, e) => { e.Handled = true; OpenLink(e.Uri); };
        // The browser's menu only where it helps: in a text field or over selected text.
        core.ContextMenuRequested += (_, e) =>
        {
            if (!e.ContextMenuTarget.IsEditable && !e.ContextMenuTarget.HasSelection) e.Handled = true;
        };
        // The files of web\ change with each build; the view must not show old copies.
        await core.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.DiskCache);

        _bridge = new Bridge(this, core, _paths, _settings, _runner, _history);
        core.Navigate(Home + "index.html");
    }

    public static void OpenLink(string url)
    {
        if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) return;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { }
    }

    private void CloseWindow(object? sender, FormClosingEventArgs e)
    {
        // Also when another program asks the window to close (it reads as "task manager"); never in a Windows shutdown.
        var question = e.CloseReason == CloseReason.WindowsShutDown ? null
            : _runner.Busy
                ? Strings.T("A script is still running: {0}. Closing stops it. Close anyway?").Replace("{0}", Strings.T(_runner.Current!.Script.Title))
            : _bridge?.JobRunning != true ? null
            : _bridge.JobKind == "publish"
                ? Strings.T("The release is being published. Closing now can leave it half done. Close anyway?")
                : Strings.T("The publish screen is still working. Closing stops it. Close anyway?");
        if (question != null && MessageBox.Show(this, question, "Release Tools", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            e.Cancel = true;
            return;
        }
        _runner.Stop();
        _bridge?.Dispose();

        var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        _settings.Window = [bounds.X, bounds.Y, bounds.Width, bounds.Height];
        _settings.Maximized = WindowState == FormWindowState.Maximized;
        _settings.Save();
    }
}
