using CampaignAIOverhaul.Core;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Lords show their reasons: the reason behind the order a lord follows now | gate: setting:ShowReasons
internal sealed partial class GoalKeeper
{
    // Of the campaign that runs now, for the tooltip patch.
    internal static GoalKeeper? Current { get; private set; }

    // For the tooltip. Those who march with an army show the reason of its leader, like the game shows his order.
    internal LordReason ReasonOf(MobileParty party)
    {
        MobileParty lord = party.AttachedTo ?? party;
        return Reasons.IsToldToPlayer(lord) ? FindReason(lord) : default;
    }

    // Of every realm, for the API.
    internal LordReason FindReason(MobileParty lord)
    {
        if (SteeredPlanOf(lord) is not { } plan || !Reasons.FollowsHisOrder(lord)) return default;

        LordReason reason = Reasons.Of(lord, plan);
        if (reason.Kind != ReasonKind.None) return reason;

        LordOrder order = LordOrder.Of(lord);
        if (order.Target is { } place && InfluenceRules.CanBeInfluenced(order.Kind) && Influences.ReasonFor(lord, place, order.Kind) is { } text) return new LordReason(ReasonKind.OtherMod, text);
        if (plan.Goal == null) return default;

        // On an errand, or his army still gathers.
        LordOrder goal = plan.Goal.Order;
        return order.Serves(goal) || IsDone(lord, goal) ? default : new LordReason(ReasonKind.NextGoal, goal.Target);
    }

    // For the question "What are you doing?".
    internal LordAnswer AnswerOf(MobileParty party)
    {
        LordPlan? plan = SteeredPlanOf(party);
        LordAnswer answer = LordTalk.AnswerOf(party, plan);
        if (answer.Next != TalkNext.None || plan?.Goal is not { } goal || LordOrder.Of(party).Serves(goal.Order) || IsDone(party, goal.Order)) return answer;
        return answer with { Next = TalkNext.Goal, NextPlace = goal.Order.Target };
    }

    // For the API: what he is after, also while he runs an errand or goes ashore. Without a goal it is his present order. default = nothing.
    internal LordOrder GoalOf(MobileParty lord)
    {
        if (SteeredPlanOf(lord) is not { } plan) return default;
        if (plan.Goal is { } goal && !IsDone(lord, goal.Order)) return goal.Order;
        LordOrder order = LordOrder.Of(lord);
        return order.Kind == GoalKind.Chase || (order.IsGoal && !IsDone(lord, order)) ? order : default;
    }

    // For the score model: he is on his way to besiege this place, on an errand on the way there, or called his army for it.
    // The game asks for the scores before he gets a plan. So right after loading, the order in the save counts.
    internal bool HasSetOutToBesiege(MobileParty lord, Settlement place)
    {
        if (_isBroken) return false;
        LordOrder goal = _plans.ContainsKey(lord) ? GoalOf(lord) : LordParties.DecidesForHimself(lord) ? LordOrder.Of(lord) : default;
        return goal.Kind == GoalKind.Siege && goal.Target == place;
    }

    // Null: he has not decided yet, or somebody else decides for him.
    private LordPlan? SteeredPlanOf(MobileParty lord) =>
        !_isBroken && _plans.TryGetValue(lord, out LordPlan plan) && !plan.IsDirectedByOthers && LordParties.DecidesForHimself(lord) ? plan : null;
}
