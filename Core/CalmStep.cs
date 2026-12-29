namespace CampaignAIOverhaul.Core;

// What a lord does in calm times, one after the other.
internal enum CalmStep
{
    Home,
    Patrol,
    Tournament,
    Visit, // of a friend or, without one, of a friendly town
    Pilgrimage, // to a holy town of his faith, far from home (Faiths of Calradia). It takes the place of an outing, like the next one
    HolyDay, // of his faith, in the nearest holy town
}