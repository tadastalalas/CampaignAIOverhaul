using System;
using System.Collections.Generic;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Calm times: lords with nothing urgent stay at home, ride around their land and go out, one after the other | gate: setting:CalmTimes
// CAI-FEATURE: Calm times: unsafe land is patrolled more often and longer, lords of safe land stay at home more | gate: setting:CalmTimes
// CAI-FEATURE: Calm log: what every lord does in calm times and why they end | gate: setting:LoggingEnabled
// Only the game's own options again: "visit" for a stay (the place he is in is always one of them) and "patrol" for everything outside.
// Not a goal (LordGoal): that is given up for a better score, and a place at home often has a very low one.
internal sealed partial class GoalKeeper
{
    private const int StepCount = 3; // home, patrol, going out

    private readonly CalmLog _calm = new();

    // True: he has decided.
    private bool LivesCalmly(MobileParty party, LordPlan plan, PartyThinkParams options, double now)
    {
        bool isTaken = options.DoNotChangeBehavior || plan.IsSecuring || plan.IsRecovering;
        if (isTaken || CalmTimes.BarFor(party) != CalmBar.None)
        {
            if (plan.Calm != null) StopCalm(party, plan, ChangeReason.CalmIsOver, next: null);
            plan.ForgetCalm();
            return false;
        }

        MBReadOnlyList<(AIBehaviorData, float)> list = options.AIBehaviorScores;
        if (list.Count == 0 || party.MapEvent != null || party.BesiegedSettlement != null) return false;

        int best = IndexOfBest(list);
        bool isBehindWalls = party.CurrentSettlement is { IsFortification: true };
        int duty = FindRival(party, list, best, GoalKind.Visit, float.MaxValue, isBehindWalls, GoalVerdict.GiveUp, out ChangeReason reason);
        if (duty >= 0)
        {
            if (plan.Calm == null)
            {
                plan.ForgetCalm();
                return false;
            }

            StopCalm(party, plan, reason, next: null);
            MakeWin(options, duty, best);
            if (list[duty].Item1.WillGatherArmy) plan.ArmyOrder = LordOrder.Of(list[duty].Item1);
            return true;
        }

        PartyShape shape = LordParties.ShapeOf(party);
        if (plan.Calm is { } present && CalmRules.HasToStop(shape, isBehindWalls, present.IsForTown))
        {
            if (ModSettings.LoggingEnabled) _calm.NoteShape(shape);
            StopCalm(party, plan, ChangeReason.UrgentNeed, CalmRules.NextOf(present.Step));
            return false;
        }

        if (plan.Calm == null)
        {
            // He finishes what he is doing. Patrols are what calm times are made of.
            if (plan.Goal is { Order.Kind: not GoalKind.Patrol }) return false;
            CalmPlan? resumed = plan.IsLoaded && plan.NextCalmStep == null ? Resume(party, plan, list, shape, now) : null;
            plan.IsLoaded = false;

            // Nobody leaves a tournament because he has lost some men since he set out.
            bool isReady = RecoveryRules.IsFit(shape) || (resumed is { Step: CalmStep.Tournament } && !CalmRules.HasToStop(shape, isBehindWalls, isForTown: true));
            if (!isReady) return false;
            if (resumed != null) Begin(party, plan, list, resumed);
            else if (!BeginCalm(party, plan, list, shape, now)) return false;
            plan.Reason = ChangeReason.Finished;
        }

        plan.DropGoals();
        int own = FollowCalm(party, plan, list, shape, now);
        if (own < 0) return false;

        (AIBehaviorData option, float score) = list[own];
        int rival = FindRival(party, list, best, LordOrder.Of(option).Kind, score, isBehindWalls, GoalVerdict.Pause, out reason);
        if (rival >= 0)
        {
            plan.Reason = reason;
            plan.IsPausing = true;
            option = list[rival].Item1;
        }

        // The game rolls dice for scores under 1 and ignores very low ones.
        options.SetBehaviorScore(in option, Math.Max(Balance.Calm.WinningScore, list[best].Item2 + Balance.Goals.WinningScoreMargin));
        return true;
    }

    // The best option with this verdict, or -1.
    private static int FindRival(MobileParty party, MBReadOnlyList<(AIBehaviorData, float)> list, int best, GoalKind goal, float goalScore, bool isBehindWalls, GoalVerdict wanted, out ChangeReason reason)
    {
        int rival = -1;
        reason = ChangeReason.None;
        for (int i = 0; i < list.Count; i++)
        {
            float score = list[i].Item2;
            if (score <= 0f || (rival >= 0 && score <= list[rival].Item2)) continue;
            LordOrder other = LordOrder.Of(list[i].Item1);
            if (other.Kind is GoalKind.Visit or GoalKind.Patrol) continue;
            bool isDefense = other.Kind == GoalKind.Defend;
            if (isDefense && other.Target!.OwnerClan != party.LeaderHero.Clan && Raids.HasEnoughHelp(party, other.Target)) continue;
            GoalContest contest = new()
            {
                Goal = goal,
                GoalScore = goalScore,
                Other = other.Kind,
                OtherScore = score,
                OwnFortBesieged = isDefense && IsOwnFortBesieged(party, other.Target),
                HelpCalled = isDefense && IsCalledTo(party, other.Target),
                HelpNearby = isDefense && score * Balance.Goals.ClearlyBetterFactor >= list[best].Item2 && IsAttackedNearby(party, other.Target),
                AtSea = party.IsCurrentlyAtSea,
                Calculating = party.LeaderHero.GetTraitLevel(DefaultTraits.Calculating),
                Valor = party.LeaderHero.GetTraitLevel(DefaultTraits.Valor),
            };
            if (CalmRules.Judge(contest, i == best, isBehindWalls, out ChangeReason why) != wanted) continue;
            rival = i;
            reason = why;
        }

        return rival;
    }

    // After loading: what he was doing, as far as his order shows it. How much of it is over nobody knows. Null = he begins like the others.
    private CalmPlan? Resume(MobileParty party, LordPlan plan, MBReadOnlyList<(AIBehaviorData, float)> list, in PartyShape shape, double now)
    {
        Hero lord = party.LeaderHero;
        LordOrder order = plan.Order;
        bool hasOrder = order is { Kind: GoalKind.Visit or GoalKind.Patrol, Target: not null, ByPort: false };
        if ((hasOrder ? order.Target : party.CurrentSettlement) is not { } place || place.MapFaction != party.MapFaction) return null;

        // Whoever is there already does not count against the number of lords who may come.
        CalmPlan? calm = null;
        if (CalmTimes.TournamentIn(place, out double hoursLeft) is { } start && hoursLeft <= Balance.Calm.TournamentWaitHours
            && Reliefs.MarchHoursTo(party, place) < hoursLeft && IsGoodForVisit(party, list, place))
        {
            calm = new CalmPlan(CalmStep.Tournament, place, 0f) { TournamentHour = start };
        }
        else if (order.Kind == GoalKind.Patrol || place.IsVillage)
        {
            bool isVillageOfHis = place == Politics.VillageOf(lord);
            if ((!isVillageOfHis && place.OwnerClan != lord.Clan) || !CanPatrol(list, place)) return null;
            CalmStep step = lord.Clan.Fiefs.Count == 0 ? CalmStep.Home : CalmStep.Patrol;
            if (step == CalmStep.Patrol && IsPatrolled(place, except: party)) return PlanPatrol(party, list) is { } other && HasFoodFor(party, list, shape, other) ? other : null;
            calm = new CalmPlan(step, place, CalmRules.DaysLeft(DaysFor(party, step), MBRandom.RandomFloat));
        }
        else if (place != CalmTimes.HomeOf(lord) && IsGoodForVisit(party, list, place))
        {
            CalmStep step = lord.Clan.Fiefs.Count == 0 ? CalmStep.Home : CalmStep.Visit;
            float days = DaysFor(party, step);
            if (party.CurrentSettlement == place)
            {
                days = CalmRules.DaysLeft(days, MBRandom.RandomFloat);
                if (!place.IsTown) days = CalmRules.AffordableDays(shape.FoodDays, 0f, days, CampaignTime.HoursInDay);
                return new CalmPlan(step, place, days, FindHost(party, list, except: null, out _, only: place));
            }

            calm = new CalmPlan(step, place, days, FindHost(party, list, except: null, out _, only: place));
        }

        return calm != null && HasFoodFor(party, list, shape, calm) ? calm : null;
    }

    // Who is at home stays there for the rest of his days, also after loading. The others begin anywhere: peace does not send all home at once.
    private bool BeginCalm(MobileParty party, LordPlan plan, MBReadOnlyList<(AIBehaviorData, float)> list, in PartyShape shape, double now)
    {
        Hero lord = party.LeaderHero;
        if (plan.NextCalmStep != null || party.CurrentSettlement is not { } here || here != CalmTimes.HomeOf(lord))
            return BeginStep(party, plan, list, shape, plan.NextCalmStep ?? RandomStep());

        CalmPlan calm = new(CalmStep.Home, here, DaysFor(party, CalmStep.Home));
        // Not Hero.PassedTimeAtHomeSettlement: whoever lives there has more than nine days on it, however long he is back.
        float days = CalmRules.DaysLeft(calm.Days, MBRandom.RandomFloat);
        if (!here.IsTown) days = CalmRules.AffordableDays(shape.FoodDays, 0f, days, CampaignTime.HoursInDay);
        calm.EndHour = now + days * CampaignTime.HoursInDay;
        Begin(party, plan, list, calm);
        return true;
    }

    private static CalmStep RandomStep() => MBRandom.RandomInt(StepCount) switch
    {
        0 => CalmStep.Home,
        1 => CalmStep.Patrol,
        _ => CalmStep.Visit,
    };

    // This step or the first one after it that is possible now.
    private bool BeginStep(MobileParty party, LordPlan plan, MBReadOnlyList<(AIBehaviorData, float)> list, in PartyShape shape, CalmStep step)
    {
        for (int i = 0; i < StepCount; i++, step = CalmRules.NextOf(step))
        {
            CalmPlan? calm = step switch
            {
                CalmStep.Home => PlanHome(party, list),
                CalmStep.Patrol => PlanPatrol(party, list),
                _ => PlanOuting(party, list),
            };
            if (TryBegin(party, plan, list, shape, calm)) return true;
        }

        return false;
    }

    // When his shortcut is not possible now, the usual rhythm.
    private bool BeginNext(MobileParty party, LordPlan plan, MBReadOnlyList<(AIBehaviorData, float)> list, in PartyShape shape, CalmStep done, CalmStep next)
    {
        CalmStep usual = CalmRules.NextOf(done);
        if (next != usual && TryBegin(party, plan, list, shape, next == CalmStep.Home ? PlanHome(party, list) : PlanOuting(party, list)))
        {
            if (ModSettings.LoggingEnabled) _calm.NoteShortcut(done);
            return true;
        }

        return BeginStep(party, plan, list, shape, usual);
    }

    // Unsafe or safe land lets him leave something out, but nobody misses a holy day or a pilgrimage (Faiths of Calradia), and whoever holds
    // a village of his own (Bellum Civile) looks after it on every patrol.
    private bool MayLeaveOut(MobileParty party, MBReadOnlyList<(AIBehaviorData, float)> list, CalmStep step) => step == CalmStep.Patrol
        ? PlanHolyDay(party, list) == null && PlanPilgrimage(party, list) == null
        : Politics.VillageOf(party.LeaderHero) == null;

    private bool TryBegin(MobileParty party, LordPlan plan, MBReadOnlyList<(AIBehaviorData, float)> list, in PartyShape shape, CalmPlan? calm)
    {
        if (calm == null || !HasFoodFor(party, list, shape, calm)) return false;
        Begin(party, plan, list, calm);
        return true;
    }

    private void Begin(MobileParty party, LordPlan plan, MBReadOnlyList<(AIBehaviorData, float)> list, CalmPlan calm)
    {
        calm.LandSecurity = LandSecurityOf(party);
        calm.Shortcut = CalmRules.ShortcutAfter(calm.Step, CalmRules.UnrestOf(calm.LandSecurity), MBRandom.RandomFloat);
        if (calm.Shortcut != null && !MayLeaveOut(party, list, calm.Step)) calm.Shortcut = null;
        plan.Calm = calm;
        plan.NextCalmStep = null;
        if (ModSettings.LoggingEnabled) _calm.AddStep(party, calm);
    }

    // next: where he goes on once his party is all right again. Null = he begins anew.
    private void StopCalm(MobileParty party, LordPlan plan, ChangeReason reason, CalmStep? next)
    {
        if (ModSettings.LoggingEnabled) _calm.AddStop(party, plan.Calm!, reason);
        plan.Calm = null;
        plan.NextCalmStep = next;
        plan.DropGoals();
        plan.Reason = reason;
    }

    // The option for what he does now. Goes on to the next step when this one is over or no longer possible. -1: the game decides.
    private int FollowCalm(MobileParty party, LordPlan plan, MBReadOnlyList<(AIBehaviorData, float)> list, in PartyShape shape, double now)
    {
        for (int i = 0; i <= StepCount; i++)
        {
            CalmPlan calm = plan.Calm!;
            bool isOver = IsOver(party, calm, now);
            int option = isOver ? -1 : OptionFor(party, calm, list, now);
            if (option >= 0)
            {
                // The next place of the same patrol, or into the town at last: he did not leave anything unfinished.
                bool movesOn = plan is { Reason: ChangeReason.GameChoice, Order.Kind: GoalKind.Patrol } && !LordOrder.Of(list[option].Item1).IsSameAs(plan.Order);
                if (movesOn) plan.Reason = IndexOf(list, plan.Order) >= 0 ? ChangeReason.Finished : ChangeReason.NotOffered;
                return option;
            }

            // A holy day may have come up since he began.
            CalmStep next = calm.Shortcut != null && MayLeaveOut(party, list, calm.Step) ? calm.Next : CalmRules.NextOf(calm.Step);
            if (!RecoveryRules.IsFit(shape))
            {
                StopCalm(party, plan, isOver ? ChangeReason.Finished : ChangeReason.NotOffered, next);
                return -1;
            }

            if (!BeginNext(party, plan, list, shape, calm.Step, next)) break;
            plan.Reason = isOver ? ChangeReason.Finished : ChangeReason.NotOffered;
        }

        StopCalm(party, plan, ChangeReason.NotOffered, next: null);
        return -1;
    }

    private static bool IsOver(MobileParty party, CalmPlan calm, double now)
    {
        // Who was inside already when the step began never enters.
        if (party.CurrentSettlement is { } here) calm.Enter(here, now);
        if (now >= calm.EndHour) return true;
        if (calm.Supplies == null && calm.Step == CalmStep.Tournament) return CalmTimes.TournamentIn(calm.Place, out double _) != calm.TournamentHour;
        if (calm.Step == CalmStep.HolyDay && now >= calm.HolyDayEndHour) return true; // he was late
        if (calm.Supplies == null && (calm.EndHour != null || calm.Step == CalmStep.Patrol)) return false;

        // He is on his way.
        calm.DeadlineHour ??= now + Reliefs.MarchHoursTo(party, calm.Supplies ?? calm.Place) * Balance.Goals.TravelTimeFactor + Balance.Goals.TravelSpareHours;
        if (now < calm.DeadlineHour) return false;
        if (calm.Supplies == null) return true;
        calm.GoOn();
        return false;
    }

    private int OptionFor(MobileParty party, CalmPlan calm, MBReadOnlyList<(AIBehaviorData, float)> list, double now)
    {
        if (calm.Supplies is { } market)
        {
            int visit = IndexOf(list, LordOrder.Visit(market));
            if (visit >= 0) return visit;
            calm.GoOn();
        }

        switch (calm.Step)
        {
            case CalmStep.Patrol:
                RideOn(party, calm, list, now);
                return IndexOfRide(calm, list);

            // Without land: his village.
            case CalmStep.Home when calm.Place.IsVillage:
                int ride = IndexOfRide(calm, list);
                if (!calm.LooksInFirst) calm.EndHour ??= now + calm.Days * CampaignTime.HoursInDay;
                return ride;

            case CalmStep.Tournament when party.CurrentSettlement != calm.Place:
                CalmTimes.TournamentIn(calm.Place, out double hoursLeft);
                int around = CalmRules.WaitsOutside(Reliefs.MarchHoursTo(party, calm.Place), hoursLeft) ? IndexOf(list, LordOrder.Patrol(calm.Place)) : -1;
                return around >= 0 ? around : IndexOf(list, LordOrder.Visit(calm.Place));

            default:
                return IndexOf(list, LordOrder.Visit(calm.Place));
        }
    }

    // The clock of a patrol starts with the first ride. Every day or two he goes on to another place.
    private void RideOn(MobileParty party, CalmPlan calm, MBReadOnlyList<(AIBehaviorData, float)> list, double now)
    {
        Settlement place = calm.Place;
        if (calm.EndHour == null) calm.EndHour = now + Reliefs.MarchHoursTo(party, place) + calm.Days * CampaignTime.HoursInDay;
        else if (now < calm.LegEndHour && IndexOf(list, LordOrder.Patrol(place)) >= 0) return;
        else if (OwnPlaceToPatrol(party, list, except: place) is { } other) place = other;
        else return;

        calm.RideAround(place, now + Reliefs.MarchHoursTo(party, place) + CalmRules.LegDays(MBRandom.RandomFloat) * CampaignTime.HoursInDay);
    }

    private static int IndexOfRide(CalmPlan calm, MBReadOnlyList<(AIBehaviorData, float)> list)
    {
        if (calm.LooksInFirst)
        {
            int visit = IndexOf(list, LordOrder.Visit(calm.Place));
            if (visit >= 0) return visit;
            calm.LooksInFirst = false;
        }

        return IndexOf(list, LordOrder.Patrol(calm.Place));
    }

    private float DaysFor(MobileParty party, CalmStep step)
    {
        float unrest = step is CalmStep.Home or CalmStep.Patrol ? CalmRules.UnrestOf(LandSecurityOf(party)) : 0f;
        return CalmRules.DaysFor(step, MBRandom.RandomFloat, party.LeaderHero.GetTraitLevel(DefaultTraits.Valor), unrest);
    }

    private void EndCalmDay()
    {
        CalmCount count = new();
        foreach (KeyValuePair<MobileParty, LordPlan> lord in _plans)
        {
            if (lord.Key.LeaderHero == null) continue; // captured or dead, his party is still there for a while
            CalmBar bar = CalmTimes.BarFor(lord.Key);
            count.Add(lord.Value.Calm, lord.Key.CurrentSettlement, bar == CalmBar.None ? CalmBar.Busy : bar);
        }

        _calm.EndDay(ModSettings.CalmTimes, count);
    }
}
