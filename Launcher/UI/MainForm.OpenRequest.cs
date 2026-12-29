using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.UI;

// --open-ai (Core\OpenRequest.cs): the AI asked for opens in the Enemy AI tab, at the start and whenever another start asks
// for one while this window is open.
internal sealed partial class MainForm
{
    public void TakeOpenRequests(EventWaitHandle signal, OpenRequest.Ask? first)
    {
        Shown += (_, _) =>
        {
            RegisteredWaitHandle wait = ThreadPool.RegisterWaitForSingleObject(signal, (_, _) =>
            {
                OpenRequest.Ask? asked = OpenRequest.Take();
                if (asked != null && IsHandleCreated) BeginInvoke(() => ShowAi(asked));
            }, null, Timeout.Infinite, executeOnlyOnce: false);
            FormClosed += (_, _) => wait.Unregister(null);
            if (first != null) BeginInvoke(() => ShowAi(first));
        };
    }

    private void ShowAi(OpenRequest.Ask ask)
    {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        LoadCreate();
        OpenAi(null);                                   // the tab
        aiTab?.OpenBrain(ask.Ai, ask.Unit);
    }
}
