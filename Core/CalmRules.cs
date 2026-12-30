using System;

namespace CampaignAIOverhaul.Core;

// The rhythm of calm times. The plan is in Docs\GoalsSpec.md, section 22. No game types.
internal static class CalmRules
{
    internal static CalmStep NextOf(CalmStep step) => step switch
    {
        CalmStep.Home => CalmStep.Patrol,
        CalmStep.Patrol => CalmStep.Visit, // or a tournament, when there is one
        _ => CalmStep.Home,
    };

    // From 1 (the land needs him) over 0 (nothing special) to -1 (all is well). security: of the least safe place of his clan, null = no land.
    internal static float UnrestOf(float? security)
    {
        if (security is not { } value) return 0f;
        float unrest = value < Balance.Calm.NormalSecurity
            ? (Balance.Calm.NormalSecurity - value) / (Balance.Calm.NormalSecurity - Balance.Calm.LawlessSecurity)
            : (Balance.Calm.NormalSecurity - value) / (Balance.Calm.SafeSecurity - Balance.Calm.NormalSecurity);
        return Math.Max(-1f, Math.Min(1f, unrest));
    }

    internal static float PatrolWeight(float security) => security switch
    {
        < Balance.Calm.AnarchyBelow => Balance.Calm.AnarchyWeight,
        < Balance.Calm.LawlessBelow => Balance.Calm.LawlessWeight,
        < Balance.Calm.WeakBelow => Balance.Calm.WeakWeight,
        < Balance.Calm.VulnerableBelow => Balance.Calm.VulnerableWeight,
        < Balance.Calm.GuardedBelow => Balance.Calm.GuardedWeight,
        _ => Balance.Calm.WellDefendedWeight,
    };

    // Unsafe land: straight home from a patrol, without a visit. Safe land: from home to a visit, without a patrol. Null: the usual rhythm.
    // He is always at home between two patrols. luck: 0 to 1.
    internal static CalmStep? ShortcutAfter(CalmStep step, float unrest, float luck) => step switch
    {
        CalmStep.Patrol when luck < unrest * Balance.Calm.SkipChance => CalmStep.Home,
        CalmStep.Home when luck < -unrest * Balance.Calm.SkipChance => CalmStep.Visit,
        _ => null,
    };

    // luck: 0 to 1. Brave lords ride longer and rest less, cautious ones the other way round. So do lords whose land is not safe.
    internal static float DaysFor(CalmStep step, float luck, int valor, float unrest) => step switch
    {
        CalmStep.Home => Between(Balance.Calm.HomeMinDays, Balance.Calm.HomeMaxDays, luck) * (1f - GoalRules.TraitShift(valor)) * (1f - Balance.Calm.SecurityShift * unrest),
        CalmStep.Patrol => Math.Min(Balance.Calm.LongestPatrolDays,
            Between(Balance.Calm.PatrolMinDays, Balance.Calm.PatrolMaxDays, luck) * (1f + GoalRules.TraitShift(valor)) * (1f + Balance.Calm.SecurityShift * unrest)),
        _ => Between(Balance.Calm.OutingMinDays, Balance.Calm.OutingMaxDays, luck),
    };

    internal static float LegDays(float luck) => Between(Balance.Calm.LegMinDays, Balance.Calm.LegMaxDays, luck);

    // He is in the middle of it, and nobody knows since when. At least a day, so that nobody leaves right after loading.
    internal static float DaysLeft(float days, float luck) => Between(Math.Min(Balance.Calm.ShortestDays, days), days, luck);

    // When both are possible.
    internal static float TournamentChance(int valor, int generosity) =>
        Balance.Calm.TournamentChance * (1f + GoalRules.TraitShift(valor)) * (1f - GoalRules.TraitShift(generosity));

    // The more lords are coming, the nearer he has to be. Brave ones ride further.
    internal static bool GoesToTournament(float wayHours, double hoursLeft, int lordsComing, int valor)
    {
        if (lordsComing >= Balance.Calm.TournamentLords || hoursLeft > Balance.Calm.TournamentWaitHours || wayHours >= hoursLeft) return false;
        float share = 1f - Balance.Calm.CrowdShift * lordsComing / Balance.Calm.TournamentLords;
        return wayHours <= Balance.Calm.TournamentWayHours * Math.Min(1f, share * (1f + GoalRules.TraitShift(valor)));
    }

    // He rides around the town until shortly before the end: many lords in a town bring its tournament to an early end.
    internal static bool WaitsOutside(float wayHours, double hoursLeft) => hoursLeft - wayHours > Balance.Calm.TournamentArriveHours;

    // Food he needs before he sets out for a place that sells none.
    internal static float FoodDaysFor(float wayHours, float days, int hoursInDay) => Balance.Recovery.EndFoodDays + wayHours / hoursInDay + days;

    // How long he can do it without buying food. Less than a day is not worth it.
    internal static float AffordableDays(float foodDays, float wayHours, float days, int hoursInDay)
    {
        float left = foodDays - Balance.Recovery.EndFoodDays - wayHours / hoursInDay;
        return left < Balance.Calm.ShortestDays ? 0f : Math.Min(days, left);
    }

    // Food runs out, or many wounded who do not heal on the road. Who is in a town or on his way to one buys his food there.
    internal static bool HasToStop(in PartyShape party, bool isBehindWalls, bool isForTown) =>
        party.FoodDays < (isForTown ? Balance.Goals.UrgentFoodDays : Balance.Recovery.EndFoodDays)
        || (!isBehindWalls && party.WoundedShare > Balance.Recovery.EndWoundedShare);

    // May this option of the game end or interrupt it? contest.Goal: patrol or visit, whatever he is doing.
    // isBest: the game would pick it if it could.
    internal static GoalVerdict Judge(in GoalContest contest, bool isBest, bool isBehindWalls, out ChangeReason reason)
    {
        reason = ChangeReason.None;
        switch (contest.Other)
        {
            // Another mod wants something, or his ships are in danger. Afterwards he goes on.
            case GoalKind.None when isBest:
                reason = ChangeReason.OtherMod;
                return GoalVerdict.Pause;

            case GoalKind.Shore when contest.OtherScore > contest.GoalScore:
                reason = ChangeReason.ShipsInDanger;
                return GoalVerdict.Pause;

            case GoalKind.Defend when contest.OwnFortBesieged:
                reason = ChangeReason.OwnFortBesieged;
                return GoalVerdict.GiveUp;

            case GoalKind.Defend when contest.HelpCalled:
                reason = ChangeReason.CalledForHelp;
                return GoalVerdict.GiveUp;

            case GoalKind.Defend when contest.HelpNearby || isBest:
            case GoalKind.Siege or GoalKind.Raid when isBest:
                reason = ChangeReason.WarDuty;
                return GoalVerdict.GiveUp;

            // Who rests lets them ride by. At sea only a patrol goes after them.
            case GoalKind.Chase when !isBehindWalls && (!contest.AtSea || contest.Goal == GoalKind.Patrol) && contest.OtherScore > contest.GoalScore * GoalRules.NeededFactor(contest):
                reason = ChangeReason.EnemyNearby;
                return GoalVerdict.Pause;

            default:
                return GoalVerdict.Keep;
        }
    }

    private static float Between(float low, float high, float luck) => low + (high - low) * luck;
}