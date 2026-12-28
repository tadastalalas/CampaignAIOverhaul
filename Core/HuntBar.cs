namespace CampaignAIOverhaul.Core;

// What keeps an army from going after an enemy army, or ends it.
internal enum HuntBar
{
    None,
    Gone, // no army any more, beaten or not
    Hidden, // in a settlement or at sea
    TooStrong,
    TooFar,
    TooFast,
    TookTooLong,
    FallingApart, // his own army
    NeededElsewhere,
    SwitchedOff,
    InBattle, // from here on they only keep him from beginning
    LeftToHelpers,
    PeaceIsNear,
    EnoughOthers,
}
