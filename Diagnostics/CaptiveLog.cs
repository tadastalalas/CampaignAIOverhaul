using System.Collections.Generic;
using CampaignAIOverhaul.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Diagnostics;

// What happens to captured lords, and whether anybody goes after their captors. Only called while logging is on.
internal sealed class CaptiveLog
{
    private readonly Dictionary<Hero, Settlement?> _places = new();
    private readonly Dictionary<MobileParty, MobileParty> _chases = new();
    private readonly List<Hero> _gone = new();

    private int _taken;
    private int _released;
    private double _releasedHours;
    private int _freedInField;
    private int _freedInPlace;
    private int _escaped;
    private int _ransomed;
    private int _peace;
    private int _other;
    private int _died;
    private int _chaseCount;
    private int _captorChases;
    private int _revengeChases;
    private int _siegeCount;
    private int _captiveSieges;
    private int _revengeSieges;

    internal void AddCapture(Hero captive, PartyBase captor)
    {
        _taken++;
        Settlement? place = Captives.DungeonOf(captive);
        _places[captive] = place;
        string keeper = (captor.LeaderHero?.Name ?? captor.Settlement?.Name)?.ToString() ?? "a party";
        CaiLog.Debug($"[captive] {Describe(captive)} taken by {keeper} ({captor.MapFaction?.Name})");
    }

    internal void AddRelease(Hero captive, EndCaptivityDetail detail)
    {
        _places.TryGetValue(captive, out Settlement? place);
        _places.Remove(captive);
        double hours = captive.CaptivityStartTime.ElapsedHoursUntilNow;
        _released++;
        _releasedHours += hours;
        switch (detail)
        {
            case EndCaptivityDetail.ReleasedAfterBattle when place != null: _freedInPlace++; break;
            case EndCaptivityDetail.ReleasedAfterBattle: _freedInField++; break;
            case EndCaptivityDetail.ReleasedAfterEscape: _escaped++; break;
            case EndCaptivityDetail.Ransom: _ransomed++; break;
            case EndCaptivityDetail.ReleasedAfterPeace: _peace++; break;
            default: _other++; break;
        }

        CaiLog.Debug($"[captive] {Describe(captive)} is free after {hours / CampaignTime.HoursInDay:0.0} days: {detail} | {(place == null ? "was with a party" : "was held in " + place.Name)}");
    }

    // He sits in a dungeon because of a peace treaty: no captive, so he is not counted any more.
    internal void AddHostage(Hero hostage)
    {
        _places.Remove(hostage);
        CaiLog.Debug($"[hostage] {Describe(hostage)} is the hostage of a treaty in {Captives.DungeonOf(hostage)?.Name}, not a captive");
    }

    // The treaty is over, but nobody let him go.
    internal void AddKeptHostage(Hero hostage)
    {
        _taken++;
        CaiLog.Debug($"[hostage] {Describe(hostage)} is no hostage any more, but {hostage.PartyBelongedToAsPrisoner?.MapFaction?.Name} keeps him: a captive from now on");
    }

    // Captives change hands without an event, and the dead are not reported as released.
    internal void NotePlaces()
    {
        foreach (Hero captive in _places.Keys)
        {
            if (captive.PartyBelongedToAsPrisoner == null) _gone.Add(captive);
        }

        foreach (Hero captive in _gone)
        {
            _places.Remove(captive);
            _died++;
            CaiLog.Debug($"[captive] {Describe(captive)} died or is gone");
        }

        _gone.Clear();
        for (int i = 0; i < Captives.All.Count; i++)
        {
            Hero captive = Captives.All[i];
            Settlement? place = Captives.DungeonOf(captive);
            if (_places.TryGetValue(captive, out Settlement? before) && before != place && place != null)
            {
                CaiLog.Debug($"[captive] {Describe(captive)} is now held in {place.Name} ({place.MapFaction?.Name})");
            }

            _places[captive] = place;
        }
    }

    internal void NoteChase(MobileParty party, MobileParty? enemy)
    {
        if (enemy == null)
        {
            _chases.Remove(party);
            return;
        }

        if (_chases.TryGetValue(party, out MobileParty before) && before == enemy) return;
        _chases[party] = enemy;
        _chaseCount++;
        CaptiveTie tie = Captives.TieTo(party, enemy, out Hero? captive);
        bool isCaptor = tie > CaptiveTie.Realm, isRevenge = Grudges.IsAgainst(party.LeaderHero, enemy.LeaderHero?.Clan);
        if (isCaptor) _captorChases++;
        if (isRevenge) _revengeChases++;
        if (!isCaptor && !isRevenge) return;
        HeartsLog.NoteRevenge(party.LeaderHero, enemy.LeaderHero?.Clan);
        CaiLog.Debug($"[captive] {party.LeaderHero.Name} chases {enemy.LeaderHero?.Name} ({enemy.MapFaction?.Name}){Reasons(isCaptor ? captive : null, tie, isRevenge)} | chase score x{Motives.ChaseFactor(party, enemy):0.00}, strength {LordParties.StrengthOf(party):0} against {LordParties.StrengthOf(enemy):0}");
    }

    internal void AddSiege(MobileParty leader, Settlement place)
    {
        _siegeCount++;
        CaptiveTie tie = Captives.TieTo(leader, place, out Hero? captive);
        bool isRevenge = Grudges.IsAgainst(leader.LeaderHero, place.OwnerClan);
        if (captive != null) _captiveSieges++;
        if (isRevenge) _revengeSieges++;
        if (captive == null && !isRevenge) return;
        HeartsLog.NoteRevenge(leader.LeaderHero, place.OwnerClan);
        CaiLog.Debug($"[captive] {leader.LeaderHero.Name} besieges {place.Name} ({place.MapFaction?.Name}){Reasons(captive, tie, isRevenge)} | siege score x{Motives.SiegeFactor(leader, place):0.00}");
    }

    internal void Forget(MobileParty party) => _chases.Remove(party);

    internal void EndDay()
    {
        int inPlaces = 0, rulers = 0;
        for (int i = 0; i < Captives.All.Count; i++)
        {
            Hero captive = Captives.All[i];
            if (Captives.DungeonOf(captive) != null) inPlaces++;
            if (captive.MapFaction?.Leader == captive) rulers++;
        }

        int held = Captives.All.Count;
        (int lords, int clans, int feuds) = Grudges.Count();
        double days = _released == 0 ? 0 : _releasedHours / _released / CampaignTime.HoursInDay;
        CaiLog.Debug($"[captives] {CampaignTime.Now} | free captives: {OnOff(ModSettings.FreeCaptives)}, revenge: {OnOff(ModSettings.TakeRevenge)}"
                     + $" | held now {held}: {inPlaces} in dungeons, {held - inPlaces} with parties, {rulers} of them rulers"
                     + $" | so far taken {_taken}, free again {_released} after {days:0.0} days on average: battle {_freedInField}, their place fell {_freedInPlace}, escaped {_escaped}, ransom {_ransomed}, peace {_peace}, other {_other} | died {_died}"
                     + $" | chases {_chaseCount}: of captors {_captorChases}, for revenge {_revengeChases}"
                     + $" | sieges {_siegeCount}: where captives are held {_captiveSieges}, for revenge {_revengeSieges}"
                     + $" | want revenge: {lords} lords, {clans} clans, {feuds} clans with a blood feud with you");
    }

    private static string Reasons(Hero? captive, CaptiveTie tie, bool isRevenge) =>
        (captive == null ? "" : $" to free {captive.Name} ({tie})") + (isRevenge ? " for revenge" : "");

    private static string Describe(Hero captive) =>
        $"{captive.Name} ({captive.MapFaction?.Name}{(captive.MapFaction?.Leader == captive ? ", ruler" : "")})";

    private static string OnOff(bool isOn) => isOn ? "on" : "off";
}
