namespace CampaignAIImprovements.Core;

// When a beaten lord looks after his party first. The plan is in Docs\GoalsSpec.md, section 8. No game types.
internal static class RecoveryRules
{
    internal static bool IsBeaten(in PartyShape party) => party.MenShare < Balance.Recovery.StartMenShare;

    internal static bool IsFit(in PartyShape party) =>
        party.MenShare >= Balance.Recovery.EndMenShare
        && party.WoundedShare <= Balance.Recovery.EndWoundedShare
        && party.FoodDays >= Balance.Recovery.EndFoodDays;

    // Until then only visits and defense are left.
    internal static bool IsRuledOut(GoalKind kind) => kind is GoalKind.Raid or GoalKind.Siege or GoalKind.Patrol or GoalKind.Chase;
}