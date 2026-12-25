namespace CampaignAIImprovements.Core;

// A besieged town or castle as one lord sees it, as plain values. Strengths are the game's own (roughly healthy men).
internal readonly struct ReliefOutlook
{
    internal float Besiegers { get; init; }

    // What will be left of them when it comes to a battle.
    internal float ExpectedBesiegers { get; init; }

    // He himself, with his army.
    internal float Own { get; init; }

    // The others who are in the place already. They fight when the garrison comes out or the walls are stormed.
    internal float Inside { get; init; }
    internal int LordsInside { get; init; }

    // The others who are already heading there and will arrive in time, with some slack.
    internal float OnTheirWay { get; init; }
    internal int LordsOnTheirWay { get; init; }

    // Also heading there, but nobody counts on them. Only for the log.
    internal float TooLate { get; init; }
    internal int LordsTooLate { get; init; }

    // The others who could still be there in time.
    internal float CouldCome { get; init; }
    internal int LordsWhoCouldCome { get; init; }

    // The part of them that the game's own defense score leaves out.
    internal float UnseenByGame { get; init; }

    // He himself can be there in time.
    internal bool IsInTime { get; init; }

    internal float Together => Own + Inside + OnTheirWay + CouldCome;

    internal float Ratio => ExpectedBesiegers > 0f ? Together / ExpectedBesiegers : 0f;
}
