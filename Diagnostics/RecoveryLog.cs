using CampaignAIImprovements.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace CampaignAIImprovements.Diagnostics;

// How many lords are beaten and how long they need to recover. Only called while logging is on.
internal sealed class RecoveryLog
{
    private const float PercentScale = 100f;

    private int _started;
    private int _fit;
    private int _gaveUp;
    private double _hours;

    internal void AddStart(MobileParty party, in PartyShape shape)
    {
        _started++;
        CaiLog.Debug($"[recovery] {party.LeaderHero?.Name} recovers first | {shape.MenShare * PercentScale:0}% of the men he can pay for, {shape.WoundedShare * PercentScale:0}% of them wounded, food for {shape.FoodDays:0} days | {party.AttachedParties.Count + 1} parties");
    }

    internal void AddEnd(double hours, bool isTooLong)
    {
        if (isTooLong)
        {
            _gaveUp++;
            return;
        }

        _fit++;
        _hours += hours;
    }

    internal void EndDay(bool recoverFirst, int lords, int beaten, int recovering) =>
        CaiLog.Debug($"[recoveries] {CampaignTime.Now} | recover first: {(recoverFirst ? "on" : "off")} | lords {lords}, beaten {beaten}, recovering {recovering} | so far started {_started}, fit again {_fit} after {(_fit == 0 ? 0 : _hours / _fit / CampaignTime.HoursInDay):0.0} days on average, gave up {_gaveUp}");
}