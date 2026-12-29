namespace CampaignAIOverhaul.Core;

// Why a lord does what he does, as far as the tooltip can tell.
internal enum ReasonKind
{
    None,
    CaptiveThere, // held in the place he goes to
    CaptiveWithThem, // carried around by the party he chases
    Revenge,
    RevengeForRelative, // whom somebody of that clan killed
    HolyTown, // to his faith: he wants it back or defends it
    RelicWithThem, // carried by somebody of the army he chases
    RelicThere, // of another faith: Faiths of Calradia draws armies to it
    HostileFaith, // of the people in the village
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
    Pilgrimage,
    HolyDay,
    BeatsArmy, // an enemy army close by
    OtherMod, // another mod sends him there
    NextGoal, // no reason, but where he goes after this
}
