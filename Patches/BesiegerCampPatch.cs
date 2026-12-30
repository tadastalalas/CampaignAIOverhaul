using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using CampaignAIOverhaul.Diagnostics;
using HarmonyLib;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Patches;

// CAI-FEATURE: Besiegers treat everybody the same and storm only when they are stronger | gate: always | Transpiler: both numbers are in the middle of a private method
// The game counts all defenders half while the player is inside. And its bonus for the walls never stops shrinking: from about hour 136 on, walls
// would count against the defenders. Every number we copy from this check is in Core\BreakInRules.cs.
[HarmonyPatch(typeof(BesiegerCamp), "StartingAssaultOnBesiegedSettlementIsLogical")]
internal class BesiegerCampPatch
{
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        MethodInfo? player = AccessTools.PropertyGetter(typeof(MobileParty), nameof(MobileParty.MainParty));
        MethodInfo? placeOf = AccessTools.PropertyGetter(typeof(MobileParty), nameof(MobileParty.CurrentSettlement));
        MethodInfo? pow = AccessTools.Method(typeof(MathF), nameof(MathF.Pow), new[] { typeof(float), typeof(float) });

        // MobileParty.MainParty.CurrentSettlement == SiegeEvent.BesiegedSettlement ? 0.5f : 1f
        CodeMatcher matcher = new CodeMatcher(instructions).MatchStartForward(new CodeMatch(i => i.Calls(player)), new CodeMatch(i => i.Calls(placeOf)));
        if (matcher.ReportFailure(original, LogProblem)) return instructions;
        matcher.Advance(1).Set(OpCodes.Call, AccessTools.Method(typeof(BesiegerCampPatch), nameof(Nowhere)));

        // MathF.Pow(settlementAdvantage, x)
        matcher.Start().MatchStartForward(new CodeMatch(i => i.Calls(pow)));
        if (matcher.ReportFailure(original, LogProblem)) return instructions;
        return matcher.Set(OpCodes.Call, AccessTools.Method(typeof(BesiegerCampPatch), nameof(WallBonus))).InstructionEnumeration();
    }

    // Where the player is does not matter.
    private static Settlement? Nowhere(MobileParty player) => null;

    private static float WallBonus(float advantage, float power) => MathF.Pow(advantage, Math.Max(0f, power));

    private static void LogProblem(string problem) => CaiLog.Error("Besiegers decide as in the unmodded game when to storm: " + problem);
}
