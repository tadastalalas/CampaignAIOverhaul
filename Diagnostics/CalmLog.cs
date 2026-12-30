using System;
using CampaignAIOverhaul.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace CampaignAIOverhaul.Diagnostics;

// What the lords do in calm times and why these end. Only called while logging is on.
internal sealed class CalmLog
{
    private const float PercentScale = 100f;

    private readonly int[] _stops = new int[Enum.GetValues(typeof(ChangeReason)).Length];
    private int _steps, _visitsSkipped, _patrolsSkipped;
    private string _shape = "";

    internal void AddStep(MobileParty party, CalmPlan calm)
    {
        _steps++;
        string stay = calm.EndHour is { } end ? $"{(end - CampaignTime.Now.ToHours) / CampaignTime.HoursInDay:0.0} more days" : $"{calm.Days:0.0} days";
        string what = calm.Step switch
        {
            CalmStep.Home when calm.Place.IsVillage => $"at his village {calm.Place.Name}, {stay}",
            CalmStep.Home when calm.Place.OwnerClan == party.LeaderHero.Clan => $"at home in {calm.Place.Name}, {stay}",
            CalmStep.Home => $"without a home, stays in {calm.Place.Name}, {stay}",
            CalmStep.Patrol => $"patrol, first {calm.Place.Name}, {stay}",
            CalmStep.Tournament => $"tournament in {calm.Place.Name}",
            CalmStep.Pilgrimage => $"pilgrimage to {calm.Place.Name}, {stay}",
            CalmStep.HolyDay => $"holy day in {calm.Place.Name}",
            _ => $"visits {calm.Place.Name}, {stay}",
        };
        string host = calm.Host == null ? "" : $" | guest of {calm.Host.Name}";
        string supplies = calm.Supplies == null ? "" : $" | buys food in {calm.Supplies.Name} first";
        string place = calm.Step == CalmStep.Patrol ? $" | security there {CalmTimes.SecurityOf(calm.Place):0}" : "";
        string land = calm.LandSecurity is { } security ? $" | least safe land {security:0}" : "";
        string next = calm.Shortcut is { } shortcut ? $" | then {shortcut.ToString().ToLowerInvariant()} at once" : "";
        CaiLog.Debug($"[calm] {party.LeaderHero.Name} | {what}{host}{supplies}{place}{land}{next}");
    }

    // After this step he left out what usually follows.
    internal void NoteShortcut(CalmStep done)
    {
        if (done == CalmStep.Patrol) _visitsSkipped++;
        else _patrolsSkipped++;
    }

    // Why he breaks off now. Call it before AddStop.
    internal void NoteShape(in PartyShape shape) => _shape = $" | food for {shape.FoodDays:0.0} days, {shape.WoundedShare * PercentScale:0}% wounded";

    internal void AddStop(MobileParty party, CalmPlan calm, ChangeReason reason)
    {
        _stops[(int)reason]++;
        CaiLog.Debug($"[calm] {party.LeaderHero.Name} | {calm.Step.ToString().ToLowerInvariant()} {calm.Place.Name} ends, nothing calm after it: {OrderLog.Describe(reason)}{_shape}");
        _shape = "";
    }

    internal void EndDay(bool isOn, CalmCount count)
    {
        CaiLog.Debug($"[calm times] {CampaignTime.Now} | {(isOn ? "on" : "off")} | lords {count.Lords}, calm {count.Calm}: home {Both(count, CalmStep.Home)}, patrol {count.In(CalmStep.Patrol)}, tournament {Both(count, CalmStep.Tournament)}, visit {Both(count, CalmStep.Visit)}, pilgrimage {Both(count, CalmStep.Pilgrimage)}, holy day {Both(count, CalmStep.HolyDay)}"
            + $" | not calm: war {count.Without(CalmBar.War)}, army {count.Without(CalmBar.Army)}, mercenary {count.Without(CalmBar.Service)}, busy or not ready {count.Without(CalmBar.Busy)}"
            + $" | today: new steps {_steps}, ended by war or army {Stops(ChangeReason.CalmIsOver)}, by a place to help or attack {Stops(ChangeReason.WarDuty) + Stops(ChangeReason.OwnFortBesieged) + Stops(ChangeReason.CalledForHelp)}, by food or wounded {Stops(ChangeReason.UrgentNeed)}, step done but not ready for the next {Stops(ChangeReason.Finished)}, nothing possible {Stops(ChangeReason.NotOffered)}, visits left out {_visitsSkipped}, patrols left out {_patrolsSkipped}");
        Array.Clear(_stops, 0, _stops.Length);
        _steps = _visitsSkipped = _patrolsSkipped = 0;
    }

    // All of them, and those who are there already.
    private static string Both(CalmCount count, CalmStep step) => $"{count.In(step)} ({count.Arrived(step)} there)";

    private int Stops(ChangeReason reason) => _stops[(int)reason];
}
