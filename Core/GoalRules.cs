namespace CampaignAIOverhaul.Core;

// Decides when a lord may leave his goal. The table is in Docs\GoalsSpec.md, "When a lord changes his mind".
internal static class GoalRules
{
    internal static bool CanBeGoal(GoalKind kind) => kind is >= GoalKind.Visit and <= GoalKind.Defend;

    internal static bool IsWarDuty(GoalKind kind) => kind is GoalKind.Raid or GoalKind.Siege or GoalKind.Defend;

    // Only called for options with a better score than the goal.
    internal static GoalVerdict Judge(in GoalContest contest, out ChangeReason reason)
    {
        if (contest.Goal == GoalKind.Secure) return JudgeSecure(contest, out reason);

        switch (contest.Other)
        {
            // A kind of order the game never offers a lord: another mod wants something.
            case GoalKind.None:
                reason = ChangeReason.OtherMod;
                return GoalVerdict.Pause;

            case GoalKind.Shore:
                reason = ChangeReason.ShipsInDanger;
                return GoalVerdict.Pause;

            case GoalKind.Defend when contest.OwnFortBesieged:
                reason = ChangeReason.OwnFortBesieged;
                return GoalVerdict.GiveUp;

            // Not when he already helps somebody else.
            case GoalKind.Defend when contest.HelpCalled && contest.Goal != GoalKind.Defend:
                reason = ChangeReason.CalledForHelp;
                return GoalVerdict.GiveUp;

            case GoalKind.Visit when contest.UrgentNeed && IsWorthTheVisit(contest):
                reason = ChangeReason.UrgentNeed;
                return contest.Goal == GoalKind.Visit ? GoalVerdict.GiveUp : GoalVerdict.Pause;
        }

        reason = ChangeReason.None;

        // At sea he finishes the crossing first. A patrol has no crossing to finish.
        if (contest.AtSea && contest.Goal != GoalKind.Patrol) return GoalVerdict.Keep;

        bool goalIsWarDuty = IsWarDuty(contest.Goal);
        if (!goalIsWarDuty && IsWarDuty(contest.Other))
        {
            reason = ChangeReason.WarDuty;
            return GoalVerdict.GiveUp;
        }

        // On the way to a siege, raid or defense only an urgent need (above) sends him into a settlement.
        if (goalIsWarDuty && contest.Other == GoalKind.Visit) return GoalVerdict.Keep;

        if (contest.OtherScore < contest.GoalScore * NeededFactor(contest)) return GoalVerdict.Keep;

        if (contest.Other == GoalKind.Chase)
        {
            reason = ChangeReason.EnemyNearby;
            return GoalVerdict.Pause;
        }

        reason = ChangeReason.ClearlyBetter;
        return contest.Goal == GoalKind.Patrol && contest.Other == GoalKind.Visit ? GoalVerdict.Pause : GoalVerdict.GiveUp;
    }

    internal static float TraitShift(int level) => level switch
    {
        0 => 0f,
        1 => Balance.Traits.Level1Shift,
        -1 => -Balance.Traits.Level1Shift,
        > 1 => Balance.Traits.Level2Shift,
        _ => -Balance.Traits.Level2Shift,
    };

    // He holds the place he has just taken for a day and leaves only when he is needed somewhere else.
    private static GoalVerdict JudgeSecure(in GoalContest contest, out ChangeReason reason)
    {
        reason = contest.Other switch
        {
            GoalKind.None => ChangeReason.OtherMod,
            GoalKind.Shore => ChangeReason.ShipsInDanger,
            GoalKind.Defend when contest.OwnFortBesieged => ChangeReason.OwnFortBesieged,
            GoalKind.Defend when contest.HelpNearby => ChangeReason.WarDuty,
            GoalKind.Visit when contest.UrgentNeed => ChangeReason.UrgentNeed,
            _ => ChangeReason.None,
        };
        return reason == ChangeReason.None ? GoalVerdict.Keep : GoalVerdict.GiveUp;
    }

    // In need he interrupts everything for a visit. Already on his way to a place he does not turn around for one that is only a
    // little better, or he would ride back and forth and starve.
    private static bool IsWorthTheVisit(in GoalContest contest) =>
        contest.Goal != GoalKind.Visit || contest.OnlyOtherHelps || contest.OtherScore >= contest.GoalScore * NeededFactor(contest);

    // How many times the goal's score the other option needs.
    internal static float NeededFactor(in GoalContest contest)
    {
        // Calculating lords stick to a plan, impulsive ones drop it sooner.
        if (contest.Other != GoalKind.Chase) return Balance.Goals.ClearlyBetterFactor * (1f + TraitShift(contest.Calculating));

        // Brave lords go after an enemy sooner, cautious ones later. Chasing enemies is what a patrol is for.
        float valorFactor = 1f - TraitShift(contest.Valor);
        return contest.Goal == GoalKind.Patrol ? valorFactor : Balance.Goals.ClearlyBetterFactor * valorFactor;
    }
}

