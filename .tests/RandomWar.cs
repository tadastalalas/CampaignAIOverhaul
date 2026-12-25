using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CampaignAIImprovements.Core;
using CampaignAIImprovements.Diagnostics;
using CampaignAIImprovements.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

// A toy war with a map: three realms, marches, sieges, relief battles, recruiting. The scores follow the game's formulas
// (DefaultTargetScoreCalculatingModel, AiMilitaryBehavior) without its details. It shows whether all rules work together: no errors,
// wars go on, places hold longer, nobody runs back and forth. It says nothing about exact numbers in the real game.
internal static partial class Program
{
    private const float TownDistance = 50f;
    private const float WaitingRadius = 3f;
    private const int ArmyDice = 150; // the lords of a realm decide 84 times a day

    // As in the second in-game test: 21 lords per realm, armies of up to 15 parties with about 1700 men.
    private const int LordsPerRealm = 21;
    private const int PartyRoom = 140;
    private const int MaxCalled = 14;

    private const int SoonDays = 30;

    private static Dictionary<object, (float X, float Y)> _positions;
    private static Dictionary<MobileParty, double> _restsUntil;
    private static Dictionary<Army, double> _calledAt;
    private static Dictionary<Settlement, double> _siegeEnds, _captures;
    private static Dictionary<MobileParty, int> _idleHours;
    private static List<Settlement> _forts;
    private static List<MobileParty> _lords;
    private static Random _dice;

    private sealed class WarResult
    {
        internal int Sieges, Fell, Broken, TurnedBack, StoppedGathering, Repeated, Armies, LostSoon, EnoughHelp, FellWithEnoughHelp, Orders, Unfinished;
        internal string Text => $"{Sieges} sieges by {Armies} armies: {Fell} places fell, {LostSoon} of them again within {SoonDays} days, {Broken} sieges broken by help, {TurnedBack} armies turned back, {StoppedGathering} stopped gathering to help"
                                + $" | enough help nearby {EnoughHelp}, {FellWithEnoughHelp} of them fell | {Unfinished * 100 / Orders}% of {Orders} orders left unfinished";
    }

    private static void RandomWar()
    {
        Dictionary<string, WarResult> results = new();
        foreach ((string name, bool help, bool wars, bool recover) in new[] { ("part 3 off", false, false, false), ("help only", true, false, false), ("all on", true, true, true) })
        {
            WarResult sum = new();
            for (int seed = 1; seed <= 12; seed++)
            {
                Reset();
                (ModSettings.HelpBesieged, ModSettings.OneWarAtATime, ModSettings.RecoverFirst) = (help, wars, recover);
                WarResult one = PlayWar(seed, days: 200);
                sum.Sieges += one.Sieges; sum.Fell += one.Fell; sum.Broken += one.Broken; sum.TurnedBack += one.TurnedBack; sum.Repeated += one.Repeated; sum.Armies += one.Armies; sum.LostSoon += one.LostSoon;
                ReadLog(sum);
                True(CaiLog.Errors.Count == 0, $"{name}, war {seed}: no errors {string.Join("; ", CaiLog.Errors.Take(1))}");
            }

            results[name] = sum;
            Console.WriteLine($"toy war, {name,-10}: {sum.Text}");
        }

        DistanceHelper_Way(null);
        WarResult off = results["part 3 off"], on = results["all on"];
        True(on.Fell > off.Fell / 5 && on.Sieges > off.Sieges / 3, "wars do not freeze: places are still besieged and taken");
        True((float)on.Fell / on.Sieges < 0.8f * off.Fell / off.Sieges, "clearly fewer of the sieges succeed");
        True((float)on.LostSoon / on.Fell < 0.8f * off.LostSoon / off.Fell, "clearly fewer conquests are lost again soon");
        True(on.Repeated == 0, "no army leaves three sieges within a week");
        True(on.FellWithEnoughHelp <= on.EnoughHelp / 10 && off.FellWithEnoughHelp > off.EnoughHelp / 5, "where enough lords are nearby, the place holds");
        True((float)on.Unfinished / on.Orders < 1.2f * off.Unfinished / off.Orders, "lords do not change their mind more often");
    }

    // Reads the mod's own log: what could have come when a siege began, and how it ended. That also tests the log.
    private static void ReadLog(WarResult sum)
    {
        Dictionary<string, bool> enough = new();
        foreach (string line in CaiLog.Lines.Where(l => l.StartsWith("[siege] ")))
        {
            if (line.Contains("stops gathering")) sum.StoppedGathering++;
            Match start = Regex.Match(line, @"^\[siege\] (.+?) \(.+?\) besieged by .* = x(\d+)[.,](\d\d) of"), end = Regex.Match(line, @"^\[siege\] (.+?) (fell|held).* after \d+ h");
            if (start.Success) enough[start.Groups[1].Value] = int.Parse(start.Groups[2].Value + start.Groups[3].Value) >= Balance.Relief.EnoughRatio * 100f;
            if (!end.Success || !enough.TryGetValue(end.Groups[1].Value, out bool isEnough) || !isEnough) continue;
            sum.EnoughHelp++;
            if (end.Groups[2].Value == "fell") sum.FellWithEnoughHelp++;
        }

        List<string> totals = CaiLog.Lines.Where(l => l.StartsWith("[orders]")).ToList();
        sum.Orders += Sum(totals, "orders ended ");
        sum.Unfinished += Sum(totals, "left unfinished ");
    }

    private static void DistanceHelper_Way(Func<MobileParty, Settlement, float> way) => Helpers.DistanceHelper.Way = way;

    private static WarResult PlayWar(int seed, int days)
    {
        _dice = new Random(seed);
        _positions = new Dictionary<object, (float X, float Y)>();
        _restsUntil = new Dictionary<MobileParty, double>();
        _calledAt = new Dictionary<Army, double>();
        _siegeEnds = new Dictionary<Settlement, double>();
        _captures = new Dictionary<Settlement, double>();
        _idleHours = new Dictionary<MobileParty, int>();
        DistanceHelper_Way((party, place) => Way(party, place));
        Kingdom north = Realm("North");
        north.Enemies.Add(Them);
        Them.Enemies.Add(north);
        Kingdom[] realms = { Us, Them, north };
        BuildMap(realms);

        WarResult result = new();
        Dictionary<MobileParty, List<double>> turns = new();
        CaiTargetScoreCalculatingModel model = new();
        model.Initialize(new WarScores());
        for (int hour = 0; hour < days * 24; hour++)
        {
            Wait(1);
            foreach (Kingdom realm in realms) realm.CurrentTotalStrength = realm.WarPartyComponents.Sum(c => c.MobileParty.Party.EstimatedStrength) + realm.Fiefs.Sum(f => Garrison(f.Settlement));
            _watcher.HourlyTick();
            if (hour % 24 == 0)
            {
                _keeper.DailyTick();
                _castles.DailyTick();
                _watcher.DailyTick();
                foreach (MobileParty lord in _lords.Where(l => l.BesiegedSettlement == null)) Recruited(lord, 3); // on his way through the villages
            }

            for (int i = 0; i < _lords.Count; i++)
            {
                MobileParty lord = _lords[i];
                if (lord.Army != null && lord.Army.LeaderParty != lord) { _keeper.AiHourlyTick(lord, new PartyThinkParams()); continue; }
                Settlement besieged = lord.BesiegedSettlement;
                if ((hour + i) % (lord.Army != null ? 3 : 6) == 0 && !lord.Ai.IsDisabled) ThinkInWar(lord, model, result);
                else _keeper.TickPartialHourlyAi(lord);
                _watcher.TickPartialHourlyAi(lord);
                if (besieged != null && lord.BesiegedSettlement == null)
                {
                    if (!turns.TryGetValue(lord, out List<double> times)) turns[lord] = times = new List<double>();
                    times.Add(CampaignTime.Hour);
                    if (lord.DefaultBehavior == AiBehavior.DefendSettlement) result.TurnedBack++;
                    if (times.Count(t => CampaignTime.Hour - t < 7 * 24) > 2) result.Repeated++;
                    _siegeEnds.Remove(besieged);
                }

                March(lord);
            }

            foreach (Settlement place in _forts) TickPlace(place, result);
        }

        return result;
    }

    private static void BuildMap(Kingdom[] realms)
    {
        _forts = new List<Settlement>();
        _lords = new List<MobileParty>();
        for (int r = 0; r < realms.Length; r++)
        {
            (float X, float Y) middle = (150f * MathF.Cos(r * 2.094f), 150f * MathF.Sin(r * 2.094f));
            for (int i = 0; i < 8; i++)
            {
                Settlement place = Fort($"{realms[r].Name} {i}", realms[r], isTown: i % 3 == 0);
                place.Worth = place.IsTown ? 250f : 100f;
                _positions[place] = (middle.X + _dice.Next(-110, 111), middle.Y + _dice.Next(-110, 111));
                place.Town.GarrisonParty = Guards(realms[r], (Recruit, 200, 0));
                ((MBList<Town>)realms[r].Fiefs).Add(place.Town);
                _forts.Add(place);
            }

            for (int i = 0; i < LordsPerRealm; i++)
            {
                MobileParty lord = Lord(realms[r]);
                lord.LeaderHero.Name = $"{realms[r].Name} lord {i}";
                lord.Party.PartySizeLimit = PartyRoom;
                SetMen(lord, PartyRoom);
                lord.LeaderHero.Valor = _dice.Next(-1, 2);
                lord.LeaderHero.Honor = _dice.Next(-1, 2);
                lord.LeaderHero.Calculating = _dice.Next(-1, 2);
                _positions[lord] = _positions[_forts[_forts.Count - 1 - i % 8]];
                ((MBList<Clan>)realms[r].Clans).Add(lord.LeaderHero.Clan);
                if (i < 8) Give(_forts[_forts.Count - 1 - i], lord.LeaderHero.Clan);
                _lords.Add(lord);
            }
        }

        foreach (Settlement place in _forts) place.Town.Neighbors.AddRange(_forts.Where(f => f != place).OrderBy(f => Distance(_positions[f], _positions[place])).Take(5));
    }

    private static void Give(Settlement place, Clan clan)
    {
        ((MBList<Town>)place.OwnerClan.Fiefs).Remove(place.Town);
        place.OwnerClan = clan;
        ((MBList<Town>)clan.Fiefs).Add(place.Town);
    }

    // Which options the game would offer, and what it does with the best one.
    private static void ThinkInWar(MobileParty lord, CaiTargetScoreCalculatingModel model, WarResult result)
    {
        List<(AIBehaviorData, float)> options = new();
        float full = lord.Army == null ? Full(lord) : lord.Army.Parties.Average(Full);
        float strength = lord.Army == null ? LordParties.StrengthOf(lord) : lord.Army.Parties.Sum(p => p.Party.EstimatedStrength); // GetTotalLandStrengthWithFollowers
        foreach (Settlement place in _forts)
        {
            float way = Way(lord, place);
            if (place.MapFaction == lord.MapFaction)
            {
                if (place.IsUnderSiege) options.Add(Defend(place, model.GetTargetScoreForFaction(place, Army.ArmyTypes.Defender, lord, strength) * (0.1f + 1.15f * Math.Max(0f, 1f - way / HourOfMarch / 192f)) * MathF.Sqrt(full)));
                else options.Add(Visit(place, (0.3f + (full < 0.6f ? 4f * (1f - full) : 0f)) * TownDistance / (TownDistance + way)));
                if (lord.Army == null && !place.IsUnderSiege) options.Add(Patrol(place, 1.44f + (float)_dice.NextDouble() * 1.5f));
                continue;
            }

            float border = place.Town.Neighbors.Count(n => n.MapFaction == lord.MapFaction) / 5f;
            if (border <= 0f || (place.IsUnderSiege && lord.BesiegedSettlement != place) || !lord.MapFaction.IsAtWarWith(place.MapFaction)) continue;
            if (lord.Army != null) options.Add(Siege(place, model.GetTargetScoreForFaction(place, Army.ArmyTypes.Besieger, lord, strength) * border * full));
        }

        MBList<MobileParty> members = null;
        if (lord.Army == null && full > 0.6f && _dice.Next(ArmyDice) == 0 && ((Kingdom)lord.MapFaction).Armies.Count == 0)
        {
            MobileParty[] possible = _lords.Where(l => l != lord && l.MapFaction == lord.MapFaction && l.Army == null && Full(l) > 0.6f && !l.Ai.IsDisabled).Take(MaxCalled).ToArray();
            if (possible.Length > 3 && CallArmy(lord, possible, out members))
            {
                float together = strength + members.Sum(m => m.Party.EstimatedStrength);
                foreach (Settlement place in _forts.Where(p => p.MapFaction != lord.MapFaction && !p.IsUnderSiege && p.Town.Neighbors.Any(n => n.MapFaction == lord.MapFaction)))
                {
                    options.Add(Siege(place, model.GetTargetScoreForFaction(place, Army.ArmyTypes.Besieger, lord, together) * 0.5f, army: true));
                }
            }
        }

        Think(lord, options.ToArray());
        if (members == null || lord.Army == null || !lord.Army.Waiting) return;
        ((MBList<Army>)((Kingdom)lord.MapFaction).Armies).Add(lord.Army);
        ((MBList<MobileParty>)lord.Army.Parties).Add(lord);
        foreach (MobileParty member in members) { member.Army = lord.Army; ((MBList<MobileParty>)lord.Army.Parties).Add(member); Leave(member); }
        _watcher.OnArmyCreated(lord.Army);
        _calledAt[lord.Army] = CampaignTime.Hour;
        result.Armies++;
    }

    // Everybody follows the leader and joins him when they meet. Army.IsWaitingForArmyMembers: the army is complete with 90% of its
    // strength, after three days with 75%, and with less every hour after that.
    private static void Gather(Army army)
    {
        MobileParty leader = army.LeaderParty;
        foreach (MobileParty member in army.Parties.Where(p => p != leader && p.AttachedTo == null).ToList())
        {
            Step(member, _positions[leader]);
            if (Distance(_positions[member], _positions[leader]) <= WaitingRadius) ((MBList<MobileParty>)leader.AttachedParties).Add(member);
        }

        double late = CampaignTime.Hour - _calledAt[army] - 72;
        if (army.Waiting && army.EstimatedStrength / army.Parties.Sum(p => p.Party.EstimatedStrength) > (late < 0 ? 0.9 : 0.75 - late * 0.01)) army.Waiting = false;
    }

    private static void Step(MobileParty party, (float X, float Y) to)
    {
        (float X, float Y) from = _positions[party];
        float way = Distance(from, to), step = Math.Min(way, HourOfMarch);
        if (way > 0f) _positions[party] = (from.X + (to.X - from.X) * step / way, from.Y + (to.Y - from.Y) * step / way);
    }

    private static void March(MobileParty lord)
    {
        if (lord.Ai.IsDisabled && CampaignTime.Hour >= _restsUntil[lord]) lord.Ai.IsDisabled = false;
        if (lord.Army != null) Gather(lord.Army);

        // Army.CheckInactivity
        if (lord.Army is { Waiting: false })
        {
            bool isIdle = lord.DefaultBehavior is not (AiBehavior.BesiegeSettlement or AiBehavior.DefendSettlement) && !lord.Ai.IsDisabled;
            _idleHours[lord] = isIdle ? (_idleHours.TryGetValue(lord, out int hours) ? hours : 0) + 1 : 0;
            if (_idleHours[lord] > 48) { Disband(lord); return; }
        }

        if (lord.BesiegedSettlement != null || lord.TargetSettlement == null || lord.CurrentSettlement == lord.TargetSettlement) return;
        Settlement place = lord.TargetSettlement;
        Step(lord, _positions[place]);
        if (Distance(_positions[lord], _positions[place]) > 0.1f) return;
        if (lord.DefaultBehavior == AiBehavior.BesiegeSettlement && !place.IsUnderSiege && place.MapFaction != lord.MapFaction)
        {
            Besiege(place, lord);
            _siegeEnds[place] = CampaignTime.Hour + _dice.Next(55, 100);
        }
        else if (lord.DefaultBehavior == AiBehavior.GoToSettlement && place.MapFaction == lord.MapFaction && !place.IsUnderSiege)
        {
            Enter(lord, place);
            foreach (MobileParty party in lord.Army?.Parties ?? Enumerable.Repeat(lord, 1)) Recruited(party, 15);
        }
    }

    private static void Recruited(MobileParty party, int men) => SetMen(party, Math.Min(party.Party.PartySizeLimit, party.MemberRoster.TotalManCount + men));

    // Relief battles and captures.
    private static void TickPlace(Settlement place, WarResult result)
    {
        if (!place.IsUnderSiege) return;
        MobileParty leader = place.SiegeEvent.BesiegerCamp.LeaderParty;

        // The siege engines on the walls: nobody dies before hour 40, by hour 60 it is a fifth of the besiegers.
        if ((int)Math.Round(place.SiegeEvent.SiegeStartTime.ElapsedHoursUntilNow) is 40 or 45 or 50 or 55) foreach (MobileParty party in leader.BesiegerCamp.Parties) SetMen(party, party.MemberRoster.TotalManCount * 19 / 20);
        List<MobileParty> helpers = _lords.Where(l => LordParties.IsLedByLord(l) && Reliefs.IsHeadingTo(l, place) && Way(l, place) <= WaitingRadius).ToList();
        float besiegers = leader.BesiegerCamp.Parties.Sum(p => p.Party.EstimatedStrength);
        if (_siegeEnds.TryGetValue(place, out double end) && CampaignTime.Hour >= end) result.Sieges++;
        else if (helpers.Sum(LordParties.StrengthOf) >= besiegers * 1.2f) { result.Sieges++; result.Broken++; Beat(leader, helpers); return; }
        else return;

        result.Fell++;
        if (_captures.TryGetValue(place, out double before) && CampaignTime.Hour - before < SoonDays * 24) result.LostSoon++;
        _captures[place] = CampaignTime.Hour;
        _siegeEnds.Remove(place);
        List<MobileParty> attackers = leader.BesiegerCamp.Parties.ToList();
        foreach (MobileParty party in attackers) SetMen(party, Math.Max(20, party.MemberRoster.TotalManCount * 3 / 4));
        Kingdom loser = (Kingdom)place.MapFaction, winner = (Kingdom)leader.MapFaction;
        leader.BesiegerCamp = null;
        ((MBList<Town>)loser.Fiefs).Remove(place.Town);
        ((MBList<Town>)winner.Fiefs).Add(place.Town);
        Clan owner = place.OwnerClan;
        Capture(place, leader, byGame: 0);
        place.OwnerClan = owner; // Capture gives it to the crown
        Give(place, leader.LeaderHero.Clan);
        _watcher.OnSettlementOwnerChanged(place, true, winner.Leader, loser.Leader, leader.LeaderHero, TaleWorlds.CampaignSystem.Actions.ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege);
        leader.Ai.IsDisabled = true; // KingdomManager.SiegeCompleted: 10 hours
        _restsUntil[leader] = CampaignTime.Hour + 10;
    }

    private static void Beat(MobileParty leader, List<MobileParty> helpers)
    {
        Settlement place = leader.BesiegedSettlement;
        List<MobileParty> beaten = leader.BesiegerCamp.Parties.ToList();
        leader.BesiegerCamp = null;
        _siegeEnds.Remove(place);
        place.LastAttackerParty = null;
        foreach (MobileParty party in beaten) SetMen(party, 25);
        if (leader.Army != null) Disband(leader);
        foreach (MobileParty lord in helpers)
        {
            foreach (MobileParty party in lord.AttachedParties.Append(lord)) SetMen(party, Math.Max(10, party.MemberRoster.TotalManCount * 3 / 4));
        }
    }

    private static void Disband(MobileParty leader)
    {
        ((MBList<Army>)((Kingdom)leader.MapFaction).Armies).Remove(leader.Army);
        foreach (MobileParty party in leader.Army.Parties.ToList())
        {
            if (party.AttachedTo != null) _positions[party] = _positions[leader];
            party.Army = null;
            Set(party, AiBehavior.Hold, null, false);
        }

        ((MBList<MobileParty>)leader.AttachedParties).Clear();
        _idleHours.Remove(leader);
    }

    private static float Full(MobileParty lord) => lord.MemberRoster.TotalManCount / (float)lord.Party.PartySizeLimit;

    private static float Way(MobileParty lord, Settlement place) => Distance(_positions[lord.AttachedTo ?? lord], _positions[place]);

    private static float Distance((float X, float Y) a, (float X, float Y) b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    // The parts of DefaultTargetScoreCalculatingModel that matter here.
    private sealed class WarScores : FixedScores
    {
        public override float GetTargetScoreForFaction(Settlement place, Army.ArmyTypes missionType, MobileParty lord, float ourStrength)
        {
            float near = MBMath.Map((5f * TownDistance - Way(lord, place)) / TownDistance, 0f, 5f, 0.9f, 10f), worth = place.IsTown ? 2.6f : 1.9f, order = lord.TargetSettlement == place ? 1.3f : 1f;
            if (missionType == Army.ArmyTypes.Besieger)
            {
                float defenders = Garrison(place) * 1.5f;
                if (place.SiegeEvent == null && ourStrength < defenders * 2f) return 0f;
                return Math.Min(2f, ourStrength / defenders) * worth * 0.8f * near * (lord.BesiegedSettlement == place ? 4f : order);
            }

            float besiegers = place.SiegeEvent.BesiegerCamp.Parties.Sum(p => p.Party.EstimatedStrength);
            float others = lord.MapFaction.WarPartyComponents.Select(c => c.MobileParty).Where(p => p != lord && LordParties.IsLedByLord(p) && Reliefs.IsHeadingTo(p, place)).Sum(LordParties.StrengthOf);
            float limit = Math.Max(100f, besiegers) * 1.1f, power = (ourStrength + others) / besiegers;
            if (ourStrength + others < limit) power *= 0.9f;
            if (others > limit * 1.75f) power *= 0.25f;
            if (ourStrength < besiegers) power *= MathF.Pow(ourStrength / besiegers, 0.25f);
            return Math.Min(2f, power) * worth * 1.75f * near * order;
        }
    }
}
