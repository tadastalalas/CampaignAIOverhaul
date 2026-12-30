using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Core
{
    // Stand-in for Core\OpenGround.cs, which asks the map. Closed: points nobody can walk to.
    internal static class OpenGround
    {
        internal static Func<Vec2, bool> Closed = _ => false;

        internal static bool IsOpen(MobileParty party, Vec2 way, out CampaignVec2 point)
        {
            Vec2 there = party.Position.ToVec2() + way;
            point = new CampaignVec2(there, true);
            return !Closed(there);
        }
    }
}
