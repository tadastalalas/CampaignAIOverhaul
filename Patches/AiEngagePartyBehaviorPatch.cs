using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CampaignAIOverhaul.Diagnostics;
using HarmonyLib;
using TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors;
using TaleWorlds.CampaignSystem.Party;

namespace CampaignAIOverhaul.Patches;

// CAI-FEATURE: Lords in the open field treat everybody the same: whom they chase | gate: always | Transpiler: one factor in the middle of a product, the score is written straight into the lord's options
// In the game a lord goes after the player 20% more readily than after another lord. The war priorities a player sets as ruler stay (MainHero).
[HarmonyPatch(typeof(AiEngagePartyBehavior), "AiHourlyTick")]
internal class AiEngagePartyBehaviorPatch
{
    // "enemy == MainParty ? 1.2f : 1f"
    private const int PlayerChecks = 1;

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo? player = AccessTools.PropertyGetter(typeof(MobileParty), nameof(MobileParty.MainParty));
        List<CodeInstruction> code = instructions.ToList();
        List<CodeInstruction> checks = code.FindAll(i => i.Calls(player));
        if (checks.Count != PlayerChecks)
        {
            CaiLog.Error($"Lords chase the player more readily, as in the unmodded game: {checks.Count} checks instead of {PlayerChecks}.");
            return code;
        }

        checks[0].operand = AccessTools.Method(typeof(AiEngagePartyBehaviorPatch), nameof(Nobody));
        return code;
    }

    // No party is compared as equal to it.
    private static MobileParty? Nobody() => null;
}
