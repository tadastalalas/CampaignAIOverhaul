using System;
using System.Collections.Generic;
using CampaignAIOverhaul.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace CampaignAIOverhaul.Diagnostics;

// Armies that go after enemy armies. Only called while logging is on.
internal sealed class HuntLog
{
    private readonly int[] _ends = new int[Enum.GetValues(typeof(HuntBar)).Length];
    private readonly int[] _leftAlone = new int[Enum.GetValues(typeof(HuntBar)).Length];
    private readonly Dictionary<(MobileParty, MobileParty), HuntBar> _leftAloneToday = new();
    private int _started;
    private int _battles;
    private int _battlesOfHunters;

    internal void AddStart(MobileParty army, MobileParty enemy, in HuntOdds odds, LordGoal? goal)
    {
        _started++;
        string why = odds.IsPinned ? "it besieges or raids" : "it is slower";
        string next = goal == null ? "nothing" : $"{goal.Order.Kind} {goal.Order.Target?.Name}";
        CaiLog.Debug($"[hunt] {army.LeaderHero?.Name} ({army.MapFaction?.Name}) goes for the army of {enemy.LeaderHero?.Name} ({enemy.MapFaction?.Name}) | strength {odds.Ours:0} against {odds.Theirs:0} | {odds.Hours:0.0} h away, {why} | {Speeds(army, enemy)} | goal: {next}");
    }

    internal void AddEnd(MobileParty army, Hunt hunt, HuntBar end, double now)
    {
        _ends[(int)end]++;
        CaiLog.Debug($"[hunt] {army.LeaderHero?.Name} ends it with the army of {hunt.Enemy.LeaderHero?.Name} | {end} | after {now - hunt.StartHour:0} h | {Speeds(army, hunt.Enemy)}");
    }

    // Once a day for every pair and reason, not at every decision.
    internal void AddLeftAlone(MobileParty army, MobileParty enemy, HuntBar why)
    {
        if (_leftAloneToday.TryGetValue((army, enemy), out HuntBar last) && last == why) return;
        _leftAloneToday[(army, enemy)] = why;
        _leftAlone[(int)why]++;
        CaiLog.Debug($"[hunt] {army.LeaderHero?.Name} ({army.MapFaction?.Name}) leaves the army of {enemy.LeaderHero?.Name} ({enemy.MapFaction?.Name}) alone | {why} | strength {LordParties.StrengthOf(army):0} against {LordParties.StrengthOf(enemy):0} | {Speeds(army, enemy)}");
    }

    internal void AddBattle(MobileParty attackers, MobileParty defenders, bool isOfHunter)
    {
        _battles++;
        if (isOfHunter) _battlesOfHunters++;
        CaiLog.Debug($"[hunt] battle of two armies | {attackers.LeaderHero?.Name}, strength {LordParties.StrengthOf(attackers):0}, attacks {defenders.LeaderHero?.Name}, strength {LordParties.StrengthOf(defenders):0} | {(isOfHunter ? "after a hunt" : "met by chance")}");
    }

    internal void EndDay(int hunting)
    {
        _leftAloneToday.Clear();
        CaiLog.Debug($"[hunts] {CampaignTime.Now} | fight armies: {(ModSettings.FightArmies ? "on" : "off")} | so far battles of two armies {_battles}, {_battlesOfHunters} after a hunt | hunts begun {_started}, now {hunting}, ended: {Count(_ends)} | close by but left alone: {Count(_leftAlone)}");
    }

    private static string Speeds(MobileParty army, MobileParty enemy) => $"speed {army.LastCalculatedBaseSpeed:0.0} against {enemy.LastCalculatedBaseSpeed:0.0}";

    private static string Count(int[] bars)
    {
        List<string> parts = new();
        for (int i = 0; i < bars.Length; i++)
        {
            if (bars[i] > 0) parts.Add($"{(HuntBar)i} {bars[i]}");
        }

        return parts.Count == 0 ? "none" : string.Join(", ", parts);
    }
}
