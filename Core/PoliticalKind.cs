namespace CampaignAIImprovements.Core;

// What the politics of Bellum Civile say about a siege or raid of one place. Only one of them counts.
internal enum PoliticalKind
{
    None,
    CountedVillage, // it already brought war score
    DisputedPlace, // what a private feud is about
    OtherFeudPlace, // another place of the opponent in a private feud
    WarAim,
    Claim, // of the leader's clan
}
