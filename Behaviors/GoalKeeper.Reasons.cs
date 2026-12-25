using CampaignAIImprovements.Core;
using TaleWorlds.CampaignSystem.Party;

namespace CampaignAIImprovements.Behaviors;

// CAI-FEATURE: Lords show their reasons: the reason behind the order a lord follows now | gate: setting:ShowReasons
internal sealed partial class GoalKeeper
{
    // Of the campaign that runs now, for the tooltip patch.
    internal static GoalKeeper? Current { get; private set; }

    // For the tooltip. Those who march with an army show the reason of its leader, like the game shows his order.
    internal LordReason ReasonOf(MobileParty party)
    {
        MobileParty lord = party.AttachedTo ?? party;
        if (_isBroken || !_plans.TryGetValue(lord, out LordPlan plan) || plan.IsDirectedByOthers) return default;
        if (!LordParties.DecidesForHimself(lord) || !Reasons.IsToldToPlayer(lord) || !Reasons.FollowsHisOrder(lord)) return default;

        LordReason reason = Reasons.Of(lord, plan);
        if (reason.Kind != ReasonKind.None || plan.Goal == null) return reason;

        // On an errand, or his army still gathers.
        LordOrder goal = plan.Goal.Order;
        return LordOrder.Of(lord).Serves(goal) || IsDone(lord, goal) ? default : new LordReason(ReasonKind.NextGoal, goal.Target);
    }
}
