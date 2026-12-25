namespace CampaignAIImprovements.Core;

// What an order of the game means for a lord. Visit to Defend can be goals, the others cannot.
// Secure is no order of the game: stay in a town or castle he has just taken.
internal enum GoalKind
{
    None,
    Visit,
    Patrol,
    Raid,
    Siege,
    Defend,
    Chase,
    Shore,
    Secure,
}

