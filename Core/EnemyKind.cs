namespace CampaignAIImprovements.Core;

// Why an enemy comes before the others whatever points he has, from the weakest to the strongest reason.
internal enum EnemyKind
{
    Ordinary, // his points decide
    FeudOpponent,
    Rebels,
    Invader, // a foreign realm that besieges us while we fight a feud or rebels
}
