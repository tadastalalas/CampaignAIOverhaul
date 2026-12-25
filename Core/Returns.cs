using System;
using System.Collections.Generic;
using CampaignAIImprovements.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace CampaignAIImprovements.Core;

// New lord parties: few men who come from somewhere, in a place of their own.
internal static class Returns
{
    // The heir of a clan could come twice, from the game's daily round and as the new head.
    private static MobileParty? _latest;

    private static bool _isBroken;

    internal static void Clear()
    {
        _latest = null;
        _isBroken = false;
        ReturnLog.Clear();
    }

    // Beaten lords, new adults, heirs.
    internal static void Start(MobileParty? party) => Change(party, true);

    // Parties that another mod has just put where they belong.
    internal static void OnlyLowerMen(MobileParty? party) => Change(party, false);

    private static void Change(MobileParty? party, bool needsPlace)
    {
        if (_isBroken || !ModSettings.ReturnWithFewMen || party == null || party == _latest) return;
        try
        {
            if (!IsAffected(party)) return;
            _latest = party;
            Hero lord = party.LeaderHero;
            Settlement? place = needsPlace ? StartPlaceFor(party) : null;
            float distance = place == null ? 0f : party.Position.Distance(place.GatePosition);
            int gold = lord.Gold, wanted = ReturnRules.MenFor(party.ActualClan.Tier, MBRandom.RandomFloat);

            // The old men go last: if something fails before that, he keeps them.
            TroopRoster men = TroopRoster.CreateDummyTroopRoster();
            List<(Settlement Source, Hero Notable, CharacterObject Troop)> hires = new();
            bool hasOwnTroops = party.ActualClan.IsMinorFaction;
            int garrison = hasOwnTroops ? 0 : TakeFromGarrison(party.ActualClan, place, men, wanted);
            int volunteers = hasOwnTroops ? 0 : HireVolunteers(party, place, men, wanted - garrison, hires);
            int household = AddHousehold(party.ActualClan, men, hasOwnTroops ? wanted : ReturnRules.FromHousehold(garrison + volunteers));
            if (men.TotalManCount == 0) return;
            ReplaceMen(party.MemberRoster, men);
            // Only now: the experience for new recruits goes to men who are in the party.
            foreach (var (source, notable, troop) in hires) CampaignEventDispatcher.Instance.OnTroopRecruited(lord, source, notable, troop, 1);
            LimitGrain(party);
            int paid = gold - lord.Gold; // before he enters: there the game buys and sells for him
            if (place != null) PutInside(party, place);
            if (ModSettings.LoggingEnabled) ReturnLog.AddReturn(party, place, distance, garrison, volunteers, household, paid);
        }
        catch (Exception ex)
        {
            _isBroken = true;
            CaiLog.Error("New lord parties start as in the game for the rest of this session.", ex);
        }
    }

    private static bool IsAffected(MobileParty party) =>
        LordParties.IsOfLord(party) && !LordParties.IsOfPlayerClan(party) && !party.IsCurrentlyUsedByAQuest
        && party.ActualClan is { IsRebelClan: false } && party.CurrentSettlement == null && party.MapEvent == null && party.Army == null;

    // The closest town or castle of his clan, else the closest town or village of his realm. A clan without a realm goes anywhere it is
    // not at war with. Closest to where the game has put him.
    private static Settlement? StartPlaceFor(MobileParty party)
    {
        if (party.IsCurrentlyAtSea) return null;
        Settlement? best = null;
        float bestDistance = float.MaxValue;
        MBReadOnlyList<Town> own = party.ActualClan.Fiefs;
        for (int i = 0; i < own.Count; i++) Compare(party, own[i].Settlement, ref best, ref bestDistance);
        if (best != null) return best;

        MBReadOnlyList<Settlement> places = party.ActualClan.Kingdom?.Settlements ?? Settlement.All;
        for (int i = 0; i < places.Count; i++)
        {
            if (places[i].IsTown || places[i].IsVillage) Compare(party, places[i], ref best, ref bestDistance);
        }

        return best;
    }

    private static void Compare(MobileParty party, Settlement place, ref Settlement? best, ref float bestDistance)
    {
        float distance = party.Position.Distance(place.GatePosition);
        if (distance >= bestDistance || !IsOpenFor(party, place)) return;
        best = place;
        bestDistance = distance;
    }

    private static bool IsOpenFor(MobileParty party, Settlement place) =>
        place.MapFaction is { } owner && !owner.IsAtWarWith(party.MapFaction)
        && !place.IsUnderSiege && !place.IsUnderRaid && !place.IsRaided && place.Party.MapEvent == null;

    // Healthy men only, each with the same chance: a mix, not the best ones.
    private static int TakeFromGarrison(Clan clan, Settlement? place, TroopRoster men, int wanted)
    {
        if (place == null || place.OwnerClan != clan || place.Town?.GarrisonParty is not { } garrison) return 0;
        TroopRoster from = garrison.MemberRoster;
        int healthy = from.TotalRegulars - from.TotalWoundedRegulars;
        int taken = ReturnRules.FromGarrison(healthy, wanted);
        for (int i = 0; i < taken; i++)
        {
            CharacterObject troop = HealthyMan(from, MBRandom.RandomInt(healthy - i));
            from.AddToCounts(troop, -1);
            men.AddToCounts(troop, 1);
        }

        return taken;
    }

    private static CharacterObject HealthyMan(TroopRoster roster, int number)
    {
        for (int i = 0; i < roster.Count; i++)
        {
            CharacterObject troop = roster.GetCharacterAtIndex(i);
            if (troop.IsHero) continue;
            number -= roster.GetElementNumber(i) - roster.GetElementWoundedNumber(i);
            if (number < 0) return troop;
        }

        throw new InvalidOperationException("The garrison has fewer healthy men than it says.");
    }

    // From the start place and the villages that belong to it. One man of everybody first, so that no notable is left with nobody.
    private static int HireVolunteers(MobileParty party, Settlement? place, TroopRoster men, int wanted,
        List<(Settlement Source, Hero Notable, CharacterObject Troop)> hires)
    {
        if (place == null) return 0;
        int hired = 0, villages = place.Town?.Villages.Count ?? 0;
        for (int slot = 0; slot < Balance.Returns.VolunteerSlots; slot++)
        {
            for (int i = -1; i < villages; i++)
            {
                Settlement source = i < 0 ? place : place.Town!.Villages[i].Settlement;
                if (!IsOpenFor(party, source)) continue;
                for (int n = 0; n < source.Notables.Count; n++)
                {
                    if (hired >= wanted) return hired;
                    if (HireVolunteer(party.LeaderHero, source, source.Notables[n], slot, men, hires)) hired++;
                }
            }
        }

        return hired;
    }

    // The rules and the price of the game (RecruitmentCampaignBehavior). The full price first: GiveGoldAction only takes what he has.
    private static bool HireVolunteer(Hero lord, Settlement source, Hero notable, int slot, TroopRoster men,
        List<(Settlement Source, Hero Notable, CharacterObject Troop)> hires)
    {
        if (!notable.IsAlive || slot >= notable.VolunteerTypes.Length || notable.VolunteerTypes[slot] is not { } troop) return false;
        if (slot >= Campaign.Current.Models.VolunteerModel.MaximumIndexHeroCanRecruitFromHero(lord, notable)) return false;
        int price = Campaign.Current.Models.PartyWageModel.GetTroopRecruitmentCost(troop, lord).RoundedResultNumber;
        if (lord.Gold <= price) return false;
        GiveGoldAction.ApplyBetweenCharacters(lord, null, price, true);
        notable.VolunteerTypes[slot] = null;
        men.AddToCounts(troop, 1);
        hires.Add((source, notable, troop));
        return true;
    }

    // Free men: the lowest troops of the clan, a few one step better, never the best ones.
    private static int AddHousehold(Clan clan, TroopRoster men, int count)
    {
        PartyTemplateObject? template = clan.DefaultPartyTemplate;
        int lowest = LowestTier(template), better = ReturnRules.BetterMen(count);
        for (int i = 0; i < count; i++)
        {
            CharacterObject? troop = (i < better ? TroopOfTier(template, lowest + 1) : null) ?? TroopOfTier(template, lowest) ?? clan.BasicTroop;
            if (troop == null) return i;
            men.AddToCounts(troop, 1);
        }

        return count;
    }

    private static int LowestTier(PartyTemplateObject? template)
    {
        int lowest = Balance.Returns.EliteTier;
        for (int i = 0; i < (template?.Stacks.Count ?? 0); i++)
        {
            if (template!.Stacks[i].Character is { IsHero: false } troop) lowest = Math.Min(lowest, troop.Tier);
        }

        return lowest;
    }

    private static CharacterObject? TroopOfTier(PartyTemplateObject? template, int tier)
    {
        if (template == null || tier >= Balance.Returns.EliteTier) return null;
        CharacterObject? picked = null;
        int seen = 0;
        for (int i = 0; i < template.Stacks.Count; i++)
        {
            if (template.Stacks[i].Character is not { IsHero: false } troop || troop.Tier != tier) continue;
            if (MBRandom.RandomInt(++seen) == 0) picked = troop; // each with the same chance
        }

        return picked;
    }

    private static void ReplaceMen(TroopRoster roster, TroopRoster men)
    {
        for (int i = roster.Count - 1; i >= 0; i--)
        {
            CharacterObject troop = roster.GetCharacterAtIndex(i);
            if (!troop.IsHero) roster.AddToCounts(troop, -roster.GetElementNumber(i), false, -roster.GetElementWoundedNumber(i));
        }

        for (int i = 0; i < men.Count; i++) roster.AddToCounts(men.GetCharacterAtIndex(i), men.GetElementNumber(i));
    }

    // The game and Harvest and Production give grain for a full party. A few men could not carry it.
    private static void LimitGrain(MobileParty party)
    {
        int tooMuch = party.ItemRoster.GetItemNumber(DefaultItems.Grain) - ReturnRules.GrainFor(party.InventoryCapacity, DefaultItems.Grain.Weight);
        if (tooMuch > 0) party.ItemRoster.AddToCounts(DefaultItems.Grain, -tooMuch);
    }

    // With a pay limit of 0 the game gives him no men of the garrison and recruits nobody while he enters.
    private static void PutInside(MobileParty party, Settlement place)
    {
        int payLimit = party.PaymentLimit;
        party.SetWagePaymentLimit(0);
        try
        {
            EnterSettlementAction.ApplyForParty(party, place);
            if (place.IsVillage) LeaveSettlementAction.ApplyForParty(party); // as in EncounterManager: lords do not stay inside villages
        }
        finally
        {
            party.SetWagePaymentLimit(payLimit);
        }

        party.SetMoveModeHold();
        party.RecalculateShortTermBehavior(); // else an old order takes him out again on the next frame
        party.Ai.RethinkAtNextHourlyTick = true;
    }
}
