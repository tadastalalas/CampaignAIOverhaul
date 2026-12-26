namespace CampaignAIOverhaul.Core;

// What two heroes are to each other in the mod Dramalord (its BondType). Same names and numbers, only those we use.
internal enum BondKind
{
    None = 0,
    Friend = 1,
    Lover = 2,
    Betrothed = 3,
    Spouse = 4, // also in secret, or one of several
    FriendWithBenefits = 8,
}
