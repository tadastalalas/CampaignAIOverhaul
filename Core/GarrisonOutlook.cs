using System;

namespace CampaignAIImprovements.Core;

// Could these attackers hold the place after the siege?
internal readonly struct GarrisonOutlook
{
    internal GarrisonOutlook(float men, float solidGarrison)
    {
        Men = Math.Max(0f, men);
        SolidGarrison = solidGarrison;
    }

    // Men they could leave behind, and how many it takes.
    internal float Men { get; }
    internal float SolidGarrison { get; }

    // 1 = they can leave a solid garrison.
    internal float SiegeScoreFactor
    {
        get
        {
            float share = SolidGarrison > 0f ? Math.Min(1f, Men / SolidGarrison) : 1f;
            return Balance.Castles.HopelessSiegeFactor + (1f - Balance.Castles.HopelessSiegeFactor) * share;
        }
    }
}
