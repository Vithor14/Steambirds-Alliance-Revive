using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.UI;

// A page of a tab whose controls are made the first time the page is shown, not when the tab is built.
//
// A page of the Server tab is dozens of controls and several files read; the launcher used to make all fifteen when PLAY was
// clicked, though only one is on screen at a time. The page's own constructor runs (and reads its files) when it is first opened,
// so it also shows the files as they are then, not as they were when the launcher started.
// Whatever must keep working while a page is closed (subscriptions to the server, the console's buffer) lives in LauncherContext,
// not in the page, and the page reads it when it is made.
internal sealed class LazyPage : Panel
{
    private Func<Control>? make;

    public LazyPage(Func<Control> make)
    {
        this.make = make;
        Dock = DockStyle.Fill;
    }

    // The control the page holds, null until it was made.
    public Control? Content { get; private set; }

    public bool IsBuilt => make == null;

    // Makes the page now (when it was not yet) and returns what it holds.
    public Control Build()
    {
        if (make == null) return Content!;
        Func<Control> factory = make;
        make = null;
        SuspendLayout();
        try
        {
            Content = Made(factory);
            Content.Dock = DockStyle.Fill;
            Controls.Add(Content);
        }
        finally
        {
            ResumeLayout(true);
        }
        return Content;
    }

    // A page that fails to open says so in its own place, like the editor tabs do: the rest of the launcher goes on.
    private static Control Made(Func<Control> factory)
    {
        try
        {
            return factory();
        }
        catch (Exception error)
        {
            CrashLog.Report(error, showDialog: false);
            return new Label
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16),
                Tag = TextRole.Bad,
                Text = L.F("This page could not open:\n\n{0}\n\nThe details were saved in {1}.", error.Message, LauncherPaths.ErrorLogFile)
            };
        }
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        if (Visible && make != null) Build();
        base.OnVisibleChanged(e);
    }
}
