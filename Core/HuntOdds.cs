namespace CampaignAIOverhaul.Core;

// An enemy army as the leader of an army sees it.
internal readonly struct HuntOdds
{
    // With the friends around both.
    internal float Ours { get; init; }
    internal float Theirs { get; init; }

    internal float Hours { get; init; }

    // He besieges or raids, so he stays where he is.
    internal bool IsPinned { get; init; }
}
