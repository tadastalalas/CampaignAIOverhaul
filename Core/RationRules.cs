using System;

namespace CampaignAIImprovements.Core;

// How much food a besieged place gives to a party inside. No game types.
internal static class RationRules
{
    // Whole pieces, never more than the place has.
    internal static int FoodFor(float ownFood, float dailyFood, float stock)
    {
        float missing = dailyFood * Balance.Rations.Days - Math.Max(0f, ownFood);
        return missing <= 0f || stock < 1f ? 0 : (int)Math.Min(Math.Ceiling(missing), Math.Floor(stock));
    }
}
