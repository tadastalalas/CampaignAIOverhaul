using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Core;

// What the game told a party to do, and where.
internal readonly struct LordOrder
{
    internal readonly GoalKind Kind;
    internal readonly Settlement? Target;
    internal readonly bool ByPort;
    internal readonly MobileParty.NavigationType Route;

    private LordOrder(GoalKind kind, Settlement? target, bool byPort, MobileParty.NavigationType route)
    {
        Kind = kind;
        Target = target;
        ByPort = byPort;
        Route = route;
    }

    internal bool IsGoal => Target != null && GoalRules.CanBeGoal(Kind);

    // The order the party follows now.
    internal static LordOrder Of(MobileParty party) =>
        new(KindOf(party.DefaultBehavior), party.TargetSettlement, party.IsTargetingPort, party.DesiredAiNavigationType);

    // An option the game may turn into an order.
    internal static LordOrder Of(in AIBehaviorData option) =>
        new(KindOf(option.AiBehavior), option.Party as Settlement, option.IsTargetingPort, option.NavigationType);

    internal static LordOrder Visit(Settlement place) => new(GoalKind.Visit, place, false, MobileParty.NavigationType.None);

    // By land.
    internal static LordOrder Patrol(Settlement place) => new(GoalKind.Patrol, place, false, MobileParty.NavigationType.None);

    // Not an order of the game: stay in this place.
    internal static LordOrder Secure(Settlement place) => new(GoalKind.Secure, place, false, MobileParty.NavigationType.None);

    // Land or sea only matters for patrols: off the port and around the walls are two different jobs.
    internal bool IsSameAs(in LordOrder other) =>
        Kind == other.Kind && Target == other.Target && (Kind != GoalKind.Patrol || ByPort == other.ByPort);

    // Does this order of the game do what the goal asks for? To secure a place he has to go there or stay there.
    internal bool Serves(in LordOrder goal) =>
        goal.Kind == GoalKind.Secure ? Kind == GoalKind.Visit && Target == goal.Target : IsSameAs(goal);

    private static GoalKind KindOf(AiBehavior behavior) => behavior switch
    {
        AiBehavior.GoToSettlement => GoalKind.Visit,
        AiBehavior.PatrolAroundPoint => GoalKind.Patrol,
        AiBehavior.RaidSettlement => GoalKind.Raid,
        AiBehavior.BesiegeSettlement => GoalKind.Siege,
        AiBehavior.DefendSettlement => GoalKind.Defend,
        AiBehavior.GoAroundParty => GoalKind.Chase,
        AiBehavior.MoveToNearestLandOrPort => GoalKind.Shore,
        _ => GoalKind.None,
    };
}

