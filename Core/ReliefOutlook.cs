namespace CampaignAIOverhaul.Core;

// A besieged town or castle as one lord sees it, as plain values. Strengths are the game's own (roughly healthy men).
internal readonly struct ReliefOutlook
{
    internal float Besiegers { get; init; }

    // What will be left of them when it comes to a battle.
    internal float ExpectedBesiegers { get; init; }

    // He himself, with his army.
    internal float Own { get; init; }

    // The others who are in the place already. They fight only when the walls are stormed or the garrison comes out.
    internal float Inside { get; init; }
    internal int LordsInside { get; init; }

    // Without the militia: it never comes out.
    internal float Garrison { get; init; }

    // Somebody inside can order the men out: there is a garrison, and it is not the player who leads the defense. He decides that himself.
    internal bool ComesOut { get; init; }

    // The others who are already heading there and will arrive in time, with some slack.
    internal float OnTheirWay { get; init; }
    internal int LordsOnTheirWay { get; init; }

    // You, close to the place and free to fight. Everybody sees you there. Part of OnTheirWay.
    internal float PlayerNear { get; init; }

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

    internal float Outside => Own + OnTheirWay + CouldCome;

    // What everybody together is worth, in men outside. Compared with ExpectedBesiegers.
    internal float Together => ReliefRules.WorthOf(Outside, Sally, Besiegers, ExpectedBesiegers);

    // The same without him and those who still have to be called, and without you: perhaps you do not even know of the siege, so nobody
    // stays away because of you.
    internal float Ready => ReliefRules.WorthOf(OnTheirWay - PlayerNear, Sally, Besiegers, ExpectedBesiegers);

    internal float Sally => ComesOut ? Inside + Garrison : 0f;

    internal float Ratio => ExpectedBesiegers > 0f ? Together / ExpectedBesiegers : 0f;
}
