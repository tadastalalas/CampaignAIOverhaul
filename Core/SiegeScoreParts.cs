namespace CampaignAIOverhaul.Core;

// What the score of a siege is made of: the game's own number and our factors. Game 0 = too strong for him.
internal readonly struct SiegeScoreParts(float game)
{
    internal float Game { get; } = game;
    internal float Politics { get; init; } = 1f;
    internal float War { get; init; } = 1f;
    internal float Motives { get; init; } = 1f;
    internal float Garrison { get; init; } = 1f;
    internal float Help { get; init; } = 1f;
}
