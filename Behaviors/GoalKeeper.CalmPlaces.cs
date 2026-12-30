using System.Collections.Generic;
using CampaignAIOverhaul.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Calm times: where a lord goes: his home, his land, a tournament, a friend (you, too), a friendly town | gate: setting:CalmTimes
// All of them are places the game offers him at this moment.
internal sealed partial class GoalKeeper
{
    private const int LovedLevel = 3, FriendLevel = 2, GoodRelationLevel = 1;

    private CalmPlan? PlanHome(MobileParty party, MBReadOnlyList<(AIBehaviorData, float)> list)
    {
        Hero lord = party.LeaderHero;
        float days = DaysFor(party, CalmStep.Home);
        if (CalmTimes.HomeOf(lord) is { } home) return CanVisit(list, home) ? new CalmPlan(CalmStep.Home, home, days) : null;

        // His clan has no land.
        if (Politics.VillageOf(lord) is { } village && CanPatrol(list, village)) return new CalmPlan(CalmStep.Home, village, days) { LooksInFirst = true };
        if (lord.Clan.Leader is { IsPrisoner: false } leader && leader != lord && leader.CurrentSettlement is { IsFortification: true } seat && CanVisit(list, seat)) return new CalmPlan(CalmStep.Home, seat, days, leader);
        if (FindHost(party, list, except: null, out Settlement? place) is { } host) return new CalmPlan(CalmStep.Home, place!, days, host);
        return FindFriendlyTown(party, list, except: null, isNearest: true) is { } town ? new CalmPlan(CalmStep.Home, town, days) : null;
    }

    // Without land there is nothing to ride around: the village of such a lord is his home already.
    private CalmPlan? PlanPatrol(MobileParty party, MBReadOnlyList<(AIBehaviorData, float)> list)
    {
        Hero lord = party.LeaderHero;
        if (lord.Clan.Fiefs.Count == 0) return null;
        float days = DaysFor(party, CalmStep.Patrol);
        if (Politics.VillageOf(lord) is { } village && CanPatrol(list, village) && !IsPatrolled(village, except: party)) return new CalmPlan(CalmStep.Patrol, village, days) { LooksInFirst = true };
        return OwnPlaceToPatrol(party, list, except: null) is { } place ? new CalmPlan(CalmStep.Patrol, place, days) : null;
    }

    private CalmPlan? PlanOuting(MobileParty party, MBReadOnlyList<(AIBehaviorData, float)> list)
    {
        if ((PlanHolyDay(party, list) ?? PlanPilgrimage(party, list)) is { } faithful) return faithful;
        Hero lord = party.LeaderHero;
        Settlement? arena = FindTournament(party, list, out double start);
        Settlement? here = party.CurrentSettlement; // going out leads somewhere else
        Hero? host = FindHost(party, list, except: here, out Settlement? place);
        if (arena != null && (host == null || MBRandom.RandomFloat < CalmRules.TournamentChance(lord.GetTraitLevel(DefaultTraits.Valor), lord.GetTraitLevel(DefaultTraits.Generosity))))
            return new CalmPlan(CalmStep.Tournament, arena, 0f) { TournamentHour = start };

        place ??= FindFriendlyTown(party, list, except: here, isNearest: false);
        return place == null ? null : new CalmPlan(CalmStep.Visit, place, DaysFor(party, CalmStep.Visit), host);
    }

    // One of the towns and villages of his clan where nobody else rides around, at random, unsafe ones more often. The game offers no
    // patrols around castles, but their villages count with the security of the castle.
    private Settlement? OwnPlaceToPatrol(MobileParty party, MBReadOnlyList<(AIBehaviorData, float)> list, Settlement? except)
    {
        Settlement? chosen = null;
        float sum = 0f;
        for (int i = 0; i < list.Count; i++)
        {
            LordOrder order = LordOrder.Of(list[i].Item1);
            if (list[i].Item2 <= 0f || order.Kind != GoalKind.Patrol || order.ByPort || order.Target is not { } place) continue;
            if (place.OwnerClan != party.LeaderHero.Clan || place == except || IsPatrolled(place, party)) continue;
            float weight = CalmRules.PatrolWeight(SecurityFor(party, CalmTimes.FiefOf(place)));
            sum += weight;
            if (chosen == null || MBRandom.RandomFloat * sum < weight) chosen = place;
        }

        return chosen;
    }

    // Security of the least safe town or castle of his clan. Null = no land.
    private float? LandSecurityOf(MobileParty party)
    {
        MBReadOnlyList<Town> fiefs = party.LeaderHero.Clan.Fiefs;
        float? lowest = null;
        for (int i = 0; i < fiefs.Count; i++)
        {
            float security = SecurityFor(party, fiefs[i]);
            if (lowest == null || security < lowest) lowest = security;
        }

        return lowest;
    }

    // Where another lord rides around already it does not count as unsafe: one is enough.
    private float SecurityFor(MobileParty party, Town? fief)
    {
        if (fief == null) return Balance.Calm.NormalSecurity;
        return fief.Security < Balance.Calm.NormalSecurity && IsLookedAfter(fief, except: party) ? Balance.Calm.NormalSecurity : fief.Security;
    }

    private bool IsLookedAfter(Town fief, MobileParty except)
    {
        if (IsPatrolled(fief.Settlement, except)) return true;
        foreach (Village village in fief.Villages)
        {
            if (IsPatrolled(village.Settlement, except)) return true;
        }

        return false;
    }

    // One lord is enough for a place. Calm lords count from the moment they decide, the others by their order.
    private bool IsPatrolled(Settlement place, MobileParty except)
    {
        foreach (KeyValuePair<MobileParty, LordPlan> lord in _plans)
        {
            if (lord.Key == except) continue;
            bool ridesThere = lord.Value.Calm is { } calm
                ? calm.Place == place && (calm.Step == CalmStep.Patrol || (calm.Step == CalmStep.Home && place.IsVillage))
                : lord.Value.Order.Kind == GoalKind.Patrol && lord.Value.Order.Target == place;
            if (ridesThere) return true;
        }

        return false;
    }

    // The nearest one that is about to end. The game does not offer everybody a patrol around it: those only come when it is time to go in.
    private Settlement? FindTournament(MobileParty party, MBReadOnlyList<(AIBehaviorData, float)> list, out double start)
    {
        int valor = party.LeaderHero.GetTraitLevel(DefaultTraits.Valor);
        Settlement? nearest = null;
        float shortest = float.MaxValue;
        start = 0;
        for (int i = 0; i < list.Count; i++)
        {
            if (VisitTo(list[i], party) is not { IsTown: true } town || CalmTimes.TournamentIn(town, out double hoursLeft) is not { } hour) continue;
            float way = Reliefs.MarchHoursTo(party, town);
            if (way >= shortest || !CalmRules.GoesToTournament(way, hoursLeft, CountGuests(town, null), valor) || CalmTimes.IsNearWar(party.MapFaction, town)) continue;
            if (CalmRules.WaitsOutside(way, hoursLeft) && !CanPatrol(list, town)) continue;
            nearest = town;
            shortest = way;
            start = hour;
        }

        return nearest;
    }

    // Whom he loves comes first, then his friends, then lords he gets on with. One of the best kind at random.
    private Hero? FindHost(MobileParty party, MBReadOnlyList<(AIBehaviorData, float)> list, Settlement? except, out Settlement? place, Settlement? only = null)
    {
        Hero lord = party.LeaderHero;
        Settlement? home = CalmTimes.HomeOf(lord);
        Hero? chosen = null;
        int bestLevel = 0, found = 0;
        place = null;
        MBReadOnlyList<Hero> lords = ((Kingdom)party.MapFaction).AliveLords;
        for (int i = -1; i < lords.Count; i++) // -1: you, also when you belong to nobody
        {
            Hero host = i < 0 ? Hero.MainHero : lords[i];
            if (host == lord || host.IsPrisoner || (i >= 0 && host == Hero.MainHero)) continue;
            Settlement? there = i < 0 ? CalmTimes.PlaceOfPlayer() : host.CurrentSettlement;
            if (there is not { IsFortification: true } || there == home || there == except || (only != null && there != only)) continue;
            int level = LevelOf(lord, host);
            if (level == 0 || level < bestLevel || !IsGoodForVisit(party, list, there)) continue;
            if (CountGuests(null, host) >= (i < 0 ? Balance.Calm.GuestsOfPlayer : Balance.Calm.GuestsOfLord)) continue;
            if (level > bestLevel) found = 0;
            bestLevel = level;
            if (MBRandom.RandomInt(++found) != 0) continue;
            chosen = host;
            place = there;
        }

        return chosen;
    }

    // 0 = no reason to visit him. To you only those come who have a bond with you in Dramalord or Bonds of Calradia.
    private static int LevelOf(Hero lord, Hero host)
    {
        bool isPlayer = host == Hero.MainHero;
        if (isPlayer && !Hearts.HasBond(lord, host)) return 0;
        if (Hearts.IsLoved(lord, host)) return LovedLevel;
        if (Hearts.IsFriend(lord, host)) return FriendLevel;
        return !isPlayer && !host.IsChild && host.Clan != lord.Clan && !Hearts.Resents(lord, host) && Relations.Between(lord, host) >= Balance.Calm.FriendRelation ? GoodRelationLevel : 0;
    }

    private static Settlement? FindFriendlyTown(MobileParty party, MBReadOnlyList<(AIBehaviorData, float)> list, Settlement? except, bool isNearest)
    {
        Hero lord = party.LeaderHero;
        Settlement? home = CalmTimes.HomeOf(lord), chosen = null;
        float shortest = float.MaxValue;
        int found = 0;
        for (int i = 0; i < list.Count; i++)
        {
            if (VisitTo(list[i], party) is not { IsTown: true } town || town == home || town == except || !IsGoodForVisit(party, list, town)) continue;
            if (town.OwnerClan?.Leader is { } owner && owner != lord && (Hearts.Resents(lord, owner) || Relations.Between(lord, owner) < 0)) continue;
            float way = Reliefs.MarchHoursTo(party, town);
            if (isNearest ? way >= shortest : MBRandom.RandomInt(++found) != 0) continue;
            shortest = way;
            chosen = town;
        }

        return chosen;
    }

    // Castles sell nothing, and neither does the road. So he buys food in a town first, or does it for a shorter time. False: not even that.
    private static bool HasFoodFor(MobileParty party, MBReadOnlyList<(AIBehaviorData, float)> list, in PartyShape shape, CalmPlan calm)
    {
        float days = calm.Days;
        if (calm.IsForTown && (calm.Step != CalmStep.Tournament || party.CurrentSettlement == calm.Place)) return true;
        if (calm.Step == CalmStep.Tournament) // he may ride around the town for days
        {
            CalmTimes.TournamentIn(calm.Place, out double hoursLeft);
            days = (float)hoursLeft / CampaignTime.HoursInDay;
        }

        float wayThere = Reliefs.MarchHoursTo(party, calm.Place), needed = CalmRules.FoodDaysFor(wayThere, days, CampaignTime.HoursInDay);
        if (shape.FoodDays >= needed) return true;

        Settlement? nearest = null;
        float shortest = Balance.Calm.VisitWayHours;
        for (int i = 0; i < list.Count; i++)
        {
            if (VisitTo(list[i], party) is not { IsTown: true } town || town == party.CurrentSettlement || town == calm.Place) continue;
            float way = Reliefs.MarchHoursTo(party, town);
            if (way >= shortest || town.ItemRoster.TotalFood < -party.FoodChange * (needed - shape.FoodDays)) continue;
            nearest = town;
            shortest = way;
        }

        calm.Supplies = nearest;
        if (nearest != null || calm.IsForTown) return true;
        calm.Days = CalmRules.AffordableDays(shape.FoodDays, wayThere, days, CampaignTime.HoursInDay);
        return calm.Days > 0f;
    }

    // Lords on their way to this tournament, or guests of this host. They count from the moment they decide.
    private int CountGuests(Settlement? arena, Hero? host)
    {
        int lords = 0;
        foreach (LordPlan plan in _plans.Values)
        {
            if (plan.Calm is { } calm && (host != null ? calm.Host == host : calm.Step == CalmStep.Tournament && calm.Place == arena)) lords++;
        }

        return lords;
    }

    private static bool IsGoodForVisit(MobileParty party, MBReadOnlyList<(AIBehaviorData, float)> list, Settlement place) =>
        place.MapFaction == party.MapFaction && CanVisit(list, place)
        && Reliefs.MarchHoursTo(party, place) <= Balance.Calm.VisitWayHours && !CalmTimes.IsNearWar(party.MapFaction, place);

    // The place of his own realm this option leads to, or null.
    private static Settlement? VisitTo(in (AIBehaviorData Option, float Score) entry, MobileParty party)
    {
        LordOrder order = LordOrder.Of(entry.Option);
        return entry.Score > 0f && order.Kind == GoalKind.Visit && order.Target?.MapFaction == party.MapFaction ? order.Target : null;
    }

    private static bool CanVisit(MBReadOnlyList<(AIBehaviorData, float)> list, Settlement place) => IndexOf(list, LordOrder.Visit(place)) >= 0;

    private static bool CanPatrol(MBReadOnlyList<(AIBehaviorData, float)> list, Settlement place) => IndexOf(list, LordOrder.Patrol(place)) >= 0;
}
