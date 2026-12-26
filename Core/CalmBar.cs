namespace CampaignAIOverhaul.Core;

// Why there are no calm times for a lord.
internal enum CalmBar
{
    None,
    Service, // a mercenary, or without a realm
    Army,
    War, // his land is close to an enemy, or he has none
    Busy, // he finishes something or fills up his party first
    Off,
}