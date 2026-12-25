namespace CampaignAIImprovements.Core;

// What a besieged place means to a lord, from the weakest to the strongest reason to break in.
internal enum BreakInTie
{
    None,
    Friend, // of the leader of the owner clan
    Family, // close family in the owner clan
    Owner, // his own clan's place, or a brother or sister is inside
    CloseKinInside, // spouse, parent or child
}
