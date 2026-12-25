using System;
using System.Collections.Generic;
using System.Linq;
using CampaignAIImprovements.Behaviors;
using CampaignAIImprovements.Core;
using CampaignAIImprovements.Diagnostics;
using CampaignAIImprovements.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Library;

// Part 3: protect home, realm campaign, several wars, recover.
internal static partial class Program
{
    private const float HourOfMarch = 3.36f; // the stub's average speed

    private static SiegeWatcher _watcher;
    private static SiegeLog _sieges;

    private static void RunPart3()
    {
        Run("siege log: who could come in time", () =>
        {
            Settlement x = Fort("X", Us), other = Fort("Other");
            MobileParty near = At(10f), far = At(100f), late = At(59f);
            MobileParty besieging = At(10f), fighting = At(10f), hungry = At(10f), unhappy = At(10f), yours = At(10f), gathering = At(10f), directed = At(10f), resting = At(55f);
            besieging.BesiegedSettlement = other;
            fighting.MapEvent = new TaleWorlds.CampaignSystem.MapEvents.MapEvent();
            hungry.Food = 10f; // two days
            unhappy.LeaderHero.Relations[Us.Leader] = -20;
            yours.ActualClan = yours.LeaderHero.Clan = Clan.PlayerClan;
            gathering.Army = new Army { LeaderParty = gathering };
            directed.Ai.DoNotMakeNewDecisions = true;
            resting.Ai.IsDisabled = true; // 10 hours of rest after a capture and 55 hours of march
            Besiege(x, ArmyOf(Lord(Them), Lord(Them), Lord(Them)));
            Logged("X (Us) besieged by Lord (Them) with 300 | 2 could come with 200 = x0.83 of the 240 expected | siege score x1.00"); // too few for the leader of the gathering army

            unhappy.LeaderHero.Relations[Us.Leader] = -19;
            hungry.Food = 15f;
            Equal(5, Seen(x).LordsWhoCouldCome, "no longer unhappy, no longer hungry, and now enough for the gathering army");
            Wait(2);
            Equal(4, Seen(x).LordsWhoCouldCome, "the last one would come too late now");
            Wait(56);
            Equal(4, Seen(x).LordsWhoCouldCome, "late in the siege those within 12 hours still count");
            True(near.IsActive && far.IsActive && late.IsActive, "all alive");
        });

        Run("siege log: an own place of an unhappy lord", () =>
        {
            Settlement x = Fort("X", Us);
            MobileParty owner = At(10f);
            owner.LeaderHero.Relations[Us.Leader] = -80;
            x.OwnerClan = owner.LeaderHero.Clan;
            Besiege(x, Lord(Them));
            Equal(1, Seen(x).LordsWhoCouldCome, "he comes for his own castle");
        });

        Run("siege log: who came, when, and how it ended", () =>
        {
            Settlement held = Fort("Held", Us), fell = Fort("Fell", Us), alone = Fort("Alone", Us);
            MobileParty enemy = Lord(Them);
            MobileParty[] lords = Enumerable.Range(0, 6).Select(_ => At(10f)).ToArray();
            Besiege(held, enemy);
            Wait(3);
            for (int i = 0; i < 5; i++) Hurry(lords[i], held);
            Hurry(lords[0], held); // seen every hour, counted once
            Wait(30);
            Hurry(lords[5], held);
            Logged("sets out to help Held with 100, 10 h away, 3 h after its start | 0 on their way with 0, 5 could come with 500, besiegers 100 = x7.50 of the 80 expected");
            EndSiege(held);
            Logged("Held held after 33 h | helpers 6, first after 3 h, on the first day 5");

            Besiege(fell, enemy);
            Wait(40);
            Hurry(lords[0], fell); // too late for the first day
            Hurry(lords[1], fell);
            EndSiege(fell, isTaken: true);
            Logged("Fell fell after 40 h | helpers 2, first after 40 h, on the first day 0");

            Besiege(alone, enemy);
            Wait(50);
            EndSiege(alone, isTaken: true);
            Logged("Alone fell after 50 h | nobody came to help | no battle outside");
            _watcher.DailyTick();
            Logged("going on 0, over 3. Set out on the first day: nobody 2 (fell 2), 1 to 4 lords 0 (fell 0), 5 or more 1 (fell 0)");
        });

        Run("siege log: every battle outside, at sea too", () =>
        {
            foreach ((MapEvent battle, bool garrison, string text) in new[]
            {
                (new MapEvent { IsSiegeOutside = true }, false, "started by Helper"),
                (new MapEvent { IsSallyOut = true }, true, "started by the garrison"),
                (new MapEvent { IsBlockade = true }, false, "at sea, started by Helper"),
                (new MapEvent { IsBlockade = true, IsFinalized = true }, false, "at sea, started by Helper, the blockade is broken at once"),
                (new MapEvent { IsBlockadeSallyOut = true }, true, "at sea, started by the garrison"),
                (new MapEvent(), false, null), // an assault
            })
            {
                Reset();
                Settlement x = Fort("X", Us), loaded = Fort("Loaded", Us);
                MobileParty enemy = Lord(Them), helper = garrison ? Guards(Us, (Recruit, 50, 0)) : Lord();
                enemy.LeaderHero.Name = "Besieger";
                if (!garrison) helper.LeaderHero.Name = "Helper";
                loaded.IsUnderSiege = true; // began before the session: nobody knows when
                loaded.SiegeEvent.BesiegerCamp.LeaderParty = Lord(Them);
                Fight(loaded, helper, enemy, new MapEvent { IsSiegeOutside = true });
                Besiege(x, enemy);
                Wait(20);
                Fight(x, helper, enemy, battle);
                Equal(text == null ? 0 : 1, CaiLog.Lines.Count(l => l.Contains("battle outside the walls")), "lines");
                if (text != null) Logged($"X: battle outside the walls after 20 h, {text} | attacker of the place: Besieger");
                enemy.MapEvent = null;
                Wait(10);
                if (text != null) Fight(x, helper, enemy, battle);
                enemy.MapEvent = null;
                EndSiege(x);
                Logged("X held after 30 h | nobody came to help | " + (text == null ? "no battle outside" : "battles outside 2, first after 20 h"));
            }
        });

        Run("siege log: which helpers fought, and against an assault", () =>
        {
            Settlement x = Fort("X", Us);
            MobileParty enemy = Lord(Them), joins = At(10f), fights = At(10f), waits = At(10f), passerby = At(10f);
            Besiege(x, enemy);
            foreach (MobileParty lord in new[] { joins, fights, waits }) Hurry(lord, x);
            Wait(20);
            MapEvent assault = new() { IsSiegeAssault = true, MapEventSettlement = x };
            Join(enemy, assault); // no helper
            Fight(x, enemy, Guards(Us, (Recruit, 50, 0)), assault);
            Wait(2);
            Join(joins, assault);
            Join(passerby, assault); // nobody who set out to help
            Wait(3);
            MapEvent outside = new() { IsSiegeOutside = true, MapEventSettlement = x };
            Join(fights, outside);
            Join(joins, outside); // counted once
            Fight(x, fights, enemy, outside);
            foreach (MobileParty lord in new[] { joins, fights, enemy }) lord.MapEvent = null;
            Join(waits, new MapEvent { MapEventSettlement = Fort("Y", Us) }); // somewhere else
            EndSiege(x);
            Logged("X held after 25 h | helpers 3, first after 0 h, on the first day 3 | battles outside 1, first after 25 h | assaults 1, first after 20 h | helpers who fought 2, first after 22 h, against an assault 1");

            Settlement z = Fort("Z", Us);
            Besiege(z, enemy);
            Hurry(waits, z);
            EndSiege(z);
            Logged("no battle outside | no assault | no helper fought");
        });

        Run("siege log: a place without defenders changes hands before the siege is over, a place without food", () =>
        {
            foreach (bool starving in new[] { false, true })
            {
                Reset();
                Settlement x = Fort("X", Us);
                Besiege(x, Lord(Them));
                Wait(70);
                if (starving) x.Town.FoodStocks = 0f;
                _watcher.OnSettlementOwnerChanged(x, true, Them.Leader, Us.Leader, Them.Leader, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege); // Harvest and Production, EmptySettlementEncounterPatch
                EndSiege(x);
                Logged("X fell after 70 h | nobody came to help | no battle outside | no assault" + (starving ? " | no food left" : ""));
                True(starving == CaiLog.Lines.Any(l => l.Contains("no food left")), "only without food");
                Equal(1, CaiLog.Lines.Count(l => l.Contains("X fell")), "written once");
            }
        });

        RunHelp();
        RunAttacker();
        RunTurnBack();
        RunGathering();
        RunFear();
        RunWars();
        RunArmyCall();
        RunRecovery();
    }

    private static void RunHelp()
    {
        Run("help: alone everybody stays away, together they all go", () =>
        {
            foreach (bool help in new[] { false, true })
            {
                Reset();
                ModSettings.HelpBesieged = help;
                Settlement x = Fort("X", Us), home = Town("Home");
                Besiege(x, ArmyOf(Enumerable.Range(0, 5).Select(_ => Lord(Them)).ToArray()));
                MobileParty[] lords = Enumerable.Range(0, 8).Select(i => At(5f + 5f * i)).ToArray();
                foreach (MobileParty lord in lords) Think(lord, Patrol(home, 3f));
                for (int hour = 0; hour < 12; hour++)
                {
                    Wait(1);
                    for (int i = 0; i < lords.Length; i++)
                    {
                        if ((hour + i) % 6 == 0) Think(lords[i], Patrol(home, 3f), DefendByGame(lords[i], x));
                    }
                }

                Equal(help ? 8 : 0, lords.Count(l => Reliefs.IsHeadingTo(l, x)), $"help {(help ? "on" : "off")}: lords on their way");
                if (help) Logged("patrol Home -> defend X | left unfinished after 1 h | called for help");
            }
        });

        Run("help: when all together are too few, nobody is called", () =>
        {
            Settlement x = Fort("X", Us), home = Town("Home");
            Besiege(x, ArmyOf(Enumerable.Range(0, 5).Select(_ => Lord(Them)).ToArray()));
            MobileParty[] lords = Enumerable.Range(0, 5).Select(_ => At(10f)).ToArray(); // 500 against 500, of whom 400 will be left: 520 are needed
            Wait(1); // the ways are worked out once per hour
            foreach (MobileParty lord in lords) Think(lord, Patrol(home, 3f), DefendByGame(lord, x));
            Equal(0, lords.Count(l => Reliefs.IsHeadingTo(l, x)), "nobody goes");
            At(10f);
            Wait(1);
            foreach (MobileParty lord in lords) Think(lord, Patrol(home, 3f), DefendByGame(lord, x));
            Equal(5, lords.Count(l => Reliefs.IsHeadingTo(l, x)), "one more lord nearby: all go");
        });

        Run("help: besiegers lose a fifth of their men, helpers count on it, attackers do not", () =>
        {
            ReliefOutlook Facing(float together) => new() { Besiegers = 1000f, ExpectedBesiegers = ReliefRules.ExpectedBesiegers(1000f), Own = together, IsInTime = true };
            Near(800f, ReliefRules.ExpectedBesiegers(1000f), "what is left of 1000");
            True(!ReliefRules.AnswersCall(Facing(1039f), 1.3f) && ReliefRules.AnswersCall(Facing(1041f), 1.3f), "1040 are enough");
            True(ReliefRules.IsHopeless(Facing(799f)) && !ReliefRules.IsHopeless(Facing(801f)), "hopeless under 800");

            Settlement x = Fort("X", Us);
            Besiege(x, ArmyOf(Lord(Them), Lord(Them), Lord(Them), Lord(Them), Lord(Them)));
            for (int i = 0; i < 6; i++) At(10f);
            Wait(1);
            ReliefOutlook seen = Seen(x);
            Near(500f, seen.Besiegers, "today");
            Near(1.5f, seen.Ratio, "600 against the 400 who will be left");
        });

        Run("help: enough are on their way, the others go on with their own business", () =>
        {
            Settlement x = Fort("X", Us), home = Town("Home");
            Besiege(x, Lord(Them)); // 100 men
            MobileParty[] lords = Enumerable.Range(0, 12).Select(_ => At(10f)).ToArray();
            Wait(1); // the ways are worked out once per hour
            foreach (MobileParty lord in lords) Think(lord, Patrol(home, 25f), DefendByGame(lord, x));
            int going = lords.Count(l => Reliefs.IsHeadingTo(l, x));
            True(going is >= 2 and <= 4, $"{going} of 12 lords go against 100 men");
        });

        Run("help: whoever is too far away does not go", () =>
        {
            Settlement x = Fort("X", Us), home = Town("Home");
            Besiege(x, Lord(Them));
            MobileParty near = At(20f), far = At(61f);
            Wait(1); // the ways are worked out once per hour
            True(!Reliefs.CallsFor(far, x, 100f, out _), "61 hours away");
            True(Reliefs.CallsFor(near, x, 100f, out _) == false, "alone he is not enough: the other one comes too late");
            At(30f);
            Wait(1);
            True(Reliefs.CallsFor(near, x, 100f, out _), "with another one nearby he goes");
        });

        Run("help: those on their way count only when they are at most 12 hours too late", () =>
        {
            Settlement x = Fort("X", Us);
            Besiege(x, Lord(Them), Lord(Them)); // 208 are needed
            MobileParty near = At(10f), other = At(10f), army = ArmyOf(At(70f), Lord(), Lord());
            Wait(1); // the ways are worked out once per hour. A siege lasts 60 hours at least: 59 are left, and 12 more
            void Way(float hours) { army.ExtraWay = hours * HourOfMarch - PlaceDistance; Wait(1); }
            Set(army, AiBehavior.DefendSettlement, x, false);
            ReliefOutlook seen = Reliefs.OutlookFor(x, near, 100f);
            Equal(1, seen.LordsOnTheirWay, "70 hours away: he counts");
            Near(300f, seen.OnTheirWay, "with his army");
            True(Reliefs.OutlookFor(x, army, 300f).IsInTime, "he thinks so, too");
            Way(71f);
            seen = Reliefs.OutlookFor(x, near, 100f);
            Equal(0, seen.LordsOnTheirWay + (int)seen.OnTheirWay, "an hour later still 71: too late");
            Equal(1, seen.LordsTooLate, "one is too late");
            Near(300f, seen.TooLate, "with 300");
            True(!Reliefs.OutlookFor(x, army, 300f).IsInTime, "he knows it, too");
            Way(65f);
            Set(army, AiBehavior.Hold, null, false);
            True(!Reliefs.OutlookFor(x, army, 300f).IsInTime && Reliefs.OutlookFor(x, near, 100f).CouldCome == 100f, "nobody sets out who would be late");

            Set(army, AiBehavior.DefendSettlement, x, false);
            Wait(68);
            Way(23f);
            Near(300f, Reliefs.OutlookFor(x, near, 100f).OnTheirWay, "late in the siege: 12 hours and 12 more");
            True(!Reliefs.CallsFor(near, x, 100f, out _), "enough are on their way");
            Way(25f);
            Near(0f, Reliefs.OutlookFor(x, near, 100f).OnTheirWay, "25 hours are too many");
            True(!Reliefs.CallsFor(near, x, 100f, out _), "the two who are near are too few without him");
            At(10f);
            Wait(1);
            True(Reliefs.CallsFor(near, x, 100f, out _) && Reliefs.CallsFor(other, x, 100f, out _), "three are enough: they do not rely on the army");
        });

        Run("help: lords inside the place are there already", () =>
        {
            Settlement x = Fort("X", Us), home = Town("Home");
            MobileParty near = At(10f), waiting = At(5f);
            MobileParty[] inside = { At(0f), At(0f), At(0f) };
            void Enter(int count) { for (int i = 0; i < inside.Length; i++) inside[i].CurrentSettlement = i < count ? x : home; Wait(1); }
            foreach (MobileParty lord in inside) lord.Ai.DoNotMakeNewDecisions = true; // nobody counts on them while they are somewhere else
            waiting.Food = 0f; // he does not come by himself
            inside[0].CurrentSettlement = x;
            Besiege(x, Lord(Them), Lord(Them)); // 208 are needed
            Logged("X (Us) besieged by Lord (Them) with 200 | 1 could come with 100 = x1.25 of the 160 expected, 1 inside with 100 | siege score x1.00");
            Wait(1);
            True(!Reliefs.CallsFor(near, x, 100f, out _), "200 are too few");
            Enter(2);
            True(Reliefs.CallsFor(near, x, 100f, out ReliefOutlook seen), "two inside and he: he goes");
            Equal(2, seen.LordsInside, "lords inside");
            float score = DefendByGame(near, x).Item2;
            for (int i = 0; i < 2; i++) Set(inside[i], AiBehavior.DefendSettlement, x, false);
            Enter(2);
            True(DefendByGame(near, x).Item2 <= score, "with the order that brought them the game counts them itself: not twice");
            Near(200f, Reliefs.OutlookFor(x, near, 100f).Inside, "inside, not on their way");
            Near(0f, Reliefs.OutlookFor(x, near, 100f).OnTheirWay + 0f * score - 0f, "one is somewhere else, but his order counts only from outside");
            Enter(3);
            True(!Reliefs.CallsFor(near, x, 100f, out _), "300 inside are enough, nobody else is called");

            Enter(1);
            near.IsActive = inside[1].IsActive = inside[2].IsActive = false;
            waiting.Food = 100f;
            Think(waiting, Defend(x, 5f));
            Wait(6);
            Think(waiting, Defend(x, 5f), Patrol(home, 6f));
            Is(waiting, AiBehavior.DefendSettlement, x); // with the one inside not hopeless
            inside[0].IsActive = false;
            Wait(6);
            Think(waiting, Defend(x, 5f), Patrol(home, 6f));
            Is(waiting, AiBehavior.PatrolAroundPoint, home);
        });

        Run("help: a gathering army counts on lords inside, attackers have counted them as defenders", () =>
        {
            Settlement x = Fort("X", Us);
            for (int i = 0; i < 3; i++) At(0f).CurrentSettlement = x;
            Besiege(x, Lord(Them), Lord(Them), Lord(Them), Lord(Them), Lord(Them)); // 520 are needed
            Logged("with 500 | 0 could come with 0 = x0.75 of the 400 expected, 3 inside with 300 | siege score x1.00");
            MobileParty near = At(10f), leader = Gathering(20f, arrived: 1);
            Wait(1);
            True(Reliefs.CallsFor(near, x, 100f, out ReliefOutlook seen) && seen.CouldCome == 200f, "300 inside, 200 with the army and he");
            True(Reliefs.CallsFor(leader, x, 200f, out _), "the leader comes, too");

            Settlement y = Fort("Y", Us);
            for (int i = 0; i < 3; i++) At(0f).CurrentSettlement = y;
            foreach (MobileParty lord in new[] { near, leader }) lord.IsActive = false;
            Besiege(y, Lord(Them));
            Logged("with 100 | 0 could come with 0 = x3.75 of the 80 expected, 3 inside with 300 | siege score x1.00");
        });

        Run("help: whoever waits at the walls gives up when the others come too late", () =>
        {
            Settlement x = Fort("X", Us), home = Town("Home");
            Besiege(x, Lord(Them), Lord(Them));
            MobileParty lord = At(5f), army = ArmyOf(At(40f), Lord(), Lord());
            foreach (MobileParty party in new[] { lord, army }) Think(party, Defend(x, 5f));
            Wait(66);
            Think(lord, Defend(x, 5f), Patrol(home, 6f));
            Is(lord, AiBehavior.PatrolAroundPoint, home);
            Logged("defend X -> patrol Home | stopped by events after 66 h | hopeless");
            _watcher.TickPartialHourlyAi(army);
            Logged("Lord sets out to help X with 300, 40 h away, 66 h after its start | 0 on their way with 0, 1 could come with 100, besiegers 200 = x2.50 of the 160 expected");
            Set(lord, AiBehavior.DefendSettlement, x, false);
            _watcher.TickPartialHourlyAi(lord);
            Logged("besiegers 200 = x0.63 of the 160 expected, 1 too late with 300");
        });

        Run("help: brave and honorable lords go sooner, nobody goes for less than the game needs", () =>
        {
            foreach ((int valor, int honor, bool own, float ratio) in new[]
            {
                (0, 0, false, 1.3f), (1, 0, false, 1.2f), (-1, 0, false, 1.495f), (-2, 0, false, 1.755f), (2, 2, false, 1.2f),
                (0, -1, false, 1.495f), (0, -2, true, 1.3f), (-1, 1, false, 1.27075f), (-2, -2, false, 2.36925f),
            })
            {
                Near(ratio, ReliefRules.NeededRatio(valor, honor, own, isOnHisWay: false), $"valor {valor}, honor {honor}, own place {own}");
            }

            Near(1.2f, ReliefRules.NeededRatio(-2, -2, isOwnPlace: false, isOnHisWay: true), "on his way he goes on while an attack is possible");
        });

        Run("help: unhappy lords only come for their own clan", () =>
        {
            Settlement x = Fort("X", Us);
            Besiege(x, Lord(Them));
            MobileParty lord = At(10f), friend = At(10f);
            lord.LeaderHero.Relations[Us.Leader] = -25;
            Wait(1); // the ways are worked out once per hour
            True(!Reliefs.CallsFor(lord, x, 100f, out _), "a place of somebody else");
            True(friend.IsActive && !Reliefs.CallsFor(friend, x, 100f, out _), "nobody counts on him");
            x.OwnerClan = lord.LeaderHero.Clan;
            True(Reliefs.CallsFor(lord, x, 100f, out _) && Reliefs.CallsFor(friend, x, 100f, out _), "his own place: he comes and is counted");
        });

        Run("help: an army on its way to a siege turns around, one that already helps does not", () =>
        {
            Settlement target = Fort("Target"), x = Fort("X", Us), y = Fort("Y", Us);
            MobileParty army = ArmyOf(At(10f), Lord(), Lord());
            Think(army, Siege(target, 20f));
            Besiege(x, ArmyOf(Lord(Them), Lord(Them)));
            Wait(3);
            Think(army, Siege(target, 20f), Defend(x, 21f)); // not twice as good
            Is(army, AiBehavior.DefendSettlement, x);
            Logged("siege Target -> defend X | left unfinished after 3 h | called for help");
            Besiege(y, Lord(Them));
            Wait(3);
            Think(army, Defend(x, 21f), Defend(y, 40f));
            Is(army, AiBehavior.DefendSettlement, x);

            Reset(); // nobody is on his way yet
            ModSettings.HelpBesieged = false;
            Besiege(x, ArmyOf(Lord(Them), Lord(Them)));
            MobileParty other = ArmyOf(At(10f), Lord(), Lord());
            Think(other, Siege(target, 20f));
            Wait(3);
            Think(other, Siege(target, 20f), Defend(x, 21f));
            Is(other, AiBehavior.BesiegeSettlement, target);
        });

        Run("help: he stops waiting when it is hopeless, but not for his own place", () =>
        {
            foreach (bool own in new[] { false, true })
            {
                Reset(); // nobody left over who could come
                Settlement x = Fort("X", Us), home = Town("Home");
                Besiege(x, ArmyOf(Lord(Them), Lord(Them)));
                MobileParty lord = At(5f), friend = At(5f);
                if (own) x.OwnerClan = lord.LeaderHero.Clan;
                Think(lord, Defend(x, 5f));
                Wait(6);
                Think(lord, Defend(x, 5f), Patrol(home, 6f));
                Is(lord, AiBehavior.DefendSettlement, x); // two against two: not hopeless
                friend.IsActive = false;
                Wait(6);
                Think(lord, Defend(x, 5f), Patrol(home, 6f));
                Is(lord, own ? AiBehavior.DefendSettlement : AiBehavior.PatrolAroundPoint, own ? x : home);
                if (!own) Logged("defend X -> patrol Home | stopped by events after 12 h | hopeless");
            }
        });
    }

    private static void RunAttacker()
    {
        Run("attacker: a battle that our side starts sends no helper home", () =>
        {
            foreach (bool help in new[] { true, false })
            {
                foreach (MapEvent battle in new[] { new MapEvent { IsSiegeOutside = true }, new MapEvent { IsSallyOut = true }, new MapEvent { IsBlockade = true }, new MapEvent { IsBlockade = true, IsFinalized = true } })
                {
                    Reset();
                    ModSettings.HelpBesieged = help;
                    Settlement x = Fort("X", Us), home = Town("Home");
                    MobileParty besieger = Lord(Them), first = At(5f), second = At(20f);
                    Besiege(x, besieger);
                    foreach (MobileParty lord in new[] { first, second }) Think(lord, DefendIfOffered(lord, x));
                    Wait(5);
                    Fight(x, first, besieger, battle);
                    Wait(1);
                    Think(second, DefendIfOffered(second, x).Append(Visit(home, 1f)).ToArray());
                    Is(second, help ? AiBehavior.DefendSettlement : AiBehavior.GoToSettlement, help ? x : home);
                    True(x.LastAttackerParty == (help ? besieger : first), $"help {help}: the attacker of the place");
                    if (!help) Logged("defend X -> visit Home | finished after 6 h | done");
                }
            }
        });

        Run("attacker: every hour, for a loaded save and when the lord who began the siege leaves the others", () =>
        {
            Settlement x = Fort("X", Us), y = Fort("Y", Us);
            MobileParty first = Lord(Them), second = Lord(Them), helper = At(5f);
            Besiege(x, first);
            second.BesiegerCamp = x.SiegeEvent.BesiegerCamp;
            x.LastAttackerParty = second;
            y.LastAttackerParty = helper;
            foreach (Settlement place in new[] { x, y }) _keeper.HourlyTickSettlement(place);
            True(x.LastAttackerParty == second, "one of the besiegers: nothing to do");
            True(y.LastAttackerParty == helper, "no siege: nothing to do");
            x.LastAttackerParty = helper;
            _keeper.HourlyTickSettlement(x);
            True(x.LastAttackerParty == first, "loaded in the middle of a battle");
            first.BesiegerCamp = null;
            x.SiegeEvent.BesiegerCamp.LeaderParty = second;
            _keeper.HourlyTickSettlement(x);
            True(x.LastAttackerParty == second, "the first one has left");
            x.LastAttackerParty = null;
            _keeper.HourlyTickSettlement(x);
            True(x.LastAttackerParty == second, "forgotten");
        });

        Run("attacker: when the battle ends the siege, the game's own attacker is back", () =>
        {
            foreach (string end in new[] { "relieved", "stormed", "left", "off" })
            {
                Reset();
                Settlement x = Fort("X", Us);
                MobileParty besieger = Lord(Them), helper = At(5f);
                Besiege(x, besieger);
                Fight(x, helper, besieger, new MapEvent { IsSiegeOutside = true });
                True(x.LastAttackerParty == besieger, "during the battle");
                if (end == "stormed") Fight(x, besieger, helper, new MapEvent());
                if (end == "left") besieger.MapEvent = null;
                if (end == "off") ModSettings.HelpBesieged = false;
                EndSiege(x);
                True(x.LastAttackerParty == (end == "relieved" ? helper : besieger), end);
            }
        });
    }

    // AiMilitaryBehavior.cs 435: only while the attacker of the place is an enemy.
    private static (AIBehaviorData, float)[] DefendIfOffered(MobileParty lord, Settlement place) =>
        place.LastAttackerParty is { IsActive: true } attacker && attacker.MapFaction.IsAtWarWith(lord.MapFaction) ? new[] { DefendByGame(lord, place) } : Array.Empty<(AIBehaviorData, float)>();

    // MapEvent.Initialize: whoever starts a battle at a place becomes its attacker. A strong fleet breaks the blockade at once, that battle
    // is over before anybody hears of it (BlockadeBattleEventComponent.CheckLiftingBlockade).
    private static void Fight(Settlement place, MobileParty attacker, MobileParty defender, MapEvent battle)
    {
        battle.MapEventSettlement = place;
        battle.AttackerSide = new MapEventSide { LeaderParty = attacker.Party };
        if (!battle.IsFinalized) attacker.MapEvent = defender.MapEvent = battle;
        place.LastAttackerParty = attacker;
        _keeper.OnMapEventStarted(battle, attacker.Party, defender.Party);
        _watcher.OnMapEventStarted(battle, attacker.Party, defender.Party);
    }

    private static void Join(MobileParty party, MapEvent battle)
    {
        party.MapEvent = battle;
        _watcher.OnPartyAddedToMapEvent(party.Party);
    }

    private static void RunTurnBack()
    {
        Run("turn back: an army at the walls goes to save a place of its realm, with the goals on and off", () =>
        {
            foreach ((bool help, bool goals) in new[] { (true, true), (true, false), (false, true), (false, false) })
            {
                Reset();
                ModSettings.HelpBesieged = help;
                ModSettings.KeepGoals = goals;
                (MobileParty army, Settlement target, Settlement place) = AtTheWalls(besiegers: 2); // 300 against 200
                SiegeEvent siege = target.SiegeEvent;
                Wait(3);
                Think(army, Siege(target, 40f), Defend(place, 12f));
                TickSiege(siege);
                Is(army, help ? AiBehavior.DefendSettlement : AiBehavior.BesiegeSettlement, help ? place : target);
                True(help == (target.SiegeEvent == null), $"help {help}, goals {goals}: the siege goes on only without the setting");
                if (!help) continue;
                Logged("gives up Target to save Home");
                Logged("siege Target -> defend Home | left unfinished after 3 h | called for help");
                _watcher.HourlyTick();
                Logged("Target held, the army turned back after 3 h | nobody came to help");
                _watcher.DailyTick();
                Logged("armies turned back 1");
                Wait(3);
                Think(army, Siege(target, 11f), Defend(place, 12f));
                Is(army, AiBehavior.DefendSettlement, place);
            }
        });

        Run("turn back: only when it is enough together", () =>
        {
            (MobileParty army, Settlement target, Settlement place) = AtTheWalls(besiegers: 3); // 300 against 300, 312 are needed
            Wait(3);
            Think(army, Siege(target, 40f), Defend(place, 12f));
            Is(army, AiBehavior.BesiegeSettlement, target);
            MobileParty friend = At(20f);
            Wait(3);
            Think(army, Siege(target, 40f), Defend(place, 12f));
            Is(army, AiBehavior.DefendSettlement, place);
            True(Reliefs.CallsFor(friend, place, 100f, out ReliefOutlook seen) && seen.OnTheirWay == 300f, "now the others count on the army and come, too");
        });

        Run("turn back: it takes its own target first when there is time for both", () =>
        {
            Settlement target = Fort("Target"), place = Fort("Home", Us);
            MobileParty army = ArmyOf(At(10f), Lord(), Lord());
            Think(army, Siege(target, 10f));
            Besiege(target, army);
            Wait(39);
            Besiege(place, ArmyOf(Lord(Them), Lord(Them)));
            Wait(3); // 18 hours to go + 10 of rest + 10 of march, the other place holds for 57 hours
            Think(army, Siege(target, 40f), Defend(place, 12f));
            Is(army, AiBehavior.BesiegeSettlement, target);
            Wait(24); // its own siege takes longer than usual: 12 + 10 + 10 hours, the other place holds for 33 hours
            Think(army, Siege(target, 40f), Defend(place, 12f));
            Is(army, AiBehavior.BesiegeSettlement, target);
            Wait(3);
            Think(army, Siege(target, 40f), Defend(place, 12f));
            Is(army, AiBehavior.DefendSettlement, place);
        });

        Run("turn back: whether it is worth it, by character", () =>
        {
            foreach ((float worthHere, int calculating, bool own, bool turns) in new[]
            {
                (200f, 0, false, true), (201f, 0, false, false), (229f, -1, false, true), (231f, -1, false, false), (269f, -2, false, true),
                (171f, 1, false, false), (169f, 1, false, true), (131f, 2, false, false), (129f, 2, false, true), (900f, 2, true, true),
            })
            {
                Reset();
                (MobileParty army, Settlement target, Settlement place) = AtTheWalls(besiegers: 2);
                target.Worth = worthHere;
                army.LeaderHero.Calculating = calculating;
                if (own) place.OwnerClan = army.LeaderHero.Clan;
                Wait(3);
                Think(army, Siege(target, 40f), Defend(place, 12f));
                Is(army, turns ? AiBehavior.DefendSettlement : AiBehavior.BesiegeSettlement, turns ? place : target);
                if (own) Logged("siege Target -> defend Home | left unfinished after 3 h | own town or castle besieged");
            }
        });

        Run("turn back: not from an assault, not from too far away, not when another mod leads", () =>
        {
            (MobileParty army, Settlement target, Settlement place) = AtTheWalls(besiegers: 2);
            army.MapEvent = new TaleWorlds.CampaignSystem.MapEvents.MapEvent { MapEventSettlement = target };
            Wait(3);
            Think(army, Siege(target, 40f), Defend(place, 12f));
            Is(army, AiBehavior.BesiegeSettlement, target);
            army.MapEvent = null;
            Wait(3);
            ThinkDirected(army, Siege(target, 40f), Defend(place, 12f));
            Is(army, AiBehavior.BesiegeSettlement, target);
            True(army.BesiegerCamp != null, "still in the camp");
            army.ExtraWay = 61f * HourOfMarch - PlaceDistance;
            Wait(1);
            Think(army, Siege(target, 40f), Defend(place, 12f));
            Is(army, AiBehavior.BesiegeSettlement, target);
        });
    }

    private static void RunGathering()
    {
        Run("gathering army: it goes at once when everybody together is enough, with the goals on and off", () =>
        {
            foreach ((bool help, bool goals) in new[] { (true, true), (true, false), (false, true), (false, false) })
            {
                Reset();
                ModSettings.HelpBesieged = help;
                ModSettings.KeepGoals = goals;
                Settlement x = Fort("X", Us);
                Besiege(x, ArmyOf(Enumerable.Range(0, 5).Select(_ => Lord(Them)).ToArray())); // 500 men, 520 are needed
                MobileParty leader = Gathering(20f, arrived: 1, 30f, 30f, 30f, 65f); // 500 in time
                Wait(1); // the ways are worked out once per hour
                Think(leader, DefendByGame(leader, x));
                Is(leader, AiBehavior.GoToPoint, null);
                At(10f);
                Wait(3);
                Think(leader, DefendByGame(leader, x));
                Is(leader, help ? AiBehavior.DefendSettlement : AiBehavior.GoToPoint, help ? x : null);
                if (!help) continue;
                Logged("Lord stops gathering his army to save X | 2 of 6 parties are with him");
                Wait(3);
                Think(leader, DefendByGame(leader, x));
                Is(leader, AiBehavior.DefendSettlement, x);
                Equal(1, CaiLog.Lines.Count(l => l.Contains("stops gathering")), "written once");
                _watcher.DailyTick();
                Logged("stopped gathering to help 1");
            }
        });

        Run("gathering army: everybody counts on it, attackers too, but not on those who would come too late", () =>
        {
            Settlement x = Fort("X", Us), theirs = Fort("Theirs");
            Besiege(x, ArmyOf(Enumerable.Range(0, 5).Select(_ => Lord(Them)).ToArray())); // 520 are needed
            MobileParty lord = At(10f), leader = Gathering(20f, arrived: 1, 30f, 30f, 72f), yours = At(10f), gone = At(10f);
            foreach (MobileParty party in new[] { yours, gone }) Call(leader, party);
            yours.ActualClan = yours.LeaderHero.Clan = Clan.PlayerClan;
            gone.IsActive = false;
            Wait(1);
            True(!Reliefs.CallsFor(lord, x, 100f, out _), "500 are too few");
            Call(leader, At(10f));
            Wait(1);
            True(Reliefs.CallsFor(lord, x, 100f, out ReliefOutlook seen), "one more is called to the army: he goes");
            Near(500f, seen.CouldCome, "the leader, one who has arrived and three on their way");
            Equal(1, seen.LordsWhoCouldCome, "an army is one");
            Set(leader, AiBehavior.DefendSettlement, x, false);
            Near(500f, Reliefs.OutlookFor(x, lord, 100f).OnTheirWay, "on its way, with those who follow");
            Near(500f, Reliefs.OutlookFor(x, leader, 9000f).Own, "he does not count on those who come too late, either");
            MobileParty arrives = leader.Army.Parties[2];
            ((MBList<MobileParty>)leader.AttachedParties).Add(arrives);
            Near(500f, Reliefs.OutlookFor(x, leader, 9000f).Own, "one more has arrived in the same hour, he counts once");
            ((MBList<MobileParty>)leader.AttachedParties).Remove(arrives);
            leader.Army.Parties[4].ExtraWay = 65f * HourOfMarch - PlaceDistance;
            Wait(1);
            Near(600f, Reliefs.OutlookFor(x, lord, 100f).OnTheirWay, "on their way those who follow may be late by 12 hours, too");
            Near(600f, Reliefs.OutlookFor(x, leader, 9000f).Own, "the leader sees it the same way");
            leader.Army.Waiting = false;
            Near(200f, Reliefs.OutlookFor(x, leader, 200f).Own, "complete: the game's own number");

            MobileParty enemy = Gathering(20f, 1, Them, 30f, 61f);
            Near(300f, Reliefs.HelpFor(theirs), "attackers expect it");
            enemy.Army.Waiting = false;
            Near(200f, Reliefs.HelpFor(theirs), "with those who march with it");
        });

        Run("gathering army: nobody counts on a leader who wants to see more men", () =>
        {
            foreach ((int valor, bool own, bool comes) in new[] { (0, false, true), (-1, false, false), (-1, true, false), (1, false, true) })
            {
                Reset();
                Settlement x = Fort("X", Us);
                Besiege(x, ArmyOf(Lord(Them), Lord(Them), Lord(Them), Lord(Them), Lord(Them), Lord(Them))); // 600
                MobileParty lord = At(10f), leader = Gathering(20f, arrived: 1, 30f, 30f, 30f, 30f); // 700 together = x1.46, he wants x1.50 when he is cautious
                leader.LeaderHero.Valor = valor;
                if (own) x.OwnerClan = leader.LeaderHero.Clan;
                Wait(1);
                True(comes == Reliefs.CallsFor(lord, x, 100f, out ReliefOutlook seen), $"valor {valor}, own place {own}: the other lord goes {comes}");
                Near(comes ? 600f : 0f, seen.CouldCome, "men he counts on");
                Equal(comes ? 1 : 0, seen.LordsWhoCouldCome, "lords he counts on");
                True(comes == Reliefs.CallsFor(leader, x, 0f, out _), "the leader himself");
            }
        });

        Run("gathering army: called in the same hour, its lords are counted at once", () =>
        {
            Settlement x = Fort("X", Us);
            Besiege(x, ArmyOf(Lord(Them), Lord(Them), Lord(Them))); // 312 are needed
            MobileParty[] lords = Enumerable.Range(0, 4).Select(_ => At(10f)).ToArray();
            Wait(1);
            foreach (MobileParty lord in lords) Think(lord, DefendByGame(lord, x));
            Equal(4, lords.Count(l => Reliefs.IsHeadingTo(l, x)), "all four are on their way");
            MobileParty leader = lords[0];
            leader.Army = new Army { LeaderParty = leader };
            Call(leader, leader);
            foreach (MobileParty lord in lords.Skip(1)) Call(leader, lord); // they have their old order until their next decision
            Set(leader, AiBehavior.GoToPoint, null, false);
            Near(400f, Reliefs.OutlookFor(x, leader, 400f).Together, "nobody counts twice");
            Think(leader, DefendByGame(leader, x));
            Is(leader, AiBehavior.DefendSettlement, x);
        });

        Run("gathering army: it goes on gathering when the siege is over or hopeless", () =>
        {
            foreach ((string end, bool own, bool goals) in new[] { ("held", false, true), ("fell", false, true), ("besieged by others", false, true), ("held", false, false), ("hopeless", false, true), ("hopeless", true, true), ("goes on", false, true), ("fight", false, true) })
            {
                Reset();
                ModSettings.KeepGoals = goals;
                Settlement x = Fort("X", Us);
                Besiege(x, ArmyOf(Lord(Them), Lord(Them)));
                MobileParty leader = Gathering(20f, arrived: 1, 30f, 30f), friend = At(10f);
                if (own) x.OwnerClan = leader.LeaderHero.Clan;
                Wait(1);
                Think(leader, DefendByGame(leader, x));
                Is(leader, AiBehavior.DefendSettlement, x);
                if (end is not "hopeless" and not "goes on") EndSiege(x);
                if (end is "fell" or "besieged by others") x.MapFaction = Them;
                if (end == "besieged by others") Besiege(x, Lord(Allies));
                if (end == "fight") leader.MapEvent = new TaleWorlds.CampaignSystem.MapEvents.MapEvent();
                if (end == "hopeless") foreach (MobileParty party in leader.Army.Parties.Skip(2).Append(friend)) party.IsActive = false; // 200 are left
                if (end == "hopeless") Reinforce(x);
                Wait(3);
                Think(leader, Defend(x, 5f));
                bool stays = end is "goes on" or "fight" || own;
                Is(leader, stays ? AiBehavior.DefendSettlement : AiBehavior.Hold, stays ? x : null);
            }
        });

        Run("gathering army: not when it is short of food or in a fight, and a complete army decides as before", () =>
        {
            Settlement x = Fort("X", Us), target = Fort("Target");
            Besiege(x, Lord(Them));
            MobileParty leader = Gathering(20f, arrived: 1, 30f);
            leader.Food = leader.AttachedParties[0].Food = 10f; // two days
            Wait(1);
            Think(leader, DefendByGame(leader, x));
            Is(leader, AiBehavior.GoToPoint, null);
            leader.Food = leader.AttachedParties[0].Food = 100f;
            leader.MapEvent = new TaleWorlds.CampaignSystem.MapEvents.MapEvent();
            Think(leader, DefendByGame(leader, x));
            Is(leader, AiBehavior.GoToPoint, null);
            leader.MapEvent = null;
            leader.Army.Waiting = false;
            ThinkDirected(leader, Siege(target, 9f), DefendByGame(leader, x));
            Is(leader, AiBehavior.GoToPoint, null); // another mod leads it
            Think(leader, Siege(target, 90f), DefendByGame(leader, x));
            Is(leader, AiBehavior.BesiegeSettlement, target); // no goal yet: the best score wins
            Set(leader, AiBehavior.DefendSettlement, x, false);
            EndSiege(x);
            ThinkDirected(leader, Siege(target, 9f));
            Is(leader, AiBehavior.DefendSettlement, x); // the game takes the order back
        });
    }

    // Two more parties join the besiegers.
    private static void Reinforce(Settlement place)
    {
        for (int i = 0; i < 2; i++) Lord(Them).BesiegerCamp = place.SiegeEvent.BesiegerCamp;
    }

    // An army that still gathers: the leader and those who have arrived are this far from every place, the others are on their way to him.
    private static MobileParty Gathering(float hours, int arrived, params float[] others) => Gathering(hours, arrived, null, others);

    private static MobileParty Gathering(float hours, int arrived, Kingdom kingdom, params float[] others)
    {
        MobileParty leader = At(hours, kingdom);
        leader.Army = new Army { LeaderParty = leader };
        Call(leader, leader);
        for (int i = 0; i < arrived; i++)
        {
            MobileParty party = At(hours, kingdom);
            Call(leader, party);
            ((MBList<MobileParty>)leader.AttachedParties).Add(party);
        }

        foreach (float way in others) Call(leader, At(way, kingdom));
        Set(leader, AiBehavior.GoToPoint, null, false);
        return leader;
    }

    private static void Call(MobileParty leader, MobileParty party)
    {
        party.Army = leader.Army;
        ((MBList<MobileParty>)leader.Army.Parties).Add(party);
    }

    private static void RunFear()
    {
        Run("attackers expect help: how much lowers the siege score", () =>
        {
            // 1.3 times the attackers would beat them: up to 0.8 of that is harmless, from 1.25 of it on it is too much.
            foreach ((float help, float factor) in new[] { (0f, 1f), (1040f, 1f), (1332.5f, 0.625f), (1625f, 0.25f), (9000f, 0.25f) })
            {
                Near(factor, ReliefRules.SiegeScoreFactor(help, 1000f), $"{help} men against 1000");
            }

            Near(1f, ReliefRules.SiegeScoreFactor(500f, 0f), "no attackers, no division by zero");
        });

        Run("attackers expect help: only from those who could be there in time", () =>
        {
            Settlement target = Fort("Target"), other = Fort("Other");
            ((MBList<Town>)Us.Fiefs).Add(Fort("Home", Us).Town);
            ModSettings.SecureCastles = false;
            MobileParty attackers = ArmyOf(Lord(), Lord()); // 200 men: no fear up to 208, full fear from 325 on
            float Score() => SiegeByGame(attackers, target);
            Near(10f, Score(), "nobody could help");
            MobileParty near = At(20f, Them), late = At(61f, Them), inside = At(0f, Them), busy = At(5f, Them), yours = At(5f, Them);
            inside.CurrentSettlement = target; // the game counts him as a defender already
            busy.BesiegedSettlement = other;
            yours.ActualClan = yours.LeaderHero.Clan = Clan.PlayerClan;
            Wait(1);
            Near(100f, Reliefs.HelpFor(target), "one of the five counts");
            Near(10f, Score(), "one lord is harmless");
            MobileParty[] more = { At(30f, Them), At(40f, Them), At(59f, Them) };
            Wait(1);
            Near(2.5f, Score(), "four lords in time");
            foreach (MobileParty lord in more) lord.IsActive = false;
            Near(10f, Score(), "gone in the same hour");
            foreach (MobileParty lord in more) lord.IsActive = true;
            True(near.IsActive && late.IsActive, "all alive");

            ModSettings.HelpBesieged = false;
            Near(10f, Score(), "setting off");
            ModSettings.HelpBesieged = true;
            target.IsUnderSiege = true;
            Near(10f, Score(), "a siege that is going on is finished");
            target.IsUnderSiege = false;
            Us.Fiefs = new MBList<Town>();
            Near(10f, Score(), "a realm without land takes what it can get");
        });

        Run("attackers expect help: the worse of help and garrison counts, not both", () =>
        {
            Settlement target = Fort("Target");
            ((MBList<Town>)Us.Fiefs).Add(Fort("Home", Us).Town);
            MobileParty weak = Band(Us, (Recruit, 40, 0)); // could leave 10 men behind of 139
            float garrison = Garrisons.OutlookFor(weak, 40f, target).SiegeScoreFactor;
            True(garrison is > 0.25f and < 0.4f, $"garrison alone x{garrison:0.00}");
            Near(10f * garrison, SiegeByGame(weak, target), "nobody could help");
            for (int i = 0; i < 4; i++) At(10f, Them);
            Wait(1);
            Near(2.5f, SiegeByGame(weak, target), "much help: x0.25, not x0.25 of the rest");
        });

        Run("attackers expect help: a place that changes hands is looked at anew at once", () =>
        {
            Settlement place = Fort("Place");
            for (int i = 0; i < 3; i++) At(10f, Them);
            Near(300f, Reliefs.HelpFor(place), "their three lords");
            place.MapFaction = Us;
            At(10f);
            Near(100f, Reliefs.HelpFor(place), "our one lord, in the same hour");
        });

        Run("siege log: sieges against much help", () =>
        {
            Settlement x = Fort("X", Us), y = Fort("Y", Us);
            Besiege(x, Lord(Them));
            for (int i = 0; i < 3; i++) At(10f);
            Wait(1);
            Besiege(y, Lord(Them));
            Logged("X (Us) besieged by Lord (Them) with 100 | 0 could come with 0 = x0.00 of the 80 expected | siege score x1.00");
            Logged("Y (Us) besieged by Lord (Them) with 100 | 3 could come with 300 = x3.75 of the 80 expected | siege score x0.25");
            for (int i = 0; i < 9; i++) At(10f, Us); // attackers count the besiegers as they are today: 1.2 of what beats them, not 1.5
            Settlement z = Fort("Z", Us);
            Wait(1);
            Besiege(z, ArmyOf(Lord(Them), Lord(Them), Lord(Them), Lord(Them), Lord(Them), Lord(Them), Lord(Them), Lord(Them), Lord(Them), Lord(Them)));
            Logged("Z (Us) besieged by Lord (Them) with 1000 | 12 could come with 1200 = x1.50 of the 800 expected | siege score x0.79");
            _watcher.DailyTick();
            Logged("started 3, against much help 1 | going on 3, over 0.");
        });
    }

    // The score of a siege as the game would see it, with the mod's wrapper in between. The game alone: 10.
    private static float SiegeByGame(MobileParty attackers, Settlement place, Army.ArmyTypes mission = Army.ArmyTypes.Besieger)
    {
        CaiTargetScoreCalculatingModel model = new();
        model.Initialize(new FixedScores { Score = 10f });
        return model.GetTargetScoreForFaction(place, mission, attackers, attackers.GetTotalLandStrengthWithFollowers());
    }

    // An army of 300 men at the walls of Target, 10 hours away from Home, which gets besieged in the same hour.
    private static (MobileParty Army, Settlement Target, Settlement Place) AtTheWalls(int besiegers)
    {
        Settlement target = Fort("Target"), place = Fort("Home", Us);
        MobileParty army = ArmyOf(At(10f), Lord(), Lord());
        Think(army, Siege(target, 10f));
        Besiege(target, army);
        Besiege(place, ArmyOf(Enumerable.Range(0, besiegers).Select(_ => Lord(Them)).ToArray()));
        return (army, target, place);
    }

    // SiegeEvent.Tick: a leader with another order leaves the camp.
    private static void TickSiege(SiegeEvent siege)
    {
        MobileParty leader = siege.BesiegerCamp.LeaderParty;
        if (leader.DefaultBehavior != AiBehavior.BesiegeSettlement) leader.BesiegerCamp = null;
    }

    // The option as the game would offer it, with the mod's wrapper in between.
    private static (AIBehaviorData, float) DefendByGame(MobileParty lord, Settlement place)
    {
        CaiTargetScoreCalculatingModel model = new();
        model.Initialize(new DefenseScores());
        return Defend(place, model.GetTargetScoreForFaction(place, Army.ArmyTypes.Defender, lord, lord.GetTotalLandStrengthWithFollowers()));
    }

    // DefaultTargetScoreCalculatingModel 129-186 and 282. Worth and distance of the place are always 20.
    private sealed class DefenseScores : FixedScores
    {
        public override float GetTargetScoreForFaction(Settlement targetSettlement, Army.ArmyTypes missionType, MobileParty mobileParty, float ourStrength)
        {
            float besiegers = targetSettlement.SiegeEvent.BesiegerCamp.Parties.Sum(p => p.Party.EstimatedStrength), others = 0f;
            foreach (MobileParty party in mobileParty.MapFaction.WarPartyComponents.Select(c => c.MobileParty))
            {
                if (party != mobileParty && party.DefaultBehavior == AiBehavior.DefendSettlement && party.TargetSettlement == targetSettlement) others += party.Party.EstimatedStrength;
            }

            float limit = Math.Max(100f, besiegers) * 1.1f, power = (ourStrength + others) / besiegers;
            if (ourStrength + others < limit) power *= 0.9f;
            if (others > limit * 1.75f) power *= 0.25f;
            if (ourStrength < besiegers) power *= MathF.Pow(ourStrength / besiegers, 0.25f);
            return Math.Min(2f, power) * 20f;
        }
    }

    private static void ResetPart3()
    {
        ModSettings.HelpBesieged = true;
        ModSettings.OneWarAtATime = true;
        ModSettings.RecoverFirst = true;
        Reliefs.Clear();
        WarPlans.Clear();
        Hero.MainHero = new Hero { Name = "You" };
        Kingdom.All.Clear();
        Kingdom.All.AddRange(new[] { Us, Them, Allies });
        Us.Enemies.Clear();
        Us.Enemies.Add(Them);
        Them.Enemies.Clear();
        Them.Enemies.Add(Us);
        _armyModel = new CaiArmyManagementCalculationModel();
        _sieges = new SiegeLog();
        _watcher = new SiegeWatcher(_sieges);
        SiegeEvent.Ended = siege =>
        {
            _keeper.OnSiegeEventEnded(siege);
            _watcher.OnSiegeEventEnded(siege);
        };
    }

    // A lord this many hours of march away from every place.
    private static MobileParty At(float hours, Kingdom kingdom = null)
    {
        MobileParty lord = Lord(kingdom);
        lord.ExtraWay = hours * HourOfMarch - PlaceDistance;
        return lord;
    }

    private const float PlaceDistance = 40f; // Settlement.Distance of the stub

    private static ReliefOutlook Seen(Settlement place) => Reliefs.OutlookFor(place, null, 0f);

    private static void Besiege(Settlement place, MobileParty leader, params MobileParty[] others)
    {
        SiegeEvent siege = new() { BesiegedSettlement = place };
        siege.BesiegerCamp.SiegeEvent = siege;
        siege.BesiegerCamp.LeaderParty = leader;
        place.SiegeEvent = siege;
        leader.BesiegerCamp = siege.BesiegerCamp;
        foreach (MobileParty other in others) other.BesiegerCamp = siege.BesiegerCamp;
        place.LastAttackerParty = leader;
        _keeper.OnSiegeEventStarted(siege);
        _watcher.OnSiegeEventStarted(siege);
    }

    // KingdomManager.SiegeCompleted: the siege is over before the place changes hands.
    private static void EndSiege(Settlement place, bool isTaken = false)
    {
        foreach (MobileParty party in place.SiegeEvent.BesiegerCamp.Parties.Where(p => p.AttachedTo == null).ToList()) party.BesiegerCamp = null;
        if (isTaken) _watcher.OnSettlementOwnerChanged(place, true, Them.Leader, Us.Leader, Them.Leader, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege);
        _watcher.HourlyTick();
    }

    private static void Hurry(MobileParty lord, Settlement place)
    {
        Set(lord, AiBehavior.DefendSettlement, place, false);
        _watcher.TickPartialHourlyAi(lord);
    }
}
