using SteambirdsLauncher.Core;
using SteambirdsShared;

namespace SteambirdsLauncher.UI;

// MapsPage (part): the rows of the tutorial missions' dungeons (Shared\Maps\CampaignDungeons.cs). They work like any other
// dungeon's (carrier in the Nexus, map or rooms folder); only switching one off means something more.
internal sealed partial class MapsPage
{
    private void BuildCampaignCells(DataGridViewRow row)
    {
        if (!CampaignDungeons.IsCampaign(row.Tag as string ?? "")) return;
        row.Cells["active"].ToolTipText = L.T("Off: the Mission Transport stops offering this tutorial mission, so a pilot cannot go past it.");
    }
}
