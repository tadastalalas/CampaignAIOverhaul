namespace CampaignAIImprovements.Core;

// The finished siege engines of the besiegers, counted like the game does it for the advantage of the walls.
internal struct SiegeWorks
{
    internal bool HasRam;
    internal bool HasImprovedRam;
    internal int Towers;
    internal int Engines; // trebuchets, onagers, ballistas
    internal int FireEngines;
}
