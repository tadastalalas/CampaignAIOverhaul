using System;

namespace CampaignAIImprovements.Core;

// Who wants to raid which village. The plan is in Docs\GoalsSpec.md, section 10. No game types.
internal static class RaidRules
{
    internal static float CharacterFactor(int mercy)
    {
        if (mercy == 0) return 1f;
        if (mercy < 0) return mercy == -1 ? Balance.Raids.CruelFactor : Balance.Raids.VeryCruelFactor;
        return mercy == 1 ? Balance.Raids.MercifulFactor : Balance.Raids.VeryMercifulFactor;
    }

    // A fresh grudge counts in full, a bad relation grows to it. The stronger one counts.
    internal static float AngerFactor(bool hasGrudge, int relation)
    {
        float anger = hasGrudge ? 1f : Math.Max(0f, Math.Min(1f, relation / Balance.Raids.HatedRelation));
        return 1f + (Balance.Raids.AngerFactor - 1f) * anger;
    }

    // Compared with the average of all villages, because other mods let them grow far beyond the game's own numbers.
    internal static float WealthFactor(float hearths, float average)
    {
        if (average <= 0f) return 1f;
        float share = hearths / average;
        if (share < Balance.Raids.PoorShare) return 0f;
        if (share < 1f) return Balance.Raids.PoorFactor + (1f - Balance.Raids.PoorFactor) * (share - Balance.Raids.PoorShare) / (1f - Balance.Raids.PoorShare);
        return 1f + (Balance.Raids.RichFactor - 1f) * Math.Min(1f, (share - 1f) / (Balance.Raids.RichShare - 1f));
    }
}
