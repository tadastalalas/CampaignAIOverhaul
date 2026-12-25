using System;
using CampaignAIImprovements.Core;
using CampaignAIImprovements.Diagnostics;
using TaleWorlds.CampaignSystem;

namespace CampaignAIImprovements.Behaviors;

// CAI-FEATURE: Bellum Civile log: was it found, and once a day what it says about every war | gate: setting:LoggingEnabled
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
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    public override void DailyTick()
    {
        if (_isBroken || !ModSettings.LoggingEnabled || !BellumApi.IsPresent) return;
        try
        {
            BellumLog.EndDay();
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    private void TurnOff(Exception ex)
    {
        _isBroken = true;
        CaiLog.Error("The log about Bellum Civile is turned off for this session. Everything else goes on.", ex);
    }
}