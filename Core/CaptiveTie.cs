namespace CampaignAIImprovements.Core;

// What a captive means to a lord, from the weakest to the strongest reason.
internal enum CaptiveTie
{
    None,
    Realm, // a lord of his own realm
    Friend,
    Relative,
    Heir, // to the throne of his realm (Bellum Civile)
    Ruler,
}
