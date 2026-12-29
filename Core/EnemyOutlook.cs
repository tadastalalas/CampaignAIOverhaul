namespace CampaignAIOverhaul.Core;

// One enemy of a realm as its ruler sees him, as plain values.
internal readonly struct EnemyOutlook
{
    // Our towns and castles he besieges now.
    internal int PlacesBesieged { get; init; }

    // Towns and castles of our culture he holds.
    internal int TownsToRetake { get; init; }
    internal int CastlesToRetake { get; init; }

    // Other towns he holds that are holy to the faith of our ruler, while their owner has another one (Faiths of Calradia).
    internal int HolyTownsToRetake { get; init; }

    // Our lords he keeps captive, without the ruler and the heir.
    internal int LordsCaptured { get; init; }
    internal bool IsHeirCaptured { get; init; }
    internal bool IsRulerCaptured { get; init; }

    // Bellum Civile: our aim names one of his places next to our land, and how the war goes for us. Null: unknown.
    internal bool IsAimAtTheBorder { get; init; }
    internal float? WarScore { get; init; }

    // The game's own strength of both realms, garrisons included.
    internal float OurStrength { get; init; }
    internal float HisStrength { get; init; }
}