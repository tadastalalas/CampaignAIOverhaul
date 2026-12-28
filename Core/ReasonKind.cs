namespace CampaignAIOverhaul.Core;

// Why a lord does what he does, as far as the tooltip can tell.
internal enum ReasonKind
{
    None,
    CaptiveThere, // held in the place he goes to
    CaptiveWithThem, // carried around by the party he chases
    Revenge,
    RevengeForRelative, // whom somebody of that clan killed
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
    AtHome, // calm times, from here on
    OwnVillage,
    Tournament,
    Visiting,
    Resting, // in a friendly town
    BeatsArmy, // an enemy army close by
    OtherMod, // another mod sends him there
    NextGoal, // no reason, but where he goes after this
}
