using System;
using System.Collections.Generic;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Lords finish what they start | gate: setting:KeepGoals (the order log: setting:LoggingEnabled)
// CAI-FEATURE: Lords secure what they capture: the stay after the siege | gate: setting:SecureCastles
// An event receiver instead of a CampaignBehaviorBase:
// - The game calls the listeners of an event newest first, so a mod's AiHourlyTickEvent listener runs before the game has
//   added its options. Receivers run after all listeners.
// - A behavior always writes an entry into the save, a receiver writes nothing.
// It never gives orders. It only changes the scores of the options the game itself offers. Six things more: a clan without a kingdom gets
// the offer to defend its own places, which the game makes only to kingdoms, an army that is called away
// from a siege leaves its camp a moment before the game would do it, one that helped before it was complete goes on gathering, during a
// siege the besieger stays the attacker of the place (all in GoalKeeper.Help.cs), a lord at the walls breaks in (GoalKeeper.BreakIn.cs, when he is chased GoalKeeper.Shelter.cs),
// and the leader of an army gets the offer to go after an enemy army close by (GoalKeeper.Hunt.cs).
internal sealed partial class GoalKeeper : CampaignEventReceiver
{
    private readonly Dictionary<MobileParty, LordPlan> _plans = new();
    private readonly OrderLog _log = new();
    private readonly SiegeLog _sieges;
    private bool _isBroken;
    private bool _isDailyLogBroken;
    private double? _firstHour; // of this session

    internal GoalKeeper(SiegeLog sieges)
    {
        _sieges = sieges;
        Current = this;
    }

    // All options are in, the game picks the best score right after this.
    public override void AiHourlyTick(MobileParty party, PartyThinkParams partyThinkParams)
    {
        if (_isBroken || !Campaign.Current.GameStarted) return;
        try
        {
            if (LordParties.DecidesForHimself(party)) DecideAndLog(party, partyThinkParams);
            else DropPlanOf(party);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // Every hour for every party, and right after the game has picked: look at the order the party has now.
    public override void TickPartialHourlyAi(MobileParty party)
    {
        if (_isBroken) return;
        try
        {
            NoteDefender(party); // also without a plan: after loading he gets one only hours later
            if (!_plans.TryGetValue(party, out LordPlan plan)) return;
            NoteOrder(party, plan);
            BreakInAtTheWalls(party);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // The game calls this right after AiHourlyTick when the picked option needs an army.
    public override void OnArmyCreated(Army army)
    {
        if (_isBroken || !_plans.TryGetValue(army.LeaderParty, out LordPlan plan)) return;
        plan.Reason = ChangeReason.CallsArmy;
        plan.DropGoals();
        plan.ForgetCalm();
        if (plan.ArmyOrder.IsGoal) plan.Goal = new LordGoal(plan.ArmyOrder, CampaignTime.Now.ToHours);
    }

    // Lords leave a village in the same moment they enter it, so an arrival can only be seen here.
    public override void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
    {
        if (_isBroken || party == null) return;
        try
        {
            if (party.IsMainParty) CalmTimes.NotePlayer(settlement);
            NoteWhoSailsIn(party, settlement);
            NotePilgrimage(party, settlement);
            if (!_plans.TryGetValue(party, out LordPlan plan)) return;
            if (IsVisitTo(plan.Order, settlement)) plan.OrderReached = true;
            plan.Calm?.Enter(settlement, CampaignTime.Now.ToHours);
            if (plan.Errand != null && IsVisitTo(plan.Errand.Order, settlement)) plan.EndErrand();
            if (plan.Goal != null && IsVisitTo(plan.Goal.Order, settlement)) plan.Goal = null;

            // Now and not only at his first decision hours later: he may be outside by then to fight, and would never come back.
            if (LordParties.DecidesForHimself(party) && !Politics.HasRoyalOrder(party)) StayInNewCastle(party, plan, CampaignTime.Now.ToHours);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    public override void OnPartyRemoved(PartyBase party)
    {
        if (party.MobileParty == null) return;
        DropPlanOf(party.MobileParty);
        _chases.Forget(party.MobileParty);
    }

    // With Bellum Civile you can go on as the leader of another clan and take over his party. The game never asks your party for a decision,
    // so AiHourlyTick would not drop his plan, and it would keep his patrol or his place as a guest taken.
    public override void OnPlayerCharacterChanged(Hero oldPlayer, Hero newPlayer, MobileParty newMainParty, bool isMainPartyChanged)
    {
        if (newMainParty != null) DropPlanOf(newMainParty);
    }

    private void DropPlanOf(MobileParty party)
    {
        _plans.Remove(party);
        BreakIns.GiveUp(party); // without a plan nobody looks at him again
        _defenders.Remove(party);
    }

    public override void DailyTick()
    {
        if (_isBroken || _isDailyLogBroken || !ModSettings.LoggingEnabled) return;
        try
        {
            _log.EndDay(_plans.Count, ModSettings.KeepGoals);
            EndRecoveryDay();
            EndCalmDay();
            _chases.EndDay();
            EndHuntDay();
            TargetLog.EndDay();
            InfluenceLog.EndDay();
        }
        catch (Exception ex)
        {
            // Only the log. The lords go on.
            _isDailyLogBroken = true;
            CaiLog.Error("The daily totals about the lords are turned off for this session. Everything else goes on.", ex);
        }
    }

    private void Decide(MobileParty party, PartyThinkParams options)
    {
        double now = CampaignTime.Now.ToHours;
        LordPlan plan = GetPlan(party, now);
        plan.ArmyOrder = default;
        plan.IsPausing = false;
        plan.IsDirectedByOthers = false;
        plan.Reason = ChangeReason.GameChoice;

        // From the moment the army gathers: Bellum Civile marks it only while it marches.
        if (Politics.HasRoyalOrder(party))
        {
            EndHunt(party, plan, HuntBar.NeededElsewhere, now);
            LeaveToOthers(plan);
            return;
        }

        StayInNewCastle(party, plan, now);
        OfferOwnDefense(party, options);
        if (!options.DoNotChangeBehavior) RuleOutForbidden(party, plan, options, now);
        Recover(party, plan, options, now);
        ApplyInfluences(party, plan, options);
        ConsiderPersonalEnemies(party, options);
        GoOnGathering(party);
        if (AnswersCall(party, plan, options))
        {
            BreakIns.GiveUp(party);
            EndHunt(party, plan, HuntBar.NeededElsewhere, now);
            plan.ForgetCalm();
            return;
        }

        if (GoesToBreakIn(party, plan, options))
        {
            EndHunt(party, plan, HuntBar.NeededElsewhere, now);
            plan.ForgetCalm();
            return;
        }

        if (Hunts(party, plan, options, now)) return;
        if (LivesCalmly(party, plan, options, now)) return;
        if (!ModSettings.KeepGoals && !plan.IsSecuring)
        {
            plan.DropGoals();
            NoteIfNotOffered(plan, options);
            return;
        }

        if (LordParties.IsGathering(party))
        {
            // No new orders while the army gathers. The way to its target starts when it marches.
            if (!plan.IsSecuring) plan.Goal?.Restart(now);
            return;
        }

        if (options.DoNotChangeBehavior)
        {
            LeaveToOthers(plan);
            return;
        }

        if (options.AIBehaviorScores.Count == 0) return;

        int picked = plan.Goal == null ? PickFreely(plan, options) : Weigh(party, plan, options, now);
        AIBehaviorData option = options.AIBehaviorScores[picked].Item1;
        if (option.WillGatherArmy) plan.ArmyOrder = LordOrder.Of(option);
    }

    // Another mod leads this party.
    private static void LeaveToOthers(LordPlan plan)
    {
        plan.DropGoals();
        plan.ForgetCalm();
        plan.IsDirectedByOthers = true;
        plan.Reason = ChangeReason.OtherMod;
    }

    // What our own rules forbid has a tiny score, not 0 (see the score model). Here it leaves the choice, also with KeepGoals off.
    private static void RuleOutForbidden(MobileParty party, LordPlan plan, PartyThinkParams options, double now)
    {
        MBReadOnlyList<(AIBehaviorData, float)> list = options.AIBehaviorScores;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Item2 <= 0f) continue;
            AIBehaviorData option = list[i].Item1;
            LordOrder order = LordOrder.Of(option);
            if (order.Target is not { } place) continue;
            bool isForbidden = order.Kind switch
            {
                GoalKind.Siege => WarPlans.Forbids(party, place) || PoliticalAims.Forbids(party, place, isSiege: true),
                GoalKind.Raid => Raids.Forbids(party, place) || PoliticalAims.Forbids(party, place, isSiege: false),
                GoalKind.Defend => StaysAwayFrom(party, place) || IsTooStrongFor(party, plan, place, now),
                _ => false,
            };
            if (isForbidden) options.SetBehaviorScore(in option, 0f);
        }
    }

    // The game's own points for a defence know nothing of hatred.
    private static bool StaysAwayFrom(MobileParty party, Settlement place)
    {
        if (!place.IsFortification || !place.IsUnderSiege || !Hearts.StaysAwayFrom(party.LeaderHero, place)) return false;
        HeartsLog.NoteAvoided(party.LeaderHero, place);
        return true;
    }

    private LordPlan GetPlan(MobileParty party, double now)
    {
        if (_plans.TryGetValue(party, out LordPlan plan)) return plan;

        // New party or loaded save: he goes on with the order he has.
        _firstHour ??= now;
        plan = new LordPlan(LordOrder.Of(party), now) { IsLoaded = now - _firstHour <= Balance.Calm.LoadedHours };
        plan.OrderReached = party.CurrentSettlement != null && IsVisitTo(plan.Order, party.CurrentSettlement);
        if (plan.Order.IsGoal && !plan.OrderReached) plan.Goal = new LordGoal(plan.Order, now);
        _plans.Add(party, plan);
        return plan;
    }

    // He stands without an order in a town or castle his side took less than a day ago, so he is one of those who took it:
    // a siege ends without a new order, and a visitor still has the one that brought him. Called when he enters and at every
    // decision, so it also works right after loading.
    private static void StayInNewCastle(MobileParty party, LordPlan plan, double now)
    {
        if (!ModSettings.SecureCastles)
        {
            if (plan.IsSecuring) plan.DropGoals();
            return;
        }

        if (plan.IsSecuring || party.DefaultBehavior != AiBehavior.Hold || party.CurrentSettlement is not { } place) return;
        if (place.MapFaction != party.MapFaction || !NewCastles.TryGetCaptureHour(place, out double captureHour)) return;

        double end = captureHour + Balance.Castles.StayHours;
        if (now >= end) return;
        plan.DropGoals();
        plan.Goal = new LordGoal(LordOrder.Secure(place), captureHour) { DeadlineHour = end };
    }

    private static int PickFreely(LordPlan plan, PartyThinkParams options)
    {
        NoteIfNotOffered(plan, options);
        return IndexOfBest(options.AIBehaviorScores);
    }

    // Returns the option the game is going to pick. Raises its score when it would not win by itself.
    private int Weigh(MobileParty party, LordPlan plan, PartyThinkParams options, double now)
    {
        MBReadOnlyList<(AIBehaviorData, float)> list = options.AIBehaviorScores;
        int best = IndexOfBest(list);
        if (!EndWhatIsOver(party, plan, list, now)) return best;

        LordGoal goal = plan.Goal!;
        LordGoal current = plan.Errand ?? goal;

        // Already at the walls or raiding: the game's own bonus for finishing counts (siege x4, raid x1.5).
        if (IsAtWork(party, current.Order)) return best;

        int own = IndexOf(list, current.Order);
        float currentScore = list[own].Item2;
        float goalScore = plan.Errand == null ? currentScore : list[IndexOf(list, goal.Order)].Item2;
        int calculating = party.LeaderHero.GetTraitLevel(DefaultTraits.Calculating);
        int valor = party.LeaderHero.GetTraitLevel(DefaultTraits.Valor);
        bool? urgentNeed = null;
        bool? currentHelps = null;

        int rival = -1;
        GoalVerdict verdict = GoalVerdict.Keep;
        ChangeReason reason = ChangeReason.None;
        for (int i = 0; i < list.Count; i++)
        {
            float score = list[i].Item2;
            if (score <= currentScore || (rival >= 0 && score <= list[rival].Item2)) continue;

            LordOrder other = LordOrder.Of(list[i].Item1);
            if (plan.Errand != null && other.Serves(goal.Order)) continue; // he goes back after the errand
            if (other.Kind == GoalKind.Visit) urgentNeed ??= HasUrgentNeed(party, countWounded: !plan.IsSecuring);

            bool isUrgentVisit = other.Kind == GoalKind.Visit && urgentNeed == true;
            bool onlyOtherHelps = isUrgentVisit && current.Order.Kind == GoalKind.Visit
                                  && !(currentHelps ??= HelpsInNeed(party, current.Order.Target!)) && HelpsInNeed(party, other.Target!);

            GoalContest contest = new()
            {
                Goal = current.Order.Kind,
                GoalScore = currentScore,
                Other = other.Kind,
                OtherScore = score,
                UrgentNeed = isUrgentVisit,
                OnlyOtherHelps = onlyOtherHelps,
                OwnFortBesieged = IsOwnFortBesieged(party, other.Target),
                HelpCalled = other.Kind == GoalKind.Defend && IsCalledTo(party, other.Target),
                HelpNearby = plan.IsSecuring && other.Kind == GoalKind.Defend
                             && score * Balance.Goals.ClearlyBetterFactor >= list[best].Item2 // not a hopeless fight
                             && IsAttackedNearby(party, other.Target),
                AtSea = party.IsCurrentlyAtSea,
                Calculating = calculating,
                Valor = valor,
            };
            GoalVerdict answer = GoalRules.Judge(contest, out ChangeReason why);
            if (answer != GoalVerdict.Keep && plan.Errand != null)
            {
                // On an errand it must also be worth leaving the goal behind it.
                answer = GoalRules.Judge(contest with { Goal = goal.Order.Kind, GoalScore = goalScore }, out why);
                if (answer == GoalVerdict.GiveUp && score <= goalScore) answer = GoalVerdict.Keep;
            }

            if (answer == GoalVerdict.Keep) continue;
            rival = i;
            verdict = answer;
            reason = why;
        }

        int picked = rival >= 0 ? rival : own;
        if (verdict != GoalVerdict.Keep)
        {
            plan.Reason = reason;
            plan.IsPausing = verdict == GoalVerdict.Pause;
            if (plan.IsPausing) plan.EndErrand();
            else plan.DropGoals();
        }

        MakeWin(options, picked, best);
        return picked;
    }

    // The game takes the option with the best score.
    private void MakeWin(PartyThinkParams options, int picked, int best)
    {
        if (picked == best) return;
        AIBehaviorData option = options.AIBehaviorScores[picked].Item1;
        float bestScore = options.AIBehaviorScores[best].Item2;
        options.SetBehaviorScore(in option, Math.Max(bestScore * Balance.Goals.WinningScoreFactor, bestScore + Balance.Goals.WinningScoreMargin));
        if (ModSettings.LoggingEnabled) _log.AddOverruled();
    }

    // Drops an errand or goal that is done, no longer possible or too old. False = nothing left to keep.
    private static bool EndWhatIsOver(MobileParty party, LordPlan plan, MBReadOnlyList<(AIBehaviorData, float)> list, double now)
    {
        if (plan.Errand != null && WhyOver(party, plan, plan.Errand, list, now, isUnderWay: true) != ChangeReason.None) plan.EndErrand();

        ChangeReason end = WhyOver(party, plan, plan.Goal!, list, now, isUnderWay: plan.Errand == null);
        if (end == ChangeReason.None) return true;

        plan.Goal = plan.Errand; // an errand he is on is all that is left to finish
        plan.Errand = null;
        if (plan.Goal != null) return true;

        plan.Reason = end;
        plan.IsStale = end == ChangeReason.TookTooLong;
        return false;
    }

    private static ChangeReason WhyOver(MobileParty party, LordPlan plan, LordGoal goal, MBReadOnlyList<(AIBehaviorData, float)> list, double now, bool isUnderWay)
    {
        if (IsDone(party, goal.Order)) return ChangeReason.Finished;
        if (IndexOf(list, goal.Order) < 0) return WhyNotOffered(plan, goal.Order.Kind);
        if (now - goal.StartHour > Balance.Goals.MaxGoalDays * CampaignTime.HoursInDay) return ChangeReason.TookTooLong;
        if (!isUnderWay || IsAtWork(party, goal.Order)) return ChangeReason.None;
        if (IsHopeless(party, goal.Order)) return ChangeReason.Hopeless;

        goal.DeadlineHour ??= now + AllowedHours(party, goal.Order);
        if (now < goal.DeadlineHour) return ChangeReason.None;
        return goal.Order.Kind is GoalKind.Patrol or GoalKind.Secure ? ChangeReason.Finished : ChangeReason.TookTooLong;
    }

    // Visits end when he enters (OnSettlementEntered), patrols and stays end by the clock.
    private static bool IsDone(MobileParty party, in LordOrder order)
    {
        Settlement target = order.Target!;
        return order.Kind switch
        {
            GoalKind.Visit => party.CurrentSettlement == target,
            GoalKind.Raid => target.IsVillage && target.Village.VillageState == Village.VillageStates.Looted,
            GoalKind.Siege => target.MapFaction == party.MapFaction,
            GoalKind.Defend => target.LastAttackerParty is not { IsActive: true } attacker || !attacker.MapFaction.IsAtWarWith(party.MapFaction),
            GoalKind.Secure => target.MapFaction != party.MapFaction, // lost again
            _ => false,
        };
    }

    private static bool IsAtWork(MobileParty party, in LordOrder order) =>
        (order.Kind == GoalKind.Siege && party.BesiegedSettlement == order.Target)
        || (party.MapEvent != null && party.MapEvent.MapEventSettlement == order.Target);

    private static double AllowedHours(MobileParty party, in LordOrder order)
    {
        double limit = Balance.Goals.MaxGoalDays * CampaignTime.HoursInDay;
        if (order.Kind == GoalKind.Defend) return limit; // ends with the threat

        float distance = DistanceHelper.FindClosestDistanceFromMobilePartyToSettlement(party, order.Target!, party.NavigationCapability);
        double travel = distance / Campaign.Current.EstimatedAverageLordPartySpeed;
        double allowed = order.Kind == GoalKind.Patrol
            ? travel + Balance.Goals.PatrolDays * CampaignTime.HoursInDay
            : travel * Balance.Goals.TravelTimeFactor + Balance.Goals.TravelSpareHours;
        return Math.Min(allowed, limit); // no way there: the distance is huge, the limit counts
    }

    // For an army: all parties that march with the leader.
    private static bool HasUrgentNeed(MobileParty party, bool countWounded)
    {
        if (LordParties.IsShortOfFood(party)) return true;
        if (!countWounded) return false;
        int wounded = party.MemberRoster.TotalWounded;
        int men = party.MemberRoster.TotalManCount;
        for (int i = 0; i < party.AttachedParties.Count; i++)
        {
            wounded += party.AttachedParties[i].MemberRoster.TotalWounded;
            men += party.AttachedParties[i].MemberRoster.TotalManCount;
        }

        return wounded > men * Balance.Goals.UrgentWoundedShare;
    }

    // Only asked when he has an urgent need. Wounded heal much faster behind walls.
    private static bool HelpsInNeed(MobileParty party, Settlement place) =>
        LordParties.IsShortOfFood(party) ? LordParties.CanFeed(party, place) : place.IsFortification;

    private static bool IsOwnFortBesieged(MobileParty party, Settlement? target) =>
        target is { IsFortification: true, IsUnderSiege: true } && PoliticalAims.CountsAsOwn(party.LeaderHero, target);


    private static bool IsAttackedNearby(MobileParty party, Settlement? target) =>
        target != null && (target.IsUnderSiege || target.IsUnderRaid)
        && DistanceHelper.FindClosestDistanceFromMobilePartyToSettlement(party, target, party.NavigationCapability)
        <= Balance.Castles.HelpNearbyHours * Campaign.Current.EstimatedAverageLordPartySpeed;

    private static bool IsVisitTo(in LordOrder order, Settlement settlement) => order.Kind == GoalKind.Visit && order.Target == settlement;

    private static int IndexOfBest(MBReadOnlyList<(AIBehaviorData, float)> list)
    {
        int best = 0; // the game also takes the first of equal scores
        for (int i = 1; i < list.Count; i++)
        {
            if (list[i].Item2 > list[best].Item2) best = i;
        }

        return best;
    }

    // The best option that serves this goal, or -1. A score of 0 means the game rules it out (for example not enough men).
    private static int IndexOf(MBReadOnlyList<(AIBehaviorData, float)> list, in LordOrder goal)
    {
        int found = -1;
        for (int i = 0; i < list.Count; i++)
        {
            float score = list[i].Item2;
            if (score > 0f && (found < 0 || score > list[found].Item2) && LordOrder.Of(list[i].Item1).Serves(goal)) found = i;
        }

        return found;
    }

    // Only for the log: he could not have finished this order.
    private static void NoteIfNotOffered(LordPlan plan, PartyThinkParams options)
    {
        if (plan.Reason != ChangeReason.GameChoice || !ModSettings.LoggingEnabled || !plan.Order.IsGoal) return;
        if (IndexOf(options.AIBehaviorScores, plan.Order) < 0) plan.Reason = WhyNotOffered(plan, plan.Order.Kind);
    }

    private void NoteOrder(MobileParty party, LordPlan plan)
    {
        LordOrder order = LordOrder.Of(party);
        double now = CampaignTime.Now.ToHours;
        bool isLogging = ModSettings.LoggingEnabled;
        if (!order.IsSameAs(plan.Order))
        {
            if (isLogging && plan.Order.IsGoal) _log.AddChange(party, plan, order, now, IsFinished(party, plan, now));
            plan.StartOrder(order, now);
        }
        else if (order.Route != plan.Order.Route)
        {
            plan.ChangeRoute(order);
            if (isLogging) _log.AddRouteChange();
        }

        plan.Reason = ChangeReason.None;
        plan.ArmyOrder = default; // the game called the army by now or never will
        if (!order.IsGoal || plan.OrderReached || plan.IsStale || plan.IsDirectedByOthers) return;
        if (ModSettings.KeepGoals) AdoptOrder(plan, order, now);
        else if (plan.Goal != null && !order.Serves(plan.Goal.Order)) plan.DropGoals(); // sent away from the place he secured
    }

    private static void AdoptOrder(LordPlan plan, LordOrder order, double now)
    {
        if (plan.Goal == null)
        {
            plan.Goal = new LordGoal(order, now);
            return;
        }

        if (order.Serves(plan.Goal.Order) || (plan.Errand != null && order.IsSameAs(plan.Errand.Order))) return;

        if (!plan.IsPausing)
        {
            // The game went its own way (for example it left a siege).
            plan.DropGoals();
            plan.Goal = new LordGoal(order, now);
        }
        else if (order.Kind == GoalKind.Visit)
        {
            plan.Errand = new LordGoal(order, now);
        }
    }

    // The reason comes first: a patrol with an errand on the way is over by its goal's clock, not by the clock of the last order.
    private static bool IsFinished(MobileParty party, LordPlan plan, double now) =>
        plan.OrderReached || plan.Reason == ChangeReason.Finished || IsDone(party, plan.Order)
        || (plan.Order.Kind == GoalKind.Patrol && now - plan.OrderStartHour >= Balance.Goals.PatrolDays * CampaignTime.HoursInDay);

    // Never take the game down: from here on the lords decide like in the unmodded game.
    private void TurnOff(Exception ex)
    {
        _isBroken = true;
        _plans.Clear();
        _defenders.Clear();
        CaiLog.Error("Goals are turned off for this session. The lords decide like in the unmodded game.", ex);
    }
}

