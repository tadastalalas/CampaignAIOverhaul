using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Core;

// Can a party on land walk there on a nearly straight way? Asks the map itself: MapDistanceModel only estimates short ways.
internal static class OpenGround
{
    // The game's own size of a party for finding a way.
    private const float PartyRadius = 0.3f;

    internal static bool IsOpen(MobileParty party, Vec2 way, out CampaignVec2 point)
    {
        point = new CampaignVec2(party.Position.ToVec2() + way, true);
        if (!point.IsValid() || !NavigationHelper.IsPositionValidForNavigationType(point.Face, MobileParty.NavigationType.Default)) return false;

        // The same piece of ground: nothing can be in between.
        if (point.Face.FaceIndex == party.CurrentNavigationFace.FaceIndex) return true;
        int[] closed = Campaign.Current.Models.PartyNavigationModel.GetInvalidTerrainTypesForNavigationType(MobileParty.NavigationType.Default);
        float limit = way.Length * Balance.Bandits.LongestDetour;
        return Campaign.Current.MapSceneWrapper.GetPathDistanceBetweenAIFaces(party.CurrentNavigationFace, point.Face, party.Position.ToVec2(), point.ToVec2(), PartyRadius, limit, out float distance, closed,
                   Campaign.Current.Models.MapDistanceModel.RegionSwitchCostFromLandToSea, Campaign.Current.Models.MapDistanceModel.RegionSwitchCostFromSeaToLand)
               && distance <= limit;
    }
}
