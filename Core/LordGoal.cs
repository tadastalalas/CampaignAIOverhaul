namespace CampaignAIImprovements.Core;

// What a lord set out to do. Never saved: after loading he goes on with the order he has.
internal sealed class LordGoal
{
    internal LordGoal(LordOrder order, double hour)
    {
        Order = order;
        StartHour = hour;
    }

    internal LordOrder Order { get; }

    internal double StartHour { get; private set; }

    // Latest arrival, or the end of a patrol. Null = worked out at his next decision.
    internal double? DeadlineHour { get; set; }

    // The army is still gathering: the clock starts when it marches.
    internal void Restart(double hour)
    {
        StartHour = hour;
        DeadlineHour = null;
    }
}

