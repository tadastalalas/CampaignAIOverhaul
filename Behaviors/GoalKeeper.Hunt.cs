using System.Collections.Generic;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Armies fight enemy armies: an army goes after one close by that it can beat, then on to its goal | gate: setting:FightArmies
// CAI-FEATURE: Hunt log: who goes after which army, how it ends, and how often armies meet in battle | gate: setting:LoggingEnabled
internal sealed partial class GoalKeeper
{
    private readonly HuntLog _hunts = new();

    // The game offers an army that attacks no chase at all, only those nearby come to blows. So two armies march past each other, and each
    // takes a castle of the other. Here the leader gets the offer. True = he goes. Works with KeepGoals off, too.
    private bool Hunts(MobileParty party, LordPlan plan, PartyThinkParams options, double now)
    {
        if (party.MapEvent != null) return false; // perhaps the battle he wanted
        bool isFree = ModSettings.FightArmies && IsFreeToHunt(party, plan, options);
        if (plan.Hunt is { } hunt)
        {
            // Gone first: a battle can last longer than the chase may, and after a victory he needs no rest.
            HuntBar end = !ModSettings.FightArmies ? HuntBar.SwitchedOff
                : Core.Hunts.IsGone(party, hunt.Enemy) ? HuntBar.Gone
                : !isFree ? HuntBar.NeededElsewhere
                : now - hunt.StartHour >= Balance.Hunt.MaxChaseHours ? HuntBar.TookTooLong
                : !HoldsTogether(party, hunt.StartHour + Balance.Hunt.MaxChaseHours - now) ? HuntBar.FallingApart
                : Core.Hunts.WhyNot(party, hunt.Enemy, isUnderWay: true, out _);
            if (end != HuntBar.None) EndHunt(party, plan, end, now);
        }

        if (!isFree)
        {
            if (ModSettings.LoggingEnabled && ModSettings.FightArmies && party.Army?.LeaderParty == party) NoteLeftAlone(party, HuntBar.NeededElsewhere);
            return false;
        }

        if (now < plan.NextHuntHour) return false;
        if (plan.Hunt == null)
        {
            if (!HoldsTogether(party, Balance.Hunt.MaxChaseHours))
            {
                if (ModSettings.LoggingEnabled) NoteLeftAlone(party, HuntBar.FallingApart);
                return false;
            }

            if (Core.Hunts.FindFor(party, out HuntOdds odds, ModSettings.LoggingEnabled ? _hunts : null) is not { } found) return false;
            plan.StartHunt(found, now);
            if (ModSettings.LoggingEnabled) _hunts.AddStart(party, found, odds, plan.Goal);
        }

        GoFor(plan.Hunt!.Enemy, options);
        plan.Reason = ChangeReason.EnemyNearby;
        plan.IsPausing = true; // he returns to his goal
        plan.EndErrand();
        return true;
    }

    private void EndHunt(MobileParty party, LordPlan plan, HuntBar end, double now)
    {
        if (plan.Hunt is not { } hunt) return;
        plan.EndHunt(HuntRules.NeedsRest(end) ? now + Balance.Hunt.RestHours : now);
        if (ModSettings.LoggingEnabled) _hunts.AddEnd(party, hunt, end, now);
    }

    // Only for the log: he would go, but for this.
    private void NoteLeftAlone(MobileParty party, HuntBar why)
    {
        if (Core.Hunts.FindFor(party, out _) is { } enemy) _hunts.AddLeftAlone(party, enemy, why);
    }

    private static bool HoldsTogether(MobileParty party, double hours) =>
        HuntRules.HoldsTogether(party.Army.Cohesion, party.Army.DailyCohesionChange, hours);

    // Only leaders of complete armies with nothing more urgent to do. At the walls they finish what they began.
    private static bool IsFreeToHunt(MobileParty party, LordPlan plan, PartyThinkParams options)
    {
        if (party.Army?.LeaderParty != party || options.DoNotChangeBehavior || LordParties.IsGathering(party)) return false;
        if (party.BesiegedSettlement != null || party.IsCurrentlyAtSea || party.IsTransitionInProgress) return false;
        if (party.CurrentSettlement is { IsUnderSiege: true } || plan.IsSecuring || plan.IsRecovering || LordParties.IsShortOfFood(party)) return false;
        if (party.DefaultBehavior == AiBehavior.DefendSettlement && party.TargetSettlement is { } place && (place.IsUnderSiege || place.IsUnderRaid)) return false;

        MBReadOnlyList<(AIBehaviorData, float)> list = options.AIBehaviorScores;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Item2 <= 0f) continue;
            LordOrder order = LordOrder.Of(list[i].Item1);
            if (order.Kind == GoalKind.Defend && IsCalledTo(party, order.Target)) return false;
        }

        return true;
    }

    // The game takes the best score, but with a low one it only rolls the dice, and it disbands an army without anything worth doing.
    private void GoFor(MobileParty enemy, PartyThinkParams options)
    {
        MBReadOnlyList<(AIBehaviorData, float)> list = options.AIBehaviorScores;
        int picked = 0;
        while (picked < list.Count && (list[picked].Item1.AiBehavior != AiBehavior.GoAroundParty || list[picked].Item1.Party != enemy)) picked++;
        if (picked == list.Count)
        {
            options.AddBehaviorScore((new AIBehaviorData(enemy, AiBehavior.GoAroundParty, MobileParty.NavigationType.Default, false, false, false), Balance.Hunt.Score));
        }
        else if (list[picked].Item2 < Balance.Hunt.Score)
        {
            AIBehaviorData option = list[picked].Item1;
            options.SetBehaviorScore(in option, Balance.Hunt.Score);
        }

        MakeWin(options, picked, IndexOfBest(options.AIBehaviorScores));
    }

    // Counted with the setting off, too, to compare.
    private void NoteBattle(MapEvent battle, PartyBase attackers, PartyBase defenders)
    {
        if (!ModSettings.LoggingEnabled || battle.MapEventSettlement != null) return;
        if (attackers.MobileParty?.Army?.LeaderParty is not { } first || defenders.MobileParty?.Army?.LeaderParty is not { } second) return;
        _hunts.AddBattle(first, second, IsHunted(second, first) || IsHunted(first, second));
    }

    private void EndHuntDay()
    {
        int hunting = 0;
        foreach (KeyValuePair<MobileParty, LordPlan> lord in _plans)
        {
            if (lord.Value.Hunt != null) hunting++;
        }

        _hunts.EndDay(hunting);
    }

    private bool IsHunted(MobileParty enemy, MobileParty by) => _plans.TryGetValue(by, out LordPlan plan) && plan.Hunt?.Enemy == enemy;
}
