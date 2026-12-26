using System;
using System.Collections.Generic;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Core;

// Who breaks into which besieged town or castle. Never saved: after loading, the lords roll the same dice again.
internal static class BreakIns
{
    // Lords of the besieged realm who came in after the start of the siege.
    private static readonly Dictionary<Settlement, List<MobileParty>> Inside = new();
    private static readonly Dictionary<MobileParty, (Settlement Place, BreakInTie Tie)> OnTheirWay = new();

    internal static void Clear()
    {
        Inside.Clear();
        OnTheirWay.Clear();
    }

    // A siege begins: those who are inside already do not count.
    internal static void Begin(Settlement place) => Inside[place] = new List<MobileParty>();

    // The siege is over. Whoever is still on his way gives up at his next hour.
    internal static void Forget(Settlement place) => Inside.Remove(place);

    internal static void GiveUp(MobileParty lord) => OnTheirWay.Remove(lord);

    internal static void SetOut(MobileParty lord, Settlement place, BreakInTie tie) => OnTheirWay[lord] = (place, tie);

    internal static Settlement? TargetOf(MobileParty lord) => OnTheirWay.TryGetValue(lord, out (Settlement Place, BreakInTie Tie) way) ? way.Place : null;

    internal static bool IsOnHisWay(MobileParty lord, Settlement place) => OnTheirWay.Count > 0 && TargetOf(lord) == place;

    // Also for one who sails in through an open port. True when he counts from now on.
    internal static bool NoteEntry(MobileParty lord, Settlement place)
    {
        OnTheirWay.Remove(lord);
        if (LordParties.IsOfPlayerClan(lord) || TieOf(lord.LeaderHero, place) == BreakInTie.None) return false;
        List<MobileParty> inside = InsideOf(place);
        if (inside.Contains(lord)) return false;
        inside.Add(lord);
        return true;
    }

    internal static BreakInTie TieOf(Hero lord, Settlement place)
    {
        Clan? owner = place.OwnerClan;
        BreakInTie best = (lord.Clan != null && lord.Clan == owner) || (place.MapFaction?.Leader == lord && IsLastStand(place)) ? BreakInTie.Owner : BreakInTie.None;
        for (int i = 0; i < place.Parties.Count && best != BreakInTie.CloseKinInside; i++) CompareInside(lord, place.Parties[i].LeaderHero, ref best);
        for (int i = 0; i < place.HeroesWithoutParty.Count && best != BreakInTie.CloseKinInside; i++) CompareInside(lord, place.HeroesWithoutParty[i], ref best);
        if (best > BreakInTie.Friend || owner == null) return best;
        if (owner.Leader is { } hated && Hearts.Resents(lord, hated)) return best; // then only those inside count

        Hero? spouse = lord.Spouse != null && Hearts.IsLoved(lord, lord.Spouse) ? lord.Spouse : null;
        MBReadOnlyList<Hero> members = owner.AliveLords;
        for (int i = 0; i < members.Count; i++)
        {
            Hero member = members[i];
            if (Kin.AreFamily(lord, member) || Hearts.IsLoved(lord, member) || (spouse != null && Kin.AreFamily(spouse, member))) return BreakInTie.Family;
        }

        return best == BreakInTie.Friend || IsFriendOf(lord, owner.Leader) ? BreakInTie.Friend : BreakInTie.None;
    }

    // Of the leader of the owner clan.
    internal static bool IsFriendOf(Hero lord, Hero? leader) =>
        leader != null && !Hearts.Resents(lord, leader) && (Relations.Between(lord, leader) >= Balance.BreakIn.FriendRelation || Hearts.IsFriend(lord, leader));

    internal static BreakInCase CaseOf(MobileParty lord, Settlement place, BreakInTie tie)
    {
        SiegeEvent siege = place.SiegeEvent;
        Hero hero = lord.LeaderHero;
        int losses = LossesOf(lord, siege);
        float factor = SiegeOdds.InsideFactor(place), besiegers = SiegeOdds.StrengthOfBesiegers(siege);
        float without = SiegeOdds.StrengthInside(place) + factor * StrengthAhead(lord, place, tie, out int ahead);
        float with = without + factor * StrengthInside(lord, losses);
        float age = siege.SiegeStartTime.ElapsedHoursUntilNow, ride = Reliefs.HoursTo(lord, place), arrival = age + ride;
        return new BreakInCase
        {
            Tie = tie,
            Relation = RelationFor(hero, place, tie),
            Valor = hero.GetTraitLevel(DefaultTraits.Valor),
            Men = lord.MemberRoster.TotalManCount,
            MaxMen = IsRulerOrOwner(hero, place) ? int.MaxValue : ModSettings.BreakInMaxMen,
            IsLastStand = IsLastStand(place),
            Losses = losses,
            HealthyMen = lord.MemberRoster.TotalRegulars - lord.MemberRoster.TotalWoundedRegulars,
            RideHours = ride,
            ArrivalHour = arrival,
            HoldsUntilHour = arrival > Balance.BreakIn.MaxHours ? age + Reliefs.HoursOfWait(siege) : 0f,
            IsReliefPossible = Reliefs.CanBeSaved(lord, place),
            OddsWith = SiegeOdds.For(place, with, besiegers),
            OddsWithout = SiegeOdds.For(place, without, besiegers),
            LordsAhead = ahead,
            FoodDays = FoodDaysOf(place, lord),
            FoodDaysWithout = FoodDaysOf(place, null),
            Dice = BreakInRules.Dice(hero.StringId, place.StringId, (long)siege.SiegeStartTime.ToHours),
            IsOnHisWay = IsOnHisWay(lord, place),
        };
    }

    private static bool IsRulerOrOwner(Hero lord, Settlement place) =>
        place.MapFaction?.Leader == lord || (lord.Clan != null && lord.Clan == place.OwnerClan);

    // Without any place the game destroys a realm. Rebels hold their town as a clan of their own, without a kingdom.
    private static bool IsLastStand(Settlement place) => place.MapFaction is { } realm && realm.Fiefs.Count <= Balance.BreakIn.LastPlaces;

    // To the leader of the owner clan. A friend of Dramalord, he or somebody inside, counts like a good relation at least.
    private static int RelationFor(Hero lord, Settlement place, BreakInTie tie)
    {
        Hero? leader = place.OwnerClan?.Leader;
        int relation = leader == null ? 0 : Relations.Between(lord, leader);
        bool isForFriend = tie == BreakInTie.Friend && ((leader != null && Hearts.IsFriend(lord, leader)) || Hearts.HasSomeoneDearIn(lord, place));
        return isForFriend ? Math.Max(relation, Balance.Hearts.FriendRelation) : relation;
    }

    // The player and everybody who marches with him. The exceptions are those of the lords, but only in his own realm. Through an open port
    // he sails in without a fight, then nothing limits him.
    internal static bool IsPlayerTooBig(SiegeEvent? siege)
    {
        MobileParty player = MobileParty.MainParty;
        if (siege == null || (player.IsCurrentlyAtSea && !siege.IsBlockadeActive)) return false;
        Settlement place = siege.BesiegedSettlement;
        if (place.MapFaction == Hero.MainHero.MapFaction && (IsRulerOrOwner(Hero.MainHero, place) || IsLastStand(place))) return false;
        int men = player.Army != null && player.Army.LeaderParty == player ? player.Army.TotalManCount : player.MemberRoster.TotalManCount;
        return men > ModSettings.BreakInMaxMen;
    }

    // Besieging or defending there, or it is his clan's place.
    internal static bool ConcernsPlayer(Settlement place) =>
        place.OwnerClan == Clan.PlayerClan || (MobileParty.MainParty is { } player && (player.CurrentSettlement == place || player.BesiegedSettlement == place));

    // The game's rule for the player's break-in (DefaultTroopSacrificeModel), with the lord's own skill and perks. The game always takes
    // those of the player.
    private static int LossesOf(MobileParty lord, SiegeEvent siege)
    {
        ExplainedNumber losses = new(LossShareOf(lord, siege) * lord.MemberRoster.TotalRegulars);
        SkillHelper.AddSkillBonusForCharacter(DefaultSkillEffects.TacticsTroopSacrificeReduction, lord.LeaderHero.CharacterObject, ref losses);
        losses = new ExplainedNumber(Balance.BreakIn.BaseLosses + (int)losses.ResultNumber);
        PerkHelper.AddPerkBonusForParty(DefaultPerks.Tactics.Improviser, lord, false, ref losses, lord.CurrentBattleEnvironment);
        return (int)losses.ResultNumber;
    }

    // The share of its men the way in costs a party, before skills and perks. At sea it goes through the blockade.
    internal static float LossShareOf(MobileParty party, SiegeEvent siege)
    {
        MapEvent.PowerCalculationContext way = party.IsCurrentlyAtSea ? MapEvent.PowerCalculationContext.SeaBattle : MapEvent.PowerCalculationContext.PlainBattle;
        float besiegers = 0f;
        int index = -1;
        while (siege.BesiegerCamp.GetNextInvolvedPartyForEventType(ref index) is { } besieger) besiegers += besieger.GetCustomStrength(BattleSideEnum.Attacker, way);
        return BreakInRules.LossShare(besiegers, party.Party.GetCustomStrength(BattleSideEnum.Defender, way));
    }

    // What arrives inside.
    private static float StrengthInside(MobileParty lord, int losses)
    {
        int healthy = lord.Party.NumberOfHealthyMembers;
        return healthy > losses ? lord.Party.CalculateCurrentStrength() * (healthy - losses) / healthy : 0f;
    }

    // Those who are on their way and go before him. Those inside count for the number only: the place's own strength has them already.
    private static float StrengthAhead(MobileParty lord, Settlement place, BreakInTie tie, out int count)
    {
        count = 0;
        List<MobileParty> inside = InsideOf(place);
        for (int i = 0; i < inside.Count; i++)
        {
            if (inside[i].IsActive && inside[i].CurrentSettlement == place) count++;
        }

        float strength = 0f;
        foreach (KeyValuePair<MobileParty, (Settlement Place, BreakInTie Tie)> other in OnTheirWay)
        {
            if (other.Value.Place != place || other.Key == lord || !other.Key.IsActive || !LordParties.IsLedByLord(other.Key) || !BreakInRules.GoesFirst(other.Value.Tie, tie)) continue;
            strength += StrengthInside(other.Key, LossesOf(other.Key, place.SiegeEvent));
            count++;
        }

        return strength;
    }

    // A siege of a loaded save: nobody knows who was inside before. Rather one too few comes later.
    private static List<MobileParty> InsideOf(Settlement place)
    {
        if (Inside.TryGetValue(place, out List<MobileParty> inside)) return inside;
        Inside[place] = inside = new List<MobileParty>();
        for (int i = 0; i < place.Parties.Count; i++)
        {
            MobileParty party = place.Parties[i];
            if (LordParties.IsOfLord(party) && !LordParties.IsOfPlayerClan(party) && TieOf(party.LeaderHero, place) != BreakInTie.None) inside.Add(party);
        }

        return inside;
    }

    // The stock of the place, what is on the market of a town, and what all lords inside have brought. With one more who comes, or without.
    private static float FoodDaysOf(Settlement place, MobileParty? coming)
    {
        if (place.Town == null) return 0f;
        float market = HarvestApi.MarketFood(place), food = place.Town.FoodStocks + market + (coming?.Food ?? 0f);
        // The normal number has what the market gives every day in it. Then the market would count twice.
        float change = market > 0f ? place.Town.FoodChangeWithoutMarketStocks : place.Town.FoodChange;
        float daily = Math.Max(0f, -change) - (coming?.FoodChange ?? 0f);
        for (int i = 0; i < place.Parties.Count; i++)
        {
            MobileParty party = place.Parties[i];
            if (party == coming || !LordParties.IsOfLord(party)) continue;
            food += party.Food;
            daily -= party.FoodChange;
        }

        return BreakInRules.FoodDays(food, daily);
    }

    private static void CompareInside(Hero lord, Hero? other, ref BreakInTie best)
    {
        if (other == null || other == lord || other.IsPrisoner) return;
        if (Kin.AreParentAndChild(lord, other) || Hearts.IsLoved(lord, other)) best = BreakInTie.CloseKinInside;
        else if (Kin.AreSiblings(lord, other)) best = BreakInTie.Owner;
        else if (best == BreakInTie.None && Hearts.IsFriend(lord, other)) best = BreakInTie.Friend;
    }
}
