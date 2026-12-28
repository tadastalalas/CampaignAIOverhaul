using TaleWorlds.CampaignSystem.Party;

namespace CampaignAIOverhaul.Core;

// The enemy army a lord goes after with his own.
internal sealed class Hunt
{
    internal Hunt(MobileParty enemy, double startHour)
    {
        Enemy = enemy;
        StartHour = startHour;
    }

    internal MobileParty Enemy { get; }
    internal double StartHour { get; }
}
