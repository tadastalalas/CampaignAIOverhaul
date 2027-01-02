using System;
using System.Collections.Generic;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Core;

// Who could save a besieged town or castle. The ways there are worked out once per hour and place, everything else is always
// looked up: several lords decide within the same hour. Never saved.
internal static class Reliefs
{
    private static readonly Dictionary<Settlement, Muster> Musters = new();

    // The same for the tooltip. Kept apart: what the lords decide must not depend on when somebody looks at them.
    private static readonly Dictionary<Settlement, Muster> Glances = new();

    // Work list: armies that still gather, and what everybody hopes to get from them.
    private static readonly List<(MobileParty Leader, float Strength)> Hopes = new();

    internal static void Clear()
    {
        Musters.Clear();
        Glances.Clear();
    }

    internal static void Forget(Settlement place)
    {
        Musters.Remove(place);
        Glances.Remove(place);
    }

    // lord = null: the place as nobody in particular sees it (for the log). Only for places under siege.
    internal static ReliefOutlook OutlookFor(Settlement place, MobileParty? lord, float ownStrength, bool isGlance = false)
    {
        float hoursLeft = HoursLeft(place.SiegeEvent, isGlance), hoursOnTheWay = hoursLeft + Balance.Relief.SlackHours;
        float inside = 0f, unseen = 0f, onTheirWay = 0f, tooLate = 0f, couldCome = 0f, playerNear = 0f;
        int lordsInside = 0, lordsOnTheirWay = 0, lordsTooLate = 0, lordsWhoCouldCome = 0;
        bool isInTime = false, comesOut = ComesOut(place);
        float garrison = place.Town?.GarrisonParty?.Party.EstimatedStrength ?? 0f;
        Hopes.Clear();
        List<(MobileParty Party, float Hours)> ways = WaysTo(place, isGlance ? Glances : Musters);
        for (int i = 0; i < ways.Count; i++)
        {
            (MobileParty party, float hours) = ways[i];
            if (party == lord)
            {
                float limit = IsHeadingTo(party, place) ? hoursOnTheWay : hoursLeft;
                isInTime = hours <= limit;
                if (LordParties.IsGathering(party)) ownStrength = StrengthOf(party, ways, limit); // the game counts everybody he has called
                continue;
            }

            if (!party.IsActive || !LordParties.IsLedByLord(party) || party.MapFaction != place.MapFaction) continue;
            if (party.CurrentSettlement == place)
            {
                // The game's score counts him only when he still has the order that brought him.
                float strength = LordParties.StrengthOf(party);
                inside += strength;
                if (!IsHeadingTo(party, place)) unseen += strength;
                lordsInside++;
            }
            else if (party.IsMainParty)
            {
                if (hours <= Balance.Relief.NearHours && IsFreeToFight(party)) playerNear = LordParties.StrengthOf(party);
            }
            else if (BreakIns.IsOnHisWay(party, place))
            {
                // He goes there to break in, because relief is not possible. Nobody can count on him outside.
            }
            else if (IsHeadingTo(party, place))
            {
                if (hours <= hoursOnTheWay)
                {
                    onTheirWay += StrengthOf(party, ways, hoursOnTheWay);
                    lordsOnTheirWay++;
                }
                else
                {
                    tooLate += LordParties.StrengthOf(party);
                    lordsTooLate++;
                }
            }
            else if (hours <= hoursLeft && CanLeaveFor(party, place))
            {
                float strength = StrengthOf(party, ways, hoursLeft);
                couldCome += strength;
                lordsWhoCouldCome++;
                if (LordParties.IsGathering(party)) Hopes.Add((party, strength));
            }
        }

        // The game's own score leaves you out: you have no order to defend the place.
        onTheirWay += playerNear;
        unseen += playerNear;

        // The leader of an army that still gathers only comes when he is called, never by the game's own choice. If he wants to see more
        // men than there are, nobody can count on him.
        float besiegers = StrengthOfBesiegers(place.SiegeEvent), expected = ReliefRules.ExpectedBesiegers(besiegers);
        for (int i = 0; i < Hopes.Count; i++)
        {
            float together = ReliefRules.WorthOf(ownStrength + onTheirWay + couldCome, comesOut ? inside + garrison : 0f, besiegers, expected);
            if (together >= expected * NeededRatio(Hopes[i].Leader, place)) continue;
            couldCome -= Hopes[i].Strength;
            lordsWhoCouldCome--;
        }

        return new ReliefOutlook
        {
            Besiegers = besiegers,
            ExpectedBesiegers = expected,
            Own = ownStrength,
            Inside = inside,
            LordsInside = lordsInside,
            Garrison = garrison,
            ComesOut = comesOut,
            UnseenByGame = unseen + couldCome,
            OnTheirWay = onTheirWay,
            LordsOnTheirWay = lordsOnTheirWay,
            PlayerNear = playerNear,
            TooLate = tooLate,
            LordsTooLate = lordsTooLate,
            CouldCome = couldCome,
            LordsWhoCouldCome = lordsWhoCouldCome,
            IsInTime = isInTime,
        };
    }

    // The game leaves the decision to the player when he leads the defense, and nobody comes out without a garrison (SallyOutsCampaignBehavior).
    private static bool ComesOut(Settlement place) =>
        place.Town?.GarrisonParty != null
        && (Hero.MainHero.CurrentSettlement != place || Campaign.Current.Models.EncounterModel.GetLeaderOfSiegeEvent(place.SiegeEvent, BattleSideEnum.Defender) != Hero.MainHero);

    // Does this lord go there, because all together can save the place? Only for places under siege. isGlance: for the tooltip.
    internal static bool CallsFor(MobileParty lord, Settlement place, float ownStrength, out ReliefOutlook outlook, bool isGlance = false)
    {
        outlook = OutlookFor(place, lord, ownStrength, isGlance);
        if (LordParties.RefusesToHelp(lord.LeaderHero, place)) return false;
        return ReliefRules.AnswersCall(outlook, NeededRatio(lord, place));
    }

    // Relief comes first: as long as it is possible, nobody breaks in. Only for places under siege.
    internal static bool CanBeSaved(MobileParty lord, Settlement place) =>
        ReliefRules.CanBeSaved(OutlookFor(place, lord, LordParties.StrengthOf(lord)), NeededRatio(lord, place));

    // Who rides to break in has the same order as one who helps outside, but must not turn back because of it.
    private static float NeededRatio(MobileParty lord, Settlement place)
    {
        bool isOnHisWay = IsHeadingTo(lord, place) && !BreakIns.IsOnHisWay(lord, place);
        Hero hero = lord.LeaderHero;
        return ReliefRules.NeededRatio(hero.GetTraitLevel(DefaultTraits.Valor), hero.GetTraitLevel(DefaultTraits.Honor), PoliticalAims.CountsAsOwn(hero, place), isOnHisWay);
    }

    // What attackers have to expect at a place that is not besieged yet: everybody who could be there before it falls.
    internal static float HelpFor(Settlement place)
    {
        float help = 0f;
        List<(MobileParty Party, float Hours)> ways = WaysTo(place, Musters);
        for (int i = 0; i < ways.Count; i++)
        {
            (MobileParty party, float hours) = ways[i];
            if (hours > Balance.Relief.SiegeHours || !party.IsActive || party.MapFaction != place.MapFaction || party.CurrentSettlement == place) continue;
            if (CanLeaveFor(party, place)) help += StrengthOf(party, ways, Balance.Relief.SiegeHours);
        }

        return help;
    }

    // With his army. An army that still gathers: those who have arrived and those who could be at the place in time, too.
    private static float StrengthOf(MobileParty leader, List<(MobileParty Party, float Hours)> ways, float hoursLeft)
    {
        float strength = LordParties.StrengthOf(leader);
        if (!LordParties.IsGathering(leader)) return strength;
        for (int i = 0; i < ways.Count; i++)
        {
            (MobileParty party, float hours) = ways[i];
            if (party != leader && party.Army == leader.Army && party.AttachedTo == null && party.IsActive && hours <= hoursLeft && !LordParties.IsOfPlayerClan(party)) strength += party.Party.EstimatedStrength;
        }

        return strength;
    }

    internal static bool IsHeadingTo(MobileParty party, Settlement place) =>
        party.DefaultBehavior == AiBehavior.DefendSettlement && party.TargetSettlement == place;

    // Hours of march for an average lord, plus the rest a leader takes after a capture (the game switches his AI off for it).
    internal static float HoursTo(MobileParty party, Settlement place) =>
        MarchHoursTo(party, place) + (party.Ai.IsDisabled ? Balance.Relief.RestHours : 0f);

    internal static float MarchHoursTo(MobileParty party, Settlement place) =>
        DistanceHelper.FindClosestDistanceFromMobilePartyToSettlement(party, place, party.NavigationCapability) / Campaign.Current.EstimatedAverageLordPartySpeed;

    // How long the place will hold at least. Late in a siege nobody knows, then only those close by count, unless the besiegers wait.
    internal static float HoursLeft(SiegeEvent siege, bool isGlance = false)
    {
        float hours = Math.Max(Balance.Relief.LateHours, Balance.Relief.SiegeHours - siege.SiegeStartTime.ElapsedHoursUntilNow);
        return hours < Balance.Relief.WaitingHours ? Math.Max(hours, HoursOfWait(siege, isGlance)) : hours;
    }

    // They do not storm for a while: its walls will still be too strong for them, or Harvest and Production makes them wait. 0 = nobody knows.
    // Not by BesiegerCamp.IsReadyToBesiege: the game rolls the dice there, every time somebody asks. Nobody knows what the player will do.
    internal static float HoursOfWait(SiegeEvent siege, bool isGlance = false)
    {
        if (siege.BesiegerCamp.LeaderParty is not { IsMainParty: false }) return 0f;
        Settlement place = siege.BesiegedSettlement;
        if (SiegeOdds.In(Balance.Relief.WaitingHours, place) >= 1f) return Balance.Relief.WaitingHours;

        // Once an hour: the other mod searches the map around the camp every time.
        Muster muster = MusterOf(place, isGlance ? Glances : Musters);
        long hour = (long)CampaignTime.Now.ToHours;
        if (muster.WaitHour == hour && muster.Siege == siege) return muster.Wait;
        muster.WaitHour = hour;
        muster.Siege = siege;
        return muster.Wait = HarvestApi.HoursOfWait(siege.BesiegerCamp, place, Balance.Relief.WaitingHours);
    }

    private static Muster MusterOf(Settlement place, Dictionary<Settlement, Muster> musters)
    {
        if (!musters.TryGetValue(place, out Muster muster)) musters[place] = muster = new Muster();
        return muster;
    }

    // Of all lords. Those who march with an army are left out, they have no way of their own.
    private static List<(MobileParty Party, float Hours)> WaysTo(Settlement place, Dictionary<Settlement, Muster> musters)
    {
        Muster muster = MusterOf(place, musters);
        long hour = (long)CampaignTime.Now.ToHours;
        if (muster.Hour == hour && muster.Side == place.MapFaction) return muster.Ways;

        muster.Hour = hour;
        muster.Side = place.MapFaction;
        muster.Ways.Clear();
        MBReadOnlyList<WarPartyComponent> parties = place.MapFaction.WarPartyComponents;
        for (int i = 0; i < parties.Count; i++)
        {
            MobileParty party = parties[i].MobileParty;
            if (LordParties.IsOfLord(party) && party.AttachedTo == null) muster.Ways.Add((party, HoursTo(party, place)));
        }

        return muster.Ways;
    }

    private static float StrengthOfBesiegers(SiegeEvent siege)
    {
        float strength = 0f;
        int index = -1;
        while (siege.BesiegerCamp.GetNextInvolvedPartyForEventType(ref index) is { } party) strength += party.EstimatedStrength;
        return strength;
    }

    // Not behind the walls of another siege, not at his own, not in a battle.
    internal static bool IsFreeToFight(MobileParty party) =>
        party.MapEvent == null && party.BesiegedSettlement == null && party.CurrentSettlement is not { IsUnderSiege: true } && !party.ShouldBeIgnored;

    // Free to go there now, and willing to.
    internal static bool CanLeaveFor(MobileParty party, Settlement place) =>
        LordParties.DecidesForHimself(party)
        && party.MapEvent == null
        && party.BesiegedSettlement == null
        && !party.Ai.DoNotMakeNewDecisions
        && party.CurrentSettlement is not { IsUnderSiege: true }
        && !(party.DefaultBehavior == AiBehavior.DefendSettlement && party.TargetSettlement is { IsFortification: true, IsUnderSiege: true })
        && !LordParties.RefusesToHelp(party.LeaderHero, place)
        && !LordParties.IsShortOfFood(party)
        && !Politics.HasRoyalOrder(party);

    private sealed class Muster
    {
        internal readonly List<(MobileParty Party, float Hours)> Ways = new();
        internal long Hour = -1;
        internal IFaction? Side;

        // How long the besiegers wait, asked in this hour of this siege.
        internal float Wait;
        internal long WaitHour = -1;
        internal SiegeEvent? Siege;
    }
}
