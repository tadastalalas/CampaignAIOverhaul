using System;
using System.Collections.Generic;
using System.Linq;
using CampaignAIImprovements.Core;
using CampaignAIImprovements.Diagnostics;
using CampaignAIImprovements.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;

// Part 3, step 5 and 6: one main enemy, too many enemies, who stays at home.
internal static partial class Program
{
    private static CaiArmyManagementCalculationModel _armyModel;

    private static void RunWars()
    {
        Run("wars: how important an enemy is", () =>
        {
            foreach ((float points, EnemyOutlook enemy, int honor, int valor, string why) in new (float, EnemyOutlook, int, int, string)[]
            {
                (1f, Foe(), 0, 0, "nothing special"),
                (3f, Foe() with { PlacesBesieged = 2 }, 0, 0, "besieges two of our places"),
                (3.5f, Foe() with { TownsToRetake = 2, CastlesToRetake = 1 }, 0, 0, "holds places of our culture"),
                (4f, Foe() with { TownsToRetake = 9 }, 0, 0, "never more than 3 for them"),
                (1.5f, Foe() with { LordsCaptured = 1 }, 0, 0, "one captive"),
                (3f, Foe() with { IsRulerCaptured = true }, 0, 0, "the ruler"),
                (4f, Foe() with { IsRulerCaptured = true, LordsCaptured = 6 }, 0, 0, "never more than 3 for them"),
                (3.7f, Foe() with { IsRulerCaptured = true }, 2, 0, "honorable"),
                (2.3f, Foe() with { IsRulerCaptured = true }, -2, 0, "without honor"),
                (0.8f, Foe() with { HisStrength = 1250f }, 0, 0, "a bit stronger than we are"),
                (0.5f, Foe() with { HisStrength = 5000f }, 0, 0, "much stronger"),
                (2f, Foe() with { HisStrength = 100f }, 0, 0, "much weaker"),
                (2f, Foe() with { HisStrength = 0f }, 0, 0, "no army at all"),
                (0.637f, Foe() with { HisStrength = 5000f }, 0, 2, "much stronger, a brave ruler"),
                (0.392f, Foe() with { HisStrength = 5000f }, 0, -2, "much stronger, a cautious ruler"),
            })
            {
                Near(points, WarRules.PointsOf(enemy, honor, valor), why);
            }
        });

        Run("wars: when he changes his main enemy, when there are too many", () =>
        {
            foreach ((float other, int calculating, bool switches) in new[] { (1.99f, 0, false), (2f, 0, true), (2.6f, 2, false), (2.8f, 2, true), (1.2f, -2, false), (1.4f, -2, true) })
            {
                True(switches == WarRules.Switches(1f, other, calculating), $"{other} points against 1, calculating {calculating}");
            }

            foreach ((float ours, int valor, bool already, bool overrun) in new[]
            {
                (590f, 0, false, true), (610f, 0, false, false), (710f, 0, true, true), (730f, 0, true, false),
                (380f, 2, false, true), (400f, 2, false, false), (800f, -2, false, true), (820f, -2, false, false),
            })
            {
                True(overrun == WarRules.IsOverrun(ours, 1000f, valor, already), $"{ours} against 1000, valor {valor}, already {already}");
            }
        });

        Run("wars: sieges and raids go against the main enemy first", () =>
        {
            Border border = TwoEnemies(strength: 2000f); // twice as strong as each of them
            border.Theirs.Culture = Us.Culture; // Them: 1.5 x 2 points, North: 1 x 2
            MobileParty lord = Lord();
            Settlement village = Village("Raid", Them), northVillage = Village("Raid", border.North);
            Near(13f, SiegeByGame(lord, border.Theirs), "the main enemy");
            Near(6.5f, SiegeByGame(lord, border.Norths), "the other one");
            Near(13f, SiegeByGame(lord, village, Army.ArmyTypes.Raider), "raid at the main enemy");
            Near(6.5f, SiegeByGame(lord, northVillage, Army.ArmyTypes.Raider), "raid at the other one");
            Near(10f, SiegeByGame(lord, border.Ours, Army.ArmyTypes.Defender), "defense is not changed");
            Logged("[war] Us: main enemy Them | 2 enemies at the borders, most points Them with 3.0 | strength 2000 against 2000 = 1.00");

            Kingdom far = Realm("Far");
            Near(6.5f, SiegeByGame(lord, Fort("Far away", far, culture: Us.Culture)), "an enemy without a common border counts as another one");
            border.Theirs.IsUnderSiege = true;
            Near(10f, SiegeByGame(lord, border.Theirs), "a siege that is going on is finished");
            lord.MapEvent = new TaleWorlds.CampaignSystem.MapEvents.MapEvent();
            Near(10f, SiegeByGame(lord, northVillage, Army.ArmyTypes.Raider), "a raid that is going on is finished");
            lord.MapEvent = null;
            ModSettings.OneWarAtATime = false;
            Near(10f, SiegeByGame(lord, border.Norths), "setting off");
        });

        Run("wars: nothing to choose with one enemy at the borders, and nothing when you rule", () =>
        {
            Border border = TwoEnemies();
            MobileParty lord = Lord();
            border.Ours.Town.Neighbors.Remove(border.Norths);
            Near(10f, SiegeByGame(lord, border.Theirs), "only one touches our land");
            Near(10f, SiegeByGame(lord, border.Norths), "the one who does not");

            border.Ours.Town.Neighbors.Add(border.Norths);
            Wait(6);
            True(SiegeByGame(lord, border.Norths) != 10f, "now two");
            Hero.MainHero = Us.Leader;
            Wait(6);
            Near(10f, SiegeByGame(lord, border.Theirs), "you rule: your war strategy decides");
            True(WarPlans.PlanOf(Us) is { MainEnemy: null, IsOverrun: false } plan && plan.BorderClans.Count == 0, "no plan at all");
            Logged("[war] Us: no main enemy any more (was ");
        });

        Run("wars: he sticks to his main enemy until peace, 21 days, or a much more important one", () =>
        {
            Border border = TwoEnemies(strength: 2000f);
            border.Theirs.Culture = Us.Culture;
            IFaction Main() => WarPlans.PlanOf(Us).MainEnemy;
            True(Main() == Them, "1.5 points against 1");
            Settlement second = Fort("Second", border.North, culture: Us.Culture), third = Fort("Third", border.North, culture: Us.Culture, isTown: true);
            ((MBList<Town>)border.North.Fiefs).Add(second.Town);
            ((MBList<Town>)border.North.Fiefs).Add(third.Town);
            Wait(6);
            True(Main() == Them, "2.5 points against 1.5: not twice as many");
            Wait(20 * 24);
            True(Main() == Them, "still after 20 days");
            Wait(24);
            True(Main() == border.North, "after 21 days the most important one");
            Logged("[war] Us: main enemy North instead of Them | 2 enemies at the borders, most points North with");

            Settlement ours = Fort("Ours too", Us);
            ((MBList<Town>)Us.Fiefs).Add(ours.Town);
            border.Theirs.IsCastle = false; // a town of our culture: 2 points
            for (int i = 0; i < 4; i++) Captive(Them);
            Wait(6);
            True(Main() == border.North, "4 points against 2.5: not enough");
            Besiege(ours, Lord(Them));
            Wait(1);
            True(Main() == border.North, "he thinks every 6 hours");
            Wait(5);
            True(Main() == Them, "5 points against 2.5: twice as many");

            ((MBList<Hero>)Us.AliveLords).Clear(); // free again
            foreach (string name in new[] { "Fourth", "Fifth" }) ((MBList<Town>)border.North.Fiefs).Add(Fort(name, border.North, culture: Us.Culture, isTown: true).Town);
            Wait(6);
            True(Main() == Them, "4 points against 3: not enough");
            Us.Leader.Calculating = -2;
            Wait(6);
            True(Main() == border.North, "enough for an impulsive ruler");
            Us.Leader.Calculating = 0;
            Wait(21 * 24);
            True(Main() == border.North, "still the most important one");
            for (int i = 0; i < 6; i++) Captive(Them);
            Wait(6);
            True(Main() == border.North, "6 points against 4: not enough, the 21 days began anew");
            Us.Leader.Calculating = -2;
            Wait(6);
            True(Main() == Them, "6 points against 4");

            Us.Enemies.Remove(Them);
            Wait(1);
            True(Main() == null, "peace: within the hour, and only one enemy is left");
        });

        Run("wars: without a main enemy he goes on against the one his army fights, so loading a game changes nothing", () =>
        {
            Border border = TwoEnemies(strength: 2000f);
            border.Theirs.Culture = Us.Culture; // Them: more points, but less than twice as many
            ((MBList<Town>)border.North.Fiefs).Add(Fort("Second", border.North, culture: Us.Culture).Town);
            MobileParty small = ArmyOf(Lord(), Lord()), big = ArmyOf(Lord(), Lord(), Lord());
            ((MBList<Army>)Us.Armies).Add(big.Army);
            ((MBList<Army>)Us.Armies).Add(small.Army);
            Set(small, AiBehavior.BesiegeSettlement, border.Theirs, false);
            Set(big, AiBehavior.PatrolAroundPoint, border.Norths, false);
            WarPlans.Clear();
            True(WarPlans.PlanOf(Us).MainEnemy == Them, "the small one marches, the big one only patrols");
            Set(big, AiBehavior.BesiegeSettlement, border.Norths, false);
            WarPlans.Clear();
            True(WarPlans.PlanOf(Us).MainEnemy == border.North, "the bigger army counts");
            Wait(6);
            True(WarPlans.PlanOf(Us).MainEnemy == border.North, "and he sticks to it");
        });

        Run("wars: too many enemies, only defend and retake", () =>
        {
            Border border = TwoEnemies(strength: 1100f); // against 1000 + 1000
            MobileParty lord = Lord();
            Settlement village = Village("Raid", Them), northVillage = Village("Raid", border.North), lost = Fort("Lost", Them, culture: Us.Culture);
            IFaction main = WarPlans.PlanOf(Us).MainEnemy;
            True(main == Them && WarPlans.PlanOf(Us).IsOverrun, "about half as strong as both");
            Logged("[war] Us: main enemy Them | 2 enemies at the borders, most points Them with 1.1 | strength 1100 against 2000 = 0.55, too many: only defend and retake");
            Near(0.1f, SiegeByGame(lord, border.Theirs), "no siege on foreign land");
            Near(0.1f, SiegeByGame(lord, border.Norths), "nowhere");
            Near(13f, SiegeByGame(lord, lost), "a place of our culture");
            Near(6.5f, SiegeByGame(lord, village, Army.ArmyTypes.Raider), "raids count half");
            Near(3.25f, SiegeByGame(lord, northVillage, Army.ArmyTypes.Raider), "raids count half");

            border.North.Enemies.Add(Allies); // he has another war, but not against somebody with land
            Wait(6);
            True(WarPlans.PlanOf(Us).IsOverrun, "a war against a realm without land does not keep him busy");
            ((MBList<Town>)Allies.Fiefs).Add(Fort("Allied", Allies).Town);
            Us.CurrentTotalStrength = 1050f;
            Wait(6);
            True(WarPlans.PlanOf(Us).IsOverrun, "1050 against 1500 = 0.70: it ends only at 0.72");
            Us.CurrentTotalStrength = 1100f;
            Wait(6);
            True(!WarPlans.PlanOf(Us).IsOverrun, "1100 against 1500");
            Near(13f, SiegeByGame(lord, border.Theirs), "sieges again");
        });

        Run("war log: whom the sieges hit, also with the setting off", () =>
        {
            foreach (bool on in new[] { true, false })
            {
                Reset();
                ModSettings.OneWarAtATime = on;
                Border border = TwoEnemies(); // too many enemies
                Besiege(border.Theirs, Lord());
                Besiege(border.Norths, Lord());
                Besiege(Fort("Lost", border.North, culture: Us.Culture), Lord());
                Besiege(border.Ours, Lord(Them)); // they have one enemy
                _watcher.DailyTick();
                Logged($"one war at a time: {(on ? "on" : "off")} | realms with several enemies at the borders 1, with too many 1 | sieges started against the main enemy 1, against others 2, only one enemy 1 | on foreign land with too many enemies 2 | armies called 0 with 0.0 parties, 0 complete after 0 h on average | main enemies: Us against Them (too many)");
            }
        });
    }

    private static void RunArmyCall()
    {
        Run("army call: who has a threatened home or is unhappy stays there", () =>
        {
            Border border = TwoEnemies(strength: 2000f);
            border.Theirs.Culture = Us.Culture; // Them: the main enemy
            Settlement safe = Fort("Safe", Us), quiet = Fort("Quiet", Us), besieged = Fort("Besieged", Us);
            safe.Town.Neighbors.Add(border.Theirs);
            foreach (Settlement place in new[] { safe, quiet, besieged }) ((MBList<Town>)Us.Fiefs).Add(place.Town);
            MobileParty leader = Big(), landless = Big(), atTheMainEnemy = Owner(safe), inland = Owner(quiet), atTheOther = Owner(border.Ours), underSiege = Owner(besieged);
            MobileParty unhappy = Big(), brother = Big(), yours = Owner(border.Ours);
            besieged.IsUnderSiege = true;
            foreach (MobileParty lord in new[] { unhappy, brother, yours }) lord.LeaderHero.Relations[Us.Leader] = -20;
            brother.LeaderHero.Clan = brother.ActualClan = leader.LeaderHero.Clan;
            border.Ours.OwnerClan = atTheOther.LeaderHero.Clan;
            yours.ActualClan = yours.LeaderHero.Clan = Clan.PlayerClan;

            MobileParty[] all = { landless, atTheMainEnemy, inland, atTheOther, underSiege, unhappy, brother, yours };
            True(CallArmy(leader, all, out MBList<MobileParty> called), "still an army");
            foreach ((MobileParty lord, bool comes, string who) in new[]
            {
                (landless, true, "without land"), (atTheMainEnemy, true, "next to the main enemy"), (inland, true, "inland"), (atTheOther, false, "next to another enemy"),
                (underSiege, false, "his castle is besieged"), (unhappy, false, "unhappy"), (brother, true, "unhappy, but of the leader's clan"), (yours, true, "yours, unhappy: as the game says"),
            })
            {
                True(comes == called.Contains(lord), $"{who}: {(comes ? "comes" : "stays at home")}");
            }

            ModSettings.OneWarAtATime = false;
            True(CallArmy(leader, all, out called) && called.Count == all.Length, "setting off: everybody");
            ModSettings.HelpBesieged = true;
            True(CallArmy(leader, all, out called) && called.Count == all.Length - 1 && !called.Contains(underSiege), "only help is on: nobody but the one whose castle is besieged stays");
            besieged.OwnerClan = new Clan();
            besieged.IsUnderSiege = false;
            True(CallArmy(leader, all, out called) && called.Count == all.Length, "the siege is over: everybody");
            ModSettings.OneWarAtATime = true;
            ModSettings.HelpBesieged = false;
            True(CallArmy(yours, all, out called) && called.Count == all.Length, "a party of your clan calls: everybody");
        });

        Run("army call: with too few left there is no army", () =>
        {
            foreach ((int men, bool land, bool canCall) in new[] { (499, true, false), (500, true, true), (100, false, true) })
            {
                Reset();
                if (land) ((MBList<Town>)Us.Fiefs).Add(Fort("Home", Us).Town);
                MobileParty leader = Big(), happy = Band(Us, (Recruit, men, 0)), unhappy = Big();
                unhappy.LeaderHero.Relations[Us.Leader] = -50;
                True(canCall == CallArmy(leader, new[] { happy, unhappy }, out MBList<MobileParty> called), $"500 + {men} men, land {land}");
                Equal(canCall ? 1 : 0, called.Count, "on the list");
                happy.LeaderHero.Relations[Us.Leader] = -50;
                True(!CallArmy(leader, new[] { happy, unhappy }, out called) && called.Count == 0, "nobody is left");
            }

            ((MBList<Town>)Us.Fiefs).Add(Fort("Home", Us).Town);
            MobileParty weak = Lord(), other = Lord();
            True(CallArmy(weak, new[] { other }, out MBList<MobileParty> list) && list.Count == 1, "nobody taken off: the game (or another mod) decides about the size");
            True(!CallArmy(weak, new[] { other }, out _, gameSays: false), "the game says no");
        });

        Run("army call: an error lets the game decide alone", () =>
        {
            MobileParty leader = Big(), broken = Big();
            broken.LeaderHero.Clan = null;
            True(CallArmy(leader, new[] { broken }, out MBList<MobileParty> called) && called.Count == 1, "everybody comes");
            Equal(1, CaiLog.Errors.Count, "one error is logged");
            CaiLog.Errors.Clear();
        });

        Run("war log: a new army and who is not in it", () =>
        {
            Border border = TwoEnemies(strength: 2000f);
            border.Theirs.Culture = Us.Culture;
            Settlement besieged = Fort("Besieged", Us);
            besieged.IsUnderSiege = true;
            MobileParty leader = ArmyOf(Lord(), Lord(), Lord()), guard = Owner(border.Ours), defender = Owner(besieged), unhappy = Lord();
            foreach (MobileParty lord in new[] { unhappy, leader }) lord.LeaderHero.Relations[Us.Leader] = -30;
            True(guard.IsActive && defender.IsActive, "at the border of North, and with a besieged castle");
            _watcher.OnArmyCreated(leader.Army);
            Logged("[war] Lord (Us) calls an army of 3 parties | not in it: 2 with a threatened home, 1 unhappy");
            _watcher.DailyTick();
            Logged("armies called 1 with 3.0 parties");
        });

        Run("war log: how long an army gathers", () =>
        {
            MobileParty leader = Gathering(10f, arrived: 1, 30f), gone = Gathering(10f, arrived: 1, 30f);
            _watcher.OnArmyCreated(leader.Army);
            _watcher.OnArmyCreated(gone.Army);
            Wait(30);
            _watcher.TickPartialHourlyAi(leader);
            Equal(0, CaiLog.Lines.Count(l => l.Contains("has gathered")), "not yet");
            _watcher.OnArmyDispersed(gone.Army, Army.ArmyDispersionReason.Unknown, false);
            leader.Army.Waiting = gone.Army.Waiting = false;
            foreach (MobileParty party in new[] { leader, leader.AttachedParties[0], leader, gone }) _watcher.TickPartialHourlyAi(party);
            Logged("[war] Lord (Us) has gathered his army after 30 h | 2 of 3 parties with 200");
            Equal(1, CaiLog.Lines.Count(l => l.Contains("has gathered")), "written once");
            _watcher.DailyTick();
            Logged("armies called 2 with 3.0 parties, 1 complete after 30 h on average");
        });
    }

    // What the game's army model says, with the mod's wrapper around it.
    private static bool CallArmy(MobileParty leader, MobileParty[] possible, out MBList<MobileParty> called, bool gameSays = true)
    {
        _armyModel.Initialize(new FixedArmies { Possible = possible, CanCreate = gameSays });
        return _armyModel.CanLordCreateArmy(leader, out called);
    }

    private static MobileParty Big() => Band(Us, (Recruit, 500, 0));

    private static MobileParty Owner(Settlement place)
    {
        MobileParty lord = Big();
        place.OwnerClan = lord.LeaderHero.Clan;
        ((MBList<Town>)lord.LeaderHero.Clan.Fiefs).Add(place.Town);
        return lord;
    }

    private sealed class FixedArmies : ArmyManagementCalculationModel
    {
        internal MobileParty[] Possible;
        internal bool CanCreate;
        public override float AIMobilePartySizeRatioToCallToArmy => 0.6f;
        public override float PlayerMobilePartySizeRatioToCallToArmy => 0.4f;
        public override float MinimumNeededFoodInDaysToCallToArmy => 15f;
        public override float MaximumDistanceToCallToArmy => 300f;
        public override int InfluenceValuePerGold => 40;
        public override int AverageCallToArmyCost => 20;
        public override int CohesionThresholdForDispersion => 10;
        public override float MaximumWaitTime => 72f;
        public override bool CanPlayerCreateArmy(out TextObject disabledReason) { disabledReason = null; return true; }
        public override int CalculatePartyInfluenceCost(MobileParty armyLeaderParty, MobileParty party) => 1;
        public override float DailyBeingAtArmyInfluenceAward(MobileParty armyMemberParty) => 1f;
        public override int CalculateTotalInfluenceCost(Army army, float percentage) => 1;
        public override float GetPartySizeScore(MobileParty party) => 1f;
        public override bool CheckPartyEligibility(MobileParty party, out TextObject explanation) { explanation = null; return true; }
        public override int GetPartyRelation(Hero hero) => 0;
        public override ExplainedNumber CalculateDailyCohesionChange(Army army, bool includeDescriptions = false) => new(-2f);
        public override int CalculateNewCohesion(Army army, PartyBase newParty, int calculatedCohesion, int sign) => 100;
        public override int GetCohesionBoostInfluenceCost(Army army, int percentageToBoost = 100) => 1;

        public override bool CanLordCreateArmy(MobileParty leaderParty, out MBList<MobileParty> possibleArmyMembers)
        {
            possibleArmyMembers = new MBList<MobileParty>();
            possibleArmyMembers.AddRange(Possible);
            return CanCreate;
        }
    }

    private static EnemyOutlook Foe() => new() { OurStrength = 1000f, HisStrength = 1000f };

    private sealed class Border
    {
        internal Kingdom North;
        internal Settlement Ours, Theirs, Norths;
    }

    // One castle of ours between Them and a second enemy, North. All castles are of their owner's culture. No other rule changes a score.
    private static Border TwoEnemies(float strength = 1000f)
    {
        ModSettings.SecureCastles = false;
        ModSettings.HelpBesieged = false;
        Border border = new() { North = Realm("North"), Ours = Fort("Ours", Us), Theirs = Fort("Theirs", Them) };
        border.Norths = Fort("Norths", border.North);
        Us.CurrentTotalStrength = strength;
        ((MBList<Town>)Us.Fiefs).Add(border.Ours.Town);
        ((MBList<Town>)Them.Fiefs).Add(border.Theirs.Town);
        ((MBList<Town>)border.North.Fiefs).Add(border.Norths.Town);
        border.Ours.Town.Neighbors.AddRange(new[] { border.Theirs, border.Norths });
        border.Theirs.Town.Neighbors.Add(border.Ours);
        border.Norths.Town.Neighbors.Add(border.Ours);
        return border;
    }

    // Another realm at war with us.
    private static Kingdom Realm(string name)
    {
        Kingdom realm = new() { Name = name };
        Clan crown = new() { Name = name + " crown" };
        crown.Leader = realm.Leader = new Hero { Name = "Ruler of " + name, Clan = crown, MapFaction = realm };
        realm.Enemies.Add(Us);
        Us.Enemies.Add(realm);
        Kingdom.All.Add(realm);
        return realm;
    }

    private static Hero Captive(Kingdom captor)
    {
        Hero lord = new() { Name = "Captive", MapFaction = Us, PartyBelongedToAsPrisoner = Lord(captor).Party };
        ((MBList<Hero>)Us.AliveLords).Add(lord);
        return lord;
    }
}
