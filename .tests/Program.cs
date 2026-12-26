using System;
using System.Collections.Generic;
using System.Linq;
using CampaignAIOverhaul.Behaviors;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

internal static partial class Program
{
    private static int _failed;
    private static int _passed;
    private static GoalKeeper _keeper;
    private static CastleKeeper _castles = new();

    private static readonly Kingdom Us = new() { Name = "Us" };
    private static readonly Kingdom Them = new() { Name = "Them" };

    private static int Main()
    {
        Us.Enemies.Add(Them);
        Them.Enemies.Add(Us);

        Run("patrol is kept against a better patrol, then free after 3 days", () =>
        {
            Settlement a = Town("A"), b = Town("B");
            MobileParty p = Lord();
            Think(p, Patrol(a, 1.6f), Patrol(b, 1.5f));
            Is(p, AiBehavior.PatrolAroundPoint, a);
            for (int i = 0; i < 11; i++) { Wait(6); Think(p, Patrol(a, 1.5f), Patrol(b, 1.9f)); Is(p, AiBehavior.PatrolAroundPoint, a); }
            Wait(24);
            Think(p, Patrol(a, 1.5f), Patrol(b, 1.9f));
            Is(p, AiBehavior.PatrolAroundPoint, b);
        });

        Run("setting off: the game flips as before", () =>
        {
            ModSettings.KeepGoals = false;
            Settlement a = Town("A"), b = Town("B");
            MobileParty p = Lord();
            Think(p, Patrol(a, 1.6f), Patrol(b, 1.5f));
            Wait(6);
            Think(p, Patrol(a, 1.5f), Patrol(b, 1.9f));
            Is(p, AiBehavior.PatrolAroundPoint, b);
            True(CaiLog.Lines.Any(l => l.Contains("left unfinished") && l.Contains("game's choice")), "change is logged");
        });

        Run("a visit is kept until he arrives, then he is free", () =>
        {
            Settlement a = Village("A"), b = Village("B");
            MobileParty p = Lord();
            Think(p, Visit(a, 2f), Visit(b, 1f));
            Wait(6);
            Think(p, Visit(a, 1.5f), Visit(b, 2.9f));
            Is(p, AiBehavior.GoToSettlement, a);
            EnterVillage(p, a);
            Is(p, AiBehavior.Hold, null);
            Wait(1);
            Think(p, Visit(a, 0.5f), Visit(b, 0.6f));
            Is(p, AiBehavior.GoToSettlement, b);
            True(CaiLog.Lines.Any(l => l.Contains("visit A -> no order | finished")), "arrival counts as finished");
        });

        Run("a visit is dropped for something twice as good", () =>
        {
            Settlement a = Village("A"), b = Village("B");
            MobileParty p = Lord();
            Think(p, Visit(a, 2f), Visit(b, 1f));
            Wait(6);
            Think(p, Visit(a, 1.5f), Visit(b, 3.1f));
            Is(p, AiBehavior.GoToSettlement, b);
        });

        Run("patrol: a much better visit is an errand, he finishes it and comes back", () =>
        {
            Settlement a = Town("A"), v = Village("V"), c = Town("C");
            MobileParty p = Lord();
            Think(p, Patrol(a, 1.6f), Visit(v, 1f), Patrol(c, 1.5f));
            Wait(6);
            Think(p, Patrol(a, 1.6f), Visit(v, 3.5f), Patrol(c, 1.5f));
            Is(p, AiBehavior.GoToSettlement, v);
            Wait(6);
            Think(p, Patrol(a, 1.6f), Visit(v, 1.7f), Patrol(c, 2.5f)); // the visit got worse: still finished first
            Is(p, AiBehavior.GoToSettlement, v);
            EnterVillage(p, v);
            Wait(1);
            Think(p, Patrol(a, 1.6f), Visit(v, 0.3f), Patrol(c, 2.5f));
            Is(p, AiBehavior.PatrolAroundPoint, a);
        });

        Run("raid: only an urgent need sends him into a town, then the raid goes on", () =>
        {
            Settlement r = Village("R", Them), t = Town("T"), r2 = Village("R2", Them);
            MobileParty p = Lord();
            Think(p, Raid(r, 2f), Visit(t, 1f));
            Wait(6);
            Think(p, Raid(r, 2f), Visit(t, 20f));
            Is(p, AiBehavior.RaidSettlement, r);
            p.Food = 10f; // two days
            Wait(6);
            Think(p, Raid(r, 2f), Visit(t, 20f), Raid(r2, 3f));
            Is(p, AiBehavior.GoToSettlement, t);
            p.CurrentSettlement = t;
            _keeper.OnSettlementEntered(p, t, p.LeaderHero);
            p.Food = 100f;
            Wait(6);
            Think(p, Raid(r, 2f), Visit(t, 5f), Raid(r2, 3f));
            Is(p, AiBehavior.RaidSettlement, r);
        });

        Run("raid: food runs out on both, the urgent errand may change its target", () =>
        {
            Settlement r = Village("R", Them), t = Town("T"), u = Town("U");
            MobileParty p = Lord();
            Think(p, Raid(r, 2f));
            p.Food = 10f;
            Wait(6);
            Think(p, Raid(r, 2f), Visit(t, 20f));
            Is(p, AiBehavior.GoToSettlement, t);
            Wait(6);
            Think(p, Raid(r, 2f), Visit(t, 20f), Visit(u, 30f));
            Is(p, AiBehavior.GoToSettlement, t); // not clearly better: no turning around
            Wait(6);
            Think(p, Raid(r, 2f), Visit(t, 20f), Visit(u, 41f));
            Is(p, AiBehavior.GoToSettlement, u);
            p.CurrentSettlement = u;
            _keeper.OnSettlementEntered(p, u, p.LeaderHero);
            p.Food = 100f;
            Wait(6);
            Think(p, Raid(r, 2f), Visit(u, 5f));
            Is(p, AiBehavior.RaidSettlement, r);
        });

        Run("in need he does not ride back and forth between two places", () =>
        {
            Settlement a = Village("A"), b = Village("B"), castle = Town("C");
            castle.IsCastle = true;
            Stock(a, 100);
            Stock(b, 100);
            MobileParty p = Lord();
            p.Food = 10f; // two days
            Think(p, Visit(a, 2f), Visit(b, 1.9f));
            for (int i = 0; i < 4; i++) { Wait(1); Think(p, Visit(a, 2f), Visit(b, 3.9f)); Is(p, AiBehavior.GoToSettlement, a); }
            Stock(a, -100); // sold out: B still has some
            Wait(1);
            Think(p, Visit(a, 2f), Visit(b, 2.1f));
            Is(p, AiBehavior.GoToSettlement, b);
            Stock(b, -90); // 10 left, he eats 15 in three days. Neither helps
            Wait(1);
            Think(p, Visit(a, 2.2f), Visit(b, 2f), Visit(castle, 3f));
            Is(p, AiBehavior.GoToSettlement, b);
            Wait(1);
            Think(p, Visit(a, 4.1f), Visit(b, 2f));
            Is(p, AiBehavior.GoToSettlement, a);
        });

        Run("in need at sea: another port only when it is clearly better", () =>
        {
            Settlement a = Town("A"), b = Town("B");
            a.Town = new Town { Settlement = a };
            b.Town = new Town { Settlement = b };
            Stock(a, 100);
            Stock(b, 100);
            MobileParty p = Lord();
            p.Food = 10f;
            Think(p, Visit(a, 2f));
            p.IsCurrentlyAtSea = true;
            Wait(6);
            Think(p, Visit(a, 2f), Visit(b, 3f));
            Is(p, AiBehavior.GoToSettlement, a);
            Wait(6);
            Think(p, Visit(a, 2f), Visit(b, 5f));
            Is(p, AiBehavior.GoToSettlement, b);
        });

        Run("with many wounded he leaves a village for a town at once, but not a town for a town", () =>
        {
            Settlement v = Village("V"), a = Town("A"), b = Town("B");
            MobileParty p = Lord();
            p.MemberRoster.AddToCounts(new CharacterObject(), 100, woundedCount: 50);
            Think(p, Visit(v, 2f));
            Wait(6);
            Think(p, Visit(v, 2f), Visit(a, 2.1f));
            Is(p, AiBehavior.GoToSettlement, a);
            Wait(6);
            Think(p, Visit(v, 1f), Visit(a, 2f), Visit(b, 3f));
            Is(p, AiBehavior.GoToSettlement, a);
        });

        Run("raid is over when the village is looted", () =>
        {
            Settlement r = Village("R", Them), t = Town("T");
            MobileParty p = Lord();
            Think(p, Raid(r, 2f));
            r.Village.VillageState = TaleWorlds.CampaignSystem.Settlements.Village.VillageStates.Looted;
            Wait(6);
            Think(p, Visit(t, 0.4f));
            Is(p, AiBehavior.GoToSettlement, t);
            True(CaiLog.Lines.Any(l => l.Contains("raid R -> visit T | finished")), "logged as finished");
        });

        Run("an army keeps the target it was called for", () =>
        {
            Settlement x = Town("X", Them), y = Town("Y", Them), home = Town("H");
            MobileParty p = Lord();
            Think(p, Patrol(home, 1.6f));
            Wait(6);
            Think(p, Patrol(home, 1.6f), Siege(x, 10f, army: true), Siege(y, 9f, army: true));
            True(p.Army != null, "army called");
            for (int i = 0; i < 10; i++) { Wait(3); Think(p, Siege(x, 5f), Siege(y, 12f)); Is(p, AiBehavior.GoToPoint, null); }
            p.Army.Waiting = false;
            Wait(3);
            Think(p, Siege(x, 8f), Siege(y, 15f));
            Is(p, AiBehavior.BesiegeSettlement, x);
            Wait(3);
            Think(p, Siege(x, 7f), Siege(y, 15f));
            Is(p, AiBehavior.BesiegeSettlement, y); // more than twice as good
        });

        Run("an army too weak for its target picks another one", () =>
        {
            Settlement x = Town("X", Them), y = Town("Y", Them);
            MobileParty p = Lord();
            Think(p, Siege(x, 10f, army: true));
            p.Army.Waiting = false;
            Wait(3);
            Think(p, Siege(x, 0f), Siege(y, 3f));
            Is(p, AiBehavior.BesiegeSettlement, y);
        });

        Run("at the walls the game decides alone", () =>
        {
            Settlement x = Town("X", Them), y = Town("Y", Them);
            MobileParty p = Lord();
            Think(p, Siege(x, 10f));
            p.BesiegedSettlement = x;
            Wait(6);
            Think(p, Siege(x, 10f), Siege(y, 11f));
            Is(p, AiBehavior.BesiegeSettlement, y);
        });

        Run("own castle besieged pulls him away, a stranger's only when twice as good", () =>
        {
            Settlement x = Town("X", Them), mine = Town("Mine"), theirs = Town("Friend");
            MobileParty p = Lord();
            mine.OwnerClan = p.LeaderHero.Clan;
            mine.IsUnderSiege = theirs.IsUnderSiege = true;
            MobileParty enemy = Lord(Them);
            mine.LastAttackerParty = theirs.LastAttackerParty = enemy;
            Think(p, Siege(x, 10f));
            Wait(6);
            Think(p, Siege(x, 10f), Defend(theirs, 12f));
            Is(p, AiBehavior.BesiegeSettlement, x);
            Wait(6);
            Think(p, Siege(x, 10f), Defend(theirs, 12f), Defend(mine, 11f));
            Is(p, AiBehavior.DefendSettlement, mine);
        });

        Run("war duty beats a visit and a patrol at once", () =>
        {
            Settlement a = Town("A"), z = Village("Z");
            z.LastAttackerParty = Lord(Them);
            MobileParty p = Lord();
            Think(p, Patrol(a, 1.6f));
            Wait(6);
            Think(p, Patrol(a, 1.6f), Defend(z, 1.7f));
            Is(p, AiBehavior.DefendSettlement, z);
        });

        Run("at sea he finishes the crossing, but not with failing ships or without food", () =>
        {
            Settlement a = Town("A"), b = Town("B"), x = Town("X", Them);
            MobileParty p = Lord();
            Think(p, Visit(a, 2f));
            p.IsCurrentlyAtSea = true;
            Wait(6);
            Think(p, Visit(a, 2f), Visit(b, 30f), Siege(x, 50f), Chase(3f));
            Is(p, AiBehavior.GoToSettlement, a);
            Wait(6);
            Think(p, Visit(a, 1.5f), Visit(b, 30f), Shore(1.8f)); // Shore is not the best, but the only one allowed
            Is(p, AiBehavior.MoveToNearestLandOrPort, null);
            p.IsCurrentlyAtSea = false;
            Wait(6);
            Think(p, Visit(a, 1.5f), Visit(b, 2.9f));
            Is(p, AiBehavior.GoToSettlement, a);
        });

        Run("took too long: free, and no new goal for the same order", () =>
        {
            Settlement a = Town("A"), b = Town("B");
            a.Distance = 33.6f; // 10 hours: allowed 2 x 10 + 12 = 32
            MobileParty p = Lord();
            Think(p, Visit(a, 2f), Visit(b, 1f));
            for (int i = 0; i < 6; i++) { Wait(6); Think(p, Visit(a, 2f), Visit(b, 2.2f)); Is(p, AiBehavior.GoToSettlement, a); }
            Wait(6);
            Think(p, Visit(a, 2f), Visit(b, 1f)); // over: the game picks A again
            Is(p, AiBehavior.GoToSettlement, a);
            Wait(6);
            Think(p, Visit(a, 2f), Visit(b, 2.2f));
            Is(p, AiBehavior.GoToSettlement, b);
        });

        Run("an order of another mod is left alone and not continued", () =>
        {
            Settlement x = Town("X", Them), a = Town("A"), b = Town("B");
            MobileParty p = Lord();
            Think(p, Visit(a, 2f));
            Wait(6);
            p.DefaultBehavior = AiBehavior.BesiegeSettlement;
            p.TargetSettlement = x;
            ThinkDirected(p, Visit(b, 5f), Siege(x, 6f));
            Is(p, AiBehavior.BesiegeSettlement, x);
            Wait(6);
            ThinkDirected(p, Visit(b, 9f), Siege(x, 6f));
            Is(p, AiBehavior.BesiegeSettlement, x);
            Wait(6);
            Think(p, Siege(x, 6f), Visit(b, 7f)); // released
            Is(p, AiBehavior.GoToSettlement, b);
        });

        Run("character: calculating lords need more, impulsive ones less", () =>
        {
            foreach ((int level, float score, bool moves) in new[] { (2, 2.6f, false), (2, 2.8f, true), (1, 2.2f, false), (1, 2.4f, true), (-1, 1.6f, false), (-1, 1.8f, true), (-2, 1.2f, false), (-2, 1.4f, true) })
            {
                Settlement a = Village("A"), b = Village("B");
                MobileParty p = Lord();
                p.LeaderHero.Calculating = level;
                Think(p, Visit(a, 1f));
                Wait(6);
                Think(p, Visit(a, 1f), Visit(b, score));
                Is(p, AiBehavior.GoToSettlement, moves ? b : a);
            }
        });

        Run("character: brave lords chase from a patrol, cautious ones hesitate", () =>
        {
            foreach ((int level, float score, bool moves) in new[] { (0, 1.01f, true), (2, 1.01f, true), (-1, 1.1f, false), (-1, 1.2f, true), (-2, 1.3f, false), (-2, 1.4f, true) })
            {
                Settlement a = Town("A");
                MobileParty p = Lord();
                p.LeaderHero.Valor = level;
                Think(p, Patrol(a, 1f));
                Wait(6);
                Think(p, Patrol(a, 1f), Chase(score));
                Is(p, moves ? AiBehavior.GoAroundParty : AiBehavior.PatrolAroundPoint, moves ? null : a);
                Wait(6);
                Think(p, Patrol(a, 1f), Patrol(Town("B"), 1.3f));
                Is(p, AiBehavior.PatrolAroundPoint, a);
            }
        });

        Run("the player's clan, quest parties and army members are never touched", () =>
        {
            foreach (Action<MobileParty> change in new Action<MobileParty>[]
            {
                p => p.ActualClan = p.LeaderHero.Clan = Clan.PlayerClan,
                p => p.IsCurrentlyUsedByAQuest = true,
                p => p.IsDisbanding = true,
                p => p.Army = new Army { LeaderParty = Lord(), Waiting = false },
            })
            {
                Settlement a = Town("A"), b = Town("B");
                MobileParty p = Lord();
                change(p);
                Think(p, Patrol(a, 1.6f));
                Wait(6);
                Think(p, Patrol(a, 1.5f), Patrol(b, 1.6f));
                Is(p, AiBehavior.PatrolAroundPoint, b);
            }
        });

        Run("after loading he goes on with the order he has", () =>
        {
            Settlement a = Town("A"), b = Town("B");
            MobileParty p = Lord();
            p.DefaultBehavior = AiBehavior.GoToSettlement;
            p.TargetSettlement = a;
            Think(p, Visit(a, 1.5f), Visit(b, 2f));
            Is(p, AiBehavior.GoToSettlement, a);
        });

        Run("sea and land patrol of the same town are two jobs", () =>
        {
            Settlement a = Town("A");
            MobileParty p = Lord();
            Think(p, Patrol(a, 1.6f, byPort: true), Patrol(a, 1.5f));
            True(p.IsTargetingPort, "at sea");
            Wait(6);
            Think(p, Patrol(a, 1.5f, byPort: true), Patrol(a, 1.9f));
            True(p.IsTargetingPort, "still at sea");
        });

        Run("no options at all: nothing breaks, the goal waits", () =>
        {
            Settlement a = Town("A"), b = Town("B");
            MobileParty p = Lord();
            Think(p, Patrol(a, 1.6f));
            Wait(6);
            Think(p);
            Wait(6);
            Think(p, Patrol(a, 1.5f), Patrol(b, 1.9f));
            Is(p, AiBehavior.PatrolAroundPoint, a);
        });

        Run("an error turns the feature off instead of crashing", () =>
        {
            Settlement a = Town("A");
            MobileParty p = Lord();
            Think(p, Patrol(a, 1.6f));
            p.LeaderHero = new Hero { Name = "broken" };
            p.MemberRoster = null;
            Wait(6);
            Think(p, Patrol(a, 1.6f), Visit(Village("V"), 5f));
            True(CaiLog.Errors.Count == 1, "one error is logged");
            CaiLog.Errors.Clear();
        });

        Run("an army target is forgotten when the game calls no army", () =>
        {
            Settlement x = Town("X", Them), y = Town("Y", Them), home = Town("H");
            MobileParty p = Lord();
            _noArmies = true;
            Think(p, Patrol(home, 1.6f));
            Wait(6);
            Think(p, Patrol(home, 1.6f), Siege(x, 10f, army: true));
            _noArmies = false;
            Wait(2);
            p.Army = new Army { LeaderParty = p }; // another mod calls one later
            Set(p, AiBehavior.GoToPoint, null, false);
            _keeper.OnArmyCreated(p.Army);
            _keeper.TickPartialHourlyAi(p);
            p.Army.Waiting = false;
            Wait(3);
            Think(p, Siege(x, 5f), Siege(y, 6f));
            Is(p, AiBehavior.BesiegeSettlement, y);
        });

        Run("logging off: nothing is written, goals still work", () =>
        {
            ModSettings.LoggingEnabled = false;
            Settlement a = Town("A"), b = Town("B");
            MobileParty p = Lord();
            Think(p, Patrol(a, 1.6f));
            Wait(6);
            Think(p, Patrol(a, 1.5f), Patrol(b, 1.9f));
            Is(p, AiBehavior.PatrolAroundPoint, a);
            _keeper.DailyTick();
            True(CaiLog.Lines.Count == 0, "log is empty");
        });

        Run("switching the setting during the game works both ways", () =>
        {
            Settlement a = Town("A"), b = Town("B");
            MobileParty p = Lord();
            Think(p, Patrol(a, 1.6f));
            ModSettings.KeepGoals = false;
            Wait(6);
            Think(p, Patrol(a, 1.5f), Patrol(b, 1.9f));
            Is(p, AiBehavior.PatrolAroundPoint, b);
            ModSettings.KeepGoals = true;
            Wait(6);
            Think(p, Patrol(a, 1.6f), Patrol(b, 1.7f));
            Wait(6);
            Think(p, Patrol(a, 1.9f), Patrol(b, 1.5f));
            Is(p, AiBehavior.PatrolAroundPoint, b);
        });

        Run("a removed party is forgotten", () =>
        {
            Settlement a = Town("A");
            MobileParty p = Lord();
            Think(p, Patrol(a, 1.6f));
            _keeper.OnPartyRemoved(new PartyBase { MobileParty = p });
            _keeper.OnPartyRemoved(new PartyBase());
            _keeper.DailyTick();
            Logged("| lords 0 |");
        });

        Run("on an errand, only something better than the goal behind it counts", () =>
        {
            Settlement a = Town("A"), v = Village("V"), r = Village("R", Them);
            MobileParty p = Lord();
            Think(p, Patrol(a, 1.6f));
            Wait(6);
            Think(p, Patrol(a, 1.6f), Visit(v, 3.5f));
            Is(p, AiBehavior.GoToSettlement, v);
            Wait(6);
            Think(p, Patrol(a, 1.6f), Visit(v, 1.2f), Raid(r, 1.4f)); // better than the visit, worse than the patrol
            Is(p, AiBehavior.GoToSettlement, v);
            Wait(6);
            Think(p, Patrol(a, 1.6f), Visit(v, 1.2f), Raid(r, 1.7f));
            Is(p, AiBehavior.RaidSettlement, r);
        });

        Run("an army called by another mod starts without the old goal", () =>
        {
            Settlement x = Town("X", Them), y = Town("Y", Them);
            MobileParty p = Lord();
            Think(p, Siege(x, 5f));
            Wait(6);
            p.Army = new Army { LeaderParty = p };
            Set(p, AiBehavior.GoToPoint, null, false);
            _keeper.OnArmyCreated(p.Army);
            _keeper.TickPartialHourlyAi(p);
            p.Army.Waiting = false;
            Wait(3);
            Think(p, Siege(x, 5f), Siege(y, 6f));
            Is(p, AiBehavior.BesiegeSettlement, y);
        });

        RunPart2();
        RunPart3();
        RunPart4();
        RunPart5();
        RunPart6();
        RunPart7();
        RunPart8();
        RunPart9();
        RunPart10();
        RunPart12();
        RunPart15();

        _current = "random world";
        Fuzz();
        _current = "toy war";
        RandomWar();

        Console.WriteLine($"{_passed} checks passed, {_failed} failed");
        return _failed;
    }

    // Random worlds: nothing may throw, he may only follow options with a score, and fewer orders must stay unfinished.
    private static void Fuzz()
    {
        Dictionary<bool, double> share = new(); Dictionary<bool, int> unfinished = new();
        foreach (bool keep in new[] { false, true })
        {
            Random random = new(12345);
            Reset();
            ModSettings.KeepGoals = keep;
            List<Settlement> ours = Enumerable.Range(0, 12).Select(i => i % 3 == 0 ? Town("T" + i) : Village("V" + i)).ToList();
            List<Settlement> enemy = Enumerable.Range(0, 8).Select(i => i % 2 == 0 ? Town("X" + i, Them) : Village("R" + i, Them)).ToList();
            List<MobileParty> lords = Enumerable.Range(0, 40).Select(_ => Lord()).ToList();
            foreach (MobileParty lord in lords) { lord.LeaderHero.Calculating = random.Next(-2, 3); lord.LeaderHero.Valor = random.Next(-2, 3); }
            Dictionary<(MobileParty, Settlement), int> arrival = new();
            // Steady scores: a fixed base per lord and place, +-25% noise at every decision. War targets come and go every 4 days.
            Dictionary<(MobileParty, Settlement, int), float> bases = new();
            float Score(MobileParty lord, Settlement s, int kind, float low, float high)
            {
                if (!bases.TryGetValue((lord, s, kind), out float value)) bases[(lord, s, kind)] = value = low + (float)random.NextDouble() * (high - low);
                return value * (0.75f + (float)random.NextDouble() * 0.5f);
            }

            HashSet<Settlement> open = new();
            int bad = 0;
            for (int hour = 0; hour < 24 * 60; hour++)
            {
                Wait(1);
                if (hour % 24 == 0) _keeper.DailyTick();
                if (hour % 96 == 0) { open.Clear(); foreach (Settlement s in enemy) if (random.Next(4) == 0) open.Add(s); }
                foreach (MobileParty lord in lords)
                {
                    lord.Food = Math.Max(0f, lord.Food - 5f / 24f);
                    if (lord.DefaultBehavior == AiBehavior.GoToSettlement && lord.CurrentSettlement != lord.TargetSettlement)
                    {
                        (MobileParty, Settlement) key = (lord, lord.TargetSettlement);
                        arrival[key] = arrival.TryGetValue(key, out int h) ? h + 1 : 1;
                        if (arrival[key] > 14)
                        {
                            arrival.Remove(key);
                            lord.Food = 100f;
                            EnterVillage(lord, lord.TargetSettlement);
                        }
                    }

                    if ((hour + lords.IndexOf(lord)) % 6 != 0) { _keeper.TickPartialHourlyAi(lord); continue; }
                    List<(AIBehaviorData, float)> options = new();
                    foreach (Settlement s in ours)
                    {
                        options.Add(Visit(s, Score(lord, s, 0, 0.3f, 2.6f) + (lord.Food < 15f ? 10f : 0f)));
                        if (lord.Food > 30f) options.Add(Patrol(s, 1.44f + Score(lord, s, 1, 0f, 1f)));
                    }

                    foreach (Settlement s in enemy)
                    {
                        if (open.Contains(s)) options.Add(s.IsVillage ? Raid(s, Score(lord, s, 2, 0.5f, 3f)) : Siege(s, Score(lord, s, 3, 1f, 6f)));
                    }

                    Think(lord, options.ToArray());
                    if (!options.Any(o => o.Item1.Party == lord.TargetSettlement && o.Item1.AiBehavior == lord.DefaultBehavior && o.Item2 > 0f)) bad++;
                }
            }

            List<string> totals = CaiLog.Lines.Where(l => l.StartsWith("[orders]")).ToList();
            int ended = Sum(totals, "orders ended "), left = Sum(totals, "left unfinished ");
            share[keep] = 100.0 * left / ended; unfinished[keep] = left;
            True(bad == 0, $"fuzz keep={keep}: only real options are followed ({bad} bad)");
            True(CaiLog.Errors.Count == 0, $"fuzz keep={keep}: no errors {string.Join("; ", CaiLog.Errors.Take(1))}");
            Console.WriteLine($"random world, keep goals {(keep ? "on " : "off")}: {ended} orders ended, {left} left unfinished ({share[keep]:0}%)");
            Console.WriteLine("  sample: " + totals[totals.Count / 2]);
            foreach (IGrouping<string, string> g in CaiLog.Lines.Where(l => l.StartsWith("[order]") && l.Contains("left unfinished")).GroupBy(l => l.Substring(l.LastIndexOf("|", StringComparison.Ordinal) + 2)).OrderByDescending(g => g.Count())) Console.WriteLine($"    {g.Count(),5} {g.Key}");
        }

        True(unfinished[true] < unfinished[false] / 2, "fewer than half as many unfinished orders with goals on");
    }

    private static int Sum(List<string> lines, string label) => lines.Sum(l =>
    {
        int start = l.IndexOf(label, StringComparison.Ordinal) + label.Length;
        int end = start;
        while (end < l.Length && char.IsDigit(l[end])) end++;
        return int.Parse(l.Substring(start, end - start));
    });

    // The game's own choice, from AiPartyThinkBehavior.PartyHourlyAiTick (no enemy near: the best score always wins).
    private static void Think(MobileParty p, params (AIBehaviorData, float)[] options) => Think(p, false, options);

    private static void ThinkDirected(MobileParty p, params (AIBehaviorData, float)[] options) => Think(p, true, options);

    private static void Think(MobileParty p, bool directed, (AIBehaviorData, float)[] options)
    {
        PartyThinkParams think = new() { DoNotChangeBehavior = directed || (p.Army != null && p.Army.LeaderParty == p && p.Army.Waiting) };
        foreach ((AIBehaviorData, float) option in options) think.AddBehaviorScore(option);
        _keeper.AiHourlyTick(p, think);
        AIBehaviorData best = default;
        float bestScore = -1f;
        foreach ((AIBehaviorData data, float score) in think.AIBehaviorScores)
        {
            if (score > bestScore) { bestScore = score; best = data; }
        }

        if (bestScore >= 0f)
        {
            if (best.WillGatherArmy && _noArmies) { }
            else if (best.WillGatherArmy && p.Army == null)
            {
                p.Army = new Army { LeaderParty = p };
                Set(p, AiBehavior.GoToPoint, null, false);
                _keeper.OnArmyCreated(p.Army);
            }
            else if (best.AiBehavior == AiBehavior.GoToSettlement && best.Party != null && best.Party == p.CurrentSettlement) { } // already there
            else if (!think.DoNotChangeBehavior)
            {
                Set(p, best.AiBehavior, best.Party as Settlement, best.IsTargetingPort);
                p.TargetParty = best.Party as MobileParty;
            }
        }

        _keeper.TickPartialHourlyAi(p);
    }

    private static void Set(MobileParty p, AiBehavior behavior, Settlement target, bool byPort)
    {
        p.DefaultBehavior = behavior;
        p.TargetSettlement = target;
        p.IsTargetingPort = byPort;
        if (target != p.CurrentSettlement) Leave(p);
    }

    private static void Leave(MobileParty p)
    {
        Settlement place = p.CurrentSettlement;
        p.CurrentSettlement = null;
        if (place != null) _castles.OnSettlementLeft(p, place);
    }

    // EncounterManager: enters, leaves at once, holds.
    private static void EnterVillage(MobileParty p, Settlement s)
    {
        p.CurrentSettlement = s;
        _keeper.OnSettlementEntered(p, s, p.LeaderHero);
        p.CurrentSettlement = null;
        Set(p, AiBehavior.Hold, null, false);
        _keeper.TickPartialHourlyAi(p);
    }

    private static void Wait(double hours) => CampaignTime.Hour += hours;

    private static MobileParty Lord(Kingdom kingdom = null)
    {
        Clan clan = new();
        Kingdom side = kingdom ?? Us;
        MobileParty party = new() { LeaderHero = new Hero { Name = "Lord", Clan = clan, MapFaction = side }, ActualClan = clan, MapFaction = side };
        clan.Leader = party.LeaderHero;
        ((MBList<WarPartyComponent>)side.WarPartyComponents).Add(new WarPartyComponent { MobileParty = party });
        return party;
    }

    private static void Stock(Settlement place, int food) => place.ItemRoster.AddToCounts(TaleWorlds.Core.DefaultItems.Grain, food);

    private static Settlement Town(string name, Kingdom owner = null) => new() { Name = name, IsFortification = true, MapFaction = owner ?? Us, OwnerClan = new Clan() };
    private static Settlement Village(string name, Kingdom owner = null) => new() { Name = name, IsVillage = true, MapFaction = owner ?? Us, OwnerClan = new Clan(), Culture = (owner ?? Us).Culture };

    private static (AIBehaviorData, float) Option(AiBehavior behavior, Settlement s, float score, bool army = false, bool byPort = false) =>
        (new AIBehaviorData { AiBehavior = behavior, Party = s, WillGatherArmy = army, IsTargetingPort = byPort, NavigationType = MobileParty.NavigationType.Default }, score);

    private static (AIBehaviorData, float) Visit(Settlement s, float score) => Option(AiBehavior.GoToSettlement, s, score);
    private static (AIBehaviorData, float) Patrol(Settlement s, float score, bool byPort = false) => Option(AiBehavior.PatrolAroundPoint, s, score, byPort: byPort);
    private static (AIBehaviorData, float) Raid(Settlement s, float score) => Option(AiBehavior.RaidSettlement, s, score);
    private static (AIBehaviorData, float) Siege(Settlement s, float score, bool army = false) => Option(AiBehavior.BesiegeSettlement, s, score, army);
    private static (AIBehaviorData, float) Defend(Settlement s, float score) => Option(AiBehavior.DefendSettlement, s, score);
    private static (AIBehaviorData, float) Shore(float score) => Option(AiBehavior.MoveToNearestLandOrPort, null, score);
    private static (AIBehaviorData, float) Chase(float score) => Chase(Lord(Them), score);
    private static (AIBehaviorData, float) Chase(MobileParty enemy, float score) => (new AIBehaviorData { AiBehavior = AiBehavior.GoAroundParty, Party = enemy }, score);

    private static void Reset()
    {
        _castles = new CastleKeeper();
        ResetPart2();
        ResetPart3();
        ResetPart4();
        ResetPart5();
        ResetPart6();
        ResetPart7();
        ResetPart8();
        ResetPart9();
        ResetPart10();
        ResetPart12();
        ResetPart15();
        _keeper = new GoalKeeper(_sieges);
        ModSettings.KeepGoals = true;
        ModSettings.LoggingEnabled = true;
        CaiLog.Lines.Clear();
        CaiLog.Errors.Clear();
        CampaignTime.Hour = 2_000_000;
    }

    private static string _current = ""; private static bool _noArmies;

    private static void Run(string name, Action test)
    {
        Reset();
        _current = name;
        int before = _failed;
        try { test(); }
        catch (Exception ex) { True(false, "exception " + ex); }
        True(CaiLog.Errors.Count == 0, "no logged errors " + string.Join("; ", CaiLog.Errors));
        Console.WriteLine((_failed == before ? "ok    " : "FAIL  ") + name);
    }

    private static void Is(MobileParty p, AiBehavior behavior, Settlement target) =>
        True(p.DefaultBehavior == behavior && p.TargetSettlement == target, $"expected {behavior} {target?.Name}, got {p.DefaultBehavior} {p.TargetSettlement?.Name}");

    private static void True(bool condition, string what)
    {
        if (condition) { _passed++; return; }
        _failed++;
        Console.WriteLine($"   FAILED in '{_current}': {what}");
    }
}
