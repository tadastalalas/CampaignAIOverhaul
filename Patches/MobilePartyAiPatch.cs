using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Patches;

// CAI-FEATURE: Bandits run away properly | gate: setting:BanditsRunAway | Postfix: only the game's own flight, where it orders a new patrol, to stand still, or to run back from a town that is only on the way
// FleeToPoint also brings the game's pause for fleeing bandits (MobilePartyAi.Tick): they walk for a while before they think again.
// Called for every party that flees, whenever it thinks: plain checks first.
[HarmonyPatch(typeof(MobilePartyAi), "GetFleeBehavior")]
internal class MobilePartyAiGetFleeBehaviorPatch
{
    // avarageEnemyVec: spelled like this in the game.
    private static void Postfix(MobilePartyAi __instance, MobileParty ____mobileParty, ref AiBehavior fleeBehaviorInternal, ref CampaignVec2 fleeTargetPoint, MobileParty partyToFleeFrom, Vec2 avarageEnemyVec)
    {
        if (partyToFleeFrom == null || !BanditFlight.IsOurs(____mobileParty)) return;
        try
        {
            Settlement? place = BanditFlight.FearedPlaceOf(____mobileParty, partyToFleeFrom, fleeBehaviorInternal);
            if (place != null)
            {
                if (BanditWay.TryStep(____mobileParty, place, out AiBehavior behavior, out CampaignVec2 step))
                {
                    fleeTargetPoint = step;
                    fleeBehaviorInternal = behavior;
                    return;
                }

                BanditFears.Add(____mobileParty, place);
            }

            bool isMissing = BanditFlight.IsMissing(____mobileParty, fleeBehaviorInternal);
            if (ModSettings.LoggingEnabled && (isMissing || place != null)) BanditLog.AddFlight(____mobileParty, place, wasStanding: isMissing && fleeBehaviorInternal == AiBehavior.Hold);
            if (!isMissing) return;
            __instance.CalculateFleePosition(out CampaignVec2 target, partyToFleeFrom, avarageEnemyVec);
            fleeTargetPoint = target;
            fleeBehaviorInternal = AiBehavior.FleeToPoint;
        }
        catch (Exception ex)
        {
            BanditFlight.IsBroken = true;
            CaiLog.Error("Bandits run away as in the unmodded game for the rest of this session.", ex);
        }
    }
}

// CAI-FEATURE: Bandits run away properly | gate: setting:BanditsRunAway | Postfix: moves a patrol point that is next to a town or castle that scared them away
// Called for every party on patrol on land, whenever it thinks: plain checks first.
[HarmonyPatch(typeof(MobilePartyAi), "GetLandPatrolBehavior")]
internal class MobilePartyAiGetLandPatrolBehaviorPatch
{
    private static void Postfix(MobileParty ____mobileParty, AiBehavior patrolBehavior, ref CampaignVec2 patrolTargetPoint)
    {
        if (patrolBehavior != AiBehavior.GoToPoint || !BanditFlight.IsOurs(____mobileParty)) return;
        try
        {
            if (BanditFears.TryMove(____mobileParty, patrolTargetPoint, out CampaignVec2 better)) patrolTargetPoint = better;
        }
        catch (Exception ex)
        {
            BanditFlight.IsBroken = true;
            CaiLog.Error("Bandits patrol as in the unmodded game for the rest of this session.", ex);
        }
    }
}

// CAI-FEATURE: Lords who help do not let themselves be caught one by one: they run from the attacker when he comes for them | gate: setting:HelpBesieged | Transpiler: one condition in the middle of a long method
// In the game whoever defends a place never runs from its attacker, also not when that one has left the siege or the raid: it remembers him
// for a day. Here he is an enemy like every other as soon as he neither besieges nor raids the place.
[HarmonyPatch(typeof(MobilePartyAi), "GetBehaviors")]
internal class MobilePartyAiGetBehaviorsPatch
{
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        // bestInitiativeTargetParty != _mobileParty.TargetSettlement.LastAttackerParty
        MethodInfo? placeOf = AccessTools.PropertyGetter(typeof(MobileParty), nameof(MobileParty.TargetSettlement));
        MethodInfo? attackerOf = AccessTools.PropertyGetter(typeof(Settlement), nameof(Settlement.LastAttackerParty));
        CodeMatcher matcher = new CodeMatcher(instructions).MatchStartForward(new CodeMatch(i => i.Calls(placeOf)), new CodeMatch(i => i.Calls(attackerOf)));
        if (matcher.ReportFailure(original, LogProblem)) return instructions;
        matcher.Set(OpCodes.Call, AccessTools.Method(typeof(Attackers), nameof(Attackers.StoodUpToBy))).Advance(1).Set(OpCodes.Nop, null);
        return matcher.InstructionEnumeration();
    }

    private static void LogProblem(string problem) => CaiLog.Error("Lords who defend a place never run from its attacker, as in the unmodded game: " + problem);
}

// CAI-FEATURE: Lords in the open field treat everybody the same: how often they think | gate: always | Transpiler: the factors are in the middle of the method that sets the next time
// In the game whoever attacks the player thinks twice as often, and whoever runs from him 1.5 times as often, bandits 3 times.
[HarmonyPatch(typeof(MobilePartyAi), "Tick")]
internal class MobilePartyAiTickPatch
{
    // "ShortTermTargetParty == MainParty": he attacks him, he runs from him, a bandit runs from him.
    private const int PlayerChecks = 3;

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo? player = AccessTools.PropertyGetter(typeof(MobileParty), nameof(MobileParty.MainParty));
        MethodInfo? target = AccessTools.PropertyGetter(typeof(MobileParty), nameof(MobileParty.ShortTermTargetParty));
        List<CodeInstruction> code = instructions.ToList();
        List<int> checks = new();
        for (int i = 1; i < code.Count; i++)
        {
            if (code[i].Calls(player) && code[i - 1].Calls(target)) checks.Add(i);
        }

        if (checks.Count != PlayerChecks || code.Count(i => i.Calls(player)) != PlayerChecks)
        {
            CaiLog.Error($"Whoever chases the player or runs from him thinks more often, as in the unmodded game: {checks.Count} checks instead of {PlayerChecks}.");
            return code;
        }

        // Both sides: a party without a target would be equal to Nobody.
        foreach (int i in checks)
        {
            code[i - 1].opcode = OpCodes.Call;
            code[i - 1].operand = AccessTools.Method(typeof(MobilePartyAiTickPatch), nameof(Himself));
            code[i].operand = AccessTools.Method(typeof(MobilePartyAiTickPatch), nameof(Nobody));
        }

        return code;
    }

    private static MobileParty Himself(MobileParty party) => party;

    private static MobileParty? Nobody() => null;
}

// CAI-FEATURE: Lords in the open field treat everybody the same: helpers at a siege of the player | gate: always | Transpiler: one condition in the middle of a long method
// In the game helpers outside a siege join in when the strongest of them attacks, except when the player is one of the besiegers.
[HarmonyPatch(typeof(MobilePartyAi), "GetNearbyPartyDataWhileDefendingSettlement")]
internal class MobilePartyAiGetNearbyPartyDataWhileDefendingSettlementPatch
{
    // "!BesiegerCamp.IsBesiegerSideParty(MobileParty.MainParty)"
    private const int PlayerChecks = 1;

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo? isBesieger = AccessTools.Method(typeof(BesiegerCamp), nameof(BesiegerCamp.IsBesiegerSideParty), new[] { typeof(MobileParty) });
        List<CodeInstruction> code = instructions.ToList();
        List<CodeInstruction> checks = code.FindAll(i => i.Calls(isBesieger));
        if (checks.Count != PlayerChecks)
        {
            CaiLog.Error($"Helpers do not join in at sieges of the player, as in the unmodded game: {checks.Count} checks instead of {PlayerChecks}.");
            return code;
        }

        checks[0].opcode = OpCodes.Call;
        checks[0].operand = AccessTools.Method(typeof(MobilePartyAiGetNearbyPartyDataWhileDefendingSettlementPatch), nameof(IsSpecial));
        return code;
    }

    // A siege of the player is like every other.
    private static bool IsSpecial(BesiegerCamp camp, MobileParty player) => false;
}
