namespace CampaignAIOverhaul.Core;

// One lord and one besieged place, as plain values.
internal readonly struct BreakInCase
{
    internal BreakInTie Tie { get; init; }

    // To the leader of the owner clan. Only matters for friends.
    internal int Relation { get; init; }

    // Trait level, -2 to 2.
    internal int Valor { get; init; }

    // All his men, and the most a party may have. No limit for rulers and the owner's clan.
    internal int Men { get; init; }
    internal int MaxMen { get; init; }

    // Men the way in would cost, and those who can be lost: healthy ones, no heroes.
    internal int Losses { get; init; }
    internal int HealthyMen { get; init; }

    // One of the last places of its realm: no limit of men or parties.
    internal bool IsLastStand { get; init; }

    // Hours he still needs to get there.
    internal float RideHours { get; init; }

    // Hours from the start of the siege to his arrival.
    internal float ArrivalHour { get; init; }

    // Known when the besiegers wait: until this hour of the siege they will not storm. 0 = nobody knows.
    internal float HoldsUntilHour { get; init; }

    // Lords outside can still save the place.
    internal bool IsReliefPossible { get; init; }

    // How well the place holds with him and without him, see BreakInRules.Odds.
    internal float OddsWith { get; init; }
    internal float OddsWithout { get; init; }

    // Others who are inside already or go first.
    internal int LordsAhead { get; init; }

    // Food for everybody inside, with him and what he brings, and as it is without him.
    internal float FoodDays { get; init; }
    internal float FoodDaysWithout { get; init; }

    // 0 to 1, always the same for this lord and this siege.
    internal float Dice { get; init; }

    internal bool IsOnHisWay { get; init; }
}
