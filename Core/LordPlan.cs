using TaleWorlds.CampaignSystem.Party;

namespace CampaignAIOverhaul.Core;

// Everything the mod remembers about one lord party. Never saved.
internal sealed class LordPlan
{
    internal LordPlan(LordOrder order, double hour) => StartOrder(order, hour);

    // The order the game gave last. OrderReached: he entered the settlement he was sent to.
    internal LordOrder Order { get; private set; }
    internal double OrderStartHour { get; private set; }
    internal bool OrderReached { get; set; }

    // Null = the game decides freely.
    internal LordGoal? Goal { get; set; }

    internal bool IsSecuring => Goal is { Order.Kind: GoalKind.Secure };

    // A visit on the way. He finishes it before he returns to his goal.
    internal LordGoal? Errand { get; set; }

    // The goal took too long: no new goal before the game gives another order.
    internal bool IsStale { get; set; }

    // Since when he looks after his beaten party first. Null = he has no need to.
    internal double? RecoveryHour { get; private set; }
    internal bool IsRecovering => RecoveryHour != null;

    // It took too long: no new try before he had enough men once.
    internal bool HasGivenUpRecovery { get; set; }

    internal void StartRecovery(double hour) => RecoveryHour = hour;

    internal void EndRecovery() => RecoveryHour = null;

    // What he does in calm times. Null = he has none.
    internal CalmPlan? Calm { get; set; }

    // He had to break off to look after his party and goes on with this one.
    internal CalmStep? NextCalmStep { get; set; }

    // The save was loaded a moment ago and he has decided nothing since: his order shows what he was doing.
    internal bool IsLoaded { get; set; }

    internal void ForgetCalm()
    {
        Calm = null;
        NextCalmStep = null;
        IsLoaded = false;
    }

    // The enemy army he goes after before he returns to his goal. Null = none.
    internal Hunt? Hunt { get; private set; }

    // The last one came to nothing: he goes after nobody before this hour.
    internal double NextHuntHour { get; private set; }

    internal void StartHunt(MobileParty enemy, double hour) => Hunt = new Hunt(enemy, hour);

    internal void EndHunt(double nextHour)
    {
        Hunt = null;
        NextHuntHour = nextHour;
    }

    // He turned back from a village, because those he had counted on did not come. It holds for every village, or he would ride back and
    // forth between two of them.
    private double? _leftAloneHour;

    internal void NoteLeftAlone(double hour) => _leftAloneHour = hour;

    internal bool WasLeftAlone(double hour) => hour - _leftAloneHour < Balance.Relief.LeftAloneHours;

    // Results of his last decision.
    internal ChangeReason Reason { get; set; }
    internal bool IsPausing { get; set; }
    internal bool IsDirectedByOthers { get; set; }

    // The game may call an army for this order in the same moment. It does not store the target anywhere.
    internal LordOrder ArmyOrder { get; set; }

    internal void StartOrder(LordOrder order, double hour)
    {
        Order = order;
        OrderStartHour = hour;
        OrderReached = false;
        IsStale = false;
    }

    // Same order, other way there (land or sea).
    internal void ChangeRoute(LordOrder order) => Order = order;

    internal void DropGoals()
    {
        Goal = null;
        Errand = null;
    }

    internal void EndErrand()
    {
        Errand = null;
        if (Goal != null) Goal.DeadlineHour = null; // the way to the goal starts from here
    }
}

