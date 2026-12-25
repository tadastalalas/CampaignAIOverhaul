namespace CampaignAIImprovements.Core;

// Does he break in, and if not: why. The first reason that applies.
internal enum BreakInAnswer
{
    Goes,
    NoTie,
    TooManyMen,
    TooFewMen, // the way in would cost all he has, or too few would be left
    TooLate,
    ReliefIsPossible,
    HoldsAlready,
    EnoughOthers,
    TooLittleFood,
    TooRisky, // his dice
}
