using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Core;

// Everything a lord could tell about his plans. A stranger gets only the topic, in vague words.
internal readonly struct LordAnswer
{
    internal TalkTopic Topic { get; init; }
    internal Settlement? Place { get; init; }
    internal Hero? Hero { get; init; }
    internal MobileParty? Enemy { get; init; }

    // Days left. 0 = he does not know, or he is still on his way.
    internal int Days { get; init; }

    internal TalkNext Next { get; init; }
    internal Settlement? NextPlace { get; init; }
}
