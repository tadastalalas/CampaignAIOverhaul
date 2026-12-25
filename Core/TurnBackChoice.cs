namespace CampaignAIImprovements.Core;

// An army at the walls of an enemy place while a place of its own realm is besieged, as plain values.
internal readonly struct TurnBackChoice
{
    // Hours until its own siege is over, and hours of march to the place that needs help.
    internal float HoursToFinish { get; init; }
    internal float Way { get; init; }

    // Hours that place will hold at least.
    internal float HoursLeft { get; init; }

    // The game's own value of the place it besieges and of the one that needs help.
    internal float WorthHere { get; init; }
    internal float WorthThere { get; init; }

    // The place that needs help belongs to the leader's clan.
    internal bool IsOwnPlace { get; init; }

    // Trait level, -2 to 2.
    internal int Calculating { get; init; }
}