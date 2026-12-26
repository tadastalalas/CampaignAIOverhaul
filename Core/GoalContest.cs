namespace CampaignAIOverhaul.Core;

// A lord's goal against one other option of the game, as plain values.
internal readonly struct GoalContest
{
    internal GoalKind Goal { get; init; }
    internal float GoalScore { get; init; }
    internal GoalKind Other { get; init; }
    internal float OtherScore { get; init; }

    // Food for less than UrgentFoodDays, or too many wounded. Only matters when Other is a visit.
    // For a lord who secures a place only the food counts: his wounded heal where he is.
    internal bool UrgentNeed { get; init; }

    // Both are visits and he has an urgent need: the other place can help him, the one he rides to cannot.
    internal bool OnlyOtherHelps { get; init; }

    // Other = defend a besieged town or castle of his own clan.
    internal bool OwnFortBesieged { get; init; }

    // Other = defend a besieged place of his realm that all together can save.
    internal bool HelpCalled { get; init; }

    // Other = defend a place under attack that is close by. Only filled in for a lord who secures a place.
    internal bool HelpNearby { get; init; }

    internal bool AtSea { get; init; }

    // Trait levels, -2 to 2.
    internal int Calculating { get; init; }
    internal int Valor { get; init; }
}

