using System;
using CampaignAIImprovements.Behaviors;
using CampaignAIImprovements.Core;
using CampaignAIImprovements.Diagnostics;
using HarmonyLib;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Localization;

namespace CampaignAIImprovements.Patches;

// CAI-FEATURE: Lords show their reasons | gate: setting:ShowReasons | Postfix: adds a line below the text about what a party does (party and army tooltip, party list)
// Low priority = after other mods: Bellum Civile replaces this text for armies that support another one.
[HarmonyPatch(typeof(CampaignUIHelper), nameof(CampaignUIHelper.GetMobilePartyBehaviorText))]
[HarmonyPriority(Priority.Low)]
internal class CampaignUIHelperPatch
{
    private static bool _isBroken;

    private static void Postfix(MobileParty party, ref string __result)
    {
        if (!ModSettings.ShowReasons || _isBroken || party == null || string.IsNullOrEmpty(__result)) return;
        try
        {
            if (GoalKeeper.Current is { } keeper && Texts.ForReason(keeper.ReasonOf(party)) is { } reason) __result += "\n" + reason;
        }
        catch (Exception ex)
        {
            _isBroken = true;
            CaiLog.Error("The reasons in the tooltips are turned off for this session.", ex);
        }
    }
}
