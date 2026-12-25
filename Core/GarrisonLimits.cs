using System;

namespace CampaignAIImprovements.Core;

// What a town or castle can keep. Above any of these its men starve or desert.
internal readonly struct GarrisonLimits
{
    // Men it has room for.
    internal int Room { get; init; }

    // Men it can feed.
    internal int Food { get; init; }

    // Gold per day its owner pays.
    internal float Pay { get; init; }

    internal int Men => Math.Min(Room, Food);
}
