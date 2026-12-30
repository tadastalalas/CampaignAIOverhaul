using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Core;

// Bandits who are afraid. When the feared party is at the centre of their patrol, mostly the garrison of the town they live near, the game gives them a
// new random place to patrol instead of a flight, again every ten minutes, or lets them stand still. When a town is only on their way: BanditWay. When they
// live next to it: BanditFears.
internal static class BanditFlight
{
    // Set after an error, for the rest of the session.
    internal static bool IsBroken { get; set; }

    internal static void Clear()
    {
        IsBroken = false;
        BanditWay.Clear();
        BanditFears.Clear();
        BanditLog.Clear();
    }

    // Parties of quests keep what their quest expects, pirates at sea stay as they are.
    internal static bool IsOurs(MobileParty? party) =>
        party is { IsBandit: true, IsCurrentlyAtSea: false, CurrentSettlement: null, IsCurrentlyUsedByAQuest: false }
        && !IsBroken
        && ModSettings.BanditsRunAway;

    // chosen: what the game made of his flight. A real one is FleeToPoint.
    internal static bool IsMissing(MobileParty party, AiBehavior chosen) =>
        chosen is AiBehavior.GoToPoint or AiBehavior.Hold && party.DefaultBehavior == AiBehavior.PatrolAroundPoint;

    // The town or castle he is afraid of: its garrison, or somebody strong who is inside. Null: a party on the road, from which he runs.
    internal static Settlement? FearedPlaceOf(MobileParty party, MobileParty enemy, AiBehavior chosen) =>
        chosen is AiBehavior.FleeToPoint or AiBehavior.GoToPoint or AiBehavior.Hold
        && party.DefaultBehavior is AiBehavior.PatrolAroundPoint or AiBehavior.GoToSettlement or AiBehavior.GoToPoint
        && enemy.CurrentSettlement is { IsFortification: true } place
            ? place
            : null;
}
