using System;
using System.Collections.Generic;
using System.Linq;
using CampaignAIImprovements.Behaviors;
using CampaignAIImprovements.Core;
using CampaignAIImprovements.Diagnostics;
using CampaignAIImprovements.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.LogEntries;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Library;

// Part 2: lords secure what they capture.
internal static partial class Program
{
    private static readonly CharacterObject Recruit = CharacterObject.Recruit; // 2 gold a day
    private static readonly CharacterObject Footman = new() { Name = "footman", TroopWage = 5 };
    private static readonly CharacterObject Archer = new() { Name = "archer", TroopWage = 5, IsRanged = true };
    private static readonly CharacterObject Veteran = new() { Name = "veteran", TroopWage = 12 };
    private static readonly CharacterObject Companion = new() { Name = "companion", IsHero = true };
    private static readonly Kingdom Allies = new() { Name = "Allies" };

    private static void RunPart2()
    {
        Run("garrison: the army adds its cheapest men, every party keeps enough", () =>
        {
            Settlement x = Fort("X");
            MobileParty leader = BatteredArmy();
            MobileParty second = leader.AttachedParties[0], small = leader.AttachedParties[1];
            Capture(x, leader, byGame: 20); // its 20 veterans
            Equal(110, Garrison(x), "20 by the game, 40 + 50 added");
            Equal(90, x.Town.GarrisonParty.MemberRoster.NumberOf(Recruit), "only recruits were added");
            Equal(40, leader.MemberRoster.TotalRegulars, "the leader gave half of his healthy men");
            Equal(50, second.MemberRoster.TotalRegulars, "the second gave half of his healthy men");
            Equal(35, small.MemberRoster.TotalRegulars, "a party under 30% of its size gives nobody");
            Equal(90, CampaignEventDispatcher.Instance.MenGiven, "the game is told about every man");
            True(Math.Abs(GainKingdomInfluenceAction.Given[leader.LeaderHero] - 40 * 0.4f / 3f) < 0.01f, "influence like for the game's own transfer");
        });

        Run("garrison: a place that brings in no food gets one, too (Harvest and Production)", () =>
        {
            Campaign.Current.Models.SettlementFoodModel = HarvestAndProduction();
            Settlement x = Fort("X");
            x.Town.FoodStocks = 300f;
            Equal(0, IncomeAlone(x), "by its daily income it could feed nobody");
            Capture(x, BatteredArmy(), byGame: 20);
            Equal(110, Garrison(x), "same garrison as in the unmodded game");

            Settlement y = Fort("Y");
            Capture(y, ArmyOf(Lord(), Lord(), Lord(), Lord()));
            Equal(168, Garrison(y), "it stops at the game's own number for a place just taken");
        });

        Run("garrison: the stand-in for Harvest and Production gives the numbers of the game log", () =>
        {
            // Tepes Castle, 2026-12-22, lines 3165 and 3166: food 35 for an empty castle, 44 with 35 men in it.
            DeliveredFoodModel food = HarvestAndProduction();
            food.PolicyFood = 2f;
            Campaign.Current.Models.SettlementFoodModel = food;
            Settlement x = Fort("Tepes", prosperity: 800f);
            x.Town.FoodStocks = 160.5f;
            Equal(35, IncomeAlone(x), "empty");
            x.Town.GarrisonParty = Guards(Us, (Recruit, 35, 0));
            Equal(44, IncomeAlone(x), "with 35 men");
        });

        Run("garrison: how many men the food is good for", () =>
        {
            Settlement castle = Fort("Castle", Us), town = Fort("Town", Us, isTown: true);
            Equal(680, Garrisons.LimitsOf(castle).Food, "castle, two good villages");
            foreach (Settlement place in new[] { castle, town })
            {
                foreach (TaleWorlds.CampaignSystem.Settlements.Village village in place.Town.Villages) village.VillageState = TaleWorlds.CampaignSystem.Settlements.Village.VillageStates.Looted;
            }

            Equal(200, Garrisons.LimitsOf(castle).Food, "castle, villages burned: the land alone");
            Equal(300, Garrisons.LimitsOf(town).Food, "town, villages burned: the land alone");

            Campaign.Current.Models.SettlementFoodModel = HarvestAndProduction();
            foreach ((float prosperity, int men) in new[] { (0f, 150), (4000f, 225), (8000f, 300), (12000f, 300) })
            {
                town.Town.Prosperity = prosperity;
                town.Town.FoodStocks = prosperity; // much stock spoils much: no income at all
                Equal(men, Garrisons.LimitsOf(town).Food, $"no income, prosperity {prosperity}");
            }
        });

        Run("garrison: not more than the owner pays for", () =>
        {
            Us.IdealGarrison = 45f; // about 261 gold a day, the veterans of the game cost 240
            Settlement x = Fort("X");
            Capture(x, BatteredArmy(), byGame: 20);
            float pay = Garrisons.LimitsOf(x).Pay;
            Equal(30, Garrison(x), "ten recruits fit in");
            True(x.Town.GarrisonParty.TotalWage <= pay, $"wages {x.Town.GarrisonParty.TotalWage} of {pay:0}");

            Us.IdealGarrison = 30f; // the game alone is already over it
            Settlement y = Fort("Y");
            Capture(y, BatteredArmy(), byGame: 20);
            Equal(20, Garrison(y), "nobody is added");
        });

        Run("garrison: wounded, heroes, the player's clan and quest parties give nobody", () =>
        {
            Settlement x = Fort("X");
            MobileParty leader = Band(Us, (Companion, 1, 0), (Recruit, 100, 60));
            MobileParty player = Lord(), quest = Lord(), unwilling = Lord();
            player.ActualClan = player.LeaderHero.Clan = Clan.PlayerClan;
            quest.IsCurrentlyUsedByAQuest = true;
            unwilling.LeaderHero.CanDonateTroopsToGarrison = false;
            Capture(x, ArmyOf(leader, player, quest, unwilling));
            Equal(20, Garrison(x), "half of the leader's 40 healthy men");
            Equal(0, x.Town.GarrisonParty.MemberRoster.TotalWounded, "no wounded in the garrison");
            Equal(1, leader.MemberRoster.NumberOf(Companion), "the companion stays");
            foreach (MobileParty party in new[] { player, quest, unwilling }) Equal(100, party.MemberRoster.TotalRegulars, "gave nobody");

            Settlement y = Fort("Y");
            Capture(y, player);
            Equal(0, Garrison(y), "taken by the player's clan: hands off");
        });

        Run("garrison: only those who took the place fill it", () =>
        {
            Settlement x = Fort("X");
            Capture(x, Band(Us, (Recruit, 40, 0)));
            Equal(4, Garrison(x), "a small party");
            Enter(Lord(Allies), x);
            Equal(4, Garrison(x), "an ally in the same hour");
            Wait(2);
            Enter(Lord(), x);
            Equal(4, Garrison(x), "a friend two hours later");
        });

        Run("garrison: setting off, the game alone, but in the log", () =>
        {
            ModSettings.SecureCastles = false;
            Settlement x = Fort("X");
            Capture(x, BatteredArmy(), byGame: 20);
            Equal(20, Garrison(x), "nobody is added");
            Logged("X garrison: 20 men by the game + 0 = 20 (room 290, food 680,");
        });

        Run("garrison: 3000 random armies, nobody is lost and no limit is broken", RandomArmies);

        Run("stay: whoever took a place stays for a day, then he goes on", () =>
        {
            Settlement x = Fort("X"), y = Fort("Y"), t = Town("T");
            MobileParty p = Besiegers(x);
            Capture(x, p);
            Wait(10);
            for (int hour = 10; hour < 24; hour += 3)
            {
                Think(p, Visit(x, 1f), Siege(y, 10f), Visit(t, 5f));
                True(p.CurrentSettlement == x, $"still inside after {hour} h");
                Wait(3);
            }

            Think(p, Visit(x, 1f), Siege(y, 10f), Visit(t, 5f));
            Is(p, AiBehavior.BesiegeSettlement, y);
            Logged("leaves X after 25 h -> siege Y");
        });

        Run("stay: he goes out to fight before his first decision, comes back and stays", () =>
        {
            Settlement x = Fort("X"), y = Fort("Y"), t = Town("T");
            MobileParty p = Besiegers(x);
            Capture(x, p);
            Wait(6);
            Leave(p); // an enemy at the gate, no order
            Wait(3);
            Think(p, Visit(x, 1f), Siege(y, 10f), Visit(t, 5f));
            Is(p, AiBehavior.GoToSettlement, x);
            Wait(1);
            Enter(p, x);
            Wait(6);
            Think(p, Visit(x, 1f), Siege(y, 10f), Visit(t, 5f));
            True(p.CurrentSettlement == x, "inside again after 16 h");
            Wait(9);
            Think(p, Visit(x, 1f), Siege(y, 10f), Visit(t, 5f));
            Is(p, AiBehavior.BesiegeSettlement, y);
            Logged("leaves X after 6 h -> no order");
            Logged("leaves X after 25 h -> siege Y");
        });

        Run("stay: he leaves sooner when he is needed, and only then", () =>
        {
            Settlement y = Fort("Y"), t = Town("T");
            (string Why, bool Leaves, Func<MobileParty, (AIBehaviorData, float)> Offer)[] cases =
            {
                ("own castle besieged, far away", true, p => Defend(Attacked("Mine", 1000f, p.LeaderHero.Clan), 3f)),
                ("friend attacked nearby", true, _ => Defend(Attacked("Friend", 40f), 6f)),
                ("friend attacked far away", false, _ => Defend(Attacked("Friend", 100f), 6f)),
                ("friend attacked nearby, hopeless", false, _ => Defend(Attacked("Friend", 40f), 4f)),
                ("food for two days", true, p => { foreach (MobileParty party in p.Army.Parties) party.Food = 10f; return Visit(t, 5f); }),
                ("half of them wounded", false, p => { foreach (MobileParty party in p.Army.Parties) party.MemberRoster.AddToCounts(Recruit, 0, false, 25); return Visit(t, 5f); }),
            };
            foreach ((string why, bool leaves, Func<MobileParty, (AIBehaviorData, float)> offer) in cases)
            {
                Settlement x = Fort("X");
                MobileParty p = Besiegers(x);
                Capture(x, p);
                Wait(10);
                Think(p, Visit(x, 1f), Siege(y, 10f), offer(p));
                Equal(leaves ? 0 : 1, p.CurrentSettlement == x ? 1 : 0, why);
            }
        });

        Run("stay: after loading he stays for the rest of the day", () =>
        {
            Settlement x = Fort("X", Us), old = Fort("Old", Us), y = Fort("Y");
            MBList<LogEntry> entries = (MBList<LogEntry>)Campaign.Current.LogEntryHistory.GameActionLogs;
            entries.Add(new SiegeAftermathLogEntry { CapturedSettlement = old, GameTime = new CampaignTime(CampaignTime.Hour - 10 * 24) });
            entries.Add(new SiegeAftermathLogEntry { CapturedSettlement = x, GameTime = new CampaignTime(CampaignTime.Hour - 12) });
            _castles.OnSessionStart(null);
            True(NewCastles.IsNew(x) && !NewCastles.IsNew(old), "only the siege of the last days counts");
            MobileParty p = Lord();
            p.CurrentSettlement = x;
            Think(p, Visit(x, 1f), Siege(y, 10f));
            True(p.CurrentSettlement == x, "12 h after the capture");
            Wait(13);
            Think(p, Visit(x, 1f), Siege(y, 10f));
            Is(p, AiBehavior.BesiegeSettlement, y);
        });

        Run("stay: visitors are free, and so is everybody when the place is lost again", () =>
        {
            Settlement x = Fort("X"), t = Town("T");
            MobileParty p = Besiegers(x), visitor = Lord();
            Capture(x, p);
            Think(visitor, Visit(x, 5f));
            Enter(visitor, x);
            Wait(10);
            Think(visitor, Visit(x, 1f), Visit(t, 5f));
            Is(visitor, AiBehavior.GoToSettlement, t);

            Leave(p);
            x.MapFaction = Them;
            Think(p, Visit(t, 5f), Siege(x, 1f));
            Is(p, AiBehavior.GoToSettlement, t);
        });

        Run("stay: both settings work alone", () =>
        {
            Settlement x = Fort("X"), y = Fort("Y"), t = Town("T");
            ModSettings.KeepGoals = false;
            MobileParty p = Besiegers(x);
            Capture(x, p);
            Wait(10);
            Think(p, Visit(x, 1f), Siege(y, 10f));
            True(p.CurrentSettlement == x, "goals off: he still stays");
            Wait(15);
            Think(p, Visit(x, 1f), Siege(y, 10f));
            Wait(3);
            Think(p, Siege(y, 5f), Visit(t, 6f));
            Is(p, AiBehavior.GoToSettlement, t); // no goals: the game flips as before

            ModSettings.KeepGoals = true;
            ModSettings.SecureCastles = false;
            Settlement z = Fort("Z");
            MobileParty q = Besiegers(z);
            Capture(z, q);
            Wait(10);
            Think(q, Visit(z, 1f), Siege(y, 10f));
            Is(q, AiBehavior.BesiegeSettlement, y);
        });

        Run("log: a later visit is not a long stay", () =>
        {
            ModSettings.SecureCastles = false;
            Settlement x = Fort("X"), t = Town("T");
            MobileParty p = Besiegers(x);
            Capture(x, p);
            Wait(6);
            Leave(p);
            Wait(39);
            Set(p, AiBehavior.GoToSettlement, x, false);
            Enter(p, x);
            Wait(9);
            Set(p, AiBehavior.GoToSettlement, t, false);
            True(!CaiLog.Lines.Any(l => l.Contains("after 54 h")), "the visit after 45 h is not counted");
        });

        Run("log: garrisons day by day, and who starves", () =>
        {
            Settlement x = Fort("X"), y = Fort("Y");
            Capture(x, BatteredArmy(), byGame: 20);
            Capture(y, BatteredArmy(), byGame: 20);
            y.Town.FoodStocks = 0f;
            Wait(24);
            _castles.DailyTick();
            Logged("taken 2, lost again 0 | garrisons: X day 1: 110, Y day 1: 110 (no food)");
        });

        Run("siege score: lower when nobody could be left behind", () =>
        {
            ((MBList<Town>)Us.Fiefs).Add(Fort("Home", Us).Town);
            CaiTargetScoreCalculatingModel model = new();
            FixedScores game = new() { Score = 4f };
            model.Initialize(game);
            Settlement x = Fort("X"); // solid: 139 men. Its 40 defenders cost 20 men.
            ((MBList<MobileParty>)x.Parties).Add(Guards(Them, (Recruit, 40, 0)));
            MobileParty strong = ArmyOf(Lord(), Lord(), Lord()), weak = Band(Us, (Recruit, 40, 0)), middle = ArmyOf(Lord(), Band(Us, (Recruit, 62, 0)));
            float Score(MobileParty party, float strength = 0f, Army.ArmyTypes mission = Army.ArmyTypes.Besieger) => model.GetTargetScoreForFaction(x, mission, party, strength);
            Near(4f, Score(strong), "three full parties");
            Near(1f, Score(weak, 40f), "a battered party alone");
            Near(4f * (0.25f + 0.75f * 70f / 139.3f), Score(middle), "in between");
            Near(4f, Score(Lord(), 300f), "alone now, but he would call two more");
            Near(4f, Score(weak, 40f, Army.ArmyTypes.Raider), "raids are not changed");
            game.Score = 0f;
            Near(0f, Score(strong), "ruled out by the game");
            game.Score = 4f;
            MobileParty player = Band(Us, (Recruit, 40, 0));
            player.ActualClan = player.LeaderHero.Clan = Clan.PlayerClan;
            Near(4f, Score(player), "the player's clan");
            x.SiegeEvent = new SiegeEvent();
            Near(4f, Score(weak, 40f), "a siege that is going on");
            x.SiegeEvent = null;
            ModSettings.SecureCastles = false;
            Near(4f, Score(weak, 40f), "setting off");
            ModSettings.SecureCastles = true;
            Us.Fiefs = new MBList<Town>();
            Near(4f, Score(weak, 40f), "a realm without land takes what it can get");
        });

        Run("an error turns new castles off instead of crashing", () =>
        {
            Settlement x = Fort("X"), y = Fort("Y");
            MobileParty p = Besiegers(x);
            Campaign.Current.Models = null;
            Capture(x, p);
            Capture(y, p);
            Equal(1, CaiLog.Errors.Count, "one error is logged");
            True(!NewCastles.IsNew(x) && !NewCastles.IsNew(y), "no stay is left");
            CaiLog.Errors.Clear();
        });
    }

    private static void RandomArmies()
    {
        Random random = new(4711);
        CharacterObject[] kinds = { Recruit, Footman, Archer, Veteran };
        int added = 0, small = 0;
        for (int round = 0; round < 3000; round++)
        {
            ResetPart2();
            Us.IdealGarrison = random.Next(20, 200);
            Campaign.Current.Models.PartySizeLimitModel.GarrisonRoom = random.Next(150, 500);
            if (random.Next(2) == 0) Campaign.Current.Models.SettlementFoodModel = HarvestAndProduction();
            Settlement x = Fort("X", prosperity: random.Next(0, 9000), isTown: random.Next(2) == 0);
            x.Town.FoodStocks = random.Next(0, 300);
            foreach (TaleWorlds.CampaignSystem.Settlements.Village village in x.Town.Villages) village.VillageState = random.Next(2) == 0 ? TaleWorlds.CampaignSystem.Settlements.Village.VillageStates.Normal : TaleWorlds.CampaignSystem.Settlements.Village.VillageStates.Looted;
            MobileParty[] parties = Enumerable.Range(0, random.Next(1, 16)).Select(_ =>
            {
                MobileParty party = Band(Us, kinds.Select(k => { int men = random.Next(0, 50); return (k, men, random.Next(0, men + 1)); }).Where(k => k.men > 0).ToArray());
                party.Party.PartySizeLimit = random.Next(60, 250);
                return party;
            }).ToArray();

            Dictionary<CharacterObject, int> before = kinds.ToDictionary(k => k, k => parties.Sum(p => p.MemberRoster.NumberOf(k)));
            Dictionary<MobileParty, (int Men, int Wounded)> start = new();
            GarrisonLimits limits = default;
            int byGame = 0, wagesByGame = 0;
            Capture(x, ArmyOf(parties), random.Next(0, 100), beforeTopUp: () =>
            {
                foreach (MobileParty p in parties) start[p] = (p.MemberRoster.TotalRegulars, p.MemberRoster.TotalWounded);
                limits = Garrisons.LimitsOf(x);
                byGame = Garrison(x);
                wagesByGame = x.Town.GarrisonParty.TotalWage;
            });

            TroopRoster garrison = x.Town.GarrisonParty.MemberRoster;
            bool isNobodyLost = kinds.All(k => before[k] == garrison.NumberOf(k) + parties.Sum(p => p.MemberRoster.NumberOf(k)));
            bool isWithinLimits = garrison.TotalRegulars == byGame || (garrison.TotalRegulars <= limits.Men && x.Town.GarrisonParty.TotalWage <= limits.Pay);
            bool isFairToAll = parties.All(p =>
            {
                int gave = start[p].Men - p.MemberRoster.TotalRegulars, keep = Math.Max(30, (int)(p.Party.PartySizeLimit * 0.3f));
                return p.MemberRoster.TotalWounded == start[p].Wounded && gave <= (start[p].Men - start[p].Wounded) / 2 && (gave == 0 || p.MemberRoster.TotalRegulars >= keep);
            });
            if (!isNobodyLost || !isWithinLimits || !isFairToAll)
            {
                True(false, $"round {round}: nobody lost {isNobodyLost}, within limits {isWithinLimits}, fair {isFairToAll}; garrison {garrison.TotalRegulars}, by the game {byGame} for {wagesByGame}, room {limits.Room}, food {limits.Food}, pay {limits.Pay:0}");
                return;
            }
            if (garrison.TotalRegulars > byGame) added++;
            if (garrison.TotalRegulars < 100) small++;
        }

        True(added > 2000, $"most garrisons get more men ({added} of 3000)");
        True(CaiLog.Errors.Count == 0, "no errors");
        Console.WriteLine($"random armies: {added} of 3000 garrisons were filled up, {small} stayed under 100 men");
    }

    private static void ResetPart2()
    {
        NewCastles.Clear();
        ModSettings.SecureCastles = true;
        Campaign.Current = new Campaign();
        CampaignEventDispatcher.Instance.MenGiven = 0;
        GainKingdomInfluenceAction.Given.Clear();
        foreach (Kingdom kingdom in new[] { Us, Them, Allies })
        {
            Clan crown = new() { Name = kingdom.Name + " crown" };
            crown.Leader = kingdom.Leader = new Hero { Name = "Ruler of " + kingdom.Name, Clan = crown, MapFaction = kingdom };
            kingdom.Fiefs = new MBList<Town>();
            kingdom.WarPartyComponents = new MBList<WarPartyComponent>();
            kingdom.AliveLords = new MBList<Hero>();
            kingdom.Armies = new MBList<Army>();
            kingdom.CurrentTotalStrength = 1000f;
            kingdom.Clans = new MBList<Clan>();
            ((MBList<Clan>)kingdom.Clans).Add(crown);
            kingdom.IdealGarrison = 120f; // with 1000 prosperity and two villages: about 696 gold a day, 139 men
        }
    }

    private static DeliveredFoodModel HarvestAndProduction() => new() { EatingFactor = 0.75f, SpoilingShare = 0.03f * 0.75f }; // the player's settings in the test

    // What the mod did before: only the daily income counts.
    private static int IncomeAlone(Settlement place)
    {
        SettlementFoodModel food = Campaign.Current.Models.SettlementFoodModel;
        float surplus = food.CalculateTownFoodStocksChange(place.Town).ResultNumber + place.Town.Prosperity / food.NumberOfProsperityToEatOneFood;
        return Math.Max(0, Garrison(place) + (int)(surplus * food.NumberOfMenOnGarrisonToEatOneFood));
    }

    private static int Garrison(Settlement place) => place.Town.GarrisonParty?.MemberRoster.TotalRegulars ?? 0;

    private static Settlement Fort(string name, Kingdom owner = null, float prosperity = 1000f, bool isTown = false, CultureObject culture = null)
    {
        Settlement place = new() { Name = name, IsFortification = true, IsCastle = !isTown, MapFaction = owner ?? Them, OwnerClan = (owner ?? Them).Leader.Clan, Culture = culture ?? (owner ?? Them).Culture };
        place.Town = new Town { Settlement = place, Prosperity = prosperity };
        place.Town.Villages.Add(new TaleWorlds.CampaignSystem.Settlements.Village());
        place.Town.Villages.Add(new TaleWorlds.CampaignSystem.Settlements.Village());
        return place;
    }

    private static Settlement Attacked(string name, float distance, Clan owner = null)
    {
        Settlement place = Fort(name, Us);
        place.Distance = distance;
        place.IsUnderSiege = true;
        place.LastAttackerParty = Lord(Them);
        if (owner != null) place.OwnerClan = owner;
        return place;
    }

    private static MobileParty Band(Kingdom kingdom, params (CharacterObject Troop, int Number, int Wounded)[] troops)
    {
        MobileParty party = Lord(kingdom);
        party.MemberRoster = new TroopRoster();
        foreach ((CharacterObject troop, int number, int wounded) in troops) party.MemberRoster.AddToCounts(troop, number, false, wounded);
        return party;
    }

    private static MobileParty Guards(Kingdom kingdom, params (CharacterObject Troop, int Number, int Wounded)[] troops)
    {
        MobileParty party = Band(kingdom, troops);
        party.IsLordParty = false;
        party.IsGarrison = true;
        return party;
    }

    // The first one leads.
    private static MobileParty ArmyOf(params MobileParty[] parties)
    {
        Army army = new() { LeaderParty = parties[0], Waiting = false };
        foreach (MobileParty party in parties)
        {
            party.Army = army;
            ((MBList<MobileParty>)army.Parties).Add(party);
            if (party != parties[0]) ((MBList<MobileParty>)parties[0].AttachedParties).Add(party);
        }

        return parties[0];
    }

    // 100 men with 20 veterans, 100 men, and 35 men who are too few to give any.
    private static MobileParty BatteredArmy() => ArmyOf(
        Band(Us, (Veteran, 20, 0), (Footman, 40, 0), (Recruit, 40, 0)),
        Band(Us, (Footman, 40, 0), (Recruit, 60, 0)),
        Band(Us, (Footman, 25, 0), (Recruit, 10, 0)));

    private static MobileParty Besiegers(Settlement place)
    {
        MobileParty leader = ArmyOf(Lord(), Lord());
        Think(leader, Siege(place, 10f));
        leader.BesiegedSettlement = place;
        return leader;
    }

    // KingdomManager.SiegeCompleted: the siege is over, everybody holds, the place changes hands, then they enter one after the other.
    // byGame = men the game's own transfer moves when the leader enters, here his best ones.
    private static void Capture(Settlement place, MobileParty leader, int byGame = 0, Action beforeTopUp = null)
    {
        List<MobileParty> besiegers = new() { leader };
        besiegers.AddRange(leader.AttachedParties);
        foreach (MobileParty party in besiegers)
        {
            party.BesiegedSettlement = null;
            Set(party, AiBehavior.Hold, null, false);
        }

        Hero oldOwner = place.OwnerClan.Leader;
        place.SiegeEvent = null;
        place.MapFaction = leader.MapFaction;
        place.OwnerClan = leader.MapFaction.Leader.Clan;
        place.Town.GarrisonParty = Guards((Kingdom)leader.MapFaction);
        _castles.OnSettlementOwnerChanged(place, true, leader.MapFaction.Leader, oldOwner, leader.LeaderHero, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege);
        MoveBest(leader.MemberRoster, place.Town.GarrisonParty.MemberRoster, byGame);
        beforeTopUp?.Invoke();
        foreach (MobileParty party in besiegers) Enter(party, place);
    }

    private static void MoveBest(TroopRoster from, TroopRoster to, int men)
    {
        foreach (CharacterObject troop in new[] { Veteran, Archer, Footman, Recruit })
        {
            for (int i = from.Count - 1; i >= 0; i--)
            {
                if (from.GetCharacterAtIndex(i) != troop) continue;
                int count = Math.Min(men, from.GetElementNumber(i) - from.GetElementWoundedNumber(i));
                if (count <= 0) continue;
                from.AddToCounts(troop, -count);
                to.AddToCounts(troop, count);
                men -= count;
            }
        }
    }

    // In the order SubModule adds the receivers.
    private static void Enter(MobileParty party, Settlement place)
    {
        party.CurrentSettlement = place;
        _keeper.OnSettlementEntered(party, place, party.LeaderHero);
        _castles.OnSettlementEntered(party, place, party.LeaderHero);
    }

    private static void Equal(int expected, int actual, string what) => True(expected == actual, $"{what}: expected {expected}, got {actual}");
    private static void Near(float expected, float actual, string what) => True(Math.Abs(expected - actual) < 0.01f, $"{what}: expected {expected:0.00}, got {actual:0.00}");
    private static void Logged(string text) => True(CaiLog.Lines.Any(l => l.Contains(text)), $"the log has no '{text}'");

    private class FixedScores : TargetScoreCalculatingModel
    {
        internal float Score;
        public override float TravelingToAssignmentFactor => 1f;
        public override float BesiegingFactor => 1f;
        public override float AssaultingTownFactor => 1f;
        public override float RaidingFactor => 1f;
        public override float DefendingFactor => 1f;
        public override float GetDefensivePatrollingFactor(bool isNavalPatrolling) => 1f;
        public override float GetOffensivePatrollingFactor(bool isNavalPatrolling) => 1f;
        public override float CalculateDefensivePatrollingScoreForSettlement(Settlement settlement, bool isTargetingPort, MobileParty mobileParty) => 1f;
        public override float CalculateOffensivePatrollingScoreForSettlement(Settlement settlement, bool isTargetingPort, MobileParty mobileParty) => 1f;
        public override float CurrentObjectiveValue(MobileParty mobileParty) => 1f;
        public override float GetTargetScoreForFaction(Settlement targetSettlement, Army.ArmyTypes missionType, MobileParty mobileParty, float ourStrength) => Score;
    }
}
