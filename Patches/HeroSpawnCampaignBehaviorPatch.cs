using CampaignAIImprovements.Core;
using HarmonyLib;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;

namespace CampaignAIImprovements.Patches;

// CAI-FEATURE: New lord parties start with few men in a place of their own | gate: setting:ReturnWithFewMen | Postfix: the event for new parties also comes for quests, your clan and a new campaign
// __result can be null: Bellum Civile skips the method for some lords.
[HarmonyPatch(typeof(HeroSpawnCampaignBehavior), "SpawnLordParty")]
internal class HeroSpawnCampaignBehaviorPatch
{
    private static void Postfix(bool isNewGame, MobileParty? __result)
    {
        if (!isNewGame) Returns.Start(__result);
    }
}
