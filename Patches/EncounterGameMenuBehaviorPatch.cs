using System;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using HarmonyLib;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Patches;

// CAI-FEATURE: Most men for a break-in, for the player too: by land | gate: setting:BreakInMaxMen | Postfix: greys out the option when his party or army is too big, not as ruler, at a place of his clan or in a last stand
// The game asks both options and the attack on the besiegers with the same method, so the limit has to be set at each option.
[HarmonyPatch(typeof(EncounterGameMenuBehavior), "break_in_to_help_defender_side_on_condition")]
internal class EncounterGameMenuBehaviorBreakInPatch
{
    private static bool _isBroken;

    private static void Postfix(MenuCallbackArgs args, bool __result) => Limit(args, __result);

    // What the game has ruled out already keeps its own reason.
    internal static void Limit(MenuCallbackArgs args, bool isOffered)
    {
        if (!isOffered || _isBroken || args is not { IsEnabled: true }) return;
        try
        {
            if (!BreakIns.IsPlayerTooBig(Settlement.CurrentSettlement?.SiegeEvent)) return;
            args.IsEnabled = false;
            args.Tooltip = Texts.TooManyMen(ModSettings.BreakInMaxMen);
        }
        catch (Exception ex)
        {
            _isBroken = true;
            CaiLog.Error("Nothing limits the player's break-ins any more in this session.", ex);
        }
    }
}

// CAI-FEATURE: Most men for a break-in, for the player too: through a blockade | gate: setting:BreakInMaxMen | Postfix: greys out the option when his party or army is too big, not as ruler, at a place of his clan or in a last stand
[HarmonyPatch(typeof(EncounterGameMenuBehavior), "attack_blockade_besieger_side_break_in_on_condition")]
internal class EncounterGameMenuBehaviorBlockadeBreakInPatch
{
    private static void Postfix(MenuCallbackArgs args, bool __result) => EncounterGameMenuBehaviorBreakInPatch.Limit(args, __result);
}
