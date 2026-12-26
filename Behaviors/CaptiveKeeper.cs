using System;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Lords free captives, Lords take revenge: who is captive, who wants revenge | gate: always (what follows from it: setting:FreeCaptives, setting:TakeRevenge)
// CAI-FEATURE: Captive log: who took whom, where he is held, how he got free, who went after him | gate: setting:LoggingEnabled
// An event receiver like GoalKeeper. It changes nothing in the game.
internal sealed class CaptiveKeeper : CampaignEventReceiver
{
    private readonly CaptiveLog _log = new();
    private bool _hasReviewed;
    private bool _isBroken;
    private bool _isLogBroken;

    public override void OnSessionStart(CampaignGameStarter campaignGameStarter)
    {
        try
        {
            Captives.Restore();
            Grudges.Restore();
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    public override void OnHeroPrisonerTaken(PartyBase capturer, Hero prisoner)
    {
        if (_isBroken || !Captives.Counts(prisoner)) return;
        try
        {
            if (Politics.CheckHostage(prisoner))
            {
                SetAside(prisoner); // both sides agreed to it: nobody to free, nothing to avenge
                return;
            }

            Captives.Add(prisoner);
            Grudges.AddCapture(prisoner, Grudges.ClanOf(capturer), CampaignTime.Now.ToHours);
            if (ModSettings.LoggingEnabled) _log.AddCapture(prisoner, capturer);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    public override void OnHeroPrisonerReleased(Hero prisoner, PartyBase party, IFaction capturerFaction, EndCaptivityDetail detail, bool showNotification = true)
    {
        if (_isBroken || !Captives.Counts(prisoner)) return;
        try
        {
            if (Politics.ForgetHostage(prisoner)) return;
            Captives.Remove(prisoner);
            Grudges.NoteRelease(prisoner, CampaignTime.Now.ToHours);
            if (ModSettings.LoggingEnabled) _log.AddRelease(prisoner, detail);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    public override void OnVillageStateChanged(Village village, Village.VillageStates oldState, Village.VillageStates newState, MobileParty raiderParty)
    {
        if (_isBroken || newState != Village.VillageStates.Looted) return;
        try
        {
            Grudges.AddRaid(village.Settlement.OwnerClan, raiderParty?.LeaderHero?.Clan, CampaignTime.Now.ToHours);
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
            // Bellum Civile must not be asked while the game is loading.
            if (!_hasReviewed) ReviewHostages();
            _hasReviewed = true;
            Captives.RemoveFreed();
        }
        catch (Exception ex)
        {
            TurnOff(ex);
            return;
        }

        if (_isLogBroken || !ModSettings.LoggingEnabled) return;
        try
        {
            _log.NotePlaces();
        }
        catch (Exception ex)
        {
            TurnOffLog(ex);
        }
    }

    public override void DailyTick()
    {
        if (_isBroken) return;
        try
        {
            Captives.Restore(); // other mods may take captives without telling
            ReviewHostages();
        }
        catch (Exception ex)
        {
            TurnOff(ex);
            return;
        }

        if (_isLogBroken || !ModSettings.LoggingEnabled) return;
        try
        {
            _log.EndDay();
        }
        catch (Exception ex)
        {
            TurnOffLog(ex);
        }
    }

    // The rest is only for the log. It counts the same way with the settings off.
    public override void TickPartialHourlyAi(MobileParty party)
    {
        if (_isBroken || _isLogBroken || !ModSettings.LoggingEnabled) return;
        try
        {
            bool isChasing = party.DefaultBehavior == AiBehavior.GoAroundParty && party.TargetParty != null && LordParties.DecidesForHimself(party);
            _log.NoteChase(party, isChasing ? party.TargetParty : null);
        }
        catch (Exception ex)
        {
            TurnOffLog(ex);
        }
    }

    public override void OnSiegeEventStarted(SiegeEvent siegeEvent)
    {
        if (_isBroken || _isLogBroken || !ModSettings.LoggingEnabled) return;
        try
        {
            if (siegeEvent.BesiegerCamp.LeaderParty is { } leader && LordParties.DecidesForHimself(leader)) _log.AddSiege(leader, siegeEvent.BesiegedSettlement);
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

    // Hostages who were taken for captives, and those who are still held when their treaty is over.
    private void ReviewHostages()
    {
        for (int i = Captives.All.Count - 1; i >= 0; i--)
        {
            Hero captive = Captives.All[i];
            if (!Politics.CheckHostage(captive)) continue;
            Grudges.ForgetCapture(captive);
            SetAside(captive);
        }

        for (int i = Politics.AllHostages.Count - 1; i >= 0; i--)
        {
            Hero hostage = Politics.AllHostages[i];
            if (Politics.CheckHostage(hostage) || hostage.PartyBelongedToAsPrisoner is not { } captor) continue;
            Captives.Add(hostage);
            Grudges.AddCapture(hostage, Grudges.ClanOf(captor), CampaignTime.Now.ToHours);
            if (ModSettings.LoggingEnabled) _log.AddKeptHostage(hostage);
        }
    }

    private void SetAside(Hero hostage)
    {
        Captives.Remove(hostage);
        if (ModSettings.LoggingEnabled) _log.AddHostage(hostage);
    }

    // Only the log. The rest goes on.
    private void TurnOffLog(Exception ex)
    {
        _isLogBroken = true;
        CaiLog.Error("The captive log is turned off for this session. Everything else goes on.", ex);
    }

    // Never take the game down: nobody is captive and nobody wants revenge.
    private void TurnOff(Exception ex)
    {
        _isBroken = true;
        Captives.Clear();
        Grudges.TurnOff();
        CaiLog.Error("Freeing captives and revenge are turned off for this session. The lords act like in the unmodded game.", ex);
    }
}
