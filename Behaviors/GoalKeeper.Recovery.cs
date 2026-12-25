using System.Collections.Generic;
using CampaignAIImprovements.Core;
using CampaignAIImprovements.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace CampaignAIImprovements.Behaviors;

// CAI-FEATURE: Beaten lords recover first: until then only visits and defense | gate: setting:RecoverFirst
internal sealed partial class GoalKeeper
{
    private readonly RecoveryLog _recoveries = new();

    // Works with KeepGoals off, too: what is ruled out here cannot be picked by the game either.
    private void Recover(MobileParty party, LordPlan plan, PartyThinkParams options, double now)
    {
        if (!ModSettings.RecoverFirst)
        {
            plan.EndRecovery();
            return;
        }

        // He finishes a siege or raid he is in. A gathering army waits, and a party that another mod leads is left alone.
        if (party.BesiegedSettlement != null || party.MapEvent != null || options.DoNotChangeBehavior) return;

        PartyShape shape = LordParties.ShapeOf(party);
        if (plan.RecoveryHour is { } since)
        {
            bool isTooLong = now - since >= Balance.Recovery.MaxDays * CampaignTime.HoursInDay;
            if (isTooLong || RecoveryRules.IsFit(shape))
            {
                plan.EndRecovery();
                plan.HasGivenUpRecovery = isTooLong;
                if (ModSettings.LoggingEnabled) _recoveries.AddEnd(now - since, isTooLong);
            }
        }
        else if (!RecoveryRules.IsBeaten(shape))
        {
            plan.HasGivenUpRecovery = false;
        }
        else if (!plan.HasGivenUpRecovery)
        {
            plan.StartRecovery(now);
            if (ModSettings.LoggingEnabled) _recoveries.AddStart(party, shape);
        }

        if (plan.IsRecovering) RuleOutFights(options);
    }

    // A score of 0 is how the game itself rules something out.
    private static void RuleOutFights(PartyThinkParams options)
    {
        MBReadOnlyList<(AIBehaviorData, float)> list = options.AIBehaviorScores;
        bool canVisit = false;
        for (int i = 0; i < list.Count && !canVisit; i++) canVisit = list[i].Item2 > 0f && LordOrder.Of(list[i].Item1).Kind == GoalKind.Visit;
        if (!canVisit) return; // nowhere to recover

        for (int i = 0; i < list.Count; i++)
        {
            AIBehaviorData option = list[i].Item1;
            if (list[i].Item2 > 0f && RecoveryRules.IsRuledOut(LordOrder.Of(option).Kind)) options.SetBehaviorScore(in option, 0f);
        }
    }

    private static ChangeReason WhyNotOffered(LordPlan plan, GoalKind kind) =>
        plan.IsRecovering && RecoveryRules.IsRuledOut(kind) ? ChangeReason.Recovers : ChangeReason.NotOffered;

    // Lords without enough men are counted with the setting off, too.
    private void EndRecoveryDay()
    {
        int beaten = 0, recovering = 0;
        foreach (KeyValuePair<MobileParty, LordPlan> lord in _plans)
        {
            if (lord.Value.IsRecovering) recovering++;
            if (RecoveryRules.IsBeaten(LordParties.ShapeOf(lord.Key))) beaten++;
        }

        _recoveries.EndDay(ModSettings.RecoverFirst, _plans.Count, beaten, recovering);
    }
}