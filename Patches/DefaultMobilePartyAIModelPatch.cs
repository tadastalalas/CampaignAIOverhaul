using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CampaignAIOverhaul.Diagnostics;
using HarmonyLib;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;

namespace CampaignAIOverhaul.Patches;

// CAI-FEATURE: Lords in the open field treat everybody the same: attack or run | gate: always | Transpiler: the numbers are in the middle of a long loop, a model wrapper only sees the result
// In the game nobody attacks anybody while a stronger player is close by, friends of a lord count for him, but not the player, friends who
// come from afar to a battle count against everybody except the player, and caravans and villagers fear him more than other enemies.
// What stays: who may not attack him for some hours, because he paid for it or was just released, and what the game needs for his battles.
[HarmonyPatch(typeof(DefaultMobilePartyAIModel), nameof(DefaultMobilePartyAIModel.GetBestInitiativeBehavior))]
internal class DefaultMobilePartyAIModelGetBestInitiativeBehaviorPatch
{
    // "is he the player": the stronger party close by, the friend.
    private const int PlayerQuestions = 2;

    // "target != MainParty && (MainParty.Army == null || target != MainParty.Army.LeaderParty)": friends who come from afar.
    private const int PlayerAsTarget = 3;

    // "(caravan || villager) && target == MainParty"
    private const int PlayerAsThreat = 1;

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo? player = AccessTools.PropertyGetter(typeof(MobileParty), nameof(MobileParty.MainParty));
        MethodInfo? isPlayer = AccessTools.PropertyGetter(typeof(MobileParty), nameof(MobileParty.IsMainParty));
        MethodInfo? armyOf = AccessTools.PropertyGetter(typeof(MobileParty), nameof(MobileParty.Army));
        MethodInfo? isInArmy = AccessTools.Method(typeof(Army), nameof(Army.DoesLeaderPartyAndAttachedPartiesContain));
        MethodInfo? mayAttack = AccessTools.Method(typeof(MobilePartyAIModel), nameof(MobilePartyAIModel.ShouldConsiderAttacking));

        List<CodeInstruction> code = instructions.ToList();
        List<int> questions = Find(code, 0, code.Count, isPlayer);
        int start = code.FindIndex(i => i.Calls(isInArmy)), last = code.FindLastIndex(i => i.Calls(mayAttack));
        if (questions.Count != PlayerQuestions || start < 0 || last < 0) return GiveUp(code, $"{questions.Count} questions for the player, landmarks {start} and {last}.");

        List<int> asTarget = Find(code, start, questions[1], player), asThreat = Find(code, last, code.Count, player);
        if (asTarget.Count != PlayerAsTarget || asThreat.Count != PlayerAsThreat || asTarget.Skip(1).Any(i => !code[i + 1].Calls(armyOf)))
            return GiveUp(code, $"{asTarget.Count} checks for the player as the target, {asThreat.Count} as a threat.");

        foreach (int i in questions) Call(code[i], nameof(Never));
        foreach (int i in asTarget.Concat(asThreat)) Call(code[i], nameof(Nobody));
        foreach (int i in asTarget.Skip(1)) Call(code[i + 1], nameof(NoArmy));
        return code;
    }

    private static List<int> Find(List<CodeInstruction> code, int from, int to, MethodInfo? method)
    {
        List<int> found = new();
        for (int i = from; i < to; i++)
        {
            if (code[i].Calls(method)) found.Add(i);
        }

        return found;
    }

    // Labels stay where they are.
    private static void Call(CodeInstruction instruction, string method)
    {
        instruction.opcode = OpCodes.Call;
        instruction.operand = AccessTools.Method(typeof(DefaultMobilePartyAIModelGetBestInitiativeBehaviorPatch), method);
    }

    private static List<CodeInstruction> GiveUp(List<CodeInstruction> code, string problem)
    {
        CaiLog.Error("In the open field lords follow the special rules of the game for the player: " + problem);
        return code;
    }

    // The player is a party like every other.
    private static bool Never(MobileParty party) => false;

    // No party is compared as equal to it.
    private static MobileParty? Nobody() => null;

    // Asked for the army of Nobody, which would crash.
    private static Army? NoArmy(MobileParty? nobody) => null;
}

// CAI-FEATURE: Lords in the open field treat everybody the same: men without any morale | gate: always | Postfix: only takes back the answer about the player
// In the game nobody runs from a party that has no morale left, because it cannot attack, except from the player.
// Called for every enemy close by, whenever a party thinks: the plain check first.
[HarmonyPatch(typeof(DefaultMobilePartyAIModel), nameof(DefaultMobilePartyAIModel.ShouldConsiderAvoiding))]
internal class DefaultMobilePartyAIModelShouldConsiderAvoidingPatch
{
    private static void Postfix(MobileParty targetParty, ref bool __result)
    {
        if (__result && targetParty.IsMainParty && !MobilePartyHelper.CanPartyAttackWithCurrentMorale(targetParty)) __result = false;
    }
}
