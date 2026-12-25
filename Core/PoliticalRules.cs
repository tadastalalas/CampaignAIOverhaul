namespace CampaignAIImprovements.Core;

// What the politics of Bellum Civile do to the scores. The plan is in Docs\GoalsSpec.md, section 12. No game types.
internal static class PoliticalRules
{
    internal static float ScoreFactor(PoliticalKind kind, bool isTired) => FactorOf(kind) * (isTired ? Balance.Politics.TiredFactor : 1f);

    // Places we want back are no conquest: a realm with too many enemies may still take them.
    internal static bool IsToWinBack(string? aim) => aim is "Defend" or "Reclaim" or "Liberation";

    private static float FactorOf(PoliticalKind kind) => kind switch
    {
        PoliticalKind.CountedVillage => Balance.Politics.CountedVillageFactor,
        PoliticalKind.DisputedPlace => Balance.Politics.DisputedPlaceFactor,
        PoliticalKind.OtherFeudPlace => Balance.Politics.OtherFeudPlaceFactor,
        PoliticalKind.WarAim => Balance.Politics.WarAimFactor,
        PoliticalKind.Claim => Balance.Politics.ClaimFactor,
        _ => 1f,
    };
}
