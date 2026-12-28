using System;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Bellum Civile log: was it found, and once a day what it says about every war | gate: setting:LoggingEnabled
// CAI-FEATURE: Dramalord and Bonds of Calradia log: were they found, and once a day how often love and hatred decided | gate: setting:LoggingEnabled
// An event receiver like GoalKeeper. It changes nothing in the game.
internal sealed class PoliticsWatcher : CampaignEventReceiver
{
    private bool _hasStarted;
    private bool _isBroken;

    public override void HourlyTick()
    {
        if (_isBroken || _hasStarted || !ModSettings.LoggingEnabled) return;
        _hasStarted = true;
        try
        {
            BellumLog.AddStart();
            HeartsLog.AddStart();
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
            if (BellumApi.IsPresent) BellumLog.EndDay();
            if (Hearts.IsPresent) HeartsLog.EndDay();
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    private void TurnOff(Exception ex)
    {
        _isBroken = true;
        CaiLog.Error("The log about Bellum Civile, Dramalord and Bonds of Calradia is turned off for this session. Everything else goes on.", ex);
    }
}