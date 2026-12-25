namespace CampaignAIImprovements.Core;

// How much a lord wants to raid a village: factors, 1 = like the game.
internal readonly struct RaidWish
{
    internal float Character { get; init; }
    internal float Anger { get; init; }
    internal float Wealth { get; init; }
    internal float Total => Character * Anger * Wealth;

    // For a raid that is going on: he finishes it. The village gets poorer while he raids it, so its wealth no longer counts.
    internal float Underway => Character * Anger > 1f ? Character * Anger : 1f;
}
