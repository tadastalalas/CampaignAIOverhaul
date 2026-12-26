namespace CampaignAIOverhaul.Core;

// What a besieged place means to a lord, from the weakest to the strongest reason to break in.
internal enum BreakInTie
{
    None,
    Friend, // of the leader of the owner clan, or a friend of Dramalord is inside
    Family, // close family or a loved one in the owner clan
    Owner, // his own clan's place, or a brother or sister is inside
    CloseKinInside, // parent, child, or a loved one: spouse, betrothed or lover
}
