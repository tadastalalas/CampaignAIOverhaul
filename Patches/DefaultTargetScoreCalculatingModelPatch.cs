using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CampaignAIOverhaul.Diagnostics;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Patches;

// CAI-FEATURE: Besiegers treat everybody the same: choosing a target | gate: always | Transpiler: the numbers are in the middle of a sum, a model wrapper only sees the result
// The game counts the player inside a place 50%, his army 80% and then everybody there 80%, and the player and his army close by 50%. So his places
// are attacked more readily than those of other lords. Its rules for the war priorities a player sets as ruler stay (MainHero without his place).
[HarmonyPatch(typeof(DefaultTargetScoreCalculatingModel), nameof(DefaultTargetScoreCalculatingModel.GetTargetScoreForFaction))]
internal class DefaultTargetScoreCalculatingModelPatch
{
    // "party == MainParty" and "party.Army.LeaderParty == MainParty", inside the place and close by.
    private const int PlayerChecks = 4;

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        MethodInfo? player = AccessTools.PropertyGetter(typeof(MobileParty), nameof(MobileParty.MainParty));
        MethodInfo? hero = AccessTools.PropertyGetter(typeof(Hero), nameof(Hero.MainHero));
        MethodInfo? placeOf = AccessTools.PropertyGetter(typeof(Hero), nameof(Hero.CurrentSettlement));

        CodeMatcher matcher = new CodeMatcher(instructions).MatchStartForward(new CodeMatch(i => i.Calls(hero)), new CodeMatch(i => i.Calls(placeOf)));
        if (matcher.ReportFailure(original, LogProblem)) return instructions;
        matcher.Advance(1).Set(OpCodes.Call, AccessTools.Method(typeof(DefaultTargetScoreCalculatingModelPatch), nameof(Nowhere)));

        int found = matcher.Instructions().Count(i => i.Calls(player));
        if (found != PlayerChecks)
        {
            LogProblem($"{found} checks for the player instead of {PlayerChecks}.");
            return instructions;
        }

        MethodInfo nobody = AccessTools.Method(typeof(DefaultTargetScoreCalculatingModelPatch), nameof(Nobody));
        matcher.Start().MatchStartForward(new CodeMatch(i => i.Calls(player))).Repeat(match => match.SetAndAdvance(OpCodes.Call, nobody));
        return matcher.InstructionEnumeration();
    }

    // Where the player is does not matter.
    private static Settlement? Nowhere(Hero player) => null;

    // No party is compared as equal to it.
    private static MobileParty? Nobody() => null;

    private static void LogProblem(string problem) => CaiLog.Error("Places with the player inside are attacked as in the unmodded game: " + problem);
}
