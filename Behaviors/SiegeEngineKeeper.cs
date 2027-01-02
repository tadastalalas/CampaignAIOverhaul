using System;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Lords break into besieged places: who takes over the defense from you builds siege engines | gate: always
// While you lead the defense, the game builds nothing by itself and waits for your orders. When a lord above you comes in, you may not give
// any more, but the game goes on waiting. For besiegers it has a cure (BesiegerCamp.ChangeSiegeStrategyIfNeeded), for defenders only when
// you leave the place. Lead it again, and your first order makes it yours again. An event receiver like GoalKeeper.
internal sealed class SiegeEngineKeeper : CampaignEventReceiver
{
    private bool _isBroken;

    public override void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero) => TakeOver(settlement);

    // For saves from the middle of such a siege, and when the lead changes without anybody coming in.
    public override void HourlyTickSettlement(Settlement settlement) => TakeOver(settlement);

    private void TakeOver(Settlement place)
    {
        if (_isBroken || place?.SiegeEvent == null || place.SiegeStrategy != DefaultSiegeStrategies.Custom) return;
        try
        {
            Hero? leader = Campaign.Current.Models.EncounterModel.GetLeaderOfSiegeEvent(place.SiegeEvent, BattleSideEnum.Defender);
            if (leader == Hero.MainHero || PickStrategy(place.SiegeEvent) is not { } strategy) return;
            place.SetSiegeStrategy(strategy);
            if (ModSettings.LoggingEnabled) CaiLog.Debug($"[siege] {place.Name}: {leader?.Name} leads the defense now and orders the siege engines ({strategy.StringId})");
        }
        catch (Exception ex)
        {
            _isBroken = true;
            CaiLog.Error("Lords who take over the defense of a place from you build no siege engines in this session.", ex);
        }
    }

    // As the game picks one at the start of a siege (SiegeEventCampaignBehavior.SetDefaultTactics).
    private static SiegeStrategy? PickStrategy(SiegeEvent siege)
    {
        SiegeStrategy? best = null;
        float bestScore = float.MinValue;
        foreach (SiegeStrategy strategy in DefaultSiegeStrategies.AllDefenderStrategies)
        {
            if (strategy == DefaultSiegeStrategies.Custom) continue;
            float score = Campaign.Current.Models.SiegeEventModel.GetSiegeStrategyScore(siege, BattleSideEnum.Defender, strategy);
            if (score <= bestScore) continue;
            bestScore = score;
            best = strategy;
        }

        return best;
    }
}
