using System.Collections.Generic;
using System.Text;
using CampaignAIImprovements.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIImprovements.Diagnostics;

// What happens to towns and castles around a siege. Written the same way with the setting on and off, to compare both.
// Only called while logging is on.
internal sealed class CastleLog
{
    // Places taken in this session with the hour of the last capture, and the lords who are still inside since then.
    private readonly Dictionary<Settlement, double> _captureHours = new();
    private readonly Dictionary<MobileParty, Settlement> _captors = new();
    private int _taken;
    private int _lostAgain;
    private double _hoursHeld;

    internal static void AddSiege(MobileParty leader, Settlement place, in GarrisonOutlook outlook) =>
        CaiLog.Debug($"[castle] {leader.LeaderHero?.Name} besieges {place.Name} | could leave {outlook.Men:0} men behind, a solid garrison is {outlook.SolidGarrison:0} | siege score x{outlook.SiegeScoreFactor:0.00}");

    internal static void AddOwner(Settlement place, Hero? owner) => CaiLog.Debug($"[castle] {place.Name} now belongs to {owner?.Clan?.Name}");

    internal void AddCapture(Settlement place, Hero? captor, Hero? newOwner, Hero? oldOwner, double hour)
    {
        string again = "";
        if (_captureHours.TryGetValue(place, out double before))
        {
            _lostAgain++;
            _hoursHeld += hour - before;
            again = $" | lost again after {(hour - before) / CampaignTime.HoursInDay:0.0} days";
        }

        _taken++;
        _captureHours[place] = hour;
        CaiLog.Debug($"[castle] {place.Name} taken by {captor?.Name} ({newOwner?.MapFaction?.Name}) from {oldOwner?.MapFaction?.Name}{again}");
    }

    internal void AddGarrison(MobileParty leader, Settlement place, int byGame, int added, in GarrisonLimits limits)
    {
        _captors[leader] = place;
        int men = leader.MemberRoster.TotalRegulars;
        int room = leader.Party.PartySizeLimit;
        for (int i = 0; i < leader.AttachedParties.Count; i++)
        {
            men += leader.AttachedParties[i].MemberRoster.TotalRegulars;
            room += leader.AttachedParties[i].Party.PartySizeLimit;
        }

        MobileParty? garrison = place.Town.GarrisonParty;
        CaiLog.Debug($"[castle] {place.Name} garrison: {byGame} men by the game + {added} = {byGame + added} (room {limits.Room}, food {limits.Food}, pay {garrison?.TotalWage} of {limits.Pay:0}) | {leader.LeaderHero?.Name} keeps {men} of {room} in {leader.AttachedParties.Count + 1} parties");
    }

    internal void AddLeaving(MobileParty party, Settlement place, double hour)
    {
        if (!_captors.TryGetValue(party, out Settlement taken) || taken != place) return;
        LordOrder order = LordOrder.Of(party);
        if (order.Kind != GoalKind.None) _captors.Remove(party); // without a new order he only goes out to fight
        CaiLog.Debug($"[castle] {party.LeaderHero?.Name} leaves {place.Name} after {HoursSinceCapture(place, hour):0} h -> {OrderLog.Describe(order)}");
    }

    // Back from a fight he is still one of those who took it. When he enters another place, or comes back after the day is over,
    // he had left before: his next leaving would look like a very long stay.
    internal void NoteEntering(MobileParty party, Settlement place, double hour)
    {
        if (!_captors.TryGetValue(party, out Settlement taken)) return;
        if (taken != place || HoursSinceCapture(place, hour) > Balance.Castles.StayHours) _captors.Remove(party);
    }

    internal void Forget(MobileParty party) => _captors.Remove(party);

    private double HoursSinceCapture(Settlement place, double hour) => _captureHours.TryGetValue(place, out double captureHour) ? hour - captureHour : 0;

    internal void EndDay(bool secureCastles, double hour)
    {
        if (_taken == 0) return;
        StringBuilder garrisons = new();
        foreach (KeyValuePair<Settlement, double> capture in _captureHours)
        {
            if (garrisons.Length > 0) garrisons.Append(", ");
            int men = capture.Key.Town.GarrisonParty?.MemberRoster.TotalRegulars ?? 0;
            garrisons.Append($"{capture.Key.Name} day {(hour - capture.Value) / CampaignTime.HoursInDay:0}: {men}{(capture.Key.IsStarving ? " (no food)" : "")}");
        }

        string held = _lostAgain == 0 ? "" : $" after {_hoursHeld / _lostAgain / CampaignTime.HoursInDay:0.0} days on average";
        CaiLog.Debug($"[castles] {CampaignTime.Now} | secure castles: {(secureCastles ? "on" : "off")} | taken {_taken}, lost again {_lostAgain}{held} | garrisons: {garrisons}");
    }
}
