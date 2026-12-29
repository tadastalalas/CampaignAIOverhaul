using System;

namespace CampaignAIOverhaul.Core;

// Which enemy a ruler fights first, and when there are too many. The plan is in Docs\GoalsSpec.md, section 8. No game types.
internal static class WarRules
{
    // How important this enemy is. Trait levels are the ruler's.
    internal static float PointsOf(in EnemyOutlook enemy, int honor, int valor)
    {
        float retake = enemy.TownsToRetake * Balance.Wars.TownPoints + enemy.CastlesToRetake * Balance.Wars.CastlePoints + enemy.HolyTownsToRetake * Balance.Faith.HolyTownPoints;
        float captives = enemy.LordsCaptured * Balance.Wars.LordPoints + (enemy.IsHeirCaptured ? Balance.Wars.HeirPoints : 0f) + (enemy.IsRulerCaptured ? Balance.Wars.RulerPoints : 0f);

        // Honorable rulers do more for their captives.
        float reasons = Balance.Wars.BasePoints
                        + enemy.PlacesBesieged * Balance.Wars.BesiegedPoints
                        + Math.Min(Balance.Wars.MaxPointsPerReason, retake)
                        + Math.Min(Balance.Wars.MaxPointsPerReason, captives) * (1f + GoalRules.TraitShift(honor))
                        + (enemy.IsAimAtTheBorder ? Balance.Politics.AimAtTheBorderPoints : 0f);

        // Nobody needs to press on in a war that is as good as won.
        if (enemy.WarScore >= Balance.Politics.WonWarScore) reasons *= Balance.Politics.WonWarFactor;

        // Brave rulers care less about the chance to win, cautious ones more.
        float chance = enemy.HisStrength > 0f ? enemy.OurStrength / enemy.HisStrength : Balance.Wars.MaxChance;
        chance = Math.Max(Balance.Wars.MinChance, Math.Min(Balance.Wars.MaxChance, chance));
        return reasons * (float)Math.Pow(chance, 1f - GoalRules.TraitShift(valor));
    }

    // Calculating rulers stick to their war, impulsive ones change it sooner.
    internal static bool Switches(float mainEnemy, float other, int calculating) =>
        other >= mainEnemy * Balance.Wars.SwitchFactor * (1f + GoalRules.TraitShift(calculating));

    // Too many enemies to attack anybody. Brave rulers see it later, cautious ones sooner.
    internal static bool IsOverrun(float ourStrength, float enemies, int valor, bool isOverrunNow) =>
        ourStrength < enemies * Balance.Wars.OverrunShare * (1f - GoalRules.TraitShift(valor)) * (isOverrunNow ? Balance.Wars.OverrunEndFactor : 1f);

    // Against too many enemies nobody conquers towns and castles. Retaking is no conquest.
    internal static bool IsForbidden(bool isOverrun, bool isSiege, bool isConquest) => isOverrun && isSiege && isConquest;

    // What the plan does to the score of a siege or raid.
    internal static float ScoreFactor(bool isMainEnemy, bool isOverrun, bool isSiege, bool isConquest)
    {
        if (IsForbidden(isOverrun, isSiege, isConquest)) return Balance.Politics.ForbiddenFactor;
        float factor = isMainEnemy ? Balance.Wars.MainEnemyFactor : Balance.Wars.OtherEnemyFactor;
        return isOverrun && !isSiege ? factor * Balance.Wars.OverrunRaidFactor : factor;
    }
}