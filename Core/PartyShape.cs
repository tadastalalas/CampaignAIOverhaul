namespace CampaignAIImprovements.Core;

// How strong a party is compared to what it could be, as plain values. An army counts as a whole.
internal readonly struct PartyShape
{
    // Its men (wounded, too) / the men its lord can pay for.
    internal float MenShare { get; init; }
    internal float WoundedShare { get; init; }
    internal float FoodDays { get; init; }
}