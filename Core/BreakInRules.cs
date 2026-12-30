using System;

namespace CampaignAIOverhaul.Core;

// Who breaks into a besieged town or castle. The plan is in Docs\GoalsSpec.md, section 13. No game types.
internal static class BreakInRules
{
    private const uint HashStart = 2166136261;
    private const uint HashFactor = 16777619;
    private const uint MixFactor1 = 0x85EBCA6B;
    private const uint MixFactor2 = 0xC2B2AE35;

    // On his way he does not roll again, and the time no longer matters. Everything else is checked again at the walls.
    internal static BreakInAnswer Judge(in BreakInCase one)
    {
        if (one.Tie == BreakInTie.None) return BreakInAnswer.NoTie;
        if (!one.IsLastStand && one.Men > one.MaxMen) return BreakInAnswer.TooManyMen;
        if (one.Losses >= one.HealthyMen || (one.HealthyMen - one.Losses < Balance.BreakIn.MinMenInside && one.Tie != BreakInTie.CloseKinInside)) return BreakInAnswer.TooFewMen;
        if (!one.IsOnHisWay && one.RideHours > Balance.BreakIn.NearHours && one.ArrivalHour > Math.Max(Balance.BreakIn.MaxHours, one.HoldsUntilHour)) return BreakInAnswer.TooLate;
        if (one.IsReliefPossible) return BreakInAnswer.ReliefIsPossible;
        if (one.OddsWithout >= Balance.BreakIn.HoldsOdds && one.FoodDaysWithout >= Balance.BreakIn.HoldsFoodDays) return BreakInAnswer.HoldsAlready;
        if (!one.IsLastStand && one.LordsAhead >= Balance.BreakIn.MaxParties) return BreakInAnswer.EnoughOthers;
        if (one.Tie == BreakInTie.Friend && one.FoodDays < Balance.BreakIn.FriendFoodDays) return BreakInAnswer.TooLittleFood;
        return one.IsOnHisWay || one.Dice < Chance(one) ? BreakInAnswer.Goes : BreakInAnswer.TooRisky;
    }

    // He waits outside and a stronger enemy is about to catch him. No dice: into his own place he always runs, as long as somebody gets through.
    // Others only when it is not about to fall anyway.
    internal static bool FindsShelter(in BreakInCase one)
    {
        if (one.Tie == BreakInTie.None || one.Losses >= one.HealthyMen) return false;
        if (one.IsLastStand) return true;
        if (one.Men > one.MaxMen) return false;
        if (one.Tie >= BreakInTie.Owner) return true;
        return one.LordsAhead < Balance.BreakIn.MaxParties && one.OddsWith >= Balance.BreakIn.BadOdds && (one.Tie != BreakInTie.Friend || one.FoodDays >= Balance.BreakIn.FriendFoodDays);
    }

    internal static float Chance(in BreakInCase one) => Chance(one.Tie, one.Relation, one.Valor, one.OddsWith, one.IsLastStand);

    internal static float Chance(BreakInTie tie, int relation, int valor, float odds, bool isLastStand = false)
    {
        (float bad, float good) = tie switch
        {
            BreakInTie.CloseKinInside => (Balance.BreakIn.CloseKinBadChance, Balance.BreakIn.CloseKinGoodChance),
            BreakInTie.Owner => (isLastStand ? Balance.BreakIn.LastStandBadChance : Balance.BreakIn.OwnerBadChance, Balance.BreakIn.OwnerGoodChance),
            BreakInTie.Family => (Balance.BreakIn.FamilyBadChance, Balance.BreakIn.FamilyGoodChance),
            BreakInTie.Friend => (Balance.BreakIn.FriendBadChance, Balance.BreakIn.FriendGoodChance),
            _ => (0f, 0f),
        };

        // Brave lords see better odds than there are, cautious ones worse.
        float seen = odds * (1f + GoalRules.TraitShift(valor));
        float chance = bad + (good - bad) * Share(seen, Balance.BreakIn.BadOdds, Balance.BreakIn.GoodOdds);
        if (tie != BreakInTie.Friend) return chance;
        return chance * (Balance.BreakIn.LeastFriendShare + (1f - Balance.BreakIn.LeastFriendShare) * Share(relation, Balance.BreakIn.FriendRelation, Balance.BreakIn.BestRelation));
    }

    // Owner clan and family go before friends. Among equals those who set out first.
    internal static bool GoesFirst(BreakInTie other, BreakInTie his) => other != BreakInTie.Friend || his == BreakInTie.Friend;

    // The game's own storm check turned around (BesiegerCamp.StartingAssaultOnBesiegedSettlementIsLogical): from 1 on they do not storm.
    internal static float Odds(float inside, float wallAdvantage, float wallPower, float besiegers) =>
        besiegers > 0f ? inside * (float)Math.Pow(wallAdvantage, wallPower) / besiegers : float.MaxValue;

    // Never under 0, there the walls count for nothing. The game itself goes on, our patch stops it there, too (Patches\BesiegerCampPatch.cs).
    internal static float WallPower(float siegeHours) =>
        Math.Max(0f, Balance.BreakIn.WallPower - Math.Max(0f, siegeHours - Balance.BreakIn.FullPowerHours) * Balance.BreakIn.PowerLossPerHour);

    // As the game sees it now: without a ram, and without a tower, the walls count more.
    internal static float WallPowerToday(float siegeHours, in SiegeWorks works)
    {
        float power = WallPower(siegeHours);
        if (!works.HasRam) power *= Balance.BreakIn.MissingEnginePowerFactor;
        return works.Towers == 0 ? power * Balance.BreakIn.MissingEnginePowerFactor : power;
    }

    // DefaultCombatSimulationModel.GetSettlementAdvantage, but a ram and a tower always count: they will stand when the storm comes.
    internal static float WallAdvantage(int wallLevel, bool areWallsDown, in SiegeWorks works)
    {
        float walls = Balance.BreakIn.WallBase + (wallLevel - 1);
        if (areWallsDown) walls *= Balance.BreakIn.FallenWallsFactor;
        float engines = 1f + Balance.BreakIn.RamOrTowerShare
            + (works.HasImprovedRam ? Balance.BreakIn.ImprovedRamShare : Balance.BreakIn.RamShare)
            + (works.Towers > 1 ? Balance.BreakIn.TowersShare : Balance.BreakIn.TowerShare)
            + works.Engines * Balance.BreakIn.EngineShare
            + works.FireEngines * Balance.BreakIn.FireEngineShare;
        return (1f + walls) / engines;
    }

    // The share of his men the way in costs, before skills and perks (DefaultTroopSacrificeModel).
    internal static float LossShare(float besiegers, float own)
    {
        double share = Balance.BreakIn.MinLossShare * Math.Pow((besiegers + 1f) / (own + 1f), Balance.BreakIn.LossPower);
        return (float)Math.Max(Balance.BreakIn.MinLossShare, Math.Min(Balance.BreakIn.MaxLossShare, share));
    }

    // food: of the place and of all lords inside together.
    internal static float FoodDays(float food, float dailyFood) => dailyFood > 0f ? food / dailyFood : float.MaxValue;

    // The same number for the same lord and siege in every session, evenly spread between 0 and 1. string.GetHashCode is not made for that.
    internal static float Dice(string lord, string place, long startHour)
    {
        uint hash = AddTo(AddTo(HashStart, lord), place);
        for (long rest = startHour; rest > 0; rest >>= 8) hash = (hash ^ (byte)rest) * HashFactor;
        hash = (hash ^ (hash >> 16)) * MixFactor1;
        hash = (hash ^ (hash >> 13)) * MixFactor2;
        return (float)((hash ^ (hash >> 16)) / (uint.MaxValue + 1d));
    }

    // Which night of the siege it is, from 1. A night belongs to the evening before it, it ends at nightEnd o'clock.
    internal static int NightOf(double siegeStart, double now, int nightEnd) =>
        (int)(Math.Floor((now - nightEnd) / 24d) - Math.Floor((siegeStart - nightEnd) / 24d)) + 1;

    private static uint AddTo(uint hash, string text)
    {
        for (int i = 0; i < text.Length; i++) hash = (hash ^ text[i]) * HashFactor;
        return (hash ^ '|') * HashFactor;
    }

    private static float Share(float value, float from, float to) => Math.Max(0f, Math.Min(1f, (value - from) / (to - from)));
}
