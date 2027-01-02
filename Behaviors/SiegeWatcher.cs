using System;
using System.Reflection;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Siege log: who could come to help, who came, how the siege ended | gate: setting:LoggingEnabled
// CAI-FEATURE: War log: the main enemy of every realm and whom its sieges hit | gate: setting:LoggingEnabled
// An event receiver like GoalKeeper. It changes nothing in the game.
internal sealed class SiegeWatcher : CampaignEventReceiver
{
    // Only for the log. Harvest and Production lets places surrender. Without the field the line says "fell".
    private static readonly FieldInfo? SurrenderField = typeof(MapEventSide).GetField("IsSurrendered", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private readonly SiegeLog _log;
    private readonly WarLog _wars = new();
    private bool _isBroken;

    internal SiegeWatcher(SiegeLog log) => _log = log;

    public override void OnSiegeEventStarted(SiegeEvent siegeEvent)
    {
        if (_isBroken || !ModSettings.LoggingEnabled) return;
        try
        {
            Settlement place = siegeEvent.BesiegedSettlement;
            _log.Start(siegeEvent, Reliefs.OutlookFor(place, null, 0f), CampaignTime.Now.ToHours);
            _wars.AddSiege(siegeEvent.BesiegerCamp.MapFaction, place);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // Every hour for every party, so it also sees lords who had no order before.
    public override void TickPartialHourlyAi(MobileParty party)
    {
        if (_isBroken || !ModSettings.LoggingEnabled) return;
        try
        {
            if (party.Army is { } army) _wars.NoteMarch(army, CampaignTime.Now.ToHours);
            if (party.DefaultBehavior != AiBehavior.DefendSettlement) return;
            if (MobileParty.IsFleeBehavior(party.ShortTermBehavior) && party.TargetSettlement?.LastAttackerParty is { } attacker && party.ShortTermTargetParty == attacker)
                CaiLog.Debug($"[siege] {party.LeaderHero?.Name} waited at {party.TargetSettlement.Name} and runs from {attacker.LeaderHero?.Name}");
            if (party.TargetSettlement is not { IsFortification: true, IsUnderSiege: true } place || !LordParties.IsLedByLord(party) || !_log.IsNewHelper(party, place)) return;
            _log.AddHelper(party, place, Reliefs.OutlookFor(place, party, LordParties.StrengthOf(party)), Reliefs.HoursTo(party, place), CampaignTime.Now.ToHours);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    public override void OnArmyCreated(Army army)
    {
        if (_isBroken || !ModSettings.LoggingEnabled) return;
        try
        {
            _wars.AddArmy(army, CampaignTime.Now.ToHours);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    public override void OnArmyDispersed(Army army, Army.ArmyDispersionReason reason, bool isPlayersArmy) => _wars.Forget(army);

    // GoalKeeper comes first, so this sees the attacker it has put back.
    public override void OnMapEventStarted(MapEvent mapEvent, PartyBase attackerParty, PartyBase defenderParty)
    {
        if (_isBroken || !ModSettings.LoggingEnabled || mapEvent.MapEventSettlement is not { } place) return;
        try
        {
            _log.AddBattle(mapEvent, place, attackerParty.MobileParty, CampaignTime.Now.ToHours);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // The battle knows its place before the first party is added (MapEvent.Initialize).
    public override void OnPartyAddedToMapEvent(PartyBase party)
    {
        if (_isBroken || !ModSettings.LoggingEnabled || party.MobileParty is not { } lord || party.MapEvent is not { MapEventSettlement: { } place } battle) return;
        try
        {
            _log.AddFighter(lord, battle, place, CampaignTime.Now.ToHours);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // Comes before the place changes hands. For the player's battles the game itself lets the beaten side "surrender".
    public override void OnMapEventEnded(MapEvent mapEvent)
    {
        if (_isBroken || !ModSettings.LoggingEnabled || !mapEvent.IsSiegeAssault || mapEvent.IsPlayerMapEvent || mapEvent.MapEventSettlement is not { } place) return;
        try
        {
            if (SurrenderField?.GetValue(mapEvent.DefenderSide) is true) _log.NoteSurrender(place);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    public override void OnSiegeEventEnded(SiegeEvent siegeEvent)
    {
        Reliefs.Forget(siegeEvent.BesiegedSettlement);
        if (_isBroken) return;
        try
        {
            _log.End(siegeEvent.BesiegedSettlement, CampaignTime.Now.ToHours);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    public override void OnSettlementOwnerChanged(Settlement settlement, bool openToClaim, Hero newOwner, Hero oldOwner, Hero capturerHero, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
    {
        if (_isBroken || detail != ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege) return;
        try
        {
            _log.Fall(settlement, CampaignTime.Now.ToHours);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    public override void HourlyTick()
    {
        if (_isBroken) return;
        try
        {
            _log.CloseHeld();
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    public override void DailyTick()
    {
        if (_isBroken || !ModSettings.LoggingEnabled) return;
        try
        {
            _log.EndDay(ModSettings.HelpBesieged);
            _wars.EndDay(ModSettings.OneWarAtATime);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // Never take the game down: only the log is lost.
    private void TurnOff(Exception ex)
    {
        _isBroken = true;
        CaiLog.Error("The siege log is turned off for this session.", ex);
    }
}
