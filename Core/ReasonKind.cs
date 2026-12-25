namespace CampaignAIImprovements.Core;

// Why a lord does what he does, as far as the tooltip can tell.
internal enum ReasonKind
{
    None,
    CaptiveThere, // held in the place he goes to
    CaptiveWithThem, // carried around by the party he chases
    Revenge,
    DisputedPlace,
    WarAim,
    ClanClaim,
    AgainstRebels, // as the main enemy
    MainEnemy,
    OwnPlaceInDanger,
    EnoughHelp,
    BreaksIn,
    BadRelations,
    CruelCharacter,
    RichVillage,
    Recovering,
    Securing,
    OtherMod, // another mod sends him there
    NextGoal, // no reason, but where he goes after this
}
