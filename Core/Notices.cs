using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace CampaignAIImprovements.Core;

// Short messages on the map.
internal static class Notices
{
    internal static void BrokeIn(Hero lord, Settlement place, int losses) =>
        MBInformationManager.AddQuickInformation(Texts.BrokeIn(lord, place, losses), announcerCharacter: lord.CharacterObject);
}
