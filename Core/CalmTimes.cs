using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Core;

// Who has calm times, and where he is at home. Never saved: homes are given out in a fixed order, so they are the same after loading as
// long as the clan is.
internal static class CalmTimes
{
    private static readonly Dictionary<Hero, Settlement> Homes = new();
    private static readonly List<Hero> Lords = new();

    // Where you are and since when. After loading the clock starts anew.
    private static Settlement? _playerPlace;
    private static double _playerSinceHour;

    internal static void Clear()
    {
        Homes.Clear();
        _playerPlace = null;
    }

    // What keeps this lord from calm times, apart from the state of his party.
    internal static CalmBar BarFor(MobileParty party)
    {
        if (!ModSettings.CalmTimes) return CalmBar.Off;
        if (party.LeaderHero?.Clan is not { IsUnderMercenaryService: false } clan || party.MapFaction is not Kingdom realm) return CalmBar.Service;
        if (party.Army != null) return CalmBar.Army;
        return IsAtWar(realm) && !IsFarFromWar(realm, clan) ? CalmBar.War : CalmBar.None;
    }

    // Bandits, outlaws and clans without land do not count.
    internal static bool IsAtWar(Kingdom realm)
    {
        MBReadOnlyList<IFaction> enemies = realm.FactionsAtWarWith;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i].IsMapFaction && (enemies[i].IsKingdomFaction || enemies[i].Fiefs.Count > 0)) return true;
        }

        return false;
    }

    // A place next to an enemy, or under siege.
    internal static bool IsNearWar(IFaction realm, Settlement place)
    {
        if (place.IsUnderSiege) return true;
        if (place.Town == null) return false;
        MBReadOnlyList<Settlement> neighbors = place.Town.GetNeighborFortifications(MobileParty.NavigationType.All);
        for (int i = 0; i < neighbors.Count; i++)
        {
            if (realm.IsAtWarWith(neighbors[i].MapFaction)) return true;
        }

        return false;
    }

    // The town or castle itself, or the one a village belongs to: a village has no security of its own.
    internal static Town? FiefOf(Settlement place) => (place.IsVillage ? place.Village?.Bound : place)?.Town;

    // From 0 to 100.
    internal static float SecurityOf(Settlement place) => FiefOf(place)?.Security ?? Balance.Calm.NormalSecurity;

    // Always the same place, so you can learn where to find him: the clan's main seat for its leader, a place of their own for the others
    // while there are enough. Null = his clan has no land.
    internal static Settlement? HomeOf(Hero lord)
    {
        Clan clan = lord.Clan;
        if (SeatOf(clan) is not { } seat) return null;
        if (lord == clan.Leader) return Homes[lord] = seat;
        if (Homes.TryGetValue(lord, out Settlement home) && IsValidHome(clan, home, seat)) return home;
        GiveHomes(clan, lord, seat);
        return Homes[lord];
    }

    // Null: no tournament there, otherwise the hour it began. hoursLeft: until the game ends it, if lords do not end it sooner.
    internal static double? TournamentIn(Settlement place, out double hoursLeft)
    {
        hoursLeft = 0;
        if (place is not { IsTown: true, Town: { } town } || Campaign.Current.TournamentManager.GetTournamentGame(town) is not { } tournament) return null;
        double start = tournament.CreationTime.ToHours;
        hoursLeft = start + tournament.RemoveTournamentAfterDays * CampaignTime.HoursInDay - CampaignTime.Now.ToHours;
        return start;
    }

    internal static void NotePlayer(Settlement? place)
    {
        _playerPlace = place;
        _playerSinceHour = CampaignTime.Now.ToHours;
    }

    // The town or castle where you have been long enough for a guest to hear of it.
    internal static Settlement? PlaceOfPlayer()
    {
        Settlement? place = Hero.MainHero.IsPrisoner ? null : MobileParty.MainParty?.CurrentSettlement;
        if (place != _playerPlace) NotePlayer(place);
        return place is { IsFortification: true } && CampaignTime.Now.ToHours - _playerSinceHour >= Balance.Calm.PlayerStayHours ? place : null;
    }

    private static bool IsFarFromWar(Kingdom realm, Clan clan)
    {
        for (int i = 0; i < clan.Fiefs.Count; i++)
        {
            if (IsNearWar(realm, clan.Fiefs[i].Settlement)) return false;
        }

        return clan.Fiefs.Count > 0;
    }

    private static Settlement? SeatOf(Clan clan)
    {
        if (clan.HomeSettlement is { IsFortification: true } home && home.OwnerClan == clan) return home;
        Settlement? seat = null;
        for (int i = 0; i < clan.Fiefs.Count; i++)
        {
            if (seat == null || ComesBefore(clan.Fiefs[i].Settlement, seat)) seat = clan.Fiefs[i].Settlement;
        }

        return seat;
    }

    private static bool IsValidHome(Clan clan, Settlement home, Settlement seat) => home.OwnerClan == clan && (home != seat || clan.Fiefs.Count == 1);

    // To all of them at once and in a fixed order, not to whoever decides first.
    private static void GiveHomes(Clan clan, Hero asking, Settlement seat)
    {
        Lords.Clear();
        Lords.Add(asking);
        for (int i = 0; i < clan.AliveLords.Count; i++)
        {
            Hero lord = clan.AliveLords[i];
            if (lord != asking && lord != clan.Leader && lord.PartyBelongedTo?.LeaderHero == lord) Lords.Add(lord);
        }

        Lords.Sort((one, other) => string.CompareOrdinal(one.StringId, other.StringId));
        for (int i = 0; i < Lords.Count; i++)
        {
            if (Homes.TryGetValue(Lords[i], out Settlement home) && !IsValidHome(clan, home, seat)) Homes.Remove(Lords[i]);
        }

        for (int i = 0; i < Lords.Count; i++)
        {
            if (!Homes.ContainsKey(Lords[i])) Homes[Lords[i]] = EmptiestPlace(clan, seat);
        }
    }

    private static Settlement EmptiestPlace(Clan clan, Settlement seat)
    {
        Settlement best = seat;
        int fewest = int.MaxValue;
        for (int i = 0; i < clan.Fiefs.Count; i++)
        {
            Settlement place = clan.Fiefs[i].Settlement;
            if (place == seat) continue;
            int lords = CountHomesIn(place);
            if (lords > fewest || (lords == fewest && !ComesBefore(place, best))) continue;
            best = place;
            fewest = lords;
        }

        return best;
    }

    private static int CountHomesIn(Settlement place)
    {
        int lords = 0;
        foreach (KeyValuePair<Hero, Settlement> home in Homes)
        {
            if (home.Value == place && home.Key.IsAlive && home.Key.Clan == place.OwnerClan) lords++;
        }

        return lords;
    }

    // Towns first.
    private static bool ComesBefore(Settlement one, Settlement other) =>
        one.IsTown != other.IsTown ? one.IsTown : string.CompareOrdinal(one.StringId, other.StringId) < 0;
}
