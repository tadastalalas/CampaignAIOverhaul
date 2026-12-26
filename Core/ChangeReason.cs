namespace CampaignAIOverhaul.Core;

// Why a lord's order changed. None = not a decision, the game stopped him (for example his target got besieged).
internal enum ChangeReason
{
    None,
    GameChoice,
    Finished,
    NotOffered,
    TookTooLong,
    OwnFortBesieged,
    CalledForHelp,
    BreaksIn,
    Hopeless,
    Recovers,
    UrgentNeed,
    ShipsInDanger,
    EnemyNearby,
    WarDuty,
    ClearlyBetter,
    CallsArmy,
    CalmIsOver,
    OtherMod,
}

