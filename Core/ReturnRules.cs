using System;

namespace CampaignAIImprovements.Core;

// How many men a new lord party starts with, where they may come from, and when recruiters bring somebody. Only numbers.
internal static class ReturnRules
{
    // Without the lord himself. luck: 0 to 1.
    internal static int MenFor(int clanTier, float luck)
    {
        int byRank = (int)Math.Round(clanTier * Balance.Returns.MenPerTier, MidpointRounding.AwayFromZero);
        int byLuck = Math.Min(Balance.Returns.LuckMen, (int)(luck * (Balance.Returns.LuckMen + 1)));
        return Math.Min(Balance.Returns.MaxMen, Math.Max(Balance.Returns.MinMen, Balance.Returns.MinMen + byRank + byLuck));
    }

    internal static int FromGarrison(int healthyMen, int wanted)
    {
        int spare = Math.Min((int)(healthyMen * Balance.Returns.GarrisonShare), healthyMen - Balance.Returns.GarrisonKeepMen);
        return Math.Max(0, Math.Min(wanted, spare));
    }

    // Free men only fill up to the smallest number.
    internal static int FromHousehold(int men) => Math.Max(0, Balance.Returns.MinMen - men);

    // How many of the free men are one step better than the lowest troop.
    internal static int BetterMen(int freeMen) => (int)Math.Round(freeMen * Balance.Returns.BetterShare, MidpointRounding.AwayFromZero);

    internal static int GrainFor(int capacity, float weight) =>
        Math.Max(Balance.Returns.MinGrain, (int)(capacity * Balance.Returns.GrainCapacityShare / Math.Max(1f, weight)));

    // The game's own chance for minor clans in nobody's service (RecruitmentCampaignBehavior.HourlyTickParty).
    internal static float HireChance(int men, int sizeLimit, int gold)
    {
        if (sizeLimit <= 0 || men >= sizeLimit) return 0f;
        float fill = (float)men / sizeLimit;
        int step = 0;
        while (step < Balance.Recruiters.FillSteps.Length && fill >= Balance.Recruiters.FillSteps[step]) step++;
        float wanted = Balance.Recruiters.WantedGold[step];
        return (1f - fill) * (gold > wanted ? 1f : (float)Math.Sqrt(Math.Max(0, gold) / wanted));
    }

    // wageRoom: what the party may still cost per day.
    internal static int MenToHire(int offered, int room, int wageRoom, int wage, int gold, int price)
    {
        int men = Math.Min(offered, room);
        if (wage > 0) men = Math.Min(men, wageRoom / wage);
        if (price > 0) men = Math.Min(men, gold / price);
        return Math.Max(0, men);
    }
}
