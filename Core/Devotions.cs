using System;
using System.Collections.Generic;
using CampaignAIOverhaul.Compat;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Core;

// Faith as a reason for lords: holy towns, relics, villages of the own or a hostile faith, pilgrimages and holy days. The only place with
// rules about the mod Faiths of Calradia, and the only one that asks it. Without that mod every answer is "no" or 1.
// That mod pulls armies to foreign relics and to the defence of the own ones itself. We leave that alone and only add what it does not have.
// Its answers are kept for a day, those about relics for an hour. Never saved.
internal static class Devotions
{
    private const string Practising = "practising";
    private const string Devout = "devout";
    private const string Gathering = "yes";
    private const char Separator = '|';

    // Where the parts of its answers are.
    private const int RelicPlacePart = 1, RelicHolderPart = 2, RelicHolderNamePart = 3;
    private const int DayFaithPart = 0, DayGatheringPart = 4;

    private static readonly Dictionary<Settlement, string[]> HolyTowns = new();
    private static readonly Dictionary<Settlement, string> VillageFaiths = new();
    private static readonly Dictionary<(string, string), bool> Odds = new();
    private static readonly Dictionary<Hero, Believer> Believers = new();
    private static readonly List<(string HolderId, string[] Faiths)> CarriedRelics = new();
    private static readonly HashSet<string> RelicsAtHome = new();
    private static readonly List<(string Faith, double EndHour)> HolyDays = new();

    // The season of his last pilgrimage. Unknown after loading: he may go once more.
    private static readonly Dictionary<Hero, int> Pilgrimages = new();

    private static long _day = -1, _hour = -1;
    private static bool _isActive;
    private static bool _pullsToRelics;

    internal static bool IsOn => IsReady();

    internal static IReadOnlyDictionary<Settlement, string[]> AllHolyTowns => HolyTowns;

    internal static int CarriedRelicCount => CarriedRelics.Count;

    internal static void Clear()
    {
        ForgetDay();
        Pilgrimages.Clear();
        CarriedRelics.Clear();
        RelicsAtHome.Clear();
        _day = _hour = -1;
        _isActive = _pullsToRelics = false;
    }

    internal static Believer Of(Hero? hero)
    {
        if (hero == null || !IsReady()) return default;
        if (Believers.TryGetValue(hero, out Believer known)) return known;
        string devotion = FaithsApi.DevotionOf(hero.StringId);
        bool isDevout = devotion == Devout;
        return Believers[hero] = new Believer(FaithsApi.FaithOf(hero.StringId), isDevout || devotion == Practising, isDevout);
    }

    #region Holy towns
    // Holy to the faith of a lord who takes it seriously.
    internal static bool IsHolyTo(Hero? lord, Settlement place) => Of(lord) is { IsPractising: true } believer && IsHoly(believer.Faith, place);

    // The same, and its owner is of a faith it means nothing to.
    internal static bool IsLostHolyTown(Hero? lord, Settlement place) =>
        IsHolyTo(lord, place) && !(place.OwnerClan?.Leader is { } owner && IsHoly(Of(owner).Faith, place));

    // For the siege score.
    internal static float SiegeFactor(Hero lord, Settlement place)
    {
        if (!IsLostHolyTown(lord, place)) return 1f;
        return Of(lord).IsDevout ? Balance.Faith.DevoutHolyTownFactor : Balance.Faith.HolyTownFactor;
    }

    // Does his faith bring him to the defence of this place? Unhappy lords would not come otherwise, and for the others that mod raises the
    // score while the relic is there.
    internal static bool DefendsForFaith(Hero lord, Settlement place) =>
        IsHolyTo(lord, place) && (LordParties.IsUnhappy(lord) || (HasRelicAtHome(place) && _pullsToRelics));

    private static bool IsHoly(string? faith, Settlement place) =>
        !string.IsNullOrEmpty(faith) && HolyTowns.TryGetValue(place, out string[] faiths) && Array.IndexOf(faiths, faith) >= 0;
    #endregion

    #region Relics
    // Who carries a relic of his faith: this enemy or somebody of his army. The winner of a battle gets it. Null = nobody.
    internal static Hero? FindRelicCarrier(Hero lord, MobileParty enemy)
    {
        if (Of(lord) is not { IsPractising: true, Faith: { } faith } || CarriedRelics.Count == 0) return null;
        if (CarriesRelicOf(faith, enemy.LeaderHero)) return enemy.LeaderHero;
        for (int i = 0; i < enemy.AttachedParties.Count; i++)
        {
            if (CarriesRelicOf(faith, enemy.AttachedParties[i].LeaderHero)) return enemy.AttachedParties[i].LeaderHero;
        }

        return null;
    }

    internal static float ChaseFactor(Hero lord, MobileParty enemy) => FindRelicCarrier(lord, enemy) != null ? Balance.Faith.RelicChaseFactor : 1f;

    // That mod makes armies want the relic of another faith. We only say so, and only when it really does.
    internal static bool IsDrawnByRelic(Hero lord, Settlement place) =>
        Of(lord).Faith is { Length: > 0 } faith && _pullsToRelics && HasRelicAtHome(place) && !IsHoly(faith, place);

    private static bool HasRelicAtHome(Settlement place) => RelicsAtHome.Contains(place.StringId);

    private static bool CarriesRelicOf(string faith, Hero? holder)
    {
        for (int i = 0; i < CarriedRelics.Count && holder != null; i++)
        {
            if (CarriedRelics[i].HolderId == holder.StringId && Array.IndexOf(CarriedRelics[i].Faiths, faith) >= 0) return true;
        }

        return false;
    }
    #endregion

    #region Villages
    // For the raid score. Most people of a village share one faith, that one counts.
    internal static float RaidFactor(Hero raider, Settlement village)
    {
        if (Of(raider) is not { IsPractising: true, Faith: { Length: > 0 } faith } || FaithOfPeople(village) is not { Length: > 0 } theirs) return 1f;
        if (theirs == faith) return Balance.Faith.OwnVillageFactor;
        return AreAtOdds(faith, theirs) ? Balance.Faith.HostileVillageFactor : 1f;
    }

    private static string FaithOfPeople(Settlement village)
    {
        if (VillageFaiths.TryGetValue(village, out string known)) return known;
        string[] faiths = FaithsApi.FaithsOfPeople(village.StringId);
        return VillageFaiths[village] = faiths.Length > 0 ? faiths[0].Split(Separator)[0] : "";
    }

    private static bool AreAtOdds(string faith, string other)
    {
        if (Odds.TryGetValue((faith, other), out bool known)) return known;
        return Odds[(faith, other)] = FaithsApi.AreAtOdds(faith, other);
    }
    #endregion

    #region Pilgrimages and holy days
    // A visit that mod counts as a pilgrimage: a holy town of his faith, far from home, without an army. It counts them for every lord.
    internal static bool IsPilgrimage(MobileParty party, Settlement place) =>
        party is { IsLordParty: true, IsMainParty: false, Army: null, LeaderHero: { } lord } && IsReady() && IsHoly(Of(lord).Faith, place) && IsFarFromHome(lord, place);

    // Once a season. Only lords who take their faith seriously set out for it.
    internal static bool WantsPilgrimageTo(Hero lord, Settlement place) => IsHolyTo(lord, place) && !HasBeenThisSeason(lord) && IsFarFromHome(lord, place);

    // False: not the first one of this season, so it does not count.
    internal static bool NotePilgrimage(Hero lord)
    {
        if (HasBeenThisSeason(lord)) return false;
        Pilgrimages[lord] = Season();
        return true;
    }

    // The end of the next holy day of his faith that is celebrated together. Null = none in the next days.
    internal static double? NextHolyDayOf(Hero lord)
    {
        if (Of(lord) is not { IsPractising: true, Faith: { } faith }) return null;
        double now = CampaignTime.Now.ToHours;
        for (int i = 0; i < HolyDays.Count; i++)
        {
            if (HolyDays[i].Faith == faith && now < HolyDays[i].EndHour) return HolyDays[i].EndHour;
        }

        return null;
    }

    private static bool HasBeenThisSeason(Hero lord) => Pilgrimages.TryGetValue(lord, out int season) && season == Season();

    private static int Season() => (int)(CampaignTime.Now.ToHours / (CampaignTime.HoursInDay * CampaignTime.DaysInSeason));

    // The straight line, measured like that mod does it.
    private static bool IsFarFromHome(Hero lord, Settlement place) =>
        (lord.HomeSettlement ?? lord.Clan?.HomeSettlement) is { } home && home.Position.Distance(place.Position) >= Balance.Faith.PilgrimageDistance;
    #endregion

    #region Answers of that mod
    private static bool IsReady()
    {
        if (!ModSettings.FollowFaith || !FaithsApi.IsPresent || !Campaign.Current.GameStarted) return false; // while loading its answers are not ready
        long hour = (long)CampaignTime.Now.ToHours;
        if (hour == _hour) return _isActive;
        _hour = hour;
        _isActive = FaithsApi.IsActive();
        if (!_isActive) return false;

        long day = hour / CampaignTime.HoursInDay;
        if (day != _day)
        {
            _day = day;
            ForgetDay();
            ReadHolyTowns();
            ReadHolyDays(day);
        }

        ReadRelics();
        _pullsToRelics = FaithsPatches.PullToRelics();
        return true;
    }

    private static void ForgetDay()
    {
        HolyTowns.Clear();
        VillageFaiths.Clear();
        Odds.Clear();
        Believers.Clear();
        HolyDays.Clear();
    }

    private static void ReadHolyTowns()
    {
        MBReadOnlyList<Settlement> places = Settlement.All;
        for (int i = 0; i < places.Count; i++)
        {
            if (places[i].IsFortification && FaithsApi.FaithsOfHolyPlace(places[i].StringId) is { Length: > 0 } faiths) HolyTowns[places[i]] = faiths;
        }
    }

    private static void ReadRelics()
    {
        CarriedRelics.Clear();
        RelicsAtHome.Clear();
        string[] relics = FaithsApi.Relics();
        for (int i = 0; i < relics.Length; i++)
        {
            string[] parts = relics[i].Split(Separator);
            if (parts.Length <= RelicHolderNamePart) continue;
            string place = parts[RelicPlacePart], holder = parts[RelicHolderPart];
            if (holder.Length > 0) CarriedRelics.Add((holder, FaithsApi.FaithsOfHolyPlace(place)));
            else if (parts[RelicHolderNamePart].Length == 0) RelicsAtHome.Add(place); // otherwise a band without a hero has it
        }
    }

    // Not when Lifestyles of Calradia is there: it sends its own guests.
    private static void ReadHolyDays(long today)
    {
        for (int ahead = 0; ahead <= Balance.Faith.HolyDayDaysAhead && !FaithsApi.HasLifestyles; ahead++)
        {
            string[][] days = FaithsApi.HolyDaysAhead(ahead);
            for (int i = 0; i < days.Length; i++)
            {
                if (days[i].Length > DayGatheringPart && days[i][DayGatheringPart] == Gathering) HolyDays.Add((days[i][DayFaithPart], (today + ahead + 1) * CampaignTime.HoursInDay));
            }
        }
    }
    #endregion
}
