using System;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Raid log: who raids, how it ends, which armies pass by | gate: setting:LoggingEnabled
// An event receiver like SiegeWatcher. It changes nothing in the game.
internal sealed class RaidWatcher : CampaignEventReceiver
{
    private readonly RaidLog _log = new();
    private bool _isBroken;

    // Raids that were already going on when the game was saved.
    public override void OnSessionStart(CampaignGameStarter campaignGameStarter)
    {
        if (_isBroken || !ModSettings.LoggingEnabled) return;
        try
        {
            MBReadOnlyList<Village> villages = Village.All;
            for (int i = 0; i < villages.Count; i++)
            {
                if (villages[i].VillageState != Village.VillageStates.BeingRaided) continue;
                Settlement place = villages[i].Settlement;
                if (place.Party.MapEvent?.AttackerSide.LeaderParty?.MobileParty is { } raider) _log.Start(place, raider, CampaignTime.Now.ToHours, isStartKnown: false);
            }
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // Ends count with the log off, too: otherwise a raid would stay open forever.
    public override void OnVillageStateChanged(Village village, Village.VillageStates oldState, Village.VillageStates newState, MobileParty raiderParty)
    {
        if (_isBroken) return;
        try
        {
            double hour = CampaignTime.Now.ToHours;
            if (newState != Village.VillageStates.BeingRaided) _log.Stop(village.Settlement, newState == Village.VillageStates.Looted, hour);
            else if (ModSettings.LoggingEnabled && raiderParty != null) _log.Start(village.Settlement, raiderParty, hour);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // Comes before the village changes its state. A raider who just leaves has no winner here.
    public override void OnMapEventEnded(MapEvent mapEvent)
    {
        if (_isBroken || !mapEvent.IsRaid || mapEvent.WinningSide != BattleSideEnum.Defender) return;
        try
        {
            _log.Beat(mapEvent.MapEventSettlement, CampaignTime.Now.ToHours);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // Every hour for every party.
    public override void TickPartialHourlyAi(MobileParty party)
    {
        if (_isBroken || !ModSettings.LoggingEnabled) return;
        try
        {
            if (LordParties.DecidesForHimself(party)) _log.NoteOrder(party);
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
            _log.CloseLeft();
            if (ModSettings.LoggingEnabled) _log.NoteArmies();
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
            BanditLog.EndDay();
            _log.EndDay();
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    public override void OnPartyRemoved(PartyBase party)
    {
        if (party.MobileParty is { } mobileParty) _log.Forget(mobileParty);
    }

    // Never take the game down: only the log is lost.
    private void TurnOff(Exception ex)
    {
        _isBroken = true;
        CaiLog.Error("The raid log is turned off for this session.", ex);
    }
}
