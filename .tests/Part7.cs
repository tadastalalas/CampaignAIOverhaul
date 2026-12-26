using System;
using System.Collections.Generic;
using System.Linq;
using CampaignAIOverhaul.Behaviors;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.LogEntries;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

// Part 7: Bellum Civile (hostages, royal orders, unhappy lords, no score of 0) and the game's blood feuds.
internal static partial class Program
{
    private static PoliticsWatcher _politics = new();

    private static void RunPart7()
    {
        Run("Bellum Civile: not there, nothing is asked and nothing is known", () =>
        {
            MobileParty army = Strong();
            Bellum.Orders.Add(army.Army);
            True(!BellumApi.IsPresent && BellumApi.Version == null && BellumApi.Missing.Count == 0, "not there");
            True(!Politics.HasRoyalOrder(army) && !Politics.WarOf(Us, Them).IsKnown && Politics.ClanOf(Us.Leader.Clan).WarWill == null, "unknown");
            _politics.HourlyTick();
            _politics.HourlyTick();
            _politics.DailyTick();
            Equal(1, CaiLog.Lines.Count(l => l.Contains("[bellum]")), "lines");
            Logged("[bellum] Bellum Civile is not loaded");
        });

        Run("Bellum Civile: a missing call is unknown, the others work", () =>
        {
            BellumApi.Connect(typeof(OldBellum));
            MobileParty army = Strong();
            Bellum.Orders.Add(army.Army);
            True(BellumApi.IsPresent && BellumApi.Version == null, "there, without a version");
            True(Politics.HasRoyalOrder(army), "the call it has");
            True(Politics.ClanOf(Us.Leader.Clan).WarWill == null && !Politics.ClanOf(Us.Leader.Clan).IsTired, "war will unknown, not 0");
            Hero captive = Captured(Lord(Them));
            True(!Politics.IsHostage(captive) && Captives.All.Contains(captive), "a captive like before");
            _politics.HourlyTick();
            Logged("Missing, the mod goes on without them: GetHostageStatus, IsTemporaryWarRealm, ");
        });

        Run("Bellum Civile: a call that fails is logged once and switches off only itself", () =>
        {
            UseBellum();
            MobileParty army = Strong();
            Bellum.Orders.Add(army.Army);
            Bellum.Fails = true;
            True(Politics.ClanOf(Us.Leader.Clan).WarWill == null, "unknown");
            Bellum.Fails = false;
            Wait(7);
            True(Politics.ClanOf(Us.Leader.Clan).WarWill == null, "not asked again");
            True(Politics.HasRoyalOrder(army), "the others go on");
            Equal(1, CaiLog.Errors.Count(e => e.Contains("did not answer GetWarWill")), "errors");
            CaiLog.Errors.Clear();
        });

        Run("Bellum Civile: not asked while the game is loading", () =>
        {
            UseBellum();
            MobileParty army = Strong();
            Bellum.Orders.Add(army.Army);
            Campaign.Current.GameStarted = false;
            True(!Politics.HasRoyalOrder(army), "loading");
            Campaign.Current.GameStarted = true;
            True(Politics.HasRoyalOrder(army), "running");
        });

        Run("Bellum Civile: answers are kept for a while, a tired clan has less than 25", () =>
        {
            UseBellum();
            Clan clan = Us.Leader.Clan;
            Bellum.Will[clan] = 24.9f;
            True(Politics.ClanOf(clan).IsTired, "24.9");
            Bellum.Will[clan] = 25f;
            Wait(5);
            True(Politics.ClanOf(clan).IsTired, "still the old answer");
            Wait(1);
            True(!Politics.ClanOf(clan).IsTired, "25, asked again");
        });

        Run("Bellum Civile: a feud house fights the wars of its liege, rebels their own", () =>
        {
            UseBellum();
            Kingdom house = Realm("House");
            house.Enemies.Clear();
            Us.Enemies.Remove(house);
            house.Enemies.Add(Them);
            Bellum.Parents[house] = Us;
            Bellum.Aims[(Us, Them)] = "Conquest";
            True(Politics.WarOf(Us, Them).Aim == "Conquest", "the liege");
            True(Politics.WarOf(house, Them).Aim == "Conquest", "the house asks with its liege");
            Bellum.Aims[(Them, Us)] = "Reclaim";
            True(Politics.WarOf(Them, house).Aim == "Reclaim", "the enemy of the house, too");

            Wait(1);
            house.Enemies.Add(Us);
            True(!Politics.WarOf(house, Them).IsKnown, "rebels do not share it");
        });

        Run("Bellum Civile: a client kingdom fights the war of its suzerain", () =>
        {
            UseBellum();
            Kingdom client = Client("Client", Us, Them);
            Settlement place = Town("Aim", Them), raided = Village("Raided", Them);
            Bellum.Aims[(Us, Them)] = "Reclaim";
            Bellum.Places[(Us, Them)] = new() { place };
            Bellum.Scores[(Us, Them)] = 30f;
            Bellum.Parleys.Add((Us, Them));
            Bellum.Aims[(client, Them)] = "Conquest";
            Bellum.Scores[(client, Them)] = -5f;
            Bellum.Counted[(client, Them)] = new() { raided };
            WarPolitics war = Politics.WarOf(client, Them);
            True(war is { Aim: "Reclaim", Score: 30f, IsPeacePending: true } && war.AimPlaces.Contains(place), "aim, score and peace of the suzerain");
            True(war.RaidedVillages.Contains(raided), "its own raids");
            Near(0f, Politics.WarOf(Us, Them).RaidedVillages.Count, "not those of the suzerain");

            Bellum.Aims[(Them, Us)] = "Defend";
            True(Politics.WarOf(Them, client).Aim == "Defend", "seen by the enemy");
            _politics.DailyTick();
            Logged("[bellum] Client (client of Us) |");
        });

        Run("Bellum Civile: clients on both sides, and the feud house of a client", () =>
        {
            UseBellum();
            Kingdom client = Client("Client", Us, Them), other = Client("Other", Them, Us, client);
            Bellum.Aims[(Us, Them)] = "Reclaim";
            True(Politics.WarOf(client, other).Aim == "Reclaim", "client against client");
            True(Politics.WarOf(Us, other).Aim == "Reclaim", "the suzerain against the other client");

            Kingdom house = Client("House", null, Them);
            Bellum.Parents[house] = client;
            Settlement byHouse = Village("By house", Them), byLiege = Village("By liege", Them);
            Bellum.Aims[(client, Them)] = "Conquest";
            Bellum.Counted[(client, Them)] = new() { byLiege };
            Bellum.Counted[(Us, Them)] = new() { byHouse };
            WarPolitics war = Politics.WarOf(house, Them);
            True(war.Aim == "Reclaim", "house, liege, suzerain");
            True(war.RaidedVillages.Single() == byHouse, "raids of a house count for the suzerain");
            Bellum.Aims.Remove((Us, Them));
            Wait(1);
            True(Politics.WarOf(house, Them).Aim == "Conquest", "no record of the suzerain: the liege");
        });

        Run("Bellum Civile: wars of a client that are its own", () =>
        {
            UseBellum();
            Kingdom far = Client("Far", null);
            Kingdom client = Client("Client", Us, Them, far, Us);
            Bellum.Aims[(client, far)] = "Conquest";
            Bellum.Aims[(client, Us)] = "Independence";
            Bellum.Aims[(client, Them)] = "Raid";
            Bellum.Aims[(Us, far)] = "Reclaim";
            True(Politics.WarOf(client, far).Aim == "Conquest", "the suzerain is not in it");
            True(Politics.WarOf(client, Us).Aim == "Independence", "against the suzerain");
            True(Politics.WarOf(client, Them).Aim == "Raid", "no record of the suzerain: its own");

            Kingdom rebels = Client("Rebels", null, client, Us);
            Bellum.Parents[rebels] = client;
            Bellum.Aims[(rebels, client)] = "Rebellion";
            Bellum.Aims[(rebels, Us)] = "Conquest";
            Bellum.Aims[(client, rebels)] = "Suppress";
            Bellum.Aims[(Us, rebels)] = "Conquest";
            True(Politics.WarOf(rebels, client).Aim == "Rebellion" && Politics.WarOf(client, rebels).Aim == "Suppress", "its own rebels");
        });

        Run("Bellum Civile: a client helps its suzerain against rebels", () =>
        {
            UseBellum();
            Kingdom rebels = Client("Rebels", null, Us), client = Client("Client", Us, rebels);
            Bellum.Parents[rebels] = Us;
            Bellum.Aims[(Us, rebels)] = "Suppress";
            Bellum.Aims[(rebels, Us)] = "Rebellion";
            Bellum.Aims[(client, rebels)] = Bellum.Aims[(rebels, client)] = "Conquest";
            Bellum.Parleys.Add((Us, rebels));
            True(Politics.WarOf(client, rebels) is { Aim: "Suppress", IsPeacePending: true }, "the client");
            True(Politics.WarOf(rebels, client).Aim == "Rebellion", "the rebels");
        });

        Run("Bellum Civile: the suzerain comes from its internal code, or from the official call once there is one", () =>
        {
            UseBellum();
            Kingdom client = Client("Client", Us, Them);
            BellumClients.Instance = null;
            True(Politics.RealmOf(client).Suzerain == null, "no instance: unknown");
            BellumClients.Instance = new BellumClients();
            Wait(1);
            True(Politics.RealmOf(client).Suzerain == Us, "asked again with the new instance");

            BellumApi.Connect(typeof(NewBellum), typeof(BellumClients));
            Wait(1);
            True(Politics.RealmOf(client).Suzerain == Them, "the official call wins");
            True(!BellumApi.Missing.Contains("GetSuzerain"), "not missing");

            BellumApi.Connect(typeof(Bellum), null, typeof(BellumLordships));
            Wait(1);
            True(Politics.RealmOf(client).Suzerain == null && BellumApi.Missing.Single() == "GetSuzerain", "neither: missing");

            UseBellum();
            BellumClients.Fails = true;
            Wait(1);
            True(Politics.RealmOf(client).Suzerain == null, "fails: unknown");
            Wait(1);
            _ = Politics.RealmOf(client);
            Equal(1, CaiLog.Errors.Count(e => e.Contains("did not answer GetSuzerain")), "errors");
            CaiLog.Errors.Clear();
        });

        Run("Bellum Civile: the daily log", () =>
        {
            UseBellum();
            Bellum.Aims[(Us, Them)] = "Conquest";
            Bellum.Will[Us.Leader.Clan] = 10f;
            Bellum.Hostages.Add(Us.Leader);
            Captured(Lord(Them), Us.Leader);
            _politics.HourlyTick();
            _politics.DailyTick();
            Logged("[bellum] Bellum Civile found, calls version 1, all there.");
            Logged("| hostages of a treaty: Ruler of Us (Us)");
            Logged("[bellum] Us | 1 clans, 1 with a war will under 25, 0 unknown | 0 claims");
            Logged("[bellum] Us against Them: aim Conquest, places none | war score unknown | villages already counted 0");
            Logged("[bellum] Them against Us: no record");
        });

        Run("hostages: nobody frees them, nobody takes revenge for them", () =>
        {
            UseBellum();
            Settlement place = Dungeon("Dungeon");
            MobileParty friend = Lord(), army = Strong();
            Hero hostage = new() { Name = "Hostage", MapFaction = Us, Clan = friend.LeaderHero.Clan };
            Bellum.Hostages.Add(hostage);
            Captured(place.Party, hostage);
            Equal(0, Captives.All.Count, "captives");
            Near(10f, SiegeByGame(army, place), "no siege for him");
            Logged("[hostage] Hostage (Us) is the hostage of a treaty in Dungeon, not a captive");
            True(!CaiLog.Lines.Any(l => l.Contains("[captive]")), "not logged as a captive");
            for (int i = 0; i < 3; i++) { Wait(24); _captives.HourlyTick(); _captives.DailyTick(); }
            Equal(0, Captives.All.Count, "captives after three days");
            Logged("so far taken 0, free again 0");

            Bellum.Hostages.Clear();
            Release(hostage);
            True(!Grudges.IsAgainst(hostage, place.OwnerClan), "home again: no revenge");
            True(Politics.AllHostages.Count == 0 && !CaiLog.Lines.Any(l => l.Contains("is free after")), "home again: gone from the list, no line");
        });

        Run("hostages: an older grudge stays", () =>
        {
            UseBellum();
            MobileParty captor = Lord(Them);
            Hero lord = Captured(captor);
            Release(lord);
            Bellum.Hostages.Add(lord);
            Captured(Dungeon("Dungeon").Party, lord);
            True(Grudges.IsAgainst(lord, captor.LeaderHero.Clan), "against the one who captured him in battle");
        });

        Run("hostages: kept when the treaty is over, he is a captive from that day", () =>
        {
            UseBellum();
            Settlement place = Dungeon("Dungeon");
            MobileParty army = Strong();
            Hero hostage = new() { Name = "Hostage", MapFaction = Us, Clan = new Clan() };
            Bellum.Hostages.Add(hostage);
            Captured(place.Party, hostage);
            Wait(100 * 24);
            Bellum.Hostages.Clear();
            _captives.DailyTick();
            True(Captives.All.Contains(hostage) && !Politics.IsHostage(hostage), "a captive");
            Near(13f, SiegeByGame(army, place), "armies come for him");
            Logged("[hostage] Hostage (Us) is no hostage any more, but Them keeps him: a captive from now on");
            Logged("so far taken 1,");
            Release(hostage);
            True(Grudges.IsAgainst(hostage, place.OwnerClan), "he wants revenge");
        });

        Run("hostages: sorted out at the first tick after loading", () =>
        {
            UseBellum();
            Settlement place = Dungeon("Dungeon");
            Hero hostage = new() { Name = "Hostage", MapFaction = Us, Clan = new Clan(), PartyBelongedToAsPrisoner = place.Party };
            Hero captive = new() { Name = "Captive", MapFaction = Us, Clan = new Clan(), PartyBelongedToAsPrisoner = place.Party };
            Bellum.Hostages.Add(hostage);
            ((MBList<Hero>)Hero.AllAliveHeroes).AddRange(new[] { hostage, captive });
            foreach (Hero hero in new[] { hostage, captive }) Record(new TakePrisonerLogEntry { Prisoner = hero, CapturerSettlement = place }, CampaignTime.Hour - 24);
            Campaign.Current.GameStarted = false;
            _captives.OnSessionStart(null);
            Equal(2, Captives.All.Count, "captives while loading");
            Campaign.Current.GameStarted = true;
            _captives.HourlyTick();
            True(Captives.All.Single() == captive && Politics.IsHostage(hostage), "only the other one is a captive");
            True(!Grudges.IsAgainst(hostage, place.OwnerClan) && Grudges.IsAgainst(captive, place.OwnerClan), "and only he wants revenge");
            _captives.DailyTick();
            Logged("held now 1: 1 in dungeons");
        });

        Run("hostages: no points for the main enemy", () =>
        {
            foreach (bool isHostage in new[] { false, true })
            {
                UseBellum();
                Border border = TwoEnemies(2000f);
                for (int i = 0; i < 4; i++)
                {
                    Hero lord = Captive(border.North);
                    if (isHostage) Bellum.Hostages.Add(lord);
                    _captives.OnHeroPrisonerTaken(lord.PartyBelongedToAsPrisoner, lord);
                }

                True(WarPlans.PlanOf(Us).MainEnemy == (isHostage ? Them : border.North), isHostage ? "hostages do not make North more important" : "captives do");
                ResetPart2();
                ResetPart3();
                ResetPart7();
            }
        });

        Run("royal order: a gathering army does not turn aside for a besieged place", () =>
        {
            foreach (bool hasOrder in new[] { false, true })
            {
                UseBellum();
                Settlement x = Fort("X", Us);
                Besiege(x, ArmyOf(Lord(Them), Lord(Them)));
                MobileParty leader = Gathering(20f, arrived: 1, 30f, 30f), friend = At(10f);
                if (hasOrder) Bellum.Orders.Add(leader.Army);
                Wait(1);
                Near(hasOrder ? 0f : 400f, Reliefs.OutlookFor(x, friend, 0f).CouldCome, "nobody counts on it");
                Think(leader, DefendByGame(leader, x));
                Is(leader, hasOrder ? AiBehavior.GoToPoint : AiBehavior.DefendSettlement, hasOrder ? null : x);
                ResetPart2();
                ResetPart3();
            }
        });

        Run("royal order: no goal, no stay and no beaten army of ours gets in its way, and it ends at any time", () =>
        {
            UseBellum();
            Settlement a = Fort("A"), b = Fort("B");
            MobileParty army = Strong();
            Think(army, Siege(a, 2f), Siege(b, 1f));
            Is(army, AiBehavior.BesiegeSettlement, a);
            Bellum.Orders.Add(army.Army);
            Wait(3);
            Think(army, Siege(a, 2f), Siege(b, 2.1f)); // while it is short of supplies it takes the best option of the game
            Is(army, AiBehavior.BesiegeSettlement, b);
            Logged("another mod");

            Settlement taken = Fort("Taken", Us);
            Capture(taken, army);
            Think(army, Siege(a, 2f), Visit(taken, 0.1f));
            Is(army, AiBehavior.BesiegeSettlement, a);

            Bellum.Orders.Clear();
            Wait(3);
            Think(army, Siege(a, 2f), Siege(b, 1f));
            Wait(3);
            Think(army, Siege(a, 2f), Siege(b, 2.1f));
            Is(army, AiBehavior.BesiegeSettlement, a);
        });

        Run("royal order: our rules do not forbid its target", () =>
        {
            UseBellum();
            Border border = TwoEnemies(1100f);
            MobileParty army = Strong();
            True(WarPlans.PlanOf(Us).IsOverrun, "too many enemies");
            True(SiegeByGame(army, border.Theirs) > 0f, "Bellum Civile does not take it for impossible");
            Settlement home = Town("Home");
            Think(army, Siege(border.Theirs, 0.1f), Patrol(home, 0.05f));
            Is(army, AiBehavior.PatrolAroundPoint, home);
            Bellum.Orders.Add(army.Army);
            Think(army, Siege(border.Theirs, 0.1f), Patrol(home, 0.05f));
            Is(army, AiBehavior.BesiegeSettlement, border.Theirs);
        });

        Run("what our rules forbid is never picked, with and without goals", () =>
        {
            foreach (bool keepGoals in new[] { true, false })
            {
                ModSettings.KeepGoals = keepGoals;
                Border border = TwoEnemies(1100f);
                Settlement home = Town("Home", Us), lost = Fort("Lost", Them, culture: Us.Culture);
                MobileParty lord = Lord();
                Think(lord, Siege(border.Theirs, 5f), Siege(border.Norths, 5f, army: true), Patrol(home, 0.05f));
                Is(lord, AiBehavior.PatrolAroundPoint, home);
                Think(Lord(), Siege(border.Theirs, 5f), Siege(lost, 1f));
                MobileParty other = Lord();
                Think(other, Siege(border.Theirs, 5f), Siege(lost, 1f));
                Is(other, AiBehavior.BesiegeSettlement, lost);

                MobileParty yours = Lord();
                yours.ActualClan = Clan.PlayerClan;
                Think(yours, Siege(border.Theirs, 5f), Patrol(home, 0.05f));
                Is(yours, AiBehavior.BesiegeSettlement, border.Theirs);

                Besiege(border.Theirs, Lord());
                MobileParty helper = Lord();
                Think(helper, Siege(border.Theirs, 5f), Patrol(home, 0.05f));
                Is(helper, AiBehavior.BesiegeSettlement, border.Theirs); // it goes on

                ModSettings.OneWarAtATime = false;
                MobileParty off = Lord();
                Think(off, Siege(border.Norths, 5f), Patrol(home, 0.05f));
                Is(off, AiBehavior.BesiegeSettlement, border.Norths);
                ResetPart2();
                ResetPart3();
            }
        });

        Run("a village our rules forbid is never picked", () =>
        {
            Settlement rich = Raided("Rich"), other = Raided("Other", 600f), poor = Raided("Poor", 30f), home = Town("Home", Them);
            MobileParty raider = Lord(Them);
            Think(raider, Raid(poor, 5f), Patrol(home, 0.05f));
            Is(raider, AiBehavior.PatrolAroundPoint, home);
            MobileParty busy = Raider(rich);
            busy.MapEvent = new MapEvent { IsRaid = true, MapEventSettlement = rich };
            Think(busy, Raid(rich, 0.5f), Raid(other, 9f));
            Is(busy, AiBehavior.RaidSettlement, rich);
            ModSettings.RaidsFollowCharacter = false;
            MobileParty off = Lord(Them);
            Think(off, Raid(poor, 5f), Patrol(home, 0.05f));
            Is(off, AiBehavior.RaidSettlement, poor);
        });

        Run("unhappy lords: with Bellum Civile the owner of the besieged place counts", () =>
        {
            Settlement x = Fort("X", Us);
            Besiege(x, Lord(Them));
            MobileParty lord = At(10f), friend = At(10f);
            Hero owner = new() { Name = "Owner", Clan = new Clan(), MapFaction = Us };
            owner.Clan.Leader = owner;
            x.OwnerClan = owner.Clan;
            lord.LeaderHero.Relations[Us.Leader] = -25;
            Wait(1);
            foreach ((bool bellum, int relation, bool comes) in new[] { (false, 50, false), (true, 50, true), (true, -19, true), (true, -20, false) })
            {
                BellumApi.Connect(bellum ? typeof(Bellum) : null);
                lord.LeaderHero.Relations[owner] = relation;
                True(comes == Reliefs.CallsFor(lord, x, 100f, out _), $"Bellum Civile {bellum}, relation {relation}: he comes {comes}");
                True(comes == Reliefs.CallsFor(friend, x, 100f, out _), $"Bellum Civile {bellum}, relation {relation}: others count on him {comes}");
            }

            x.OwnerClan = lord.LeaderHero.Clan;
            True(Reliefs.CallsFor(lord, x, 100f, out _), "his own place");
            x.OwnerClan = owner.Clan;
            lord.LeaderHero.Relations[Us.Leader] = 0;
            True(Reliefs.CallsFor(lord, x, 100f, out _), "a happy lord who dislikes the owner");
        });

        Run("unhappy lords: with Bellum Civile it decides who follows a call to an army", () =>
        {
            TwoEnemies(2000f);
            MobileParty leader = Big(), happy = Big(), unhappy = Big();
            unhappy.LeaderHero.Relations[Us.Leader] = -50;
            foreach (bool bellum in new[] { false, true })
            {
                BellumApi.Connect(bellum ? typeof(Bellum) : null);
                True(CallArmy(leader, new[] { happy, unhappy }, out MBList<MobileParty> called) && called.Contains(unhappy) == bellum, $"Bellum Civile {bellum}: he is called {bellum}");
            }
        });

        Run("blood feud: revenge on your clan as long as it lasts", () =>
        {
            MobileParty yours = Lord(Them), lord = Lord(), stranger = Lord(), army = Strong();
            yours.ActualClan = yours.LeaderHero.Clan = Clan.PlayerClan;
            Settlement place = Dungeon("Yours");
            place.OwnerClan = Clan.PlayerClan;
            Near(1f, Motives.ChaseFactor(lord, yours), "no feud");
            lord.LeaderHero.Clan.HasBloodFeudWithPlayer = army.LeaderHero.Clan.HasBloodFeudWithPlayer = true;
            ((MBList<Clan>)Clan.All).AddRange(new[] { lord.LeaderHero.Clan, stranger.LeaderHero.Clan, new Clan { HasBloodFeudWithPlayer = true, IsEliminated = true } });
            Wait(100 * 24);
            Near(1.3f, Motives.ChaseFactor(lord, yours), "100 days later");
            Near(13f, SiegeByGame(army, place), "a place of yours");
            Near(1f, Motives.ChaseFactor(stranger, yours), "another clan");
            Near(1f, Motives.ChaseFactor(lord, Lord(Them)), "a chase of somebody else");
            _captives.DailyTick();
            Logged("want revenge: 0 lords, 0 clans, 1 clans with a blood feud with you");

            ModSettings.TakeRevenge = false;
            Near(1f, Motives.ChaseFactor(lord, yours), "setting off");
            ModSettings.TakeRevenge = true;
            Grudges.TurnOff();
            Near(1f, Motives.ChaseFactor(lord, yours), "turned off after an error");
            Grudges.Clear();
            Near(1.3f, Motives.ChaseFactor(lord, yours), "the next session");
            lord.LeaderHero.Clan.HasBloodFeudWithPlayer = false;
            Near(1f, Motives.ChaseFactor(lord, yours), "the feud is over");
        });

        Run("blood feud: raids of your villages", () =>
        {
            Settlement place = Raided("Yours");
            place.OwnerClan = Clan.PlayerClan;
            MobileParty raider = Raider(place);
            Near(10f, RaidScore(raider, place), "no feud");
            raider.LeaderHero.Clan.HasBloodFeudWithPlayer = true;
            Near(15f, RaidScore(raider, place), "blood feud");
        });

        RunPart7Rules();
    }

    private static void UseBellum() => BellumApi.Connect(typeof(Bellum), typeof(BellumClients), typeof(BellumLordships));

    private static Kingdom Client(string name, Kingdom suzerain, params Kingdom[] enemies)
    {
        Kingdom client = Realm(name);
        client.Enemies.Clear();
        Us.Enemies.Remove(client);
        Them.Enemies.Remove(client);
        if (suzerain != null) BellumClients.Suzerains[client] = suzerain;
        foreach (Kingdom enemy in enemies)
        {
            client.Enemies.Add(enemy);
            if (!enemy.Enemies.Contains(client)) enemy.Enemies.Add(client);
        }

        return client;
    }

    private static void ResetPart7()
    {
        BellumApi.Connect(null);
        Politics.Clear();
        Bellum.Clear();
        BellumClients.Suzerains.Clear();
        BellumClients.Instance = new BellumClients();
        BellumClients.Fails = false;
        Clan.PlayerClan = new Clan { Name = "Yours" };
        Clan.All = new MBList<Clan>();
        _politics = new PoliticsWatcher();
        ModSettings.FollowWarAims = ModSettings.FeudsAndRebellions = ModSettings.WarWill = true;
    }

    // Stands in for BellumCivile.BellumIntegration: the same calls.
    private static class Bellum
    {
        public const int ApiVersion = 1;

        internal static readonly HashSet<Hero> Hostages = new();
        internal static readonly HashSet<Army> Orders = new();
        internal static readonly Dictionary<Clan, float> Will = new();
        internal static readonly Dictionary<Kingdom, Kingdom> Parents = new();
        internal static readonly Dictionary<(Kingdom, Kingdom), string> Aims = new();
        internal static readonly Dictionary<Kingdom, Hero> Heirs = new();
        internal static readonly Dictionary<Kingdom, List<Settlement>> Feuds = new();
        internal static readonly Dictionary<Clan, List<Settlement>> Claims = new();
        internal static readonly Dictionary<(Kingdom, Kingdom), float> Scores = new();
        internal static readonly Dictionary<(Kingdom, Kingdom), List<Settlement>> Places = new();
        internal static readonly Dictionary<(Kingdom, Kingdom), List<Settlement>> Counted = new();
        internal static readonly HashSet<(Kingdom, Kingdom)> Parleys = new();
        internal static bool Fails;

        internal static void Clear()
        {
            Hostages.Clear();
            Orders.Clear();
            Will.Clear();
            Parents.Clear();
            Aims.Clear();
            Heirs.Clear();
            Feuds.Clear();
            Claims.Clear();
            Scores.Clear();
            Places.Clear();
            Counted.Clear();
            Parleys.Clear();
            Fails = false;
        }

        public sealed class HostageStatusSnapshot { public bool InTreatyCustody { get; init; } }

        public static HostageStatusSnapshot GetHostageStatus(Hero hero) => Hostages.Contains(hero) ? new HostageStatusSnapshot { InTreatyCustody = true } : null;
        public static bool HasActiveRoyalOrders(Army army) => Orders.Contains(army);
        public static bool IsTemporaryWarRealm(Kingdom realm) => Parents.ContainsKey(realm);
        public static Kingdom GetParentRealm(Kingdom realm) => Parents.GetValueOrDefault(realm);
        public static Hero GetRealmHeir(Kingdom realm) => Heirs.GetValueOrDefault(realm);
        public static bool? ControlsFeudTargets(Kingdom realm) => null;
        public static IReadOnlyList<Settlement> GetFeudTargets(Kingdom realm) => Feuds.GetValueOrDefault(realm);
        public static IReadOnlyList<Settlement> GetClaimedSettlements(Clan clan) => Claims.GetValueOrDefault(clan);
        public static float GetWarWill(Clan clan) => Fails ? throw new InvalidOperationException("test") : Will.GetValueOrDefault(clan, 50f);
        public static float? GetWarScore(Kingdom realm, Kingdom enemy) => Scores.TryGetValue((realm, enemy), out float score) ? score : null;
        public static string GetWarAimType(Kingdom realm, Kingdom enemy) => Aims.GetValueOrDefault((realm, enemy));
        public static IReadOnlyList<Settlement> GetWarAimTargets(Kingdom realm, Kingdom enemy) => Places.GetValueOrDefault((realm, enemy));
        public static bool IsPeacePending(Kingdom realm, Kingdom enemy) => Parleys.Contains((realm, enemy));
        public static IReadOnlyList<Settlement> GetRaidedVillages(Kingdom realm, Kingdom enemy) => Counted.GetValueOrDefault((realm, enemy));
    }

    // Stands in for BellumCivile.Behaviors.ClientKingdomBehavior.
    private sealed class BellumClients
    {
        internal static readonly Dictionary<Kingdom, Kingdom> Suzerains = new();
        internal static bool Fails;

        public static BellumClients Instance { get; internal set; }

        public Kingdom GetSuzerain(Kingdom client) => Fails ? throw new InvalidOperationException("test") : Suzerains.GetValueOrDefault(client);
    }

    // Stands in for BellumCivile.Behaviors.LordshipBehavior and its PersonalLordshipRecord.
    private sealed class BellumLordships
    {
        internal static readonly Dictionary<Hero, Settlement> Villages = new();

        public sealed class Record { public Settlement Village; }

        public static BellumLordships Instance { get; internal set; } = new();

        public Record GetGrant(Hero hero) => Villages.TryGetValue(hero, out Settlement village) ? new Record { Village = village } : null;

        public Record GetGrant(Settlement village) => throw new InvalidOperationException("the wrong one of the two");
    }

    private static class NewBellum
    {
        public static Settlement GetLordshipVillage(Hero lord) => null;
        public static Kingdom GetSuzerain(Kingdom realm) => Them;
    }

    private static class OldBellum
    {
        public static bool HasActiveRoyalOrders(Army army) => Bellum.HasActiveRoyalOrders(army);
    }
}
