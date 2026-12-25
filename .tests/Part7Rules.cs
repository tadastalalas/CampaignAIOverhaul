using System;
using System.Collections.Generic;
using System.Linq;
using CampaignAIImprovements.Behaviors;
using CampaignAIImprovements.Core;
using CampaignAIImprovements.Diagnostics;
using CampaignAIImprovements.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

// Part 7, what the lords make of Bellum Civile: war aims, feuds, rebellions, war will and peace talks.
internal static partial class Program
{
    private static void RunPart7Rules()
    {
        Run("politics, sieges: aim, claim and tired, only one place counts", () =>
        {
            foreach ((bool aim, bool claim, bool tired, float expected) in new[]
                     {
                         (false, false, false, 10f), (true, false, false, 15f), (false, true, false, 12f), (true, true, false, 15f),
                         (false, false, true, 7f), (true, true, true, 10.5f), (false, true, true, 8.4f),
                     })
            {
                UseBellum();
                Settlement place = Dungeon("Place");
                MobileParty army = Strong();
                Clan clan = army.LeaderHero.Clan;
                if (aim) Aim(Us, Them, "Conquest", place);
                if (claim) Bellum.Claims[clan] = new() { place };
                if (tired) Bellum.Will[clan] = 24f;
                string what = $"aim {aim}, claim {claim}, tired {tired}";
                Near(expected, SiegeByGame(army, place), what);
                Near(tired ? 7f : 10f, SiegeByGame(army, Fort("Another")), what + ": another place");

                MobileParty yours = Strong();
                yours.ActualClan = yours.LeaderHero.Clan = Clan.PlayerClan;
                Near(10f, SiegeByGame(yours, place), what + ": your clan");

                Bellum.Parents[Us] = Allies; // a temporary realm of its own: Bellum Civile does not use the war will there
                Wait(1);
                Near(tired ? expected / 0.7f : expected, SiegeByGame(army, place), what + ": temporary realm");
                ResetPart7();
            }
        });

        Run("politics, sieges: what has begun goes on, an aim that is ours changes nothing, settings off", () =>
        {
            UseBellum();
            Settlement place = Dungeon("Place"), claimed = Fort("Claimed"), ours = Fort("Ours", Us);
            MobileParty army = Strong();
            Aim(Us, Them, "Conquest", place, ours);
            Bellum.Claims[army.LeaderHero.Clan] = new() { claimed };
            Bellum.Will[army.LeaderHero.Clan] = 5f;
            True(PoliticalAims.KindOf(army, ours, isSiege: true) == PoliticalKind.None, "ours");
            Near(1f, PatrolScore(army, ours), "no better patrol for an aim");
            ModSettings.WarWill = false;
            Near(15f, SiegeByGame(army, place), "war will off");
            ModSettings.FollowWarAims = false;
            Near(10f, SiegeByGame(army, place), "war aims off");
            Near(10f, SiegeByGame(army, claimed), "claims, too");
            ModSettings.WarWill = ModSettings.FollowWarAims = true;
            Besiege(place, army);
            Near(10f, SiegeByGame(army, place), "it goes on");
            place.SiegeEvent = null;
            army.BesiegerCamp = null;
            BellumApi.Connect(null);
            Near(10f, SiegeByGame(army, place), "no Bellum Civile");
        });

        Run("politics, raids: villages of the aim, those that already brought war score", () =>
        {
            UseBellum();
            ModSettings.OneWarAtATime = false;
            Settlement aim = Raided("Aim"), counted = Raided("Counted"), both = Raided("Both"), other = Raided("Other");
            Aim(Them, Us, "Plunder", aim, both);
            Bellum.Counted[(Them, Us)] = new() { counted, both };
            MobileParty raider = Raider(aim);
            Bellum.Claims[raider.LeaderHero.Clan] = new() { other };
            Near(15f, RaidScore(raider, aim), "aim");
            Near(5f, RaidScore(raider, counted), "counted");
            Near(5f, RaidScore(raider, both), "counted comes first");
            Near(10f, RaidScore(raider, other), "nobody raids more because of a claim");
            GiveOrder(raider, AiBehavior.RaidSettlement, aim);
            Hero.MainHero.MapFaction = Them;
            Why(raider, ReasonKind.WarAim, "tooltip");
            StartRaid(aim, raider);
            Logged("| politics x1.50 (war aim)");
            raider.MapEvent = new MapEvent { IsRaid = true, MapEventSettlement = counted };
            Near(10f, RaidScore(raider, counted), "it goes on");
        });

        Run("war aims: too many enemies forbid conquests, not what the realm wants back", () =>
        {
            foreach ((string aim, bool isAllowed) in new[] { ("Reclaim", true), ("Defend", true), ("Liberation", true), ("Conquest", false), ("Frontier", false), (null, false) })
            {
                UseBellum();
                Border border = TwoEnemies(1100f);
                Settlement home = Town("Home", Us);
                if (aim != null) Aim(Us, Them, aim, border.Theirs);
                MobileParty army = Strong();
                True(WarPlans.PlanOf(Us) is { IsOverrun: true, MainEnemy: { } enemy } && enemy == Them, $"{aim}: overrun");
                True(isAllowed == !WarPlans.Forbids(army, border.Theirs), $"{aim}: allowed {isAllowed}");
                True(isAllowed == SiegeByGame(army, border.Theirs) > 1f, $"{aim}: score {SiegeByGame(army, border.Theirs)}");
                Think(army, Siege(border.Theirs, 5f), Patrol(home, 0.05f));
                Is(army, isAllowed ? AiBehavior.BesiegeSettlement : AiBehavior.PatrolAroundPoint, isAllowed ? border.Theirs : home);
                ResetAll();
            }
        });

        Run("war aims: rebels take what their aim names, also with too many enemies", () =>
        {
            UseBellum();
            Border border = TwoEnemies(1100f);
            Bellum.Parents[Us] = Them;
            Aim(Us, Them, "Independence", border.Theirs);
            True(WarPlans.PlanOf(Us).IsOverrun && !WarPlans.Forbids(Strong(), border.Theirs), "their aim");
            True(WarPlans.Forbids(Strong(), border.Norths), "a conquest");
        });

        Run("war aims: an aim next to our land and the war score count for the main enemy", () =>
        {
            foreach ((bool aim, float? score, bool isNorth) in new (bool, float?, bool)[] { (false, null, false), (true, null, true), (false, 60f, true), (false, 59f, false) })
            {
                UseBellum();
                Border border = TwoEnemies(2000f);
                if (aim) Aim(Us, border.North, "Conquest", border.Norths);
                if (score is { } points) Bellum.Scores[(Us, Them)] = points;
                True(WarPlans.PlanOf(Us).MainEnemy == (isNorth ? border.North : Them), $"aim {aim}, war score {score}: North {isNorth}");
                ModSettings.FollowWarAims = false;
                WarPlans.Clear();
                True(WarPlans.PlanOf(Us).MainEnemy == Them, "setting off");
                ResetAll();
            }
        });

        Run("heir: sieges and chases for him", () =>
        {
            foreach (bool isHeir in new[] { false, true })
            {
                UseBellum();
                Settlement place = Dungeon("Dungeon");
                Hero son = Captured(place.Party);
                if (isHeir) Bellum.Heirs[Us] = son;
                Near(isHeir ? 14f : 13f, SiegeByGame(Strong(), place), $"heir {isHeir}: siege");
                MobileParty captor = Lord(Them);
                Release(son);
                Captured(captor, son);
                Wait(48);
                float factor = Motives.ChaseFactor(Lord(), captor);
                True(isHeir == factor > 1f, $"heir {isHeir}: any lord of the realm chases, factor {factor}");
                ResetAll();
            }
        });

        Run("heir: points for the main enemy", () =>
        {
            foreach (bool isHeir in new[] { false, true })
            {
                UseBellum();
                Border border = TwoEnemies(2000f);
                Captive(Them);
                Hero son = Captive(border.North);
                if (isHeir) Bellum.Heirs[Us] = son;
                True(WarPlans.PlanOf(Us).MainEnemy == (isHeir ? border.North : Them), $"heir {isHeir}");
                ResetAll();
            }
        });

        Run("feud: both sides fight for the disputed place and leave the others alone", () =>
        {
            UseBellum();
            Settlement place = Dungeon("Disputed"), other = Fort("Other"), village = Village("Village", Them);
            village.OwnerClan.Leader = new Hero { Name = "Owner", Clan = village.OwnerClan, MapFaction = Them };
            village.Village.Settlement = village;
            Feud(place);
            Aim(Us, Them, "ClaimFeud", place);
            MobileParty army = Strong();
            Bellum.Claims[army.LeaderHero.Clan] = new() { place, other };
            Bellum.Will[army.LeaderHero.Clan] = 5f;
            ModSettings.RaidsFollowCharacter = false;
            Near(20f, SiegeByGame(army, place), "disputed, no aim, no claim, nobody is tired");
            Near(5f, SiegeByGame(army, other), "other place");
            Near(5f, SiegeByGame(army, village, Army.ArmyTypes.Raider), "village");
            GiveOrder(army, AiBehavior.BesiegeSettlement, place);
            Why(army, ReasonKind.DisputedPlace, "tooltip");
            Besiege(place, army);
            Logged("| politics x2.00 (disputed place)");
            place.SiegeEvent = null;
            army.BesiegerCamp = null;

            Kingdom north = Realm("North");
            Settlement home = Us.Fiefs[0].Settlement;
            Besiege(home, Lord(north));
            Near(10f, SiegeByGame(army, place), "an invader comes first");
            Near(5f, SiegeByGame(army, other), "still no reason to take more");
            home.SiegeEvent = null;
            ModSettings.FeudsAndRebellions = false;
            Near(15f, SiegeByGame(army, place), "feuds off: the aim of the war");
            Near(12f, SiegeByGame(army, other), "feuds off: a claim");
        });

        Run("feud: whoever holds the disputed place defends it like his own", () =>
        {
            UseBellum();
            Settlement place = Fort("Disputed", Us);
            Besiege(place, Lord(Them));
            MobileParty lord = At(10f), friend = At(10f);
            lord.LeaderHero.Relations[place.OwnerClan.Leader] = lord.LeaderHero.Relations[Us.Leader] = -50;
            Wait(1);
            float before = DefendByGame(lord, place).Item2;
            True(!Reliefs.CallsFor(lord, place, 100f, out _), "unhappy, not his place");
            Near(1f, PatrolScore(lord, place), "patrol without a feud");

            Feud(place);
            Wait(1);
            True(Reliefs.CallsFor(lord, place, 100f, out _), "unhappy, but it is disputed");
            True(DefendByGame(lord, place).Item2 > before * 1.4f, "help");
            Near(1.5f, PatrolScore(lord, place), "patrol");
            Near(1f, PatrolScore(lord, Fort("Another", Us)), "patrol elsewhere");
            GiveOrder(lord, AiBehavior.DefendSettlement, place);
            Why(lord, ReasonKind.DisputedPlace, "tooltip");
            place.OwnerClan = lord.LeaderHero.Clan;
            Why(lord, ReasonKind.OwnPlaceInDanger, "tooltip of the owner");
            place.OwnerClan = Us.Leader.Clan;

            Settlement home = Town("Home", Us);
            Besiege(place, ArmyOf(Lord(Them), Lord(Them), Lord(Them)));
            friend.IsActive = false;
            Think(lord, Defend(place, 5f));
            Wait(6);
            Think(lord, Defend(place, 5f), Patrol(home, 6f));
            Is(lord, AiBehavior.DefendSettlement, place); // he stays although it is hopeless
            ModSettings.FeudsAndRebellions = false;
            Near(1f, PatrolScore(lord, place), "setting off");
            Think(lord, Defend(place, 5f), Patrol(home, 6f));
            Is(lord, AiBehavior.PatrolAroundPoint, home);
        });

        Run("feud: help score x1.5 also when nobody is called and with help off", () =>
        {
            foreach (bool help in new[] { true, false })
            {
                float[] scores = new float[2];
                for (int i = 0; i < 2; i++)
                {
                    UseBellum();
                    ModSettings.HelpBesieged = help;
                    Settlement place = Fort("Disputed", Us);
                    if (i == 1) Feud(place);
                    CaiTargetScoreCalculatingModel model = new();
                    model.Initialize(new FixedScores { Score = 10f });
                    scores[i] = model.GetTargetScoreForFaction(place, Army.ArmyTypes.Defender, At(5f), 100f);
                    ResetAll();
                }

                Near(scores[0] * 1.5f, scores[1], $"help {help}");
            }
        });

        Run("main enemy: invader, rebels with land, points; a higher one at once", () =>
        {
            UseBellum();
            Border border = TwoEnemies(2000f);
            True(WarPlans.PlanOf(Us).MainEnemy == Them, "points");
            True(WarPlans.PlanOf(Us).BorderClans.Contains(Us.Leader.Clan), "the border clan stays at home");
            Bellum.Parents[border.North] = Us;
            Wait(7);
            True(WarPlans.PlanOf(Us).MainEnemy == border.North, "rebels at once");
            True(WarPlans.PlanOf(Us).BorderClans.Count == 0, "in a rebellion nobody stays at home for a border");
            Logged("main enemy North (rebels)");

            Besiege(border.Ours, Lord(Them));
            Wait(7);
            True(WarPlans.PlanOf(Us).MainEnemy == Them, "invader at once");
            Logged("main enemy Them (invader)");
            True(WarPlans.IsHomeThreatened(Us, Us.Leader.Clan) == WarPlans.IsHomeThreatened(Us, border.Ours.OwnerClan), "same clan");
            border.Ours.SiegeEvent = null;
            Wait(7);
            True(WarPlans.PlanOf(Us).MainEnemy == border.North, "he leaves, the rebels again");

            MobileParty army = Marching(5f);
            Set(army, AiBehavior.BesiegeSettlement, border.Norths, false);
            GiveOrder(army, AiBehavior.BesiegeSettlement, border.Norths);
            Why(army, ReasonKind.AgainstRebels, "tooltip");

            ModSettings.FeudsAndRebellions = false;
            WarPlans.Clear();
            True(WarPlans.PlanOf(Us).BorderClans.Count > 0, "setting off");
            Why(army, WarPlans.PlanOf(Us).MainEnemy == border.North ? ReasonKind.MainEnemy : ReasonKind.None, "setting off: no rebels");
        });

        Run("main enemy: rebels far away count, rebels without land do not", () =>
        {
            UseBellum();
            TwoEnemies(2000f);
            Kingdom rebels = Realm("Rebels");
            Bellum.Parents[rebels] = Us;
            True(WarPlans.PlanOf(Us).MainEnemy == Them, "without land");
            True(WarPlans.PlanOf(Us).BorderClans.Count == 0, "but it is a rebellion");
            Settlement far = Fort("Far", rebels);
            ((MBList<Town>)rebels.Fiefs).Add(far.Town);
            Wait(7);
            True(WarPlans.PlanOf(Us).MainEnemy == rebels, "with land");
            Us.CurrentTotalStrength = 500f;
            Wait(7);
            True(WarPlans.PlanOf(Us).IsOverrun && !WarPlans.Forbids(Strong(), far), "their places are no conquest");
        });

        Run("main enemy: an invader has no special place in a realm without a war at home", () =>
        {
            UseBellum();
            Border border = TwoEnemies(2000f);
            True(WarPlans.PlanOf(Us).MainEnemy == Them, "first");
            Besiege(border.Ours, Lord(border.North));
            True(PoliticalAims.EnemyKindOf(Us, border.North) == EnemyKind.Ordinary, "the points of the siege count, as before");
        });

        Run("main enemy: in a feud the opponent, then whoever besieges us or our liege", () =>
        {
            UseBellum();
            Border border = TwoEnemies(2000f);
            for (int i = 0; i < 3; i++) Captive(border.North); // more points
            Kingdom liege = Feud(border.Theirs);
            Settlement castle = Fort("Castle of the liege", liege);
            ((MBList<Town>)liege.Fiefs).Add(castle.Town);
            True(WarPlans.PlanOf(Us).MainEnemy == Them, "opponent");
            Logged("main enemy Them (feud)");
            Besiege(castle, Lord(border.North));
            Wait(7);
            True(WarPlans.PlanOf(Us).MainEnemy == border.North, "he besieges the liege");

            castle.SiegeEvent = null;
            Bellum.Parleys.Add((liege, border.North));
            Wait(7);
            True(WarPlans.PlanOf(Us).MainEnemy == null, "the liege negotiates with him, only the opponent is left");
            MobileParty army = Strong();
            Near(0.1f, SiegeByGame(army, border.Norths), "nobody attacks him");
            Near(20f, SiegeByGame(army, border.Theirs), "the feud goes on");
        });

        Run("peace talks: the enemy is no main enemy any more, unless he besieges us", () =>
        {
            UseBellum();
            Border border = TwoEnemies(2000f);
            True(WarPlans.PlanOf(Us).MainEnemy == Them, "main enemy");
            Bellum.Parleys.Add((Us, Them));
            Besiege(border.Ours, Lord(Them));
            Wait(1);
            True(WarPlans.PlanOf(Us).MainEnemy == Them, "he besieges us");
            border.Ours.SiegeEvent = null;
            Wait(1);
            True(WarPlans.PlanOf(Us).MainEnemy == null, "an hour later, long before the 21 days are over");
            Logged("peace with him is negotiated");
            Near(10f, SiegeByGame(Strong(), border.Norths), "the other war is not held back");
            True(WarPlans.PlanOf(Us).BorderClans.Count == 0, "nobody stays at home");

            Kingdom east = Realm("East");
            Settlement place = Fort("Easts", east);
            ((MBList<Town>)east.Fiefs).Add(place.Town);
            border.Ours.Town.Neighbors.Add(place);
            Captive(east);
            Wait(7);
            True(WarPlans.PlanOf(Us).MainEnemy == east, "one of the other two");
            Bellum.Parleys.Clear();
            ModSettings.WarWill = false;
            WarPlans.Clear();
            Bellum.Parleys.Add((Us, east));
            Wait(1);
            True(WarPlans.PlanOf(Us).MainEnemy == east, "setting off");
        });

        Run("peace talks: with rebels while another enemy is at the border", () =>
        {
            UseBellum();
            Border border = TwoEnemies(2000f);
            Bellum.Parents[border.North] = Us;
            True(WarPlans.PlanOf(Us).MainEnemy == border.North, "rebels");
            Bellum.Parleys.Add((Us, border.North));
            Wait(1);
            True(WarPlans.PlanOf(Us).MainEnemy == null, "no main enemy");
            Near(10f, SiegeByGame(Strong(), border.Theirs), "the foreign war goes on");
            Near(0.1f, SiegeByGame(Strong(), border.Norths), "not against the rebels");
        });

        Run("peace talks: nobody begins a siege or raid, with the goals on and off", () =>
        {
            foreach (bool keepGoals in new[] { true, false })
            {
                UseBellum();
                ModSettings.KeepGoals = keepGoals;
                Settlement place = Dungeon("Place"), home = Town("Home", Us), village = Village("Village", Them);
                village.OwnerClan.Leader = new Hero { Name = "Owner", Clan = village.OwnerClan, MapFaction = Them };
                village.Village.Settlement = village;
                Bellum.Parleys.Add((Us, Them));
                MobileParty army = Strong(), raider = Lord();
                Think(army, Siege(place, 5f), Patrol(home, 0.05f));
                Is(army, AiBehavior.PatrolAroundPoint, home);
                Think(raider, Raid(village, 5f), Patrol(home, 0.05f));
                Is(raider, AiBehavior.PatrolAroundPoint, home);
                Near(0.1f, SiegeByGame(army, place), "never 0");

                Bellum.Orders.Add(army.Army);
                Think(army, Siege(place, 5f), Patrol(home, 0.05f));
                Is(army, AiBehavior.BesiegeSettlement, place); // the ruler's order
                Bellum.Orders.Clear();
                Besiege(place, army);
                Think(army, Siege(place, 5f), Patrol(home, 0.05f));
                Is(army, AiBehavior.BesiegeSettlement, place); // it goes on
                raider = Lord();
                raider.MapEvent = new MapEvent { IsRaid = true, MapEventSettlement = village };
                Near(10f, SiegeByGame(raider, village, Army.ArmyTypes.Raider), "a raid goes on");

                ModSettings.WarWill = false;
                raider = Lord();
                Think(raider, Raid(village, 5f), Patrol(home, 0.05f));
                Is(raider, AiBehavior.RaidSettlement, village);
                ResetAll();
            }
        });

        Run("a realm without land: its politics count, the other rules do not", () =>
        {
            UseBellum();
            Settlement place = Fort("Place"), other = Fort("Other");
            Equal(0, Us.Fiefs.Count, "land");
            Aim(Us, Them, "Conquest", place);
            Near(15f, SiegeByGame(Strong(), place), "aim");
            Near(10f, SiegeByGame(Strong(), other), "other place");
            Bellum.Parleys.Add((Us, Them));
            Wait(1);
            Near(0.1f, SiegeByGame(Strong(), place), "peace talks");
        });

        Run("a client realm and a private war without politics: as before", () =>
        {
            UseBellum();
            Border border = TwoEnemies(2000f);
            True(WarPlans.PlanOf(Us).MainEnemy == Them, "main enemy");
            Near(13f, SiegeByGame(Strong(), border.Theirs), "main");
            Near(6.5f, SiegeByGame(Strong(), border.Norths), "other");
            True(CaiLog.Lines.Any(l => l.Contains("[war] Us: main enemy Them |")), "the log names no kind");
        });
    }

    private static void Aim(Kingdom realm, Kingdom enemy, string aim, params Settlement[] places)
    {
        Bellum.Aims[(realm, enemy)] = aim;
        Bellum.Places[(realm, enemy)] = places.ToList();
    }

    // Us and Them are two houses of the same realm, at peace with it.
    private static Kingdom Feud(params Settlement[] places)
    {
        Kingdom liege = Realm("Liege");
        Us.Enemies.Remove(liege);
        liege.Enemies.Clear();
        Bellum.Parents[Us] = Bellum.Parents[Them] = liege;
        Bellum.Feuds[Us] = Bellum.Feuds[Them] = places.ToList();
        return liege;
    }

    private static float PatrolScore(MobileParty lord, Settlement place)
    {
        CaiTargetScoreCalculatingModel model = new();
        model.Initialize(new FixedScores());
        return model.CalculateDefensivePatrollingScoreForSettlement(place, false, lord);
    }

    private static void ResetAll()
    {
        ResetPart2();
        ResetPart3();
        ResetPart7();
    }
}
