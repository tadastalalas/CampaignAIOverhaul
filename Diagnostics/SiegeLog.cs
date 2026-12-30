using System.Collections.Generic;
using CampaignAIOverhaul.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;

namespace CampaignAIOverhaul.Diagnostics;

// Who comes to help a besieged town or castle and how the siege ends. Written the same way with the settings on and off, to compare both.
// Only called while logging is on.
internal sealed class SiegeLog
{
    private const int FirstDayHours = 24;
    private const int ManyHelpers = 5;
    private const int GroupCount = 3;
    private const float MuchHelpFactor = 0.5f;
    private const float ManyDays = 99f;

    // Sieges that began in this session. Those of a loaded save are left out: nobody knows who came before.
    private readonly Dictionary<Settlement, Record> _sieges = new();
    private readonly List<Settlement> _over = new();

    // By the lords who set out on the first day: nobody, one to four, five or more.
    private readonly int[] _ended = new int[GroupCount];
    private readonly int[] _fallen = new int[GroupCount];
    private int _turnedBack;
    private int _stoppedGathering;
    private int _started;
    private int _startedAgainstMuchHelp;

    internal bool IsNewHelper(MobileParty lord, Settlement place) =>
        _sieges.TryGetValue(place, out Record record) && !record.IsOver && !record.Helpers.Contains(lord);

    internal void Start(SiegeEvent siege, in ReliefOutlook outlook, double hour)
    {
        Settlement place = siege.BesiegedSettlement;
        MobileParty? leader = siege.BesiegerCamp.LeaderParty;
        _sieges[place] = new Record { StartHour = hour };
        float factor = ReliefRules.SiegeScoreFactor(outlook.Outside - outlook.PlayerNear, outlook.Besiegers); // as the attackers see it: those inside are defenders, and nobody knows what you will do
        _started++;
        if (factor <= MuchHelpFactor) _startedAgainstMuchHelp++;
        CaiLog.Debug($"[siege] {place.Name} ({place.MapFaction?.Name}) besieged by {leader?.LeaderHero?.Name} ({leader?.MapFaction?.Name}) with {outlook.Besiegers:0} | {outlook.LordsWhoCouldCome} could come with {outlook.CouldCome:0} = x{outlook.Ratio:0.00} of the {outlook.ExpectedBesiegers:0} expected{InsideText(outlook)} | siege score x{factor:0.00}{BellumLog.FactorText(leader, place, isSiege: true)}");
        AddOdds(place, "at the start");
    }

    // Will the place hold? From 1 on the besiegers do not storm yet. To tune the odds of the break-ins (Balance.BreakIn).
    private static void AddOdds(Settlement place, string when)
    {
        float inside = SiegeOdds.StrengthInside(place), besiegers = SiegeOdds.StrengthOfBesiegers(place.SiegeEvent);
        CaiLog.Debug($"[siege] {place.Name} {when}: odds {SiegeOdds.For(place, inside, besiegers):0.00} with finished engines, {SiegeOdds.Today(place, inside, besiegers):0.00} as the game sees it | {inside:0} inside, besiegers {besiegers:0}, walls of level {place.Town?.GetWallLevel() ?? 0} count x{SiegeOdds.WallAdvantage(place):0.00}");
    }

    // Every new answer of a lord who has a reason to break in.
    internal void AddAnswer(MobileParty lord, Settlement place, in BreakInCase one, BreakInAnswer answer)
    {
        if (_sieges.TryGetValue(place, out Record record))
        {
            if (record.Answers.TryGetValue(lord, out BreakInAnswer before) && before == answer) return;
            record.Answers[lord] = answer;
        }
        else if (one.IsOnHisWay && answer == BreakInAnswer.Goes)
        {
            return; // a siege of a loaded save
        }

        CaiLog.Debug($"[siege] {lord.LeaderHero?.Name} ({one.Tie}, relation {one.Relation}) and the break-in at {place.Name}: {Describe(answer)}{(one.IsOnHisWay && answer != BreakInAnswer.Goes ? ", gives up on his way" : "")} | odds {one.OddsWith:0.00} with him, {one.OddsWithout:0.00} without, chance {BreakInRules.Chance(one):0.00}, dice {one.Dice:0.00} | {one.Men} men, would lose {one.Losses} | there {one.ArrivalHour:0} h after the start, {one.LordsAhead} before him, food for {Days(one.FoodDays)} days with him, {Days(one.FoodDaysWithout)} without{(one.IsLastStand ? " | last stand" : "")}");
    }

    internal void AddEntry(MobileParty lord, Settlement place, int losses, MobileParty? chaser = null)
    {
        if (_sieges.TryGetValue(place, out Record record)) record.CameIn++;
        CaiLog.Debug($"[siege] {lord.LeaderHero?.Name} {(losses > 0 ? $"breaks into {place.Name} and loses {losses} men" : $"gets into {place.Name}")}, {lord.MemberRoster.TotalManCount} men are with him{(chaser == null ? "" : $" | chased by {chaser.Name}")}");
    }

    internal void AddNoShelter(MobileParty lord, Settlement place, in BreakInCase one, MobileParty chaser) =>
        CaiLog.Debug($"[siege] {lord.LeaderHero?.Name} ({one.Tie}) is chased by {chaser.Name} and finds no way into {place.Name} | odds {one.OddsWith:0.00} with him | {one.Men} men, would lose {one.Losses} | {one.LordsAhead} before him, food for {Days(one.FoodDays)} days with him");

    private static string Days(float days) => days > ManyDays ? "many" : days.ToString("0");

    private static string Describe(BreakInAnswer answer) => answer switch
    {
        BreakInAnswer.Goes => "goes",
        BreakInAnswer.TooManyMen => "too many men",
        BreakInAnswer.TooFewMen => "too few men",
        BreakInAnswer.TooLate => "too late",
        BreakInAnswer.ReliefIsPossible => "no, the place can be saved from outside",
        BreakInAnswer.HoldsAlready => "no, the place holds without him",
        BreakInAnswer.EnoughOthers => "no, enough others",
        BreakInAnswer.TooLittleFood => "no, too little food there",
        BreakInAnswer.TooRisky => "no, too risky for him",
        _ => answer.ToString(),
    };

    internal void AddHelper(MobileParty lord, Settlement place, in ReliefOutlook outlook, float hoursAway, double hour)
    {
        Record record = _sieges[place];
        record.Helpers.Add(lord);
        double after = hour - record.StartHour;
        if (record.Helpers.Count == 1) record.FirstAfter = after;
        if (after <= FirstDayHours) record.OnFirstDay++;
        CaiLog.Debug($"[siege] {lord.LeaderHero?.Name} sets out to help {place.Name} with {outlook.Own:0}, {hoursAway:0} h away, {after:0} h after its start | {outlook.LordsOnTheirWay} on their way with {outlook.OnTheirWay:0}, {outlook.LordsWhoCouldCome} could come with {outlook.CouldCome:0}, besiegers {outlook.Besiegers:0} = x{outlook.Ratio:0.00} of the {outlook.ExpectedBesiegers:0} expected{InsideText(outlook)}{(outlook.LordsTooLate > 0 ? $", {outlook.LordsTooLate} too late with {outlook.TooLate:0}" : "")}");
    }

    // Who is inside counts only when everybody together is strong enough to come out.
    private static string InsideText(in ReliefOutlook outlook) =>
        (outlook.PlayerNear > 0f ? $", you are close by with {outlook.PlayerNear:0}" : "")
        + (outlook.LordsInside > 0 ? $", {outlook.LordsInside} inside with {outlook.Inside:0}" : "")
        + (outlook.Garrison > 0f ? $", garrison {outlook.Garrison:0}" : "")
        + (outlook.Sally > 0f ? $", coming out needs {outlook.Besiegers * Balance.Relief.SallyRatio:0}" : "");

    internal void AddTurnBack(MobileParty leader, Settlement target, Settlement place)
    {
        _turnedBack++;
        if (_sieges.TryGetValue(target, out Record record)) record.IsGivenUp = true;
        CaiLog.Debug($"[siege] {leader.LeaderHero?.Name} gives up {target.Name} to save {place.Name}");
    }

    internal void AddFromGathering(MobileParty leader, Settlement place)
    {
        _stoppedGathering++;
        CaiLog.Debug($"[siege] {leader.LeaderHero?.Name} stops gathering his army to save {place.Name} | {leader.AttachedParties.Count + 1} of {leader.Army.Parties.Count} parties are with him");
    }

    // A battle outside the walls has begun, on land or at sea. A strong fleet breaks a blockade at once: that battle is already over here.
    // Nobody can tell an attack from a sally by the type of a sea battle, the game sets it a moment later (BlockadeBattleEventComponent).
    internal void AddBattle(MapEvent battle, Settlement place, MobileParty? starter, double hour)
    {
        if (!_sieges.TryGetValue(place, out Record record)) return;
        double after = hour - record.StartHour;
        if (battle.IsSiegeAssault && record.Assaults++ == 0)
        {
            record.FirstAssaultAfter = after;
            if (place.IsUnderSiege) AddOdds(place, $"at the first assault after {after:0} h");
        }

        bool isAtSea = battle.IsBlockade || battle.IsBlockadeSallyOut;
        if (!isAtSea && !battle.IsSiegeOutside && !battle.IsSallyOut) return;
        if (record.Battles++ == 0) record.FirstBattleAfter = after;
        CaiLog.Debug($"[siege] {place.Name}: battle outside the walls after {after:0} h{(isAtSea ? ", at sea" : "")}, started by {NameOf(starter)}{(isAtSea && battle.IsFinalized ? ", the blockade is broken at once" : "")} | attacker of the place: {NameOf(place.LastAttackerParty)}");
    }

    // Helpers outside can also join an assault, on the side of the defenders (StartBattleAction.Apply). That is no battle of its own.
    internal void AddFighter(MobileParty lord, MapEvent battle, Settlement place, double hour)
    {
        if (!_sieges.TryGetValue(place, out Record record) || record.IsOver || !record.Helpers.Contains(lord) || !record.Fighters.Add(lord)) return;
        if (record.Fighters.Count == 1) record.FirstFightAfter = hour - record.StartHour;
        if (battle.IsSiegeAssault) record.FightersInAssault++;
    }

    private static string NameOf(MobileParty? party) => party is { IsGarrison: true } ? "the garrison" : party?.LeaderHero?.Name?.ToString() ?? "nobody";

    // The game ends a siege before the place changes hands, so the result is known a moment later. Harvest and Production does it the other
    // way around when nobody is left to defend the place.
    internal void End(Settlement place, double hour)
    {
        if (!_sieges.TryGetValue(place, out Record record) || record.IsOver) return;
        record.IsOver = true;
        record.Hours = hour - record.StartHour;
        record.IsStarving = place.IsStarving;
    }

    // The defenders of an assault gave up without a fight. The place falls in a moment.
    internal void NoteSurrender(Settlement place)
    {
        if (_sieges.TryGetValue(place, out Record record)) record.HasSurrendered = true;
    }

    internal void Fall(Settlement place, double hour)
    {
        End(place, hour);
        Close(place, isFallen: true);
    }

    // Over and not taken: the place held.
    internal void CloseHeld()
    {
        _over.Clear();
        foreach (KeyValuePair<Settlement, Record> siege in _sieges)
        {
            if (siege.Value.IsOver) _over.Add(siege.Key);
        }

        for (int i = 0; i < _over.Count; i++) Close(_over[i], isFallen: false);
    }

    internal void EndDay(bool helpBesieged)
    {
        if (_started == 0) return;
        int over = _ended[0] + _ended[1] + _ended[2];
        CaiLog.Debug($"[sieges] {CampaignTime.Now} | help besieged places: {(helpBesieged ? "on" : "off")} | started {_started}, against much help {_startedAgainstMuchHelp} | going on {_sieges.Count}, over {over}. Set out on the first day: nobody {_ended[0]} (fell {_fallen[0]}), 1 to 4 lords {_ended[1]} (fell {_fallen[1]}), 5 or more {_ended[2]} (fell {_fallen[2]}) | armies turned back {_turnedBack}, stopped gathering to help {_stoppedGathering}");
    }

    private void Close(Settlement place, bool isFallen)
    {
        if (!_sieges.TryGetValue(place, out Record record)) return;
        _sieges.Remove(place);
        int group = record.OnFirstDay == 0 ? 0 : record.OnFirstDay < ManyHelpers ? 1 : 2;
        _ended[group]++;
        if (isFallen) _fallen[group]++;
        string helpers = record.Helpers.Count == 0 ? "nobody came to help" : $"helpers {record.Helpers.Count}, first after {record.FirstAfter:0} h, on the first day {record.OnFirstDay}";
        string battles = record.Battles == 0 ? "no battle outside" : $"battles outside {record.Battles}, first after {record.FirstBattleAfter:0} h";
        string assaults = record.Assaults == 0 ? "no assault" : $"assaults {record.Assaults}, first after {record.FirstAssaultAfter:0} h";
        string fighters = record.Helpers.Count == 0 ? "" : record.Fighters.Count == 0 ? " | no helper fought" : $" | helpers who fought {record.Fighters.Count}, first after {record.FirstFightAfter:0} h, against an assault {record.FightersInAssault}";
        CaiLog.Debug($"[siege] {place.Name} {(isFallen ? record.HasSurrendered ? "surrendered" : "fell" : record.IsGivenUp ? "held, the army turned back" : "held")} after {record.Hours:0} h | {helpers} | {battles} | {assaults}{fighters}{(record.CameIn > 0 ? $" | came in during the siege {record.CameIn}" : "")}{(record.IsStarving ? " | no food left" : "")}");
    }

    private sealed class Record
    {
        internal readonly HashSet<MobileParty> Helpers = new();
        internal readonly HashSet<MobileParty> Fighters = new();
        internal readonly Dictionary<MobileParty, BreakInAnswer> Answers = new();
        internal double StartHour;
        internal double Hours;
        internal double FirstAfter;
        internal double FirstBattleAfter;
        internal double FirstAssaultAfter;
        internal double FirstFightAfter;
        internal int OnFirstDay;
        internal int Battles;
        internal int Assaults;
        internal int FightersInAssault;
        internal int CameIn;
        internal bool IsOver;
        internal bool IsGivenUp;
        internal bool HasSurrendered;
        internal bool IsStarving;
    }
}
