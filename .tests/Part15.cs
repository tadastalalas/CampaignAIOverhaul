using System;
using System.Collections.Generic;
using System.Linq;
using CampaignAIOverhaul;
using CampaignAIOverhaul.Behaviors;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using Dramalord.World;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.TournamentGames;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

// Part 15: calm times and the question "What are you doing?".
internal static partial class Program
{
    private static Kingdom _vale = new();

    private static void RunPart15()
    {
        Run("calm times: peace for all, in a war only those with land far away from it", () =>
        {
            MobileParty lord = Idle(), landless = Idle();
            Settlement home = Own(lord, "Home"), next = Place("Next", Them);
            Bar(CalmBar.None, lord, "peace");
            Bar(CalmBar.None, landless, "peace, no land");

            Kingdom outlaws = new() { Name = "Outlaws", IsKingdomFaction = false };
            _vale.Enemies.Add(outlaws);
            Bar(CalmBar.None, landless, "outlaws are no war");
            _vale.Enemies.Add(Them);
            Bar(CalmBar.War, landless, "war, no land");
            Bar(CalmBar.None, lord, "war far away");
            home.Town.Neighbors.Add(next);
            Bar(CalmBar.War, lord, "an enemy next to his land");
            _vale.Enemies.Remove(Them);
            Bar(CalmBar.None, lord, "peace again");

            lord.LeaderHero.Clan.IsUnderMercenaryService = true;
            Bar(CalmBar.Service, lord, "mercenary");
            lord.LeaderHero.Clan.IsUnderMercenaryService = false;
            lord.Army = new Army { LeaderParty = lord };
            Bar(CalmBar.Army, lord, "army");
            lord.Army = null;
            ModSettings.CalmTimes = false;
            Bar(CalmBar.Off, lord, "switched off");
        });

        Run("calm times: everybody has his own home, always the same", () =>
        {
            MobileParty leader = Idle(), second = Idle(leader), third = Idle(leader), fourth = Idle(leader);
            Clan clan = leader.LeaderHero.Clan;
            Settlement castle = Own(leader, "A castle", isCastle: true), town = Own(leader, "B town"), other = Own(leader, "C castle", isCastle: true);
            clan.HomeSettlement = other;
            True(CalmTimes.HomeOf(leader.LeaderHero) == other, "the leader at the main seat");
            Settlement fourthHome = CalmTimes.HomeOf(fourth.LeaderHero); // asked in any order
            True(CalmTimes.HomeOf(second.LeaderHero) == town && CalmTimes.HomeOf(third.LeaderHero) == castle, "towns first, then castles");
            True(fourthHome == town, "more lords than places: they share");
            CalmTimes.Clear();
            True(CalmTimes.HomeOf(third.LeaderHero) == castle && CalmTimes.HomeOf(second.LeaderHero) == town, "the same after loading");
            ((MBList<Town>)clan.Fiefs).Remove(town.Town);
            town.OwnerClan = new Clan();
            True(CalmTimes.HomeOf(second.LeaderHero) == castle && CalmTimes.HomeOf(third.LeaderHero) == castle, "lost: another one");
            clan.HomeSettlement = town;
            True(CalmTimes.HomeOf(leader.LeaderHero) == castle, "a main seat that is not his does not count");
            True(CalmTimes.HomeOf(Idle().LeaderHero) == null, "no land, no home");
        });

        Run("calm times: home, patrol, visit, home again, whatever the game would rather do", () =>
        {
            MBRandom.Fixed = 0.5f; // the rest of 4 days, 4 days, 3 days
            MobileParty p = Idle();
            Settlement home = Own(p, "Home", isCastle: true), village = OwnVillage(p, "Village"), town = Place("Town", _vale), else_ = Village("Else", _vale);
            Stay(p, home);
            p.LeaderHero.HomeSettlement = home;
            (AIBehaviorData, float)[] options = [Visit(home, 0.03f), Visit(town, 0.5f), Visit(village, 0.9f), Visit(else_, 5f), Patrol(village, 1.5f), Patrol(else_, 2f)];
            List<string> steps = new();
            for (int i = 0; i < 4 * 21; i++)
            {
                Think(p, options);
                string step = $"{p.DefaultBehavior} {p.TargetSettlement?.Name}";
                if (steps.LastOrDefault() != step) steps.Add(step);
                if (p.DefaultBehavior == AiBehavior.GoToSettlement && p.CurrentSettlement == null) Stay(p, p.TargetSettlement);
                Wait(6);
            }

            True(string.Join(", ", steps) == "Hold , PatrolAroundPoint Village, GoToSettlement Town, GoToSettlement Home, PatrolAroundPoint Village, GoToSettlement Town", string.Join(", ", steps));
            Logged("[calm] Lord | at home in Home, 2.5 more days");
            Logged("[calm] Lord | patrol, first Village, 4.0 days");
            Logged("[calm] Lord | visits Town, 3.0 days");
            Logged("patrol Village -> visit Town | finished");
        });

        Run("calm times: who is inside already stays for all his days", () =>
        {
            MBRandom.Fixed = 0.5f; // 4 days
            MobileParty guest = Idle(), host = Idle();
            Settlement town = Place("Town", _vale), other = Village("Other", _vale);
            Stay(host, town);
            Likes(guest, host, 50);
            guest.CurrentSettlement = town; // since before the step began
            _keeper.AiHourlyTick(guest, new PartyThinkParams());
            PlanOf(guest).NextCalmStep = CalmStep.Home; // he has no land: with his friend
            Think(guest, Visit(town, 0.1f), Visit(other, 2f));
            CalmPlan visit = PlanOf(guest).Calm;
            True(visit.Host == host.LeaderHero, "a guest");
            for (int i = 0; i < 15; i++)
            {
                Wait(6);
                Think(guest, Visit(town, 0.1f), Visit(other, 2f));
                True(PlanOf(guest).Calm == visit, $"still the same visit after {(i + 1) * 6} h");
            }

            Wait(6);
            Think(guest, Visit(town, 0.1f), Visit(other, 2f));
            True(PlanOf(guest).Calm != visit, "over after 4 days");
            Settlement next = Place("Next", _vale);
            GoOut(guest, Visit(town, 0.1f), Visit(next, 0.1f), Visit(other, 2f));
            Is(guest, AiBehavior.GoToSettlement, next); // going out leads somewhere else, even with a friend here
        });

        Run("calm times: a party that lost its leader, and an error in the daily log, stop nobody", () =>
        {
            MobileParty p = Idle(), captured = Idle();
            Settlement home = Own(p, "Home"), v = Village("V", _vale);
            Stay(p, home);
            Think(p, Visit(home, 0.5f), Visit(v, 2f));
            Think(captured, Visit(v, 2f));
            captured.LeaderHero = null;
            _keeper.DailyTick();
            True(CaiLog.Errors.Count == 0, "no error without a leader " + string.Join("; ", CaiLog.Errors));
            Logged("| lords 1, calm 1:");

            captured.MemberRoster = null; // whatever goes wrong while it counts
            _keeper.DailyTick();
            _keeper.DailyTick();
            True(CaiLog.Errors.Count == 1, "logged once");
            CaiLog.Errors.Clear();
            Wait(6);
            Think(p, Visit(home, 0.5f), Visit(v, 2f));
            Is(p, AiBehavior.Hold, null); // still at home, not off to the village
        });

        Run("calm times: brave lords ride longer and rest less", () =>
        {
            foreach ((CalmStep step, int valor, float low, float high) in new[]
            {
                (CalmStep.Home, 0, 3f, 5f), (CalmStep.Patrol, 0, 3f, 5f), (CalmStep.Visit, 0, 2f, 4f), (CalmStep.Visit, 2, 2f, 4f),
                (CalmStep.Home, 2, 1.95f, 3.25f), (CalmStep.Patrol, 2, 4.05f, 6.75f), (CalmStep.Home, -1, 3.45f, 5.75f), (CalmStep.Patrol, -1, 2.55f, 4.25f),
            })
                True(Math.Abs(CalmRules.DaysFor(step, 0f, valor, 0f) - low) < 0.01f && Math.Abs(CalmRules.DaysFor(step, 1f, valor, 0f) - high) < 0.01f, $"{step}, valor {valor}");
            True(CalmRules.TournamentChance(2, 0) > CalmRules.TournamentChance(0, 0) && CalmRules.TournamentChance(0, 1) < CalmRules.TournamentChance(0, 0), "brave: tournaments, generous: visits");
        });

        Run("calm times: only with a full party, and he finishes what he is doing", () =>
        {
            MobileParty p = Idle();
            Settlement home = Own(p, "Home"), v = Village("V", _vale);
            Stay(p, home);
            p.Party.PartySizeLimit = 150; // 100 men = 67%
            Think(p, Visit(home, 0.5f), Visit(v, 2f));
            Is(p, AiBehavior.GoToSettlement, v);
            p.Party.PartySizeLimit = 120;
            Wait(6);
            Think(p, Visit(home, 0.5f), Visit(v, 2f));
            Is(p, AiBehavior.GoToSettlement, v); // recruits first
            EnterVillage(p, v);
            Wait(1);
            Think(p, Visit(home, 0.5f), Visit(v, 2f));
            Is(p, AiBehavior.GoToSettlement, home);
        });

        Run("calm times: after loading he goes on with his tournament, visit or patrol", () =>
        {
            MBRandom.Fixed = 0.5f;
            void Load() => _keeper = new GoalKeeper(_sieges);

            // Six others are on their way there already, he is short of food for a long ride and has lost some men.
            MobileParty p = Idle();
            Settlement home = Own(p, "Home"), arena = Place("Arena", _vale), market = Place("Market", _vale);
            Stock(market, 5000);
            (AIBehaviorData, float)[] options = [Visit(home, 2f), Visit(arena, 0.1f), Visit(market, 1f), Patrol(arena, 1.5f), Patrol(home, 1.5f)];
            Tournament(arena, daysLeft: 2);
            for (int i = 0; i < 6; i++) GoOut(Idle(), options);
            Set(p, AiBehavior.GoToSettlement, arena, false);
            p.CurrentSettlement = arena;
            p.Food = 25f;
            p.Party.PartySizeLimit = 135;
            Load();
            for (int i = 0; i < 6; i++)
            {
                Think(p, options);
                True(PlanOf(p).Calm is { Step: CalmStep.Tournament } && p.TargetSettlement == arena, $"stays for the tournament, {i * 6} h after loading");
                Wait(6);
            }

            // Still waiting outside.
            MobileParty rider = Idle();
            Own(rider, "His");
            Set(rider, AiBehavior.PatrolAroundPoint, arena, false);
            Campaign.Current.TournamentManager.Games.Clear();
            Tournament(arena, daysLeft: 3);
            Load();
            Think(rider, options);
            Is(rider, AiBehavior.PatrolAroundPoint, arena);
            True(PlanOf(rider).Calm.Step == CalmStep.Tournament, "waits for the tournament");

            MobileParty guest = Idle(), host = Idle();
            Settlement hall = Place("Hall", _vale);
            Own(guest, "Far");
            Stay(host, hall);
            Likes(guest, host, 50);
            Set(guest, AiBehavior.GoToSettlement, hall, false);
            guest.CurrentSettlement = hall;
            Load();
            Think(guest, Visit(hall, 0.1f), Visit(market, 2f));
            True(PlanOf(guest).Calm is { Step: CalmStep.Visit } visit && visit.Host == host.LeaderHero && guest.TargetSettlement is null or { Name: not "Market" }, "still a guest");
            Wait(48);
            Think(guest, Visit(hall, 0.1f), Visit(market, 2f));
            Is(guest, AiBehavior.GoToSettlement, market); // but not for good

            MobileParty patrol = Idle();
            Settlement a = OwnVillage(patrol, "A"), b = OwnVillage(patrol, "B");
            Own(patrol, "Seat");
            Set(patrol, AiBehavior.PatrolAroundPoint, b, false);
            Load();
            Think(patrol, Patrol(a, 9f), Patrol(b, 1.5f));
            Is(patrol, AiBehavior.PatrolAroundPoint, b);

            // Not after loading: whoever is new later begins like the others.
            Wait(7);
            MobileParty late = Idle();
            Own(late, "Late");
            Set(late, AiBehavior.GoToSettlement, hall, false);
            late.CurrentSettlement = hall;
            _keeper.AiHourlyTick(late, new PartyThinkParams());
            True(!PlanOf(late).IsLoaded, "a new party");
        });

        Run("calm times: the next place of a patrol does not count as left unfinished", () =>
        {
            MobileParty p = Idle();
            Own(p, "Home", isCastle: true);
            Settlement a = OwnVillage(p, "A"), b = OwnVillage(p, "B");
            _keeper.AiHourlyTick(p, new PartyThinkParams());
            PlanOf(p).NextCalmStep = CalmStep.Patrol;
            Think(p, Patrol(a, 1.5f), Patrol(b, 1.5f));
            Settlement first = p.TargetSettlement;
            for (int i = 0; i < 9 && p.TargetSettlement == first; i++) { Wait(6); Think(p, Patrol(a, 1.5f), Patrol(b, 1.5f)); }
            True(p.TargetSettlement != first, "rides on");
            True(!CaiLog.Lines.Any(l => l.Contains("left unfinished")), "finished");
        });

        Run("calm times: a place to help or attack ends them at once, a poor raid does not", () =>
        {
            MobileParty p = Idle(), enemy = Lord(Them);
            p.MemberRoster.AddToCounts(Recruit, 50); // stronger than the raider, or he stays away
            _vale.Enemies.Add(Them);
            Them.Enemies.Add(_vale);
            Settlement home = Own(p, "Home"), v = Village("V", _vale), r = Village("R", Them), far = Village("Far", _vale);
            Stay(p, home);
            Think(p, Visit(home, 0.1f), Visit(v, 2f), Raid(r, 1.9f));
            Is(p, AiBehavior.Hold, null);
            v.IsUnderRaid = true;
            v.LastAttackerParty = far.LastAttackerParty = enemy;
            far.IsUnderRaid = true;
            far.Distance = 200f;
            Wait(6);
            Think(p, Visit(home, 0.1f), Visit(v, 2f), Defend(far, 1.2f)); // too far away
            Is(p, AiBehavior.Hold, null);
            Wait(6);
            Think(p, Visit(home, 0.1f), Visit(v, 2f), Defend(v, 1.2f));
            Is(p, AiBehavior.DefendSettlement, v);
            Logged("home Home ends, nothing calm after it: war duty");

            MobileParty raider = Idle();
            Settlement his = Own(raider, "His");
            Stay(raider, his);
            Think(raider, Visit(his, 0.1f), Raid(r, 0.8f), Visit(v, 0.7f));
            Is(raider, AiBehavior.RaidSettlement, r);
        });

        Run("calm times: to a raid only as many ride as it takes, but the owner always", () =>
        {
            _vale.Enemies.Add(Them);
            Them.Enemies.Add(_vale);
            Settlement v = Village("V", _vale);
            v.IsUnderRaid = true;
            v.LastAttackerParty = Lord(Them); // 100 men
            v.Distance = 10f; // close to all of them, they count on each other
            List<MobileParty> lords = Enumerable.Range(0, 8).Select(_ => Idle()).ToList();
            foreach (MobileParty lord in lords)
            {
                Settlement home = Own(lord, "Home");
                Stay(lord, home);
                Think(lord, Visit(home, 0.1f));
            }

            v.OwnerClan = lords[7].LeaderHero.Clan;
            Wait(6);
            foreach (MobileParty lord in lords) Think(lord, Visit(lord.LeaderHero.Clan.Fiefs[0].Settlement, 0.1f), Defend(v, 9f));
            for (int i = 0; i < lords.Count; i++) True(lords[i].DefaultBehavior == AiBehavior.DefendSettlement == i is 0 or 1 or 7, $"lord {i}: {lords[i].DefaultBehavior}");

            lords[0].IsActive = false; // one of them is beaten
            Wait(6);
            v.OwnerClan = new Clan();
            lords[7].DefaultBehavior = AiBehavior.Hold;
            Think(lords[2], Visit(lords[2].LeaderHero.Clan.Fiefs[0].Settlement, 0.1f), Defend(v, 9f));
            Is(lords[2], AiBehavior.DefendSettlement, v);
        });

        Run("calm times: war next to his land ends them", () =>
        {
            MobileParty p = Idle();
            Settlement home = Own(p, "Home"), v = Village("V", _vale);
            home.Town.Neighbors.Add(Place("X", Them));
            Stay(p, home);
            Think(p, Visit(home, 0.1f), Visit(v, 2f));
            Is(p, AiBehavior.Hold, null);
            _vale.Enemies.Add(Them);
            Wait(6);
            Think(p, Visit(home, 0.1f), Visit(v, 2f));
            Is(p, AiBehavior.GoToSettlement, v);
            Logged("calm times are over");
        });

        Run("calm times: without food he breaks off and goes on with the next step", () =>
        {
            MobileParty p = Idle();
            Settlement home = Own(p, "Home", isCastle: true), v = OwnVillage(p, "V"), market = Place("Market", _vale);
            Stay(p, home);
            Think(p, Visit(home, 0.5f), Visit(market, 2f), Patrol(v, 1.6f));
            Is(p, AiBehavior.Hold, null);
            p.Food = 29f; // under 6 days
            Wait(6);
            Think(p, Visit(home, 0.5f), Visit(market, 2f));
            Is(p, AiBehavior.GoToSettlement, market);
            Stay(p, market);
            p.Food = 200f;
            Wait(6);
            Think(p, Visit(home, 0.5f), Visit(market, 2f), Patrol(v, 1.6f));
            Is(p, AiBehavior.PatrolAroundPoint, v);
            p.MemberRoster.AddToCounts(CharacterObject.Recruit, 0, woundedCount: 30);
            Wait(6);
            Think(p, Visit(home, 0.5f), Visit(market, 2f), Patrol(v, 1.6f));
            Is(p, AiBehavior.GoToSettlement, market); // on the road wounds do not heal
        });

        Run("calm times: he stocks up in a town before he stays in a castle", () =>
        {
            MBRandom.Fixed = 0.5f;
            MobileParty p = Idle();
            Settlement home = Own(p, "Home", isCastle: true), market = Place("Market", _vale), poor = Place("Poor", _vale);
            Stock(market, 200);
            market.Distance = 60f;
            _keeper.AiHourlyTick(p, new PartyThinkParams());
            PlanOf(p).NextCalmStep = CalmStep.Home;
            p.Food = 40f; // 8 days, he needs 6 + 4 + the way
            Think(p, Visit(home, 0.5f), Visit(market, 0.4f), Visit(poor, 3f));
            Is(p, AiBehavior.GoToSettlement, market);
            Logged("| buys food in Market first");
            Stay(p, market);
            p.Food = 150f;
            Wait(6);
            Think(p, Visit(home, 0.5f), Visit(market, 0.4f), Visit(poor, 3f));
            Is(p, AiBehavior.GoToSettlement, home);

            foreach ((float food, bool isTown, bool buys) in new[] { (52f, false, true), (60f, false, false), (35f, true, false) })
            {
                MobileParty other = Idle();
                Settlement place = Own(other, "Place", isCastle: !isTown);
                _keeper.AiHourlyTick(other, new PartyThinkParams());
                PlanOf(other).NextCalmStep = CalmStep.Home;
                other.Food = food;
                Think(other, Visit(place, 0.5f), Visit(market, 0.4f));
                Is(other, AiBehavior.GoToSettlement, buys ? market : place);
            }
        });

        Run("calm times: on the way to a town he only breaks off when his food is nearly gone", () =>
        {
            MobileParty p = Idle();
            Settlement town = Place("Town", _vale), v = Village("V", _vale);
            p.Food = 31f; // a bit more than 6 days
            GoOut(p, Visit(town, 0.1f), Visit(v, 2f));
            Is(p, AiBehavior.GoToSettlement, town);
            foreach ((float food, Settlement goesTo) in new[] { (25f, town), (15f, town), (14f, v) })
            {
                p.Food = food;
                Wait(6);
                Think(p, Visit(town, 0.1f), Visit(v, 2f));
                Is(p, AiBehavior.GoToSettlement, goesTo);
            }

            Logged("visit Town ends, nothing calm after it: food or wounded | food for 2.8 days, 0% wounded");
        });

        Run("calm times: with little food and no market he stays in a castle for a shorter time, or not at all", () =>
        {
            MBRandom.Fixed = 0.5f; // 4 days
            foreach ((float food, float market, float days, bool buys) in new[] { (60f, 0f, 4f, false), (45f, 0f, 3f, false), (35.5f, 0f, 1f, false), (34f, 0f, 0f, false), (45f, 8f, 4f, true), (45f, 4f, 3f, false) })
            {
                MobileParty p = Idle();
                Settlement home = Own(p, "Home", isCastle: true), town = Place("Town", _vale), v = Village("V", _vale);
                home.Distance = town.Distance = 1f; // no way worth counting
                town.OwnerClan.Leader = Idle().LeaderHero;
                Likes(p.LeaderHero, town.OwnerClan.Leader, -50); // not a place to stay, but he buys there
                if (market > 0f) Stock(town, (int)market);
                _keeper.AiHourlyTick(p, new PartyThinkParams());
                PlanOf(p).NextCalmStep = CalmStep.Home;
                p.Food = food;
                Think(p, Visit(home, 0.1f), Visit(town, 0.1f), Visit(v, 2f));
                Is(p, AiBehavior.GoToSettlement, buys ? town : days > 0f ? home : v);
                if (days > 0f) True(Math.Abs(PlanOf(p).Calm.Days - days) < 0.1f, $"food {food}: {PlanOf(p).Calm.Days} days instead of {days}");
            }
        });

        Run("calm times: at home he lets bandits ride by, on patrol he goes after them and comes back", () =>
        {
            MobileParty p = Idle(), bandits = Lord(Them);
            Settlement home = Own(p, "Home"), v = OwnVillage(p, "V");
            Stay(p, home);
            Think(p, Visit(home, 0.5f), Patrol(v, 1.6f), Chase(bandits, 3f));
            Is(p, AiBehavior.Hold, null);
            Wait(24 * 6);
            Think(p, Visit(home, 0.5f), Patrol(v, 1.6f), Chase(bandits, 1.5f));
            Is(p, AiBehavior.PatrolAroundPoint, v);
            Wait(6);
            Think(p, Visit(home, 0.5f), Patrol(v, 1.6f), Chase(bandits, 1.7f));
            Is(p, AiBehavior.GoAroundParty, null);
            Wait(6);
            Think(p, Visit(home, 0.5f), Patrol(v, 1.6f));
            Is(p, AiBehavior.PatrolAroundPoint, v);
        });

        Run("calm times: a patrol goes from place to place, only around his own land", () =>
        {
            MobileParty p = Idle();
            Settlement home = Own(p, "Home", isCastle: true), a = OwnVillage(p, "A"), b = OwnVillage(p, "B"), c = OwnVillage(p, "C"), other = Village("Other", _vale);
            _keeper.AiHourlyTick(p, new PartyThinkParams());
            PlanOf(p).NextCalmStep = CalmStep.Patrol;
            List<Settlement> seen = new();
            for (int i = 0; i < 12; i++)
            {
                Think(p, Patrol(a, 1.5f), Patrol(b, 1.5f), Patrol(c, 1.5f), Patrol(other, 9f), Patrol(home, 9f, byPort: true));
                if (seen.LastOrDefault() != p.TargetSettlement) seen.Add(p.TargetSettlement);
                Wait(6);
            }

            True(seen.Count is >= 2 and <= 3 && !seen.Contains(other), $"{seen.Count} places in 3 days: {string.Join(", ", seen)}");
        });

        Run("calm times: security changes the days, the places and the rhythm", () =>
        {
            foreach ((float? security, float unrest) in new (float?, float)[] { (null, 0f), (0f, 1f), (20f, 1f), (35f, 0.5f), (50f, 0f), (65f, -0.5f), (80f, -1f), (100f, -1f) })
                True(Math.Abs(CalmRules.UnrestOf(security) - unrest) < 0.01f, $"security {security}: {CalmRules.UnrestOf(security)}");
            foreach ((float security, float weight) in new[] { (0f, 6f), (5f, 4f), (19f, 4f), (20f, 2f), (40f, 1f), (59f, 1f), (60f, 0.5f), (80f, 0.25f), (100f, 0.25f) })
                Near(weight, CalmRules.PatrolWeight(security), $"weight at {security}");
            True(CalmRules.DaysFor(CalmStep.Patrol, 0.5f, 0, 1f) is > 5.3f and < 5.5f && CalmRules.DaysFor(CalmStep.Home, 0.5f, 0, 1f) is > 2.5f and < 2.7f, "unsafe land");
            True(CalmRules.DaysFor(CalmStep.Patrol, 0.5f, 0, -1f) is > 2.5f and < 2.7f && CalmRules.DaysFor(CalmStep.Home, 0.5f, 0, -1f) is > 5.3f and < 5.5f, "safe land");
            Near(7f, CalmRules.DaysFor(CalmStep.Patrol, 1f, 2, 1f), "never longer than this");
            Near(CalmRules.DaysFor(CalmStep.Visit, 0.5f, 0, 1f), CalmRules.DaysFor(CalmStep.Visit, 0.5f, 0, -1f), "a visit is a visit");
            True(CalmRules.ShortcutAfter(CalmStep.Patrol, 1f, 0.4f) == CalmStep.Home && CalmRules.ShortcutAfter(CalmStep.Patrol, 1f, 0.6f) == null, "unsafe: sometimes no visit");
            True(CalmRules.ShortcutAfter(CalmStep.Home, -1f, 0.4f) == CalmStep.Visit && CalmRules.ShortcutAfter(CalmStep.Home, -1f, 0.6f) == null, "safe: sometimes no patrol");
            foreach (CalmStep step in Enum.GetValues<CalmStep>()) True(CalmRules.ShortcutAfter(step, 0f, 0f) == null, $"normal: always {step}");
            True(CalmRules.ShortcutAfter(CalmStep.Home, 1f, 0f) == null && CalmRules.ShortcutAfter(CalmStep.Patrol, -1f, 0f) == null, "never the wrong way round");
        });

        Run("calm times: he picks unsafe places for his patrol, a village counts with its castle", () =>
        {
            MBRandom.Fixed = null;
            MobileParty p = Idle();
            Settlement bad = Own(p, "Bad", isCastle: true), good = Own(p, "Good");
            Settlement unsafeVillage = OwnVillage(p, "Unsafe", bad), safeVillage = OwnVillage(p, "Safe", good);
            bad.Town.Security = 10f;
            good.Town.Security = 90f;
            True(CalmTimes.SecurityOf(unsafeVillage) == 10f && CalmTimes.SecurityOf(good) == 90f && CalmTimes.SecurityOf(Village("Nobody's", _vale)) == 50f, "security of a place");
            int unsafeFirst = 0, rounds = 600;
            for (int i = 0; i < rounds; i++)
            {
                RidesOut(p, Patrol(safeVillage, 1.9f), Patrol(good, 1.9f), Patrol(unsafeVillage, 1.5f));
                if (p.TargetSettlement == unsafeVillage) unsafeFirst++;
            }

            True(unsafeFirst > rounds * 0.83f && unsafeFirst < rounds * 0.95f, $"4 : 0.25 : 0.25 = 89%, was {100f * unsafeFirst / rounds:0}%");
        });

        Run("calm times: one lord on patrol is enough, his relatives can rest", () =>
        {
            MBRandom.Fixed = 0.4f;
            MobileParty one = Idle(), two = Idle(one);
            Settlement bad = Own(one, "Bad", isCastle: true), town = Place("Town", _vale), a = OwnVillage(one, "A", bad), b = OwnVillage(one, "B", bad);
            bad.Town.Security = 20f;
            (AIBehaviorData, float)[] options = [Patrol(a, 1.5f), Patrol(b, 1.5f), Visit(bad, 0.1f), Visit(town, 0.1f)];
            RidesOut(one, options);
            RidesOut(two, options);
            True(PlanOf(one).Calm is { LandSecurity: 20f, Shortcut: CalmStep.Home, Days: > 5f }, "the first one takes care of it");
            True(PlanOf(two).Calm is { LandSecurity: 50f, Shortcut: null, Days: < 4f }, "for the second one it is ordinary land");
        });

        Run("calm times: a shortcut never costs a visit home, and he tells you about it", () =>
        {
            MBRandom.Fixed = 0.4f;
            MobileParty p = Idle();
            Settlement home = Own(p, "Home", isCastle: true), town = Place("Town", _vale), v = OwnVillage(p, "V", home);
            (AIBehaviorData, float)[] options = [Patrol(v, 1.5f), Visit(home, 0.1f), Visit(town, 0.1f)];
            home.Town.Security = 10f;
            RidesOut(p, options);
            Answers(p, TalkTopic.Patrol, v, 6, TalkNext.Home, home); // with the way there
            Logged("security there 10 | least safe land 10 | then home at once");
            Wait(24 * 7);
            Think(p, options);
            True(PlanOf(p).Calm is { Step: CalmStep.Home, Shortcut: null }, "home, and the next one is a patrol again");

            // The shortcut is not possible: the usual rhythm, not another patrol.
            RidesOut(p, options);
            Wait(24 * 7);
            Think(p, Patrol(v, 1.5f), Visit(town, 0.1f));
            True(PlanOf(p).Calm.Step == CalmStep.Visit, "no way home now: a visit");

            home.Town.Security = 90f;
            PlanOf(p).ForgetCalm();
            PlanOf(p).NextCalmStep = CalmStep.Home;
            Think(p, options);
            Stay(p, home);
            Think(p, options);
            True(PlanOf(p).Calm.Shortcut == CalmStep.Visit, "safe land");
            Wait(24 * 7);
            Think(p, options);
            True(PlanOf(p).Calm.Step == CalmStep.Visit, "from home to a visit");
            _keeper.DailyTick();
            Logged("visits left out 1, patrols left out 1");
        });

        Run("calm times: he keeps his word when he has to recruit after the patrol", () =>
        {
            MBRandom.Fixed = 0.4f;
            MobileParty p = Idle();
            Settlement home = Own(p, "Home", isCastle: true), town = Place("Town", _vale), v = OwnVillage(p, "V", home);
            (AIBehaviorData, float)[] options = [Patrol(v, 1.5f), Visit(home, 0.1f), Visit(town, 0.1f)];
            home.Town.Security = 10f;
            RidesOut(p, options);
            int limit = p.Party.PartySizeLimit;
            p.Party.PartySizeLimit = 150; // 100 men = 67%
            Wait(24 * 7);
            Think(p, options);
            True(PlanOf(p) is { Calm: null, NextCalmStep: CalmStep.Home }, "men first, then home as he said");
            p.Party.PartySizeLimit = limit;
            PlanOf(p).DropGoals();
            Think(p, options);
            True(PlanOf(p).Calm.Step == CalmStep.Home, "home");
        });

        Run("calm times: where a relative patrols already, the land is no longer preferred", () =>
        {
            MBRandom.Fixed = null;
            MobileParty one = Idle(), two = Idle(one);
            Settlement bad = Own(one, "Bad", isCastle: true), other = Own(one, "Other", isCastle: true);
            Settlement a = OwnVillage(one, "A", bad), b = OwnVillage(one, "B", bad), c = OwnVillage(one, "C", other);
            bad.Town.Security = 10f;
            RidesOut(one, Patrol(a, 1.5f));
            int unsafeLand = 0, rounds = 600;
            for (int i = 0; i < rounds; i++)
            {
                RidesOut(two, Patrol(b, 1.5f), Patrol(c, 1.5f));
                if (two.TargetSettlement == b) unsafeLand++;
            }

            True(unsafeLand > rounds * 0.4f && unsafeLand < rounds * 0.6f, $"half and half, was {100f * unsafeLand / rounds:0}%");
        });

        Run("calm times: whoever holds a village of his own looks after it, also in safe land", () =>
        {
            UseBellum();
            MBRandom.Fixed = 0.4f;
            MobileParty p = Idle();
            Settlement home = Own(p, "Home", isCastle: true), mine = OwnVillage(p, "Mine", home);
            home.Town.Security = 100f;
            BellumLordships.Villages[p.LeaderHero] = mine;
            Stay(p, home);
            Think(p, Visit(home, 0.5f), Visit(mine, 0.2f), Patrol(mine, 1.5f));
            True(PlanOf(p).Calm is { Step: CalmStep.Home, Shortcut: null }, "he will ride there");
        });

        Run("calm times: share of the time on patrol, never two patrols in a row", () =>
        {
            foreach ((float security, float low, float high) in new[] { (10f, 0.47f, 0.65f), (50f, 0.28f, 0.44f), (90f, 0.08f, 0.22f) })
            {
                MBRandom.Fixed = null;
                MobileParty p = Idle();
                Settlement home = Own(p, "Home"), town = Place("Town", _vale), a = OwnVillage(p, "A", home), b = OwnVillage(p, "B", home);
                home.Town.Security = security;
                Stay(p, home);
                (AIBehaviorData, float)[] options = [Patrol(a, 1.5f), Patrol(b, 1.5f), Visit(home, 0.1f), Visit(town, 0.1f)];
                int patrol = 0, hours = 4 * 2000;
                CalmPlan last = null;
                for (int i = 0; i < hours; i++)
                {
                    Think(p, options);
                    CalmPlan calm = PlanOf(p).Calm;
                    if (calm?.Step == CalmStep.Patrol) patrol++;
                    if (last != null && calm != last && calm?.Step == CalmStep.Patrol) True(last.Step != CalmStep.Patrol, "two patrols in a row");
                    last = calm;
                    if (p.DefaultBehavior == AiBehavior.GoToSettlement && p.CurrentSettlement != p.TargetSettlement) Stay(p, p.TargetSettlement);
                    else if (p.DefaultBehavior == AiBehavior.PatrolAroundPoint) Leave(p);
                    Wait(6);
                }

                float share = (float)patrol / hours;
                Console.WriteLine($"      security {security}: {100f * share:0}% of the time on patrol");
                True(share > low && share < high, $"security {security}: {100f * share:0}% on patrol");
            }
        });

        Run("calm times: never two patrols around the same place", () =>
        {
            MBRandom.Fixed = null;
            MobileParty one = Idle(), two = Idle(one), three = Idle(one);
            Settlement home = Own(one, "Home", isCastle: true), a = OwnVillage(one, "A"), b = OwnVillage(one, "B"), town = Place("Town", _vale);
            (AIBehaviorData, float)[] options = [Patrol(a, 1.5f), Patrol(b, 1.5f), Visit(home, 0.1f), Visit(town, 0.1f)];
            void RidesOut(MobileParty lord)
            {
                _keeper.AiHourlyTick(lord, new PartyThinkParams());
                PlanOf(lord).ForgetCalm();
                PlanOf(lord).NextCalmStep = CalmStep.Patrol;
                Think(lord, options);
            }

            foreach (MobileParty lord in new[] { one, two, three }) RidesOut(lord);
            True(one.TargetSettlement != two.TargetSettlement && PlanOf(two).Calm.Step == CalmStep.Patrol, "one village each");
            True(PlanOf(three).Calm.Step == CalmStep.Visit, "no village left: he goes out");
            for (int i = 0; i < 16; i++)
            {
                Wait(6);
                foreach (MobileParty lord in new[] { one, two, three }) Think(lord, options);
                List<Settlement> rides = new[] { one, two, three }.Where(l => PlanOf(l).Calm?.Step == CalmStep.Patrol).Select(l => l.TargetSettlement).ToList();
                True(rides.Distinct().Count() == rides.Count, "never the same one");
            }

            // A save in which two of them ride around the same village.
            foreach (MobileParty lord in new[] { one, two }) Set(lord, AiBehavior.PatrolAroundPoint, a, false);
            _keeper.OnPartyRemoved(three.Party);
            _keeper = new GoalKeeper(_sieges);
            Think(one, options);
            Think(two, options);
            True(one.TargetSettlement == a && two.TargetSettlement == b, "after loading one of them rides on");
        });

        Run("calm times: you take over the party of a lord, and his patrol is free for others", () =>
        {
            MobileParty taken = Idle(), before = Idle(taken), after = Idle(taken);
            Settlement home = Own(taken, "Home", isCastle: true), village = OwnVillage(taken, "A"), town = Place("Town", _vale);
            void RidesOut(MobileParty lord)
            {
                _keeper.AiHourlyTick(lord, new PartyThinkParams());
                PlanOf(lord).ForgetCalm();
                PlanOf(lord).NextCalmStep = CalmStep.Patrol;
                Think(lord, Patrol(village, 1.5f), Visit(home, 0.1f), Visit(town, 0.1f));
            }

            RidesOut(taken);
            RidesOut(before);
            True(PlanOf(taken).Calm.Step == CalmStep.Patrol && PlanOf(before).Calm.Step != CalmStep.Patrol, "one lord is enough");
            _keeper.OnPlayerCharacterChanged(Hero.MainHero, taken.LeaderHero, taken, true);
            RidesOut(after);
            True(PlanOf(after).Calm.Step == CalmStep.Patrol && after.TargetSettlement == village, "nobody rides there now");
        });

        Run("calm times: his own village from Bellum Civile, he looks in and then rides around it", () =>
        {
            UseBellum();
            MobileParty p = Idle(), landless = Idle();
            Settlement home = Own(p, "Home", isCastle: true), a = OwnVillage(p, "A"), mine = OwnVillage(p, "Mine"), his = Village("His", _vale), town = Place("Town", _vale);
            BellumLordships.Villages[p.LeaderHero] = mine;
            BellumLordships.Villages[landless.LeaderHero] = his;
            _keeper.AiHourlyTick(p, new PartyThinkParams());
            PlanOf(p).NextCalmStep = CalmStep.Patrol;
            Think(p, Patrol(a, 1.9f), Patrol(mine, 1.5f), Visit(mine, 0.2f));
            Is(p, AiBehavior.GoToSettlement, mine);
            Why(p, ReasonKind.OwnVillage, "his village", isOurs: false);
            EnterVillage(p, mine);
            Wait(1);
            Think(p, Patrol(a, 1.9f), Patrol(mine, 1.5f), Visit(mine, 0.2f));
            Is(p, AiBehavior.PatrolAroundPoint, mine);
            Wait(3 * 24); // at most two days there
            Think(p, Patrol(a, 1.9f), Patrol(mine, 1.5f), Visit(mine, 0.2f));
            True(p.TargetSettlement != mine || PlanOf(p).Calm == null || PlanOf(p).Calm.Step != CalmStep.Patrol, "goes on");

            _keeper.AiHourlyTick(landless, new PartyThinkParams());
            PlanOf(landless).NextCalmStep = CalmStep.Home;
            for (int i = 0; i < 3; i++)
            {
                Think(landless, Visit(his, 0.2f), Patrol(his, 1.5f), Visit(town, 0.6f), Patrol(town, 2f));
                Is(landless, i == 0 ? AiBehavior.GoToSettlement : AiBehavior.PatrolAroundPoint, his);
                if (i == 0) EnterVillage(landless, his);
                Wait(24);
            }

            Wait(24 * 4);
            Think(landless, Visit(his, 0.2f), Patrol(his, 1.5f), Visit(town, 0.6f), Patrol(town, 2f));
            Is(landless, AiBehavior.GoToSettlement, town); // no second patrol, he goes out
            his.MapFaction = Them;
            True(Politics.VillageOf(landless.LeaderHero) == null, "lost with the war");
        });

        Run("calm times: without land he is a guest of his clan leader, else of a friend, else in a friendly town", () =>
        {
            MobileParty leader = Idle(), p = Idle(leader), friend = Idle();
            Settlement near = Place("Near", _vale), seat = Place("Seat", _vale), hall = Place("Hall", _vale, isCastle: true);
            near.Distance = 10f;
            Stay(leader, seat);
            Stay(friend, hall);
            Likes(p, friend, 30);
            (AIBehaviorData, float)[] options = [Visit(near, 0.2f), Visit(seat, 0.2f), Visit(hall, 0.2f)];
            void Goes(Settlement place)
            {
                MobileParty one = p;
                _keeper.OnPartyRemoved(one.Party);
                Set(one, AiBehavior.Hold, null, false);
                _keeper.AiHourlyTick(one, new PartyThinkParams());
                PlanOf(one).NextCalmStep = CalmStep.Home;
                Think(one, options);
                Is(one, AiBehavior.GoToSettlement, place);
            }

            Goes(seat);
            Leave(leader);
            Goes(hall);
            Leave(friend);
            Goes(near);
            near.OwnerClan.Leader = friend.LeaderHero;
            Likes(p, friend, -5);
            Goes(seat);
        });

        Run("tournament: only one that ends soon, he waits outside and stays until it is over", () =>
        {
            MobileParty p = Idle();
            Settlement home = Own(p, "Home"), arena = Place("Arena", _vale);
            arena.Distance = 40f; // 12 hours
            (AIBehaviorData, float)[] options = [Visit(arena, 0.1f), Patrol(arena, 1.5f), Visit(home, 0.4f), Patrol(home, 1.5f)];
            TournamentGame game = Tournament(arena, daysLeft: 3);
            GoOut(p, options);
            Is(p, AiBehavior.PatrolAroundPoint, arena);
            Why(p, ReasonKind.Tournament, "tournament", isOurs: false);
            Wait(35);
            Think(p, options);
            Is(p, AiBehavior.PatrolAroundPoint, arena);
            Wait(2); // 35 hours left, 12 to ride
            Think(p, options);
            Is(p, AiBehavior.GoToSettlement, arena);
            Stay(p, arena);
            for (int i = 0; i < 5; i++) { Wait(6); Think(p, options); Is(p, AiBehavior.GoToSettlement, arena); }
            Campaign.Current.TournamentManager.Games.Remove(game);
            Tournament(arena, daysLeft: 15); // the next one is not his
            Wait(6);
            Think(p, options);
            Is(p, AiBehavior.GoToSettlement, home);
        });

        Run("tournament: how far lords ride for it", () =>
        {
            foreach ((float way, double left, int coming, int valor, bool goes) in new[]
            {
                (36f, 96, 0, 0, true), (37f, 96, 0, 0, false), (37f, 96, 0, 2, false), (10f, 97, 0, 0, false), (30f, 29, 0, 0, false),
                (20f, 90, 5, 0, true), (22f, 90, 5, 0, false), (22f, 90, 5, 1, true), (30f, 90, 0, -2, false), (5f, 90, 6, 2, false),
            })
                True(CalmRules.GoesToTournament(way, left, coming, valor) == goes, $"{way} h away, {left} h left, {coming} coming, valor {valor}");

            Settlement arena = Place("Arena", _vale), town = Place("Town", _vale);
            Tournament(arena, daysLeft: 2);
            List<MobileParty> lords = Enumerable.Range(0, 9).Select(_ => Idle()).ToList();
            foreach (MobileParty lord in lords) GoOut(lord, Visit(arena, 0.1f), Visit(town, 0.1f), Patrol(arena, 0.1f));
            Equal(6, lords.Count(l => PlanOf(l).Calm.Step == CalmStep.Tournament), "lords at one tournament");
        });

        Run("visits: whom he loves, then friends, then good relations, never whom he resents", () =>
        {
            Drama();
            MobileParty p = Idle(), lover = Idle(), friend = Idle(), good = Idle(), stranger = Idle();
            Settlement a = Place("A", _vale, isCastle: true), b = Place("B", _vale), c = Place("C", _vale), d = Place("D", _vale), town = Place("Town", _vale);
            Stay(lover, a);
            Stay(friend, b);
            Stay(good, c);
            Stay(stranger, d);
            Bonded(p.LeaderHero, lover.LeaderHero, BondType.Lover);
            Bonded(p.LeaderHero, friend.LeaderHero, BondType.Friend);
            Likes(p, good, 20);
            Likes(p, stranger, 19);
            (AIBehaviorData, float)[] options = [Visit(a, 0.1f), Visit(b, 0.1f), Visit(c, 0.1f), Visit(d, 0.1f), Visit(town, 3f)];
            Settlement Host() { _keeper.OnPartyRemoved(p.Party); GoOut(p, options); return PlanOf(p).Calm.Host == null ? null : p.TargetSettlement; }
            True(Host() == a, "the lover");
            Why(p, ReasonKind.Visiting, "a visit", isOurs: false);
            Leave(lover);
            True(Host() == b, "the friend");
            Hates(p.LeaderHero, friend.LeaderHero, 80);
            True(Host() == c, "the good relation");
            c.Distance = 200f; // 60 hours
            True(Host() == null, "too far away");
            c.Distance = 40f;
            c.Town.Neighbors.Add(Place("X", Them));
            _vale.Enemies.Add(Them);
            Own(p, "Home");
            True(Host() == null, "too close to the war");
            _vale.Enemies.Clear();
            for (int i = 0; i < 3; i++) { MobileParty guest = Idle(); Likes(guest, good, 40); GoOut(guest, options); }
            True(Host() == null, "three guests are enough");
            True(p.TargetSettlement != null && p.TargetSettlement.IsTown, "then a friendly town");
        });

        Run("visits: to you come only friends and lovers from Dramalord, two at most, when you are there for a day", () =>
        {
            MobileParty p = Idle();
            Settlement seat = Place("Yours", _vale), town = Place("Town", _vale);
            MobileParty.MainParty = Lord(_vale);
            MobileParty.MainParty.LeaderHero = Hero.MainHero;
            Hero.MainHero.PartyBelongedTo = MobileParty.MainParty;
            Hero.MainHero.Relations[p.LeaderHero] = p.LeaderHero.Relations[Hero.MainHero] = 100;
            bool ComesToYou(MobileParty lord) { _keeper.OnPartyRemoved(lord.Party); GoOut(lord, Visit(seat, 0.1f), Visit(town, 0.1f)); return PlanOf(lord).Calm.Host == Hero.MainHero; }
            Stay(MobileParty.MainParty, seat);
            Wait(30);
            True(!ComesToYou(p), "a good relation is not enough");
            Drama();
            True(!ComesToYou(p), "no bond");
            Bonded(p.LeaderHero, Hero.MainHero, BondType.Friend);
            True(ComesToYou(p), "a friend");
            Leave(MobileParty.MainParty);
            Think(p, Visit(seat, 0.1f), Visit(town, 0.1f));
            Is(p, AiBehavior.GoToSettlement, seat); // you left: he finishes the trip
            Stay(MobileParty.MainParty, seat);
            Wait(23);
            True(!ComesToYou(p), "not long enough");
            Wait(1);
            True(ComesToYou(p), "a day");
            MobileParty second = Idle(), third = Idle();
            Bonded(second.LeaderHero, Hero.MainHero, BondType.Lover);
            Bonded(third.LeaderHero, Hero.MainHero, BondType.FriendWithBenefits);
            True(ComesToYou(second) && !ComesToYou(third), "two guests");
        });

        Run("calm times: the tooltip says why, for the own realm", () =>
        {
            MobileParty p = Idle();
            Settlement home = Own(p, "Home"), v = OwnVillage(p, "V"), town = Place("Town", _vale);
            Stay(p, home);
            (AIBehaviorData, float)[] options = [Visit(home, 0.5f), Visit(town, 0.2f), Patrol(v, 1.5f)];
            Think(p, options);
            Why(p, ReasonKind.AtHome, "at home", isOurs: false);
            True(CampaignAIIntegration.GetReasonKind(p) == "AtHome", "for other mods");
            True(_keeper.ReasonOf(p).Kind == ReasonKind.None, "a foreign realm keeps it to itself");
            Wait(24 * 6);
            Think(p, options);
            Is(p, AiBehavior.PatrolAroundPoint, v);
            Why(p, ReasonKind.None, "a patrol speaks for itself", isOurs: false);
            GoOut(p, options);
            Is(p, AiBehavior.GoToSettlement, town);
            Why(p, ReasonKind.Resting, "a friendly town", isOurs: false);
        });

        Run("question: whom you may ask, and who tells you everything", () =>
        {
            Drama();
            MobileParty p = Idle();
            Hero lord = p.LeaderHero, you = Hero.MainHero;
            you.Clan = Clan.PlayerClan;
            True(LordTalk.CanBeAsked(lord) && !LordTalk.IsOpen(lord), "a stranger answers, but not much");
            Likes(lord, you, 20);
            True(LordTalk.IsOpen(lord), "good relation");
            Likes(lord, you, -9);
            True(LordTalk.CanBeAsked(lord) && !LordTalk.IsOpen(lord), "cool");
            Likes(lord, you, -10);
            True(!LordTalk.CanBeAsked(lord), "dislikes you");
            Likes(lord, you, 0);
            Hates(lord, you, 90);
            True(!LordTalk.CanBeAsked(lord), "resents you");
            Hates(lord, you, 0);
            Bonded(lord, you, BondType.Friend);
            True(LordTalk.IsOpen(lord), "a friend");
            Bonded(lord, you, BondType.None);
            you.MapFaction = _vale;
            True(LordTalk.IsOpen(lord), "your realm");
            you.MapFaction = Them;
            Them.Enemies.Add(_vale);
            _vale.Enemies.Add(Them);
            True(!LordTalk.CanBeAsked(lord), "an enemy");
            you.MapFaction = null;
            True(LordTalk.CanBeAsked(lord), "you belong to nobody");
            lord.PartyBelongedTo = null;
            True(!LordTalk.CanBeAsked(lord), "no party");
            lord.PartyBelongedTo = p;
            ModSettings.AskLords = false;
            True(!LordTalk.CanBeAsked(lord), "switched off");
        });

        Run("question: the answers in calm times, with days and the next step", () =>
        {
            MBRandom.Fixed = 0.5f;
            MobileParty p = Idle(), friend = Idle();
            Settlement home = Own(p, "Home"), v = OwnVillage(p, "V"), town = Place("Town", _vale), hall = Place("Hall", _vale);
            Stay(p, home);
            (AIBehaviorData, float)[] options = [Visit(home, 0.5f), Visit(town, 0.2f), Visit(hall, 0.2f), Patrol(v, 1.5f)];
            p.LeaderHero.HomeSettlement = home;
            Think(p, options);
            Answers(p, TalkTopic.AtHome, home, 2, TalkNext.Patrol, null);
            Wait(24 * 4);
            Think(p, options);
            Answers(p, TalkTopic.Patrol, v, 4, TalkNext.Outing, null);
            Stay(friend, hall);
            Likes(p, friend, 50);
            GoOut(p, options);
            Answers(p, TalkTopic.VisitsLord, hall, 0, TalkNext.Home, home);
            True(_keeper.AnswerOf(p).Hero == friend.LeaderHero, "names his host");
            Tournament(town, daysLeft: 1);
            Leave(friend);
            GoOut(p, options);
            Answers(p, TalkTopic.Tournament, town, 0, TalkNext.Home, home);
        });

        Run("question: the answers in war", () =>
        {
            Settlement x = Town("X", Them), r = Village("R", Them), a = Town("A"), v = Village("V");
            MobileParty p = Lord();
            Answers(p, TalkTopic.Nothing, null, 0, TalkNext.None, null);
            Think(p, Siege(x, 5f));
            Answers(p, TalkTopic.Siege, x, 0, TalkNext.None, null);
            p.BesiegedSettlement = x;
            Answers(p, TalkTopic.AtTheWalls, x, 0, TalkNext.None, null);
            MobileParty raider = Lord(), enemy = Lord(Them);
            Think(raider, Raid(r, 2f), Visit(a, 1f));
            Answers(raider, TalkTopic.Raid, r, 0, TalkNext.None, null);
            raider.Food = 10f;
            Wait(6);
            Think(raider, Raid(r, 2f), Visit(a, 20f));
            Answers(raider, TalkTopic.Travel, a, 0, TalkNext.Goal, r); // an errand
            MobileParty hunter = Lord();
            Think(hunter, Chase(enemy, 3f));
            True(_keeper.AnswerOf(hunter) is { Topic: TalkTopic.Chase } hunt && hunt.Enemy == enemy, "chase");
            MobileParty leader = Marching(5f), member = Lord();
            member.Army = leader.Army;
            True(_keeper.AnswerOf(member) is { Topic: TalkTopic.JoinsArmy } way && way.Hero == leader.LeaderHero, "on his way to an army");
            ((MBList<MobileParty>)leader.AttachedParties).Add(member);
            True(_keeper.AnswerOf(member) is { Topic: TalkTopic.WithArmy } march && march.Hero == leader.LeaderHero, "with an army");
            leader.Army.Waiting = true;
            Answers(leader, TalkTopic.GathersArmy, null, 0, TalkNext.None, null);
            MobileParty.MainParty = leader;
            True(_keeper.AnswerOf(member).Topic == TalkTopic.WithYou, "with you");
            ((MBList<MobileParty>)leader.AttachedParties).Remove(member);
            True(_keeper.AnswerOf(member).Topic == TalkTopic.JoinsYou, "on his way to you");
        });

        Run("question: the dialog", () =>
        {
            CampaignGameStarter starter = new();
            new LordDialog().OnSessionStart(starter);
            (string from, string to, string _, Func<bool> canAsk) = starter.Lines["cai_ask_plans"];
            (string answerFrom, string back, string _, Func<bool> answers) = starter.Lines["cai_ask_plans_answer"];
            True(from == "hero_main_options" && to == answerFrom && back == "lord_pretalk", "leads back to the questions");
            Hero.OneToOneConversationHero = null;
            True(!canAsk(), "nobody there");
            Hero.OneToOneConversationHero = Idle().LeaderHero;
            True(canAsk() && answers(), "he answers");
            True(MBTextManager.Variables["CAI_ANSWER"] == "vague Nothing", "the answer " + MBTextManager.Variables["CAI_ANSWER"]);
            Hero.OneToOneConversationHero = null; // an error must not leave the conversation without an answer
            True(answers() && !canAsk() && CaiLog.Errors.Count == 1, "an error ends the question, not the conversation");
            CaiLog.Errors.Clear();
        });

        _current = "calm world";
        CalmWorld();
    }

    // Sixty days of peace with a map of distances, hunger and wounds. Nobody may stand still for good, and all steps have to come up.
    private static void CalmWorld()
    {
        Reset();
        MBRandom.Fixed = null;
        Drama();
        Random random = new(7);
        List<MobileParty> lords = new();
        for (int c = 0; c < 8; c++)
        {
            MobileParty leader = Idle();
            lords.Add(leader);
            if (c < 6)
            {
                Own(leader, "T" + c, isCastle: c % 2 == 1);
                for (int i = 0; i < 3; i++) OwnVillage(leader, $"V{c}{i}");
            }

            lords.Add(Idle(leader));
        }

        List<Settlement> places = _vale.Settlements.ToList();
        foreach (Settlement place in places.Where(s => s.IsTown)) Stock(place, 5000);
        foreach (MobileParty lord in lords)
        {
            lord.LeaderHero.Name = "Lord " + lords.IndexOf(lord);
            lord.LeaderHero.Valor = random.Next(-2, 3);
            foreach (MobileParty other in lords.Where(o => o != lord && random.Next(4) == 0)) Likes(lord, other, 30);
        }

        Dictionary<MobileParty, int> inside = lords.ToDictionary(l => l, _ => 0), riding = lords.ToDictionary(l => l, _ => 0);
        int[] steps = new int[4];
        int longest = 0, calm = 0, decisions = 0, crowd = 0;
        for (int hour = 0; hour < 24 * 60; hour++)
        {
            Wait(1);
            if (hour % 24 == 0)
            {
                _keeper.DailyTick();
                Campaign.Current.TournamentManager.Games.RemoveAll(g => g.CreationTime.ElapsedHoursUntilNow > 15 * 24);
                Settlement town = places.Where(s => s.IsTown).ElementAt(random.Next(3));
                if (random.Next(5) == 0 && Campaign.Current.TournamentManager.GetTournamentGame(town.Town) == null) Tournament(town, 15);
            }

            foreach (MobileParty lord in lords)
            {
                lord.Food = Math.Max(0f, lord.Food - 5f / 24f);
                if (lord.CurrentSettlement is { IsTown: true }) lord.Food = 150f;
                bool travels = lord.DefaultBehavior == AiBehavior.GoToSettlement && lord.CurrentSettlement != lord.TargetSettlement;
                riding[lord] = travels ? riding[lord] + 1 : 0;
                if (riding[lord] > 12)
                {
                    riding[lord] = 0;
                    if (lord.TargetSettlement.IsVillage) EnterVillage(lord, lord.TargetSettlement);
                    else Stay(lord, lord.TargetSettlement);
                }

                inside[lord] = lord.CurrentSettlement == null ? 0 : inside[lord] + 1;
                longest = Math.Max(longest, inside[lord]);
                if ((hour + lords.IndexOf(lord)) % 6 != 0) { _keeper.TickPartialHourlyAi(lord); continue; }

                List<(AIBehaviorData, float)> options = new();
                foreach (Settlement place in places)
                {
                    options.Add(Visit(place, 0.025f + (float)random.NextDouble() * (lord.Food < 30f && place.IsTown ? 9f : 1.2f)));
                    if (lord.Food > 30f && !place.IsCastle && random.Next(20) != 0) options.Add(Patrol(place, 1.44f + (float)random.NextDouble()));
                }

                Think(lord, options.ToArray());
                decisions++;
                if (PlanOf(lord).Calm is not { } plan) continue;
                calm++;
                steps[(int)plan.Step]++;
                crowd = Math.Max(crowd, lords.Where(l => PlanOf(l)?.Calm?.Host != null).GroupBy(l => PlanOf(l).Calm.Host).Select(g => g.Count()).DefaultIfEmpty().Max());
            }
        }

        True(CaiLog.Errors.Count == 0, "no errors " + string.Join("; ", CaiLog.Errors.Take(1)));
        True(calm > decisions * 0.85, $"calm at {calm} of {decisions} decisions");
        True(steps.All(s => s > calm / 50), "every step comes up: " + string.Join(", ", steps));
        True(longest < 24 * 17, $"longest stay {longest} h"); // without land: a visit, a stay and a tournament in the same town
        True(crowd <= 5, $"{crowd} guests of one host"); // three visitors and the lords of his own clan without land
        Console.WriteLine($"calm world: home {steps[0] * 100 / calm}%, patrol {steps[1] * 100 / calm}%, tournament {steps[2] * 100 / calm}%, visit {steps[3] * 100 / calm}%, longest stay {longest} h, most guests {crowd}");
        Console.WriteLine("  sample: " + CaiLog.Lines.Last(l => l.StartsWith("[calm times]")));
    }

    private static void ResetPart15()
    {
        _vale = new Kingdom { Name = "Vale" };
        Us.Enemies.Clear();
        Them.Enemies.Clear();
        Us.Enemies.Add(Them);
        Them.Enemies.Add(Us);
        CalmTimes.Clear();
        BellumLordships.Villages.Clear();
        ModSettings.CalmTimes = ModSettings.AskLords = true;
        Campaign.Current.TournamentManager = new TournamentManager();
        MobileParty.MainParty = null;
        Hero.MainHero.PartyBelongedTo = null;
        Hero.OneToOneConversationHero = null;
        Hero.MainHero.Relations.Clear();
    }

    // A lord of a realm at peace with 83% of his men and food for 40 days. With a leader: another lord of his clan.
    private static MobileParty Idle(MobileParty leader = null)
    {
        MobileParty party = Lord(_vale);
        Hero hero = party.LeaderHero;
        hero.PartyBelongedTo = party;
        party.Food = 200f;
        if (leader != null) (hero.Clan, party.ActualClan) = (leader.LeaderHero.Clan, leader.ActualClan);
        ((MBList<Hero>)hero.Clan.AliveLords).Add(hero);
        ((MBList<Hero>)_vale.AliveLords).Add(hero);
        return party;
    }

    private static Settlement Place(string name, Kingdom realm, bool isCastle = false)
    {
        Settlement place = Town(name, realm);
        place.IsCastle = isCastle;
        place.Town = new Town { Settlement = place };
        ((MBList<Settlement>)realm.Settlements).Add(place);
        return place;
    }

    private static Settlement Own(MobileParty lord, string name, bool isCastle = false)
    {
        Settlement place = Place(name, (Kingdom)lord.MapFaction, isCastle);
        place.OwnerClan = lord.LeaderHero.Clan;
        ((MBList<Town>)lord.LeaderHero.Clan.Fiefs).Add(place.Town);
        return place;
    }

    // His next step is a patrol.
    private static void RidesOut(MobileParty party, params (AIBehaviorData, float)[] options)
    {
        _keeper.AiHourlyTick(party, new PartyThinkParams());
        PlanOf(party).ForgetCalm();
        PlanOf(party).DropGoals();
        PlanOf(party).NextCalmStep = CalmStep.Patrol;
        Think(party, options);
    }

    private static Settlement OwnVillage(MobileParty lord, string name, Settlement bound = null)
    {
        Settlement village = Village(name, (Kingdom)lord.MapFaction);
        village.Village.Settlement = village;
        village.Village.Bound = bound;
        bound?.Town.Villages.Add(village.Village);
        village.OwnerClan = lord.LeaderHero.Clan;
        ((MBList<Settlement>)lord.MapFaction.Settlements).Add(village);
        return village;
    }

    private static void Stay(MobileParty party, Settlement place)
    {
        party.CurrentSettlement = place;
        _keeper.OnSettlementEntered(party, place, party.LeaderHero);
    }

    private static void Likes(MobileParty one, MobileParty other, int relation) => Likes(one.LeaderHero, other.LeaderHero, relation);

    private static void Likes(Hero one, Hero other, int relation) => one.Relations[other] = other.Relations[one] = relation;

    private static TournamentGame Tournament(Settlement town, double daysLeft)
    {
        TournamentGame game = new() { Town = town.Town, CreationTime = new CampaignTime(CampaignTime.Hour - (15 - daysLeft) * 24) };
        Campaign.Current.TournamentManager.Games.Add(game);
        return game;
    }

    // His next step is an outing.
    private static void GoOut(MobileParty party, params (AIBehaviorData, float)[] options)
    {
        _keeper.AiHourlyTick(party, new PartyThinkParams());
        PlanOf(party).ForgetCalm();
        PlanOf(party).DropGoals();
        PlanOf(party).NextCalmStep = CalmStep.Visit;
        Think(party, options);
    }

    private static LordPlan PlanOf(MobileParty party) =>
        ((Dictionary<MobileParty, LordPlan>)typeof(GoalKeeper).GetField("_plans", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(_keeper)!).GetValueOrDefault(party);

    private static void Bar(CalmBar expected, MobileParty lord, string what) => True(CalmTimes.BarFor(lord) == expected, $"{what}: expected {expected}, got {CalmTimes.BarFor(lord)}");

    private static void Why(MobileParty lord, ReasonKind expected, string what, bool isOurs)
    {
        ReasonKind kind = isOurs ? _keeper.ReasonOf(lord).Kind : _keeper.FindReason(lord).Kind;
        True(kind == expected, $"{what}: expected {expected}, got {kind}");
    }

    private static void Answers(MobileParty lord, TalkTopic topic, Settlement place, int days, TalkNext next, Settlement nextPlace)
    {
        LordAnswer answer = _keeper.AnswerOf(lord);
        True(answer.Topic == topic && (place == null || answer.Place == place) && answer.Days == days && answer.Next == next && answer.NextPlace == nextPlace,
            $"expected {topic} {place?.Name} {days} {next} {nextPlace?.Name}, got {answer.Topic} {answer.Place?.Name} {answer.Days} {answer.Next} {answer.NextPlace?.Name}");
    }
}
