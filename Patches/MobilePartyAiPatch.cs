using System;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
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
