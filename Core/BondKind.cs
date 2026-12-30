namespace CampaignAIOverhaul.Core;

// What two heroes are to each other in the mod Dramalord (the numbers of its call GetBond, there called BondType). Only those we use.
internal enum BondKind
{
    None = 0,
    Friend = 1,
    Lover = 2,
    Betrothed = 3,
    Spouse = 4, // also in secret, or one of several
    FriendWithBenefits = 8,
}
