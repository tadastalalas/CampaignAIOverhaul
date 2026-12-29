using System;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Faith log: was Faiths of Calradia found, and where faith decided something | gate: setting:LoggingEnabled
// An event receiver like PoliticsWatcher. It changes nothing in the game.
internal sealed class FaithWatcher : CampaignEventReceiver
{
    private bool _hasStarted;
    private bool _isBroken;

    private bool IsOff => _isBroken || !ModSettings.LoggingEnabled || !FaithsApi.IsPresent;

    public override void HourlyTick()
    {
        if (_hasStarted || IsOff) return;
        _hasStarted = true;
        Try(FaithLog.AddStart);
    }

    public override void DailyTick()
    {
        if (!IsOff) Try(FaithLog.EndDay);
    }

    public override void OnSiegeEventStarted(SiegeEvent siegeEvent)
    {
        if (IsOff) return;
        try
        {
            if (siegeEvent.BesiegerCamp.LeaderParty is { } leader && LordParties.DecidesForHimself(leader)) FaithLog.NoteSiege(leader, siegeEvent.BesiegedSettlement);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    public override void OnVillageStateChanged(Village village, Village.VillageStates oldState, Village.VillageStates newState, MobileParty raiderParty)
    {
        if (IsOff || newState != Village.VillageStates.BeingRaided || raiderParty == null) return;
        try
        {
            if (LordParties.DecidesForHimself(raiderParty)) FaithLog.NoteRaid(raiderParty.LeaderHero, village.Settlement);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // Every hour for every party.
    public override void TickPartialHourlyAi(MobileParty party)
    {
        if (IsOff || party.DefaultBehavior is not (AiBehavior.GoAroundParty or AiBehavior.DefendSettlement)) return;
        try
        {
            if (!LordParties.DecidesForHimself(party)) return;
            if (party.DefaultBehavior == AiBehavior.DefendSettlement) FaithLog.NoteDefense(party.LeaderHero, party.TargetSettlement);
            else if (party.TargetParty is { } enemy) FaithLog.NoteChase(party.LeaderHero, enemy);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    private void Try(Action write)
    {
        try
        {
            write();
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    private void TurnOff(Exception ex)
    {
        _isBroken = true;
        CaiLog.Error("The log about Faiths of Calradia is turned off for this session. Everything else goes on.", ex);
    }
}
