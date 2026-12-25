using System;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIImprovements.Core;

// Another mod that has a say in where lords go.
internal sealed class Influencer
{
    internal Influencer(string modId, Func<MobileParty, Settlement, string, float> factor, Func<MobileParty, Settlement, string, string?>? reason)
    {
        ModId = modId;
        Factor = factor;
        Reason = reason;
    }

    internal string ModId { get; }
    internal Func<MobileParty, Settlement, string, float> Factor { get; }
    internal Func<MobileParty, Settlement, string, string?>? Reason { get; }

    // It failed, or it is no longer registered.
    internal bool IsOff { get; set; }

    // Its answers since the last daily line of the log.
    internal int Asked { get; private set; }
    internal int Raised { get; private set; }
    internal int Lowered { get; private set; }
    internal int Forbidden { get; private set; }

    internal void Count(float factor, bool isForbidden)
    {
        Asked++;
        if (isForbidden) Forbidden++;
        else if (factor > 1f) Raised++;
        else if (factor < 1f) Lowered++;
    }

    internal void StartCounting() => Asked = Raised = Lowered = Forbidden = 0;
}
