using System;
using System.Linq;
using CampaignAIOverhaul.Behaviors;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using HarvestAndProduction.Behaviors;
using HarvestAndProduction.PartyComponents;
using HarvestAndProduction.Patches;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Library;

// Part 8: break-ins, food from the stock of a besieged place, the player's limit.
internal static partial class Program
{
    private static readonly BreakInCase GoodCase = new()
    {
        Tie = BreakInTie.Owner, Men = 100, MaxMen = 200, Losses = 20, HealthyMen = 100, ArrivalHour = 20f, OddsWith = 0.9f, OddsWithout = 0.5f, LordsAhead = 1, FoodDays = 10f, FoodDaysWithout = 10f, Dice = 0.3f,
    };

    private static void RunPart8()
    {
        _isPart8 = true;
        Run("break-in: the chance by bond, odds, courage and relation", () =>
        {
            foreach ((BreakInTie tie, float bad, float middle, float good) in new[]
                     {
                         (BreakInTie.CloseKinInside, 0.95f, 0.95f, 0.95f), (BreakInTie.Owner, 0.15f, 0.5f, 0.85f), (BreakInTie.Family, 0.1f, 0.425f, 0.75f), (BreakInTie.Friend, 0.03f, 0.315f, 0.6f), (BreakInTie.None, 0f, 0f, 0f),
                     })
            {
                Near(bad, BreakInRules.Chance(tie, 100, 0, 0.2f), $"{tie}, hopeless");
                Near(bad, BreakInRules.Chance(tie, 100, 0, 0.5f), $"{tie}, bad");
                Near(middle, BreakInRules.Chance(tie, 100, 0, 0.75f), $"{tie}, middle");
                Near(good, BreakInRules.Chance(tie, 100, 0, 1f), $"{tie}, good");
                Near(good, BreakInRules.Chance(tie, 100, 0, 3f), $"{tie}, very good");
            }

            Near(0.36f, BreakInRules.Chance(BreakInTie.Friend, 50, 0, 1f), "relation 50");
            Near(0.48f, BreakInRules.Chance(BreakInTie.Friend, 75, 0, 1f), "relation 75");
            Near(0.85f, BreakInRules.Chance(BreakInTie.Owner, -50, 0, 1f), "in his own clan the relation does not matter");
            Near(0.5f, BreakInRules.Chance(BreakInTie.Owner, 0, 0, 0.3f, isLastStand: true), "last stand, hopeless");
            Near(0.675f, BreakInRules.Chance(BreakInTie.Owner, 0, 0, 0.75f, isLastStand: true), "last stand, middle");
            Near(0.85f, BreakInRules.Chance(BreakInTie.Owner, 0, 0, 1f, isLastStand: true), "last stand, good");
            Near(0.1f, BreakInRules.Chance(BreakInTie.Family, 0, 0, 0.3f, isLastStand: true), "last stand, family as always");
            float brave = BreakInRules.Chance(BreakInTie.Owner, 0, 2, 0.75f), cautious = BreakInRules.Chance(BreakInTie.Owner, 0, -2, 0.75f);
            True(brave > 0.55f && cautious < 0.45f, $"brave {brave:0.00}, cautious {cautious:0.00}");
        });

        Run("break-in: the first reason that applies", () =>
        {
            Judged(BreakInAnswer.Goes, GoodCase, "a good case");
            Judged(BreakInAnswer.NoTie, GoodCase with { Tie = BreakInTie.None, Men = 201 }, "a stranger");
            Judged(BreakInAnswer.TooManyMen, GoodCase with { Men = 201, Losses = 101 }, "201 men");
            Judged(BreakInAnswer.Goes, GoodCase with { Men = 200 }, "200 men");
            Judged(BreakInAnswer.TooFewMen, GoodCase with { Losses = 101, ArrivalHour = 99f }, "nobody would arrive");
            Judged(BreakInAnswer.TooFewMen, GoodCase with { HealthyMen = 39 }, "19 would arrive");
            Judged(BreakInAnswer.Goes, GoodCase with { HealthyMen = 40 }, "20 would arrive");
            Judged(BreakInAnswer.Goes, GoodCase with { Tie = BreakInTie.CloseKinInside, HealthyMen = 21 }, "his wife is inside, 1 would arrive");
            Judged(BreakInAnswer.TooFewMen, GoodCase with { Tie = BreakInTie.CloseKinInside, HealthyMen = 20 }, "his wife is inside, nobody would arrive");
            Judged(BreakInAnswer.TooLate, GoodCase with { RideHours = 12.1f, ArrivalHour = 48.1f, IsReliefPossible = true }, "over 48 hours");
            Judged(BreakInAnswer.Goes, GoodCase with { RideHours = 12f, ArrivalHour = 112f }, "over 48 hours, but he is close by");
            Judged(BreakInAnswer.Goes, GoodCase with { RideHours = 20f, ArrivalHour = 60f, HoldsUntilHour = 61f }, "over 48 hours, but the besiegers wait");
            Judged(BreakInAnswer.TooLate, GoodCase with { RideHours = 20f, ArrivalHour = 62f, HoldsUntilHour = 61f }, "they do not wait that long");
            Judged(BreakInAnswer.ReliefIsPossible, GoodCase with { IsReliefPossible = true, OddsWithout = 2f }, "relief");
            Judged(BreakInAnswer.HoldsAlready, GoodCase with { OddsWithout = 1.3f, LordsAhead = 2 }, "it holds");
            Judged(BreakInAnswer.Goes, GoodCase with { OddsWithout = 1.3f, FoodDaysWithout = 4.9f }, "it holds, but hunger comes");
            Judged(BreakInAnswer.EnoughOthers, GoodCase with { LordsAhead = 2, Dice = 0.99f }, "two others");
            Judged(BreakInAnswer.TooRisky, GoodCase with { Dice = 0.75f }, "his dice"); // chance 0.71
            Judged(BreakInAnswer.TooLittleFood, GoodCase with { Tie = BreakInTie.Friend, Relation = 100, FoodDays = 2.9f }, "a friend and no food");
            Judged(BreakInAnswer.Goes, GoodCase with { FoodDays = 0f }, "the owner and no food");

            BreakInCase onHisWay = GoodCase with { IsOnHisWay = true, RideHours = 20f, ArrivalHour = 60f, Dice = 0.99f };
            Judged(BreakInAnswer.Goes, onHisWay, "on his way: no second roll, no clock");
            Judged(BreakInAnswer.TooManyMen, onHisWay with { Men = 201 }, "on his way he has grown");
            Judged(BreakInAnswer.ReliefIsPossible, onHisWay with { IsReliefPossible = true }, "on his way relief has come");
            Judged(BreakInAnswer.EnoughOthers, onHisWay with { LordsAhead = 2 }, "on his way two others are first");

            BreakInCase lastStand = GoodCase with { IsLastStand = true, Men = 900, LordsAhead = 7 };
            Judged(BreakInAnswer.Goes, lastStand, "last stand: no limit of men or parties");
            Judged(BreakInAnswer.TooFewMen, lastStand with { HealthyMen = 39 }, "last stand: too few men");
            Judged(BreakInAnswer.TooLate, lastStand with { RideHours = 20f, ArrivalHour = 60f }, "last stand: too late");
            Judged(BreakInAnswer.HoldsAlready, lastStand with { OddsWithout = 1.3f }, "last stand: it holds");
            Judged(BreakInAnswer.Goes, lastStand with { Dice = 0.49f, OddsWith = 0.3f }, "last stand: hopeless, but he has nothing to lose");
            Judged(BreakInAnswer.TooRisky, lastStand with { Dice = 0.51f, OddsWith = 0.3f }, "last stand: his dice");
            Judged(BreakInAnswer.TooRisky, GoodCase with { Dice = 0.49f, OddsWith = 0.3f }, "no last stand: too risky");
        });

        Run("break-in: walls, losses, food as in the game", () =>
        {
            float[] expected = { 2.53f, 2.92f, 3.31f };
            for (int level = 1; level <= 3; level++) Near(expected[level - 1], BreakInRules.Odds(100f, BreakInRules.WallAdvantage(level, false, default), BreakInRules.WallPower(10f), 100f), $"walls of level {level}");
            SiegeWorks all = new() { HasRam = true, HasImprovedRam = true, Towers = 2, Engines = 2, FireEngines = 1 };
            Near(5f / 2.01f, BreakInRules.WallAdvantage(1, false, all), "all engines");
            Near(2f / 1.57f, BreakInRules.WallAdvantage(1, true, default), "walls down");
            Near(0.8f, BreakInRules.WallPower(96f), "four days");
            Near(0.6f, BreakInRules.WallPower(106f), "ten hours more");
            Near(1.25f, BreakInRules.WallPowerToday(10f, default), "no ram, no tower");
            Near(1f, BreakInRules.WallPowerToday(10f, new SiegeWorks { HasRam = true }), "no tower");
            True(BreakInRules.Odds(100f, 3f, 0.8f, 0f) > 1000f, "nobody outside");

            Near(0.12f, BreakInRules.LossShare(50f, 100f), "a small siege");
            Near(0.169f, BreakInRules.LossShare(400f, 100f), "four times his men");
            Near(0.24f, BreakInRules.LossShare(5000f, 100f), "a huge siege");

            Equal(4, RationRules.FoodFor(1f, 5f, 100f), "what is missing for a day");
            Equal(0, RationRules.FoodFor(5f, 5f, 100f), "enough for a day");
            Equal(5, RationRules.FoodFor(-3f, 5f, 100f), "a debt is not paid");
            Equal(2, RationRules.FoodFor(0f, 5f, 2.9f), "never more than there is");
            Equal(0, RationRules.FoodFor(0f, 5f, 0.9f), "nothing left");
            Equal(0, RationRules.FoodFor(0f, -1f, 100f), "he eats nothing");
        });

        Run("break-in: the dice are always the same and evenly spread", () =>
        {
            int[] tenths = new int[10];
            for (int lord = 0; lord < 200; lord++)
            {
                for (int place = 0; place < 100; place++) tenths[(int)(BreakInRules.Dice("lord_" + lord, "castle_" + place, 2_000_000 + place) * 10f)]++;
            }

            True(tenths.All(n => n is > 1800 and < 2200), "20000 rolls: " + string.Join(" ", tenths));
            True(BreakInRules.Dice("lord_1", "town_A1", 5) == BreakInRules.Dice("lord_1", "town_A1", 5), "the same again");
            True(BreakInRules.Dice("lord_1", "town_A1", 5) != BreakInRules.Dice("lord_1", "town_A1", 6), "another siege, another roll");
            True(BreakInRules.Dice("lord_1", "1town", 5) != BreakInRules.Dice("lord_11", "town", 5), "names do not run together");
        });

        Run("break-in: who is close to a place", () =>
        {
            Settlement place = Fort("Home", Us);
            Hero owner = place.OwnerClan.Leader, him = Lord().LeaderHero;
            Tied(BreakInTie.None, him, place, "a stranger");
            him.Relations[owner] = 49;
            Tied(BreakInTie.None, him, place, "relation 49");
            him.Relations[owner] = 50;
            Tied(BreakInTie.Friend, him, place, "relation 50");
            ((MBList<Hero>)place.OwnerClan.AliveLords).Add(owner);
            him.Spouse = new Hero { Name = "Wife", Father = owner };
            Tied(BreakInTie.Family, him, place, "his wife is the owner's daughter");

            Hero brother = new() { Name = "Brother", Father = new Hero() }, wife = him.Spouse;
            him.Father = brother.Father;
            ((MBList<Hero>)place.HeroesWithoutParty).Add(brother);
            Tied(BreakInTie.Owner, him, place, "his brother is inside");
            MobileParty hers = Lord();
            hers.LeaderHero = wife;
            place.Parties.Add(hers);
            Tied(BreakInTie.CloseKinInside, him, place, "his wife is inside");
            wife.PartyBelongedToAsPrisoner = new PartyBase();
            Tied(BreakInTie.Owner, him, place, "as a prisoner she does not count");
            Tied(BreakInTie.Owner, Owner(place, 10f).LeaderHero, place, "his clan's place");
        });

        Run("break-in: rides there, waits for no one, goes in at the walls", () =>
        {
            Settlement place = Fort("Home", Us), other = Fort("Other", Us);
            MobileParty lord = Owner(place, 10f);
            Besiege(place, Army400());
            Lucky(lord, place);
            Think(lord, Defend(place, 1f), Patrol(other, 9f));
            Is(lord, AiBehavior.DefendSettlement, place);
            True(BreakIns.TargetOf(lord) == place && lord.CurrentSettlement == null, "he is on his way");
            Logged("Lord (Owner, relation 0) and the break-in at Home: goes | odds 0.50 with him, 0.00 without");
            Wait(6);
            _keeper.TickPartialHourlyAi(lord);
            True(lord.CurrentSettlement == null, "not at the walls yet");
            Unlucky(lord, place);
            Think(lord, Defend(place, 1f), Patrol(other, 9f));
            Is(lord, AiBehavior.DefendSettlement, place);

            lord.Position = new CampaignVec2(3f, 0f); // waits 2.4 around the besiegers
            _keeper.TickPartialHourlyAi(lord);
            True(lord.CurrentSettlement == place && place.Parties.Contains(lord), "he is inside");
            True(lord.ShortTermTargetSettlement == place, "the game does not put him out again");
            Equal(79, lord.MemberRoster.TotalManCount, "5 men and 17% are lost");
            True(BreakIns.TargetOf(lord) == null, "no longer on his way");
            Equal(0, Notices.Shown.Count, "not the player's business");
            _keeper.TickPartialHourlyAi(lord);
            Equal(79, lord.MemberRoster.TotalManCount, "only once");
            Equal(1, CaiLog.Lines.Count(l => l.Contains("goes")), "one line per answer");
            place.Town.FoodStocks = 50f;
            EndSiege(place);
            Logged("came in during the siege 1");
        });

        Run("break-in: a lord with ships and a blockaded port, on land and at sea", () =>
        {
            foreach (bool atSea in new[] { false, true })
            {
                Settlement place = Fort(atSea ? "Port" : "Port by land", Us);
                (place.HasPort, place.PortPosition) = (true, new CampaignVec2(0f, 40f));
                MobileParty lord = Owner(place, 10f);
                Besiege(place, Army400());
                place.SiegeEvent.IsBlockadeActive = true;
                Lucky(lord, place);
                Wait(100); // long after the 48 hours, but he is close by
                lord.IsCurrentlyAtSea = atSea;
                Think(lord, Option(AiBehavior.DefendSettlement, place, 1f, byPort: true));
                True(BreakIns.TargetOf(lord) == place, $"at sea {atSea}: he goes");

                if (atSea)
                {
                    lord.Position = place.GatePosition;
                    _keeper.TickPartialHourlyAi(lord);
                    True(lord.CurrentSettlement == null, "a ship is not at the gate");
                    lord.Position = new CampaignVec2(0f, 54f); // the game lets him wait up to 5 x 2.4 around the port
                    place.SiegeEvent.IsBlockadeActive = false;
                    _keeper.TickPartialHourlyAi(lord);
                    True(lord.CurrentSettlement == null && lord.MemberRoster.TotalManCount == 100, "the blockade is broken: the game lets him in, without losses");
                    place.SiegeEvent.IsBlockadeActive = true;
                }
                else
                {
                    lord.Position = new CampaignVec2(3f, 0f);
                }

                _keeper.TickPartialHourlyAi(lord);
                True(lord.CurrentSettlement == place, $"at sea {atSea}: he is inside");
                Equal(79, lord.MemberRoster.TotalManCount, $"at sea {atSea}: his losses");
                ((MBList<TaleWorlds.CampaignSystem.Party.PartyComponents.WarPartyComponent>)Us.WarPartyComponents).Clear();
            }
        });

        Run("break-in: works with goals off, not with its own option or 'help besieged' off", () =>
        {
            foreach ((bool goals, bool help, bool breakIn, bool goes) in new[] { (false, true, true, true), (true, false, true, false), (true, true, false, false) })
            {
                (ModSettings.KeepGoals, ModSettings.HelpBesieged, ModSettings.BreakIn) = (goals, help, breakIn);
                Settlement place = Fort("Home", Us);
                MobileParty lord = Owner(place, 10f);
                Besiege(place, Army400());
                Lucky(lord, place);
                Think(lord, Defend(place, 1f), Patrol(Fort("Other", Us), 9f));
                True(BreakIns.TargetOf(lord) == place == goes, $"goals {goals}, help {help}, break-in {breakIn}");
                ((MBList<TaleWorlds.CampaignSystem.Party.PartyComponents.WarPartyComponent>)Us.WarPartyComponents).Clear();
            }

            ModSettings.BreakIn = true;
            Settlement home = Fort("Home2", Us);
            MobileParty rider = Owner(home, 10f);
            Besiege(home, Army400());
            Lucky(rider, home);
            Think(rider, Defend(home, 1f));
            ModSettings.BreakIn = false;
            rider.Position = home.GatePosition;
            _keeper.TickPartialHourlyAi(rider);
            True(rider.CurrentSettlement == null && BreakIns.TargetOf(rider) == null, "switched off on his way: he stays outside");
        });

        Run("shelter: who runs into the place when he is chased at the walls", () =>
        {
            BreakInCase chased = GoodCase with { Dice = 0.99f, LordsAhead = 5, HealthyMen = 21, OddsWith = 0.1f, FoodDays = 0f, IsReliefPossible = true };
            True(BreakInRules.FindsShelter(chased), "his own place: also with bad dice and odds");
            True(BreakInRules.FindsShelter(chased with { Tie = BreakInTie.CloseKinInside }), "his wife is inside");
            True(!BreakInRules.FindsShelter(chased with { HealthyMen = 20 }), "nobody would get through");
            True(!BreakInRules.FindsShelter(chased with { Tie = BreakInTie.None, IsLastStand = true }), "a stranger");
            True(!BreakInRules.FindsShelter(chased with { Men = 201 }) && BreakInRules.FindsShelter(chased with { Men = 201, IsLastStand = true }), "the limit of men, not in a last stand");
            BreakInCase friend = GoodCase with { Tie = BreakInTie.Friend, Dice = 0.99f };
            True(BreakInRules.FindsShelter(friend), "a friend");
            True(!BreakInRules.FindsShelter(friend with { OddsWith = 0.49f }), "a friend, the place is about to fall");
            True(!BreakInRules.FindsShelter(friend with { LordsAhead = 2 }), "a friend, enough others");
            True(!BreakInRules.FindsShelter(friend with { FoodDays = 2f }), "a friend, too little food");
        });

        Run("shelter: a lord with bad dice waits outside and runs in when he is chased", () =>
        {
            (Settlement place, MobileParty lord, MobileParty enemy) = Waiting();
            _keeper.Tick(0.1f);
            True(lord.CurrentSettlement == null, "nobody chases him: he waits");

            Chase(lord, enemy);
            lord.ShortTermBehavior = AiBehavior.FleeToGate;
            _keeper.Tick(0.1f);
            True(lord.CurrentSettlement == null, "he reaches a free castle nearby");

            lord.ShortTermBehavior = AiBehavior.FleeToPoint;
            lord.ShortTermTargetParty = null;
            _keeper.Tick(0.1f);
            True(lord.CurrentSettlement == null, "he only flees from a storm");

            Chase(lord, enemy);
            place.Party.PlaceEvent = new MapEvent();
            _keeper.Tick(0.1f);
            True(lord.CurrentSettlement == null, "not during a battle at the walls");

            place.Party.PlaceEvent = null;
            lord.Position = new CampaignVec2(50f, 0f);
            _keeper.Tick(0.1f);
            True(lord.CurrentSettlement == null, "too far away");

            lord.Position = new CampaignVec2(3f, 0f);
            _keeper.Tick(0.1f);
            True(lord.CurrentSettlement == place && lord.ShortTermTargetSettlement == place, "he is inside and stays there");
            Equal(79, lord.MemberRoster.TotalManCount, "the way in costs the same men");
            Logged("breaks into Home and loses 21 men, 79 men are with him | chased by party");
            _keeper.Tick(0.1f);
            Equal(79, lord.MemberRoster.TotalManCount, "only once");
        });

        Run("shelter: not with the setting off, in an army or with another order", () =>
        {
            foreach ((string what, Action<MobileParty> change) in new (string, Action<MobileParty>)[]
                     {
                         ("setting off", _ => ModSettings.BreakIn = false),
                         ("in an army", lord => lord.Army = ArmyOf(lord, Lord(Us)).Army),
                         ("another order", lord => (lord.DefaultBehavior, lord.TargetSettlement) = (AiBehavior.PatrolAroundPoint, Fort("Other", Us))),
                         ("gone", lord => { lord.IsActive = false; _keeper.OnPartyRemoved(new PartyBase { MobileParty = lord }); }),
                     })
            {
                Reset();
                (_, MobileParty lord, MobileParty enemy) = Waiting();
                Chase(lord, enemy);
                change(lord);
                _keeper.Tick(0.1f);
                True(lord.CurrentSettlement == null && lord.MemberRoster.TotalManCount == 100, $"{what}: stays outside");
            }
        });

        Run("shelter: who would lose all his men stays outside and is asked once an hour", () =>
        {
            (_, MobileParty lord, MobileParty enemy) = Waiting();
            lord.MemberRoster.AddToCounts(lord.MemberRoster.GetCharacterAtIndex(0), 0, woundedCount: 90);
            Chase(lord, enemy);
            _keeper.Tick(0.1f);
            _keeper.Tick(0.1f);
            True(lord.CurrentSettlement == null, "he stays outside");
            Equal(1, CaiLog.Lines.Count(l => l.Contains("finds no way into Home")), "one line for all frames");
        });

        Run("shelter: after loading he is watched before his first decision", () =>
        {
            Settlement place = Fort("Home", Us);
            MobileParty lord = Owner(place, 10f);
            Besiege(place, Army400());
            Unlucky(lord, place);
            (lord.DefaultBehavior, lord.TargetSettlement, lord.Position) = (AiBehavior.DefendSettlement, place, new CampaignVec2(3f, 0f));
            _keeper.TickPartialHourlyAi(lord);
            Chase(lord, Lord(Them));
            _keeper.Tick(0.1f);
            True(lord.CurrentSettlement == place, "he is inside");
        });

        Run("shelter: a friend who saves himself gets no thanks", () =>
        {
            Settlement place = Fort("Home", Us);
            place.Town.GarrisonParty = Garrisoned(place, 300);
            MobileParty friend = Friend(place, 10f), enemy = Lord(Them);
            Besiege(place, Army400());
            Unlucky(friend, place);
            Think(friend, Defend(place, 1f));
            friend.LeaderHero.Relations[place.OwnerClan.Leader] = 60;
            _keeper.TickPartialHourlyAi(friend);
            friend.Position = new CampaignVec2(3f, 0f);
            Chase(friend, enemy);
            _keeper.Tick(0.1f);
            True(friend.CurrentSettlement == place, "he is inside");
            Equal(60, friend.LeaderHero.Relations[place.OwnerClan.Leader], "the relation stays");
        });

        Run("break-in: who stays outside", () =>
        {
            Stays("unlucky", (lord, place) => Unlucky(lord, place));
            Stays("too many men", (lord, place) =>
            {
                ModSettings.BreakInMaxMen = 99;
                lord.ActualClan = lord.LeaderHero.Clan = new Clan();
                lord.LeaderHero.Relations[place.OwnerClan.Leader] = 100;
            });
            Stays("in an army", (lord, _) => ArmyOf(lord, Lord()));
            Stays("a stranger", (lord, _) => lord.LeaderHero.Clan = new Clan());
            Stays("player's clan", (lord, place) => lord.ActualClan = lord.LeaderHero.Clan = place.OwnerClan = Clan.PlayerClan);
            Stays("too far away", (lord, _) => lord.ExtraWay = 49f * HourOfMarch - PlaceDistance);
            Stays("hungry himself", (lord, _) => lord.Food = 5f);
            Stays("in a battle", (lord, _) => lord.MapEvent = new MapEvent());
            Stays("a strong garrison", (_, place) => Garrisoned(place, 210)); // 210 x 2.53 / 400 = 1.33
            Stays("the port is open, the game lets him in", (_, _) => { }, byPort: true);
            Stays("a battle for the blockade", (_, place) =>
            {
                place.SiegeEvent.IsBlockadeActive = true;
                place.SiegeEvent.BesiegerCamp.LeaderParty.MapEvent = new MapEvent();
            }, byPort: true);
            Stays("somebody can save it", (_, _) => { for (int i = 0; i < 4; i++) At(5f); Wait(1); }); // the lords of a realm are looked up once an hour
        });

        Run("break-in: the limit of men is not for the ruler, the owner's clan and a last stand", () =>
        {
            foreach ((string who, int places, bool goes) in new[] { ("friend", 3, false), ("ruler", 3, true), ("owner", 3, true), ("friend", 2, true) })
            {
                Reset();
                Settlement place = Fort("Home", Us);
                Us.Fiefs = Places(places);
                MobileParty lord = who == "owner" ? Owner(place, 10f) : Friend(place, 10f);
                Hero before = Us.Leader;
                if (who == "ruler") Us.Leader = lord.LeaderHero;
                Besiege(place, Army400());
                Lucky(lord, place);
                ModSettings.BreakInMaxMen = 99;
                Think(lord, Defend(place, 1f));
                Us.Leader = before;
                True(BreakIns.TargetOf(lord) == place == goes, $"{who}, {places} places left: goes {goes}");
            }
        });

        Run("rebels without a kingdom defend their only town, too", () =>
        {
            foreach ((string what, bool isLucky, bool isOn, bool isKingdom, bool goes, int asked) in new[]
            {
                ("good dice", true, true, false, true, 1), ("bad dice", false, true, false, false, 1),
                ("switched off", true, false, false, false, 0), ("a kingdom has the game's own offers", true, true, true, false, 0),
            })
            {
                Reset();
                ModSettings.HelpBesieged = isOn;
                Kingdom rebels = new() { Name = "Rebels", IsKingdomFaction = isKingdom };
                rebels.Enemies.Add(Them);
                Them.Enemies.Add(rebels);
                MobileParty lord = Lord(rebels);
                rebels.Leader = lord.LeaderHero;
                Settlement town = Fort("Town", rebels, isTown: true), village = Village("Village", rebels);
                ((MBList<Town>)rebels.Fiefs).Add(town.Town);
                town.Distance = 10f * HourOfMarch;
                lord.Position = new CampaignVec2(50f, 0f);
                AiMilitaryBehavior.Offers = [Defend(town, 0.01f)];
                AiMilitaryBehavior.Asked = 0;

                Think(lord, Patrol(village, 1.5f));
                Is(lord, AiBehavior.PatrolAroundPoint, village);
                Equal(0, AiMilitaryBehavior.Asked, $"{what}: no siege, no question");

                lord.MemberRoster.AddToCounts(CharacterObject.Recruit, 150); // 250 men: only a last stand has no limit
                Besiege(town, Army400());
                if (isLucky) Lucky(lord, town);
                else Unlucky(lord, town);
                Wait(6);
                Think(lord, Patrol(village, 1.5f));
                Equal(asked, AiMilitaryBehavior.Asked, $"{what}: asked");
                if (!goes)
                {
                    Is(lord, AiBehavior.PatrolAroundPoint, village);
                    continue;
                }

                Is(lord, AiBehavior.DefendSettlement, town);
                Wait(6);
                Think(lord, Patrol(village, 1.5f));
                Is(lord, AiBehavior.DefendSettlement, town);
                True(lord.Ai.AttackInitiative < 1f, "does not run into the besiegers");
                lord.Position = town.GatePosition;
                _keeper.TickPartialHourlyAi(lord);
                True(lord.CurrentSettlement == town, "breaks in");
                Think(lord, Visit(village, 1f));
                Equal(2, AiMilitaryBehavior.Asked, "inside nobody asks any more");
            }
        });

        Run("break-in: in a last stand the ruler counts like the owner", () =>
        {
            Drama();
            Settlement place = Fort("Home", Us);
            MobileParty lord = At(10f), stranger = At(10f);
            lord.Position = new CampaignVec2(50f, 0f);
            Hero before = Us.Leader;
            Us.Leader = lord.LeaderHero;
            Tied(BreakInTie.None, lord.LeaderHero, place, "the ruler, 3 places left");
            Us.Fiefs = Places(2);
            Tied(BreakInTie.Owner, lord.LeaderHero, place, "the ruler, 2 places left");
            Tied(BreakInTie.None, stranger.LeaderHero, place, "another lord without a bond");
            Hates(lord.LeaderHero, place.OwnerClan.Leader, 100);
            Tied(BreakInTie.Owner, lord.LeaderHero, place, "the ruler, although he hates the owner");

            Besiege(place, Army400());
            Lucky(lord, place);
            Think(lord, Defend(place, 1f));
            True(BreakIns.TargetOf(lord) == place, "he rides there");
            Us.Fiefs = Places(3);
            lord.Position = place.GatePosition;
            _keeper.TickPartialHourlyAi(lord);
            True(lord.CurrentSettlement == null && BreakIns.TargetOf(lord) == null, "the realm has a third place again: he gives up");
            Us.Fiefs = Places(2);
            Think(lord, Defend(place, 1f));
            _keeper.TickPartialHourlyAi(lord);
            Us.Leader = before;
            True(lord.CurrentSettlement == place, "he is inside");
        });

        Run("break-in: relief first, also for one who is at the walls already", () =>
        {
            Settlement place = Fort("Home", Us);
            MobileParty lord = Owner(place, 10f);
            Besiege(place, Army400());
            Lucky(lord, place);
            Think(lord, Defend(place, 1f));
            True(BreakIns.TargetOf(lord) == place, "alone he would go in");
            for (int i = 0; i < 4; i++) At(5f);
            Wait(1);
            lord.Position = place.GatePosition;
            _keeper.TickPartialHourlyAi(lord);
            True(lord.CurrentSettlement == null && BreakIns.TargetOf(lord) == null, "four lords have come near: he fights outside");
            Is(lord, AiBehavior.DefendSettlement, place);
            Logged("no, the place can be saved from outside, gives up on his way");
        });

        Run("break-in: two parties at most, the owner's clan before friends", () =>
        {
            Settlement place = Fort("Home", Us);
            MobileParty friend1 = Friend(place, 10f), friend2 = Friend(place, 10f), owner = Owner(place, 10f), late = Owner(place, 10f);
            MobileParty[] lords = { friend1, friend2, owner, late };
            Besiege(place, ArmyOf(Enumerable.Range(0, 6).Select(_ => Lord(Them)).ToArray())); // 600: even four cannot save it
            foreach (MobileParty lord in lords) Lucky(lord, place);
            foreach (MobileParty lord in lords.Take(3)) Think(lord, Defend(place, 1f));
            True(lords.Take(3).All(l => BreakIns.TargetOf(l) == place), "two friends, then one of the clan");

            friend1.Position = place.GatePosition;
            _keeper.TickPartialHourlyAi(friend1);
            True(friend1.CurrentSettlement == null && BreakIns.TargetOf(friend1) == null, "the first friend sees two others");
            friend2.Position = owner.Position = place.GatePosition;
            _keeper.TickPartialHourlyAi(friend2);
            _keeper.TickPartialHourlyAi(owner);
            True(friend2.CurrentSettlement == place && owner.CurrentSettlement == place, "the second friend and the owner's clan are inside");
            Think(late, Defend(place, 1f));
            True(BreakIns.TargetOf(late) == null, "two are inside");
            Logged("no, enough others");
            friend2.IsActive = false; // beaten inside
            Think(late, Defend(place, 1f));
            True(BreakIns.TargetOf(late) == place, "there is room again");
        });

        Run("break-in: a friend is thanked and needs food there, the player hears of his own places", () =>
        {
            Settlement place = Fort("Home", Us);
            MobileParty friend = Friend(place, 10f);
            Hero owner = place.OwnerClan.Leader;
            Besiege(place, Army400());
            Lucky(friend, place);
            place.Town.FoodChange = -100f; // 200 food for 105 a day
            Think(friend, Defend(place, 1f));
            True(BreakIns.TargetOf(friend) == null, "too little food");
            Logged("no, too little food there");
            place.Town.FoodChange = -20f;
            Think(friend, Defend(place, 1f));
            MobileParty.MainParty = Lord();
            MobileParty.MainParty.CurrentSettlement = place;
            friend.Position = place.GatePosition;
            _keeper.TickPartialHourlyAi(friend);
            Equal(105, Relations.Between(friend.LeaderHero, owner), "relation");
            Equal(105, Relations.Between(owner, friend.LeaderHero), "relation of the owner");
            True(Notices.Shown.SequenceEqual(new[] { "Lord broke into Home, 21 men lost" }), string.Join("; ", Notices.Shown));
        });

        Run("break-in: waits during a battle, gives up with another order or when the siege is over", () =>
        {
            Settlement place = Fort("Home", Us);
            MobileParty lord = Owner(place, 10f), second = Owner(place, 10f);
            Besiege(place, Army400());
            foreach (MobileParty one in new[] { lord, second }) { Lucky(one, place); Think(one, Defend(place, 1f)); one.Position = new CampaignVec2(50f, 0f); }
            lord.Position = place.GatePosition;
            place.Party.PlaceEvent = new MapEvent();
            _keeper.TickPartialHourlyAi(lord);
            True(lord.CurrentSettlement == null && BreakIns.TargetOf(lord) == place, "the storm has begun: he waits");
            place.Party.PlaceEvent = null;
            Set(lord, AiBehavior.PatrolAroundPoint, place, false);
            _keeper.TickPartialHourlyAi(lord);
            True(lord.CurrentSettlement == null && BreakIns.TargetOf(lord) == null, "another order");
            EndSiege(place);
            second.Position = place.GatePosition;
            _keeper.TickPartialHourlyAi(second);
            True(second.CurrentSettlement == null && BreakIns.TargetOf(second) == null, "the siege is over");
            Equal(100, second.MemberRoster.TotalManCount, "nobody is lost");
        });

        Run("break-in: who no longer decides for himself makes room for others", () =>
        {
            foreach ((string what, Action<MobileParty> change) in new (string, Action<MobileParty>)[]
                     {
                         ("called to an army", p => ArmyOf(Lord(), p)), ("dead", p => p.LeaderHero = null), ("in the player's clan", p => p.ActualClan = p.LeaderHero.Clan = Clan.PlayerClan),
                     })
            {
                foreach (bool isAsked in new[] { true, false })
                {
                    Reset();
                    Settlement place = Fort("Home", Us);
                    MobileParty lord = Owner(place, 10f), other = Owner(place, 10f);
                    Besiege(place, Army400());
                    Lucky(lord, place);
                    Think(lord, Defend(place, 1f));
                    Equal(1, BreakIns.CaseOf(other, place, BreakInTie.Owner).LordsAhead, $"{what}: before");
                    change(lord);
                    if (what != "in the player's clan") Equal(0, BreakIns.CaseOf(other, place, BreakInTie.Owner).LordsAhead, $"{what}: at once");
                    if (isAsked) _keeper.AiHourlyTick(lord, new PartyThinkParams());
                    else _keeper.TickPartialHourlyAi(lord);
                    True(BreakIns.TargetOf(lord) == null, $"{what}, asked {isAsked}: off the list");
                    Lucky(other, place);
                    Think(other, Defend(place, 1f));
                    True(BreakIns.TargetOf(other) == place, $"{what}, asked {isAsked}: the other one goes");
                }
            }
        });

        Run("break-in: does not turn back for help that was too weak when he set out", () =>
        {
            foreach (bool isHelping in new[] { false, true })
            {
                Reset();
                Settlement place = Fort("Home", Us);
                MobileParty lord = Owner(place, 10f);
                for (int i = 0; i < 3; i++) At(5f); // 400 against 320 that will be left: 1.25, between 1.2 and 1.3
                Besiege(place, Army400());
                Lucky(lord, place);
                if (isHelping) Set(lord, AiBehavior.DefendSettlement, place, false);
                Think(lord, Defend(place, 1f));
                True(BreakIns.TargetOf(lord) == place == !isHelping, $"rides there to help already {isHelping}: sets out");
                Think(lord, Defend(place, 1f));
                lord.Position = place.GatePosition;
                _keeper.TickPartialHourlyAi(lord);
                True(lord.CurrentSettlement == place == !isHelping, $"rides there to help already {isHelping}: inside");
            }
        });

        Run("break-in: takes the place he is closest to", () =>
        {
            Settlement friendly = Fort("Friendly", Us), own = Fort("Own", Us);
            friendly.OwnerClan = new Clan { Leader = new Hero { Name = "Friend" } };
            MobileParty lord = Owner(own, 10f);
            lord.LeaderHero.Relations[friendly.OwnerClan.Leader] = 100;
            Besiege(friendly, Army400());
            Besiege(own, Army400());
            string id = Enumerable.Range(0, 100000).Select(i => "l" + i).First(i => new[] { friendly, own }.All(p => BreakInRules.Dice(i, p.StringId, (long)CampaignTime.Hour) < 0.02f));
            lord.LeaderHero.StringId = id;
            Think(lord, Defend(friendly, 5f), Defend(own, 1f));
            Is(lord, AiBehavior.DefendSettlement, own);
        });

        Run("break-in: who sails in counts, after loading everybody close who is inside", () =>
        {
            Settlement place = Fort("Home", Us);
            MobileParty sailor = Owner(place, 10f), stranger = Lord(), early = Owner(place, 10f), lord = Owner(place, 10f);
            place.Parties.Add(early);
            early.CurrentSettlement = place;
            Besiege(place, Army400());
            Equal(0, BreakIns.CaseOf(lord, place, BreakInTie.Owner).LordsAhead, "who was there before does not count");
            EnterSettlementAction.ApplyForParty(sailor, place);
            EnterSettlementAction.ApplyForParty(stranger, place);
            Equal(1, BreakIns.CaseOf(lord, place, BreakInTie.Owner).LordsAhead, "the sailor counts, the stranger does not");
            Equal(100, sailor.MemberRoster.TotalManCount, "he lost nobody");
            BreakIns.Clear();
            Equal(2, BreakIns.CaseOf(lord, place, BreakInTie.Owner).LordsAhead, "after loading");
        });

        Run("break-in: the odds count the garrison, half of it with the player inside", () =>
        {
            Settlement place = Fort("Home", Us);
            Garrisoned(place, 100);
            MobileParty villagers = Lord();
            villagers.IsVillager = true;
            place.Parties.Add(villagers);
            Besiege(place, Army400());
            Near(100f, SiegeOdds.StrengthInside(place), "inside");
            Near(400f, SiegeOdds.StrengthOfBesiegers(place.SiegeEvent), "besiegers");
            Logged("Home at the start: odds 0.63 with finished engines");
            MobileParty.MainParty = new MobileParty { CurrentSettlement = place };
            Near(50f, SiegeOdds.StrengthInside(place), "with the player inside");
            Near(3.18f, SiegeOdds.WallAdvantage(place), "walls");
            place.SiegeEvent.GetSiegeEventSide(BattleSideEnum.Attacker).SiegeEngines.Engines.AddRange(new[]
            {
                new SiegeEvent.SiegeEngineConstructionProgress { SiegeEngine = DefaultSiegeEngineTypes.Trebuchet, IsConstructed = true },
                new SiegeEvent.SiegeEngineConstructionProgress { SiegeEngine = DefaultSiegeEngineTypes.FireOnager },
            });
            Near(5f / 1.65f, SiegeOdds.WallAdvantage(place), "one trebuchet stands, the onager is not ready");
        });

        Run("besieged place feeds the parties inside", () =>
        {
            Settlement place = Fort("Home", Us);
            Garrisoned(place, 100).Food = 0f;
            MobileParty lord = Lord(), full = Lord(), you = Lord();
            MobileParty.MainParty = you;
            you.ActualClan = you.LeaderHero.Clan = Clan.PlayerClan;
            foreach (MobileParty party in new[] { lord, full, you }) place.Parties.Add(party);
            lord.Food = you.Food = 1f;
            SiegeFoodKeeper food = new();
            food.HourlyTickSettlement(place);
            Near(1f, lord.Food, "no siege, no food");
            Besiege(place, Army400());
            food.HourlyTickSettlement(place);
            Near(5f, lord.Food, "a day for the lord");
            Near(5f, you.Food, "a day for you");
            Near(100f, full.Food, "who has enough gets nothing");
            Near(92f, place.Town.FoodStocks, "the stock");
            food.HourlyTickSettlement(place);
            Near(92f, place.Town.FoodStocks, "nothing more in the next hour");
            lord.Food = you.Food = -5f; // together with the 4 from before less than nothing
            you.Party.IsStarving = true;
            food.HourlyTickSettlement(place);
            Near(87f, place.Town.FoodStocks, "you starve already: new food would be eaten at once");
            ModSettings.BreakIn = false;
            lord.Food = -20f;
            food.HourlyTickSettlement(place);
            Near(87f, place.Town.FoodStocks, "switched off");
        });

        Run("besieged places leave the feeding to the other mod", () =>
        {
            foreach (bool isTown in new[] { false, true })
            {
                HarvestApi.Connect();
                Settlement place = Fort("Home" + isTown, Us, isTown: isTown);
                MobileParty lord = Lord();
                lord.Food = 1f;
                place.Parties.Add(lord);
                Besiege(place, Army400());
                new SiegeFoodKeeper().HourlyTickSettlement(place);
                Near(1f, lord.Food, isTown ? "town" : "castle");
                HarvestApi.Clear();
                new SiegeFoodKeeper().HourlyTickSettlement(place);
                Near(5f, lord.Food, isTown ? "town, without it" : "castle, without it");
            }
        });

        Run("besiegers who wait give relief more time", () =>
        {
            Settlement place = Fort("Home", Us);
            Garrisoned(place, 100);
            MobileParty besieger = Army400();
            Besiege(place, besieger);
            SiegeEvent siege = place.SiegeEvent;
            SiegeStarveOutPatch.Waits = true;
            Wait(10);
            Near(50f, Reliefs.HoursLeft(siege), "early");
            Wait(45);
            Near(12f, Reliefs.HoursLeft(siege), "late");
            HarvestApi.Connect();
            Wait(1);
            SiegeStarveOutPatch.Asked = 0;
            Near(36f, Reliefs.HoursLeft(siege), "late, they starve it out");
            Near(36f, Reliefs.HoursLeft(siege), "the same for the next lord");
            Equal(1, SiegeStarveOutPatch.Asked, "asked once an hour");
            MobileParty.MainParty = besieger;
            Near(12f, Reliefs.HoursLeft(siege), "nobody knows what the player will do");
            MobileParty.MainParty = null;
            Wait(1);
            SiegeStarveOutPatch.BreachDays = 1f;
            Near(24f, Reliefs.HoursLeft(siege), "they wait for the next wall to fall");
            Wait(1);
            SiegeStarveOutPatch.BreachDays = 0.1f;
            Near(12f, Reliefs.HoursLeft(siege), "a wall is about to fall");
            Wait(1);
            SiegeStarveOutPatch.BreachDays = 5f;
            Near(36f, Reliefs.HoursLeft(siege), "a wall falls in some days");
            Wait(1);
            SiegeStarveOutPatch.Waits = false;
            Near(12f, Reliefs.HoursLeft(siege), "they no longer wait");
            place.Parties[0].MemberRoster.AddToCounts(CharacterObject.Recruit, 100); // 200 x 3.18 x 0.9 / 400
            Near(36f, Reliefs.HoursLeft(siege), "the walls hold for the next days");
        });

        Run("break-in: a strong garrison without food does not hold, whatever he brings", () =>
        {
            foreach ((float stock, bool goes) in new[] { (100f, true), (400f, false) }) // 2.5 and 10 days
            {
                Settlement place = Fort("Home" + stock, Us);
                Garrisoned(place, 210);
                (place.Town.FoodStocks, place.Town.FoodChange) = (stock, -40f);
                MobileParty lord = Owner(place, 10f);
                lord.Food = 300f;
                Besiege(place, Army400());
                Lucky(lord, place);
                Think(lord, Defend(place, 1f), Patrol(Fort("Other", Us), 9f));
                True(BreakIns.TargetOf(lord) == place == goes, $"{stock} in stock");
            }
        });

        Run("food on the market of a besieged town", () =>
        {
            foreach ((float market, bool goes) in new[] { (0f, false), (40f, false), (200f, true) }) // 2.8, 2.4 and 6 days
            {
                TownFoodEconomyBehavior.Market = market;
                HarvestApi.Connect();
                Settlement town = Fort("Town" + market, Us, isTown: true);
                (town.Town.FoodStocks, town.Town.FoodChange, town.Town.SoldFood) = (10f, -20f, 20f);
                MobileParty friend = Friend(town, 10f);
                friend.Food = 60f;
                Besiege(town, Army400());
                Lucky(friend, town);
                Think(friend, Defend(town, 1f), Patrol(Fort("Other", Us), 9f));
                True(BreakIns.TargetOf(friend) == town == goes, $"a friend, {market} on the market");
            }

            Near(0f, HarvestApi.MarketFood(Fort("Castle", Us)), "castles have no market");
            TownFoodEconomyBehavior.Fails = true;
            Near(0f, HarvestApi.MarketFood(Fort("Town", Us, isTown: true)), "the other mod fails");
            TownFoodEconomyBehavior.Fails = false;
            Equal(1, CaiLog.Errors.Count, "one error is logged");
            CaiLog.Errors.Clear();
        });

        Run("suppliers slip into their besieged castle at night", () =>
        {
            HarvestApi.Connect();
            (MobileParty party, Settlement castle) = Suppliers();
            ItemObject fish = new() { IsFood = true }, wool = new();
            party.ItemRoster.AddToCounts(DefaultItems.Grain, 60);
            party.ItemRoster.AddToCounts(fish, 1);
            party.ItemRoster.AddToCounts(wool, 10);
            NightRunner runner = new();
            Campaign.Current.IsNight = false;
            runner.HourlyTickParty(party);
            True(party.CurrentSettlement == null, "not by day");
            Campaign.Current.IsNight = true;
            runner.HourlyTickParty(party);
            True(party.CurrentSettlement == castle && castle.Parties.Contains(party), "they are inside");
            True(party.ShortTermTargetSettlement == castle, "the game does not put them out again");
            float share = BreakInRules.LossShare(400f, 30f);
            Equal(30 - (int)(30 * share), party.MemberRoster.TotalManCount, "men");
            Equal(60 - (int)Math.Round(60 * share) + 1, party.ItemRoster.TotalFood, "food");
            Equal(10, party.ItemRoster.GetElementCopyAtIndex(party.ItemRoster.Count - 1).Amount, "wool is not food");
            Logged("slip into Home");
            int men = party.MemberRoster.TotalManCount;
            runner.HourlyTickParty(party);
            Equal(men, party.MemberRoster.TotalManCount, "only once");
            (party.CurrentSettlement, party.StringId) = (null, party.StringId + "_next");
            (party.DefaultBehavior, party.TargetSettlement) = (AiBehavior.PatrolAroundPoint, castle);
            runner.HourlyTickParty(party);
            Wait(48);
            runner.HourlyTickParty(party);
            True(party.CurrentSettlement == castle, "the next suppliers in the same siege get in, too");
        });

        Run("the third night always works", () =>
        {
            HarvestApi.Connect();
            NightRunner runner = new();
            (MobileParty unlucky, Settlement castle) = Suppliers(dice => dice >= 0.7f);
            long start = (long)CampaignTime.Hour;
            for (int i = 0; BreakInRules.Dice(unlucky.StringId, castle.StringId, start) < 0.7f || BreakInRules.Dice(unlucky.StringId, castle.StringId, start + 1) < 0.7f; i++) unlucky.StringId = "unlucky_" + i;
            unlucky.ItemRoster.AddToCounts(DefaultItems.Grain, 60);
            Wait(14); // 22:00
            for (int night = 1; night <= 2; night++)
            {
                for (int i = 0; i < 4; i++, Wait(1)) runner.HourlyTickParty(unlucky);
                True(unlucky.CurrentSettlement == null && unlucky.ItemRoster.TotalFood == 60 && unlucky.MemberRoster.TotalManCount == 30, $"no way in, nothing is lost, night {night}");
                Equal(night, CaiLog.Lines.Count(l => l.Contains("stay outside Home: no way in tonight")), "one line per night");
                Wait(20);
            }

            unlucky.ExtraWay = 23f * HourOfMarch - castle.Distance;
            runner.HourlyTickParty(unlucky);
            True(unlucky.CurrentSettlement == castle, "third night, from the other end of their circle");

            Equal(1, BreakInRules.NightOf(1, 1, 2), "begun at 1:00, the same night");
            Equal(2, BreakInRules.NightOf(1, 22, 2), "begun at 1:00, the next evening");
            Equal(1, BreakInRules.NightOf(2, 25, 2), "begun at 2:00, 1:00 the next day");
            Equal(1, BreakInRules.NightOf(23, 25, 2), "past midnight");
            Equal(3, BreakInRules.NightOf(8, 70, 2), "third evening");
        });

        Run("suppliers slip into their besieged town", () =>
        {
            HarvestApi.Connect();
            (MobileParty party, Settlement town) = Suppliers();
            (town.IsCastle, party.PartyComponent) = (false, new TownSupplyLinePartyComponent());
            party.ActualClan = new Clan();
            new NightRunner().HourlyTickParty(party);
            True(party.CurrentSettlement == town, "also when the town has changed hands within the realm, and without food");
        });

        Run("suppliers who stay outside", () =>
        {
            foreach ((string why, Action<MobileParty, Settlement> change) in new (string, Action<MobileParty, Settlement>)[]
                     {
                         ("an ordinary party", (party, _) => party.PartyComponent = null),
                         ("without the other mod", (_, _) => HarvestApi.Clear()),
                         ("switched off", (_, _) => ModSettings.BreakIn = false),
                         ("help switched off", (_, _) => ModSettings.HelpBesieged = false),
                         ("on their way to buy food", (party, _) => party.DefaultBehavior = AiBehavior.GoToSettlement),
                         ("too far away", (party, castle) => party.ExtraWay = 12.1f * HourOfMarch - castle.Distance),
                         ("too far away for the third night", (party, castle) => { Wait(72); party.ExtraWay = 24.1f * HourOfMarch - castle.Distance; }),
                         ("in a battle", (party, _) => party.MapEvent = new MapEvent()),
                         ("the walls are stormed", (_, castle) => castle.Party.PlaceEvent = new MapEvent()),
                         ("the castle has a new owner", (_, castle) => castle.OwnerClan = new Clan()),
                         ("without food", (party, _) => party.ItemRoster.AddToCounts(DefaultItems.Grain, -60)),
                         ("without food on the third night", (party, _) => { Wait(72); party.ItemRoster.AddToCounts(DefaultItems.Grain, -60); }),
                         ("no garrison", (_, castle) => castle.Town.GarrisonParty = null),
                         ("the siege is over", (_, castle) => EndSiege(castle)),
                     })
            {
                Reset();
                HarvestApi.Connect();
                (MobileParty party, Settlement castle) = Suppliers();
                party.ItemRoster.AddToCounts(DefaultItems.Grain, 60);
                change(party, castle);
                new NightRunner().HourlyTickParty(party);
                True(party.CurrentSettlement == null, why);
            }
        });

        Run("patrol parties slip into their besieged home at night", () =>
        {
            NightRunner runner = new();
            (MobileParty patrol, Settlement castle) = Patrol();
            patrol.ActualClan = Clan.PlayerClan = castle.OwnerClan;
            runner.HourlyTickParty(patrol);
            True(patrol.CurrentSettlement == castle && patrol.ShortTermTargetSettlement == castle, "without the other mod, without food, on its way to a village, of the player");
            Equal(30 - (int)(30 * BreakInRules.LossShare(400f, 30f)), patrol.MemberRoster.TotalManCount, "men");
            True(SiegeOdds.StrengthInside(castle) > castle.Town.GarrisonParty.Party.CalculateCurrentStrength(), "it helps to defend");
            Equal(0, BreakIns.CaseOf(Owner(castle, 3f), castle, BreakInTie.Owner).LordsAhead, "it takes no place of a lord");

            HarvestApi.Connect();
            (MobileParty suppliers, _) = Suppliers();
            suppliers.HomeSettlement = suppliers.TargetSettlement = castle;
            suppliers.ActualClan = castle.OwnerClan;
            suppliers.ItemRoster.AddToCounts(DefaultItems.Grain, 60);
            for (int i = 0; BreakInRules.Dice(suppliers.StringId, castle.StringId, (long)castle.SiegeEvent.SiegeStartTime.ToHours) >= 0.7f; i++) suppliers.StringId = "others_" + i;
            runner.HourlyTickParty(suppliers);
            True(suppliers.CurrentSettlement == castle, "suppliers of the same castle get in, too");

            (MobileParty unlucky, Settlement _) = Patrol(dice => dice >= 0.7f);
            for (int i = 0; i < 3; i++) runner.HourlyTickParty(unlucky);
            True(unlucky.CurrentSettlement == null && unlucky.MemberRoster.TotalManCount == 30, "no way in, nobody is lost");
            Equal(1, CaiLog.Lines.Count(l => l.Contains("no way in tonight")), "one line per night");
            Wait(48);
            runner.HourlyTickParty(unlucky);
            True(unlucky.CurrentSettlement != null, "the third night always works");
        });

        Run("patrol parties that stay outside", () =>
        {
            foreach ((string why, Action<MobileParty, Settlement> change) in new (string, Action<MobileParty, Settlement>)[]
                     {
                         ("by day", (_, _) => Campaign.Current.IsNight = false),
                         ("switched off", (_, _) => ModSettings.BreakIn = false),
                         ("a coastal patrol", (party, _) => party.PatrolPartyComponent.IsNaval = true),
                         ("at sea", (party, _) => party.IsCurrentlyAtSea = true),
                         ("going ashore", (party, _) => party.IsTransitionInProgress = true),
                         ("about to disband", (party, _) => party.IsDisbanding = true),
                         ("too far away", (party, castle) => party.ExtraWay = 12.1f * HourOfMarch - castle.Distance),
                         ("in a battle", (party, _) => party.MapEvent = new MapEvent()),
                         ("the walls are stormed", (_, castle) => castle.Party.PlaceEvent = new MapEvent()),
                         ("the siege is over", (_, castle) => EndSiege(castle)),
                     })
            {
                Reset();
                (MobileParty patrol, Settlement castle) = Patrol();
                change(patrol, castle);
                new NightRunner().HourlyTickParty(patrol);
                True(patrol.CurrentSettlement == null, why);
            }
        });

        Run("the player's limit for break-ins", () =>
        {
            MobileParty you = MobileParty.MainParty = Lord();
            SiegeEvent siege = new() { BesiegedSettlement = Fort("Home", Us) };
            True(!BreakIns.IsPlayerTooBig(siege), "100 men");
            you.MemberRoster.AddToCounts(CharacterObject.Recruit, 100);
            True(!BreakIns.IsPlayerTooBig(siege), "200 men");
            MobileParty second = Lord();
            ArmyOf(you, second);
            True(BreakIns.IsPlayerTooBig(siege), "200 men and 100 in his army");
            True(!BreakIns.IsPlayerTooBig(null), "no siege");
            you.IsCurrentlyAtSea = true;
            True(!BreakIns.IsPlayerTooBig(siege), "through an open port");
            siege.IsBlockadeActive = true;
            True(BreakIns.IsPlayerTooBig(siege), "through a blockade");
            ModSettings.BreakIn = false;
            True(BreakIns.IsPlayerTooBig(siege), "also when lords do not break in");
            you.Army.LeaderParty = second;
            True(!BreakIns.IsPlayerTooBig(siege), "in an army of somebody else only his own men count");
        });

        Run("the player's limit for break-ins: ruler, own place, last stand", () =>
        {
            Hero you = Hero.MainHero;
            MobileParty.MainParty = Lord();
            MobileParty.MainParty.MemberRoster.AddToCounts(CharacterObject.Recruit, 200);
            Settlement place = Fort("Home", Us), foreign = Fort("Theirs", Them);
            SiegeEvent siege = new() { BesiegedSettlement = place }, foreignSiege = new() { BesiegedSettlement = foreign };
            you.MapFaction = Us;
            True(BreakIns.IsPlayerTooBig(siege), "a vassal");
            Hero before = Us.Leader;
            Us.Leader = you;
            True(!BreakIns.IsPlayerTooBig(siege), "the ruler");
            Us.Leader = before;
            you.Clan = place.OwnerClan;
            True(!BreakIns.IsPlayerTooBig(siege), "a place of his clan");
            you.Clan = new Clan();
            (Us.Fiefs, Them.Fiefs) = (Places(2), Places(2));
            True(!BreakIns.IsPlayerTooBig(siege), "a last stand");
            True(BreakIns.IsPlayerTooBig(foreignSiege), "the last stand of another realm");
            Them.Fiefs = new MBList<Town>();
        });

        _isPart8 = false;
        Us.Fiefs = new MBList<Town>();
    }

    private static void ResetPart8()
    {
        ModSettings.BreakIn = _isPart8;
        ModSettings.BreakInMaxMen = 200;
        if (_isPart8) Us.Fiefs = Places(3); // no last stand
        BreakIns.Clear();
        AiMilitaryBehavior.Offers = [];
        HarvestApi.Clear();
        SiegeStarveOutPatch.Waits = false;
        SiegeStarveOutPatch.BreachDays = float.MaxValue;
        Campaign.Current.IsNight = false;
        Notices.Shown.Clear();
        MobileParty.MainParty = null;
        EnterSettlementAction.Entered = (party, place) => _keeper.OnSettlementEntered(party, place, party.LeaderHero);
    }

    // The older tests are about everything else.
    private static bool _isPart8;

    private static MBList<Town> Places(int count)
    {
        MBList<Town> places = new();
        for (int i = 0; i < count; i++) places.Add(new Town());
        return places;
    }

    private static void Judged(BreakInAnswer expected, BreakInCase one, string what)
    {
        BreakInAnswer answer = BreakInRules.Judge(one);
        True(answer == expected, $"{what}: expected {expected}, got {answer}");
    }

    private static void Tied(BreakInTie expected, Hero lord, Settlement place, string what)
    {
        BreakInTie tie = BreakIns.TieOf(lord, place);
        True(tie == expected, $"{what}: expected {expected}, got {tie}");
    }

    // 30 men who circle around their besieged castle, 3 hours away.
    private static (MobileParty Party, Settlement Castle) Suppliers(Func<float, bool>? dice = null)
    {
        Campaign.Current.IsNight = true;
        Settlement castle = Fort("Home", Us);
        castle.Town.GarrisonParty = Garrisoned(castle, 100);
        castle.Distance = 3f * HourOfMarch;
        Besiege(castle, Army400());
        MobileParty party = new()
        {
            Name = "Suppliers", IsLordParty = false, PartyComponent = new CastleForagerPartyComponent(), HomeSettlement = castle, TargetSettlement = castle,
            DefaultBehavior = AiBehavior.PatrolAroundPoint, MapFaction = Us, ActualClan = castle.OwnerClan,
        };
        party.MemberRoster.AddToCounts(CharacterObject.Recruit, -70);
        dice ??= roll => roll < 0.7f;
        for (int i = 0; !dice(BreakInRules.Dice(party.StringId, castle.StringId, (long)castle.SiegeEvent.SiegeStartTime.ToHours)); i++) party.StringId = "suppliers_" + i;
        return (party, castle);
    }

    // 30 men on patrol around a village of their besieged castle, 3 hours away.
    private static (MobileParty Party, Settlement Castle) Patrol(Func<float, bool>? dice = null)
    {
        (MobileParty party, Settlement castle) = Suppliers(dice);
        (party.PartyComponent, party.TargetSettlement, party.ActualClan) = (new PatrolPartyComponent(), new Settlement { IsVillage = true }, null);
        return (party, castle);
    }

    // One of the owner's clan with bad dice, who waits outside his besieged castle.
    private static (Settlement Place, MobileParty Lord, MobileParty Enemy) Waiting()
    {
        Settlement place = Fort("Home", Us);
        MobileParty lord = Owner(place, 10f);
        Besiege(place, Army400());
        Unlucky(lord, place);
        Think(lord, Defend(place, 1f));
        lord.Position = new CampaignVec2(3f, 0f);
        _keeper.TickPartialHourlyAi(lord);
        True(lord.CurrentSettlement == null && BreakIns.TargetOf(lord) == null, "he does not break in by himself");
        return (place, lord, Lord(Them));
    }

    private static void Chase(MobileParty lord, MobileParty enemy) => (lord.ShortTermBehavior, lord.ShortTermTargetParty) = (AiBehavior.FleeToPoint, enemy);

    private static MobileParty Army400() => ArmyOf(Lord(Them), Lord(Them), Lord(Them), Lord(Them));

    private static MobileParty Owner(Settlement place, float hours)
    {
        MobileParty lord = At(hours);
        lord.ActualClan = lord.LeaderHero.Clan = place.OwnerClan;
        lord.Position = new CampaignVec2(50f, 0f);
        return lord;
    }

    private static MobileParty Friend(Settlement place, float hours)
    {
        MobileParty lord = At(hours);
        lord.LeaderHero.Relations[place.OwnerClan.Leader] = 100;
        lord.Position = new CampaignVec2(50f, 0f);
        return lord;
    }

    private static MobileParty Garrisoned(Settlement place, int men)
    {
        MobileParty garrison = new() { IsLordParty = false, IsGarrison = true, MapFaction = place.MapFaction, CurrentSettlement = place, Aggressiveness = 0f };
        garrison.MemberRoster.AddToCounts(CharacterObject.Recruit, men - 100);
        place.Parties.Add(garrison);
        return garrison;
    }

    private static void Lucky(MobileParty lord, Settlement place) => Roll(lord, place, dice => dice < 0.02f);
    private static void Unlucky(MobileParty lord, Settlement place) => Roll(lord, place, dice => dice > 0.98f);

    // Another name, until the dice fall as the test needs them.
    private static void Roll(MobileParty lord, Settlement place, Func<float, bool> isGood)
    {
        long start = (long)place.SiegeEvent.SiegeStartTime.ToHours;
        for (int i = 0; ; i++)
        {
            lord.LeaderHero.StringId = "lord_" + i;
            if (isGood(BreakInRules.Dice(lord.LeaderHero.StringId, place.StringId, start))) return;
        }
    }

    // One of the owner's clan with good dice, who would go without the change.
    private static void Stays(string why, Action<MobileParty, Settlement> change, bool byPort = false)
    {
        Reset();
        Settlement place = Fort("Home", Us);
        MobileParty lord = Owner(place, 10f);
        Besiege(place, Army400());
        Lucky(lord, place);
        change(lord, place);
        Think(lord, Option(AiBehavior.DefendSettlement, place, 1f, byPort: byPort));
        lord.Position = place.GatePosition;
        _keeper.TickPartialHourlyAi(lord);
        True(BreakIns.TargetOf(lord) == null && lord.CurrentSettlement == null, $"{why}: stays outside");
    }
}