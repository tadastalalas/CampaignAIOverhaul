using System.Collections.Generic;
using CampaignAIOverhaul.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Diagnostics;

// Bandits who run from a town, or got a real flight from us, and those who walk around a town. Only called while logging is on.
internal static class BanditLog
{
    private static readonly Dictionary<MobileParty, int> Today = new();
    private static int _flights, _fromPlaces, _wereStanding, _ways, _steps, _blocked, _moved, _notMoved;

    internal static void Clear()
    {
        Today.Clear();
        _flights = _fromPlaces = _wereStanding = _ways = _steps = _blocked = _moved = _notMoved = 0;
    }

    internal static void AddFlight(MobileParty bandits, Settlement? place, bool wasStanding)
    {
        _flights++;
        if (place != null) _fromPlaces++;
        if (wasStanding) _wereStanding++;
        Today.TryGetValue(bandits, out int times);
        Today[bandits] = times + 1;
        if (times + 1 == Balance.Bandits.ManyFlights) CaiLog.Debug($"[bandits] {Describe(bandits)} runs for the {times + 1}th time today{(place == null ? "" : $", from {place.Name}")} | default {bandits.DefaultBehavior}, was {bandits.ShortTermBehavior} | going to {PointOf(bandits.AiBehaviorTarget)}, order {PointOf(bandits.TargetPosition)}{(place == null ? "" : $", gate {PointOf(place.GatePosition)}")}");
    }

    internal static void AddWay() => _ways++;

    internal static void AddStep(bool isOpen)
    {
        if (isOpen) _steps++;
        else _blocked++;
    }

    internal static void AddMoved(bool isMoved)
    {
        if (isMoved) _moved++;
        else _notMoved++;
    }

    // One party many times a day: it still does not get away.
    internal static void EndDay()
    {
        MobileParty? busiest = null;
        int most = 0;
        foreach (KeyValuePair<MobileParty, int> bandits in Today)
        {
            if (bandits.Value <= most) continue;
            most = bandits.Value;
            busiest = bandits.Key;
        }

        CaiLog.Debug($"[bandits] {CampaignTime.Now} | run away: {(ModSettings.BanditsRunAway ? "on" : "off")} | today {_flights} flights of {Today.Count} parties, {_fromPlaces} from a town or castle, {_wereStanding} would have stood still | ways around {_ways}, steps {_steps}, no way around {_blocked} | patrols moved away {_moved}, not possible {_notMoved} | most: {most}{(busiest == null ? "" : $" by {Describe(busiest)}")}");
        Clear();
    }

    private static string Describe(MobileParty bandits) => $"{bandits.Name} of {bandits.HomeSettlement?.Name} at {PointOf(bandits.Position)}";

    private static string PointOf(CampaignVec2 point) => $"{point.X:0.0};{point.Y:0.0}";
}
