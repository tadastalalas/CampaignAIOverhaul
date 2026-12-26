using System;
using System.Collections.Generic;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Lords secure what they capture: a solid garrison | gate: setting:SecureCastles (the castle log: setting:LoggingEnabled)
// An event receiver like GoalKeeper: it runs after the game's own listeners, so after the game has moved its share of the men.
internal sealed class CastleKeeper : CampaignEventReceiver
{
    private readonly CastleLog _log = new();
    private readonly List<(MobileParty Party, int Men)> _givers = new();
    private bool _isBroken;
    private bool _isLogBroken;

    public override void OnSessionStart(CampaignGameStarter campaignGameStarter)
    {
        try
        {
            NewCastles.Restore();
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // Comes before anybody enters the captured place.
    public override void OnSettlementOwnerChanged(Settlement settlement, bool openToClaim, Hero newOwner, Hero oldOwner, Hero capturerHero, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
    {
        if (_isBroken || !settlement.IsFortification) return;
        try
        {
            if (detail != ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege)
            {
                if (ModSettings.LoggingEnabled && NewCastles.IsNew(settlement)) CastleLog.AddOwner(settlement, newOwner);
                return;
            }

            double now = CampaignTime.Now.ToHours;
            NewCastles.Add(settlement, now);
            if (ModSettings.LoggingEnabled) _log.AddCapture(settlement, capturerHero, newOwner, oldOwner, now);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // The game gives the new garrison only a share of all men, so a battered army leaves few. Those who still can add some.
    public override void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
    {
        if (_isBroken || party == null) return;
        NoteEntering(party, settlement);
        if (!NewCastles.WasTakenWithin(settlement, Balance.Castles.EntryHours)) return;
        try
        {
            if (!LordParties.DecidesForHimself(party) || party.MapFaction != settlement.MapFaction) return;
            if (settlement.Town.GarrisonParty is not { } garrison) return;

            GarrisonLimits limits = Garrisons.LimitsOf(settlement);
            int byGame = garrison.MemberRoster.TotalRegulars;
            if (ModSettings.SecureCastles) TopUp(garrison, settlement, party, limits);
            if (ModSettings.LoggingEnabled) _log.AddGarrison(party, settlement, byGame, garrison.MemberRoster.TotalRegulars - byGame, limits);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // The rest is only for the log.
    public override void OnSiegeEventStarted(SiegeEvent siegeEvent)
    {
        if (_isBroken || _isLogBroken || !ModSettings.LoggingEnabled) return;
        try
        {
            MobileParty? leader = siegeEvent.BesiegerCamp.LeaderParty;
            Settlement place = siegeEvent.BesiegedSettlement;
            if (leader != null && !LordParties.IsOfPlayerClan(leader)) CastleLog.AddSiege(leader, place, Garrisons.OutlookFor(leader, leader.GetTotalLandStrengthWithFollowers(), place));
        }
        catch (Exception ex)
        {
            TurnOffLog(ex);
        }
    }

    public override void OnSettlementLeft(MobileParty party, Settlement settlement)
    {
        if (_isBroken || _isLogBroken || party == null || !ModSettings.LoggingEnabled) return;
        try
        {
            _log.AddLeaving(party, settlement, CampaignTime.Now.ToHours);
        }
        catch (Exception ex)
        {
            TurnOffLog(ex);
        }
    }

    public override void OnPartyRemoved(PartyBase party)
    {
        if (party.MobileParty != null) _log.Forget(party.MobileParty);
    }

    public override void DailyTick()
    {
        if (_isBroken || _isLogBroken || !ModSettings.LoggingEnabled) return;
        try
        {
            _log.EndDay(ModSettings.SecureCastles, CampaignTime.Now.ToHours);
        }
        catch (Exception ex)
        {
            TurnOffLog(ex);
        }
    }

    private void NoteEntering(MobileParty party, Settlement settlement)
    {
        if (_isLogBroken || !ModSettings.LoggingEnabled) return;
        try
        {
            _log.NoteEntering(party, settlement, CampaignTime.Now.ToHours);
        }
        catch (Exception ex)
        {
            TurnOffLog(ex);
        }
    }

    private void TopUp(MobileParty garrison, Settlement settlement, MobileParty leader, in GarrisonLimits limits)
    {
        int missing = limits.Men - garrison.MemberRoster.TotalRegulars;
        float pay = limits.Pay - garrison.TotalWage;
        if (missing <= 0 || pay <= 0f) return;

        _givers.Clear();
        int spare = AddGiver(leader);
        for (int i = 0; i < leader.AttachedParties.Count; i++) spare += AddGiver(leader.AttachedParties[i]);
        missing = Math.Min(missing, spare);

        // Everybody gives in proportion to what he can spare, and gets the same part of the pay that is left.
        for (int i = 0; i < _givers.Count && missing > 0; i++)
        {
            (MobileParty party, int men) = _givers[i];
            int wanted = (int)Math.Round((double)missing * men / spare);
            if (wanted > 0) pay -= MoveMen(party, garrison, settlement, wanted, pay * wanted / missing);
            missing -= wanted;
            spare -= men;
        }

        _givers.Clear();
    }

    // Returns how many men this party can spare. Never the player's clan or quest parties.
    private int AddGiver(MobileParty party)
    {
        if (party.LeaderHero is not { CanDonateTroopsToGarrison: true } || LordParties.IsOfPlayerClan(party) || party.IsCurrentlyUsedByAQuest) return 0;
        int healthy = party.MemberRoster.TotalRegulars - party.MemberRoster.TotalWoundedRegulars;
        int men = Math.Min(Garrisons.SpareMen(party), (int)(healthy * Balance.Castles.MaxShareOfHealthyMen));
        if (men <= 0) return 0;
        _givers.Add((party, men));
        return men;
    }

    // Healthy men, the cheapest first: lords keep their veterans, and the owner can pay for more men. Returns their wages.
    private static float MoveMen(MobileParty party, MobileParty garrison, Settlement settlement, int wanted, float pay)
    {
        TroopRoster from = party.MemberRoster;
        TroopRoster moved = TroopRoster.CreateDummyTroopRoster();
        float wages = 0f;
        float strength = 0f;
        while (wanted > 0)
        {
            int index = IndexOfCheapest(from);
            if (index < 0) break;

            CharacterObject troop = from.GetCharacterAtIndex(index);
            int wage = Math.Max(1, troop.TroopWage);
            int count = Math.Min(from.GetElementNumber(index) - from.GetElementWoundedNumber(index), wanted);
            count = Math.Min(count, (int)((pay - wages) / wage));
            if (count <= 0) break;

            from.AddToCounts(troop, -count);
            garrison.MemberRoster.AddToCounts(troop, count);
            moved.AddToCounts(troop, count);
            strength += count * Campaign.Current.Models.MilitaryPowerModel.GetTroopPower(troop, BattleSideEnum.Defender, MapEvent.PowerCalculationContext.Siege, 0f);
            wages += count * wage;
            wanted -= count;
        }

        if (moved.Count == 0) return 0f;

        // The same notice and reward the game gives for its own transfer.
        CampaignEventDispatcher.Instance.OnTroopGivenToSettlement(party.LeaderHero, settlement, moved);
        if (settlement.OwnerClan != party.LeaderHero.Clan) GainKingdomInfluenceAction.ApplyForLeavingTroopToGarrison(party.LeaderHero, strength / Balance.Castles.StrengthPerInfluence);
        return wages;
    }

    private static int IndexOfCheapest(TroopRoster roster)
    {
        int cheapest = -1;
        for (int i = 0; i < roster.Count; i++)
        {
            CharacterObject troop = roster.GetCharacterAtIndex(i);
            if (troop.IsHero || roster.GetElementNumber(i) <= roster.GetElementWoundedNumber(i)) continue;
            if (cheapest < 0 || IsBetterGuard(troop, roster.GetCharacterAtIndex(cheapest))) cheapest = i;
        }

        return cheapest;
    }

    private static bool IsBetterGuard(CharacterObject troop, CharacterObject other) =>
        troop.TroopWage < other.TroopWage || (troop.TroopWage == other.TroopWage && troop.IsRanged && !other.IsRanged);

    // Only the log. The rest goes on.
    private void TurnOffLog(Exception ex)
    {
        _isLogBroken = true;
        CaiLog.Error("The castle log is turned off for this session. Everything else goes on.", ex);
    }

    // Never take the game down: without new places there is no stay and no top-up.
    private void TurnOff(Exception ex)
    {
        _isBroken = true;
        NewCastles.Clear();
        CaiLog.Error("Securing new castles is turned off for this session. The lords act like in the unmodded game.", ex);
    }
}
