using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.UI;

// MainForm (part): the launcher's own checks, run by `SteambirdsLauncher.exe --startup-selftest --data <folder>` (Program.cs, Core\PerfLog.cs).
// It opens the window out of sight, loads PLAY and CREATE the way their buttons do, optionally opens a tab and leaves the launcher alone to
// count its idle processor time (--tab, --idle), optionally switches the language (--language <code>) and takes a picture of every page (--shots <folder>), writes
// logs\startup-timing.txt and closes.
internal sealed partial class MainForm
{
    // The window of a check is placed out of sight and left out of the taskbar: nobody has to watch it.
    private void HideSelfTestWindow()
    {
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        WindowState = FormWindowState.Normal;
        Location = new Point(-30000, 100);
    }

    private void RunStartupSelfTest()
    {
        PerfLog.Time("LoadPlay (total)", LoadPlay);
        PerfLog.Time("LoadCreate (total)", LoadCreate);
        PerfLog.Time("first paint of the loaded tabs", () =>
        {
            Application.DoEvents();
            Refresh();
        });
        if (PerfLog.Language.Length > 0)
            PerfLog.Time("switch the language to " + PerfLog.Language, () =>
            {
                context.Settings.Language = PerfLog.Language;
                OnLanguageChanged();
                Pump();
            });
        if (PerfLog.ShotsFolder.Length > 0) PerfLog.Time("pictures of every page", () => TakePictures(PerfLog.ShotsFolder));
        if (PerfLog.Tab.Length > 0)
            PerfLog.Time("open the " + PerfLog.Tab + " tab", () =>
            {
                nav?.Select(PerfLog.Tab);
                Application.DoEvents();
            });
        PerfLog.Mark("done");
        if (PerfLog.IdleSeconds <= 0)
        {
            PerfLog.Write(Path.Combine(LauncherPaths.LogsFolder, "startup-timing.txt"));
            Close();
            return;
        }
        // --idle <seconds>: leave the loaded launcher alone and report, every 10 seconds, how much processor time it used meanwhile.
        TimeSpan cpuBefore = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;
        DateTime wallBefore = DateTime.Now;
        TimeSpan cpuLast = cpuBefore;
        var wait = new System.Windows.Forms.Timer { Interval = 10000 };
        wait.Tick += (_, _) =>
        {
            TimeSpan cpuNow = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;
            double wall = (DateTime.Now - wallBefore).TotalMilliseconds;
            PerfLog.Mark("idle " + wall.ToString("0") + " ms: the last 10 s used " + (cpuNow - cpuLast).TotalMilliseconds.ToString("0") + " ms of processor time");
            cpuLast = cpuNow;
            if (wall < PerfLog.IdleSeconds * 1000 - 500) return;
            wait.Stop();
            PerfLog.Write(Path.Combine(LauncherPaths.LogsFolder, "startup-timing.txt"));
            Close();
        };
        wait.Start();
    }

    // One picture of the window for each main tab and, inside it, for each page of its side navigation or sub-tabs. A page that fails to open
    // is in the picture as the message it shows, and a page that throws is told in the timing file.
    private void TakePictures(string folder)
    {
        Directory.CreateDirectory(folder);
        if (nav == null) return;
        var keys = new List<string> { "welcome", "client", "server", "map", "room", "ai", "formation", "settings" };
        foreach (string key in keys)
        {
            if (!nav.Has(key)) continue;
            try
            {
                nav.Select(key);
                Pump();
                Picture(folder, key);
                IPageSwitcher? inner = FindSwitcher(nav, key == "settings" ? 1 : 0);
                if (inner == null) continue;
                for (int index = 0; index < inner.PageCount; index++)
                {
                    inner.SelectedPage = index;
                    Pump();
                    string title = new string(inner.PageTitle(index).Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
                    Picture(folder, key + "-" + (index + 1).ToString("00") + "-" + title);
                }
            }
            catch (Exception error)
            {
                PerfLog.Mark("picture of " + key + " failed: " + error.Message);
                CrashLog.Report(error, showDialog: false);
            }
        }
    }

    // The first switcher found below the page that is on screen: the side navigation of Server, the sub-tabs of Settings.
    private IPageSwitcher? FindSwitcher(Control root, int skip)
    {
        IPageSwitcher? found = null;
        void Walk(Control control)
        {
            foreach (Control child in control.Controls)
            {
                if (!child.Visible) continue;
                if (found == null && child is IPageSwitcher switcher && !ReferenceEquals(child, nav))
                {
                    if (skip-- <= 0)
                    {
                        found = switcher;
                        return;
                    }
                }
                Walk(child);
                if (found != null) return;
            }
        }
        Walk(root);
        return found;
    }

    private static void Pump()
    {
        for (int round = 0; round < 6; round++)
        {
            Application.DoEvents();
            Thread.Sleep(40);
        }
    }

    // The window is out of sight, where Windows does not paint it: every control draws itself into the picture instead (DrawToBitmap).
    private void Picture(string folder, string name)
    {
        using var bitmap = new Bitmap(ClientSize.Width, ClientSize.Height);
        DrawToBitmap(bitmap, new Rectangle(Point.Empty, ClientSize));
        bitmap.Save(Path.Combine(folder, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
    }
}
