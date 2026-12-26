using System;
using CampaignAIOverhaul.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace CampaignAIOverhaul.Diagnostics;

// Every change of plan of the AI lords plus one total per day, counted the same way with the goals on and off.
internal sealed class OrderLog
{
    private const float PercentScale = 100f;

    private readonly int[] _unfinished = new int[Enum.GetValues(typeof(GoalKind)).Length];
    private int _finished;
    private int _stopped;
    private int _paused;
    private int _routeChanges;
    private int _overruled;

    // Only call for orders that can be goals (LordOrder.IsGoal), before the plan takes over the next order.
    internal void AddChange(MobileParty party, LordPlan plan, LordOrder next, double hour, bool isFinished)
    {
        string result;
        if (isFinished)
        {
            _finished++;
            result = "finished";
        }
        else if (plan.Reason is ChangeReason.NotOffered or ChangeReason.None or ChangeReason.Hopeless or ChangeReason.Recovers or ChangeReason.CalmIsOver)
        {
            _stopped++;
            result = "stopped by events";
        }
        else
        {
            _unfinished[(int)plan.Order.Kind]++;
            if (plan.IsPausing) _paused++;
            result = plan.IsPausing ? "left unfinished (pause)" : "left unfinished";
        }

        CaiLog.Debug($"[order] {party.LeaderHero?.Name} | {Describe(plan.Order)} -> {Describe(next)} | {result} after {hour - plan.OrderStartHour:0} h | {Describe(plan.Reason)}");
    }

    internal void AddRouteChange() => _routeChanges++;

    internal void AddOverruled() => _overruled++;

    internal void EndDay(int lords, bool keepGoals)
    {
        int unfinished = 0;
        for (int i = 0; i < _unfinished.Length; i++) unfinished += _unfinished[i];
        int total = _finished + _stopped + unfinished;
        float share = total == 0 ? 0f : unfinished * PercentScale / total;
        CaiLog.Debug($"[orders] {CampaignTime.Now} | keep goals: {(keepGoals ? "on" : "off")} | lords {lords} | orders ended {total}: finished {_finished}, stopped by events {_stopped}, left unfinished {unfinished} = {share:0}% (visit {Unfinished(GoalKind.Visit)}, patrol {Unfinished(GoalKind.Patrol)}, raid {Unfinished(GoalKind.Raid)}, siege {Unfinished(GoalKind.Siege)}, defend {Unfinished(GoalKind.Defend)}; only paused {_paused}) | land/sea route changes {_routeChanges} | game overruled {_overruled}");

        Array.Clear(_unfinished, 0, _unfinished.Length);
        _finished = 0;
        _stopped = 0;
        _paused = 0;
        _routeChanges = 0;
        _overruled = 0;
    }

    private int Unfinished(GoalKind kind) => _unfinished[(int)kind];

    internal static string Describe(LordOrder order) => order.Kind switch
    {
        GoalKind.None => "no order",
        GoalKind.Chase => "chase",
        GoalKind.Shore => "go ashore",
        GoalKind.Patrol when order.ByPort => $"sea patrol {order.Target?.Name}",
        _ => $"{order.Kind.ToString().ToLowerInvariant()} {order.Target?.Name}",
    };

    internal static string Describe(ChangeReason reason) => reason switch
    {
        ChangeReason.None => "game event",
        ChangeReason.GameChoice => "game's choice",
        ChangeReason.Finished => "done",
        ChangeReason.NotOffered => "no longer possible",
        ChangeReason.TookTooLong => "took too long",
        ChangeReason.OwnFortBesieged => "own town or castle besieged",
        ChangeReason.CalledForHelp => "called for help",
        ChangeReason.BreaksIn => "breaks in",
        ChangeReason.Hopeless => "hopeless",
        ChangeReason.Recovers => "recovers first",
        ChangeReason.UrgentNeed => "food or wounded",
        ChangeReason.ShipsInDanger => "ships in danger",
        ChangeReason.EnemyNearby => "enemy nearby",
        ChangeReason.WarDuty => "war duty",
        ChangeReason.ClearlyBetter => "clearly better",
        ChangeReason.CallsArmy => "calls an army",
        ChangeReason.CalmIsOver => "calm times are over",
        ChangeReason.OtherMod => "another mod",
        _ => reason.ToString(),
    };
}

