using System;
using System.Collections.Generic;
using System.Linq;
using CampaignAIOverhaul.Behaviors;
using CampaignAIOverhaul.Compat;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using Faiths;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using Ours = CampaignAIOverhaul.Core.FaithsApi;
using Theirs = Faiths.FaithsApi;

// Part 18: the faith of lords, with the mod Faiths of Calradia.
internal static partial class Program
{
    private const string Sun = "sun", Moon = "moon", Star = "star";

    private static FaithWatcher _faith = new();

    private static void RunPart18()
    {
        Run("faith: every call is found, and one that fails does not take the others with it", () =>
        {
            Ours.Connect((Type)null);
            True(!Ours.IsPresent && !Ours.IsActive() && Ours.FaithOf("x") == "" && Ours.Relics().Length == 0, "without the mod");
            Ours.Connect();
            True(Ours.IsPresent && Ours.Missing.Count == 0 && !Ours.HasLifestyles, "found by name: " + string.Join(", ", Ours.Missing));
            Theirs.Heroes["h"] = (Sun, "devout");
            Theirs.HolyTowns["t"] = new[] { Sun };
            Theirs.Villages["v"] = Moon;
            Theirs.Odds.Add((Sun, Moon));
            Theirs.Days.Add((Sun, (long)(CampaignTime.Hour / 24), "yes"));
            (string Call, Func<bool> Works)[] calls =
            [
                ("IsActive", Ours.IsActive), ("HeroFaithId", () => Ours.FaithOf("h") == Sun), ("Devotion", () => Ours.DevotionOf("h") == "devout"),
                ("HolySiteFaiths", () => Ours.FaithsOfHolyPlace("t").Length == 1), ("SettlementFaiths", () => Ours.FaithsOfPeople("v").Length == 2),
                ("FaithsAtOdds", () => Ours.AreAtOdds(Moon, Sun)), ("Relics", () => Ours.Relics().Length == 1), ("HolyDaysAhead", () => Ours.HolyDaysAhead(0).Length == 1),
            ];
            foreach ((string call, _) in calls)
            {
                Ours.Connect(typeof(Theirs));
                Theirs.Fails = call;
                foreach ((string name, Func<bool> works) in calls) True(works() == (name != call) && works() == (name != call), $"{call} fails, {name} answers");
                Equal(1, CaiLog.Errors.Count, $"{call} logged once");
                CaiLog.Errors.Clear();
            }
        });

        Run("faith: another version", () =>
        {
            Ours.Connect(typeof(OtherFaithsApi));
            True(Ours.Missing.SequenceEqual(new[] { "HolySiteFaiths", "FaithsAtOdds", "Relics", "HolyDaysAhead" }), string.Join(", ", Ours.Missing));
            Hero hero = Lord().LeaderHero;
            True(Devotions.Of(hero) is { Faith: Sun, IsDevout: true } && !Devotions.IsHolyTo(hero, Fort("Fort")), "only the calls that fit");
            Near(1f, Devotions.RaidFactor(hero, Village("V")), "no answer about the people");
            _faith.HourlyTick();
            Logged("[faith] Faiths of Calradia of an unknown version found. Missing, the mod goes on without them: HolySiteFaiths, FaithsAtOdds, Relics, HolyDaysAhead");
        });

        Run("faith: who cares, and when nobody does", () =>
        {
            WithFaiths();
            Settlement town = Holy(Fort("Holy", isTown: true), Sun);
            foreach ((string devotion, float factor) in new[] { ("sceptical", 1f), ("lukewarm", 1f), ("practising", 1.5f), ("devout", 1.75f), ("", 1f) })
            {
                Hero hero = Believes(Lord(), Sun, devotion).LeaderHero;
                Near(factor, Devotions.SiegeFactor(hero, town), devotion);
            }

            Hero lord = Believes(Lord(), Sun, "practising").LeaderHero;
            Near(1f, Devotions.SiegeFactor(Believes(Lord(), Moon, "devout").LeaderHero, town), "another faith");
            Near(1f, Devotions.SiegeFactor(lord, Fort("Other", isTown: true)), "an ordinary town");
            ModSettings.FollowFaith = false;
            Near(1f, Devotions.SiegeFactor(lord, town), "switched off");
            ModSettings.FollowFaith = true;
            Near(1.5f, Devotions.SiegeFactor(lord, town), "switched on");
            Campaign.Current.GameStarted = false;
            Near(1f, Devotions.SiegeFactor(lord, town), "while loading");
            Campaign.Current.GameStarted = true;
            Theirs.Active = false;
            Wait(1);
            Near(1f, Devotions.SiegeFactor(lord, town), "not active, for example with Banner Kings");
            Theirs.Active = true;
            Wait(1);
            Near(1.5f, Devotions.SiegeFactor(lord, town), "active again");
            Believes(town.OwnerClan.Leader, Sun, "sceptical");
            Devotions.Clear();
            Near(1f, Devotions.SiegeFactor(lord, town), "its owner has the same faith");
            Holy(town, Moon, Sun);
            Believes(town.OwnerClan.Leader, Moon, "sceptical");
            Devotions.Clear();
            Near(1f, Devotions.SiegeFactor(lord, town), "holy to both faiths");
        });

        Run("faith: that mod is asked once a day about a lord", () =>
        {
            WithFaiths();
            Hero lord = Believes(Lord(), Sun, "practising").LeaderHero;
            for (int i = 0; i < 5; i++) Devotions.Of(lord);
            Equal(1, Theirs.Asked, "asked");
            Believes(lord, Sun, "devout");
            True(!Devotions.Of(lord).IsDevout, "the old answer");
            Wait(24);
            True(Devotions.Of(lord).IsDevout, "a day later");
        });

        Run("faith: a siege for a lost holy town, the strongest reason counts", () =>
        {
            WithFaiths();
            Hero.MainHero.MapFaction = Us;
            MobileParty army = Believes(Strong(), Sun, "practising");
            Settlement castle = Dungeon("Town");
            castle.IsCastle = false;
            Holy(castle, Sun);
            float plain = SiegeByGame(Strong(), castle);
            Near(plain * 1.5f, SiegeByGame(army, castle), "the score of the model");
            Think(army, Siege(castle, 10f));
            Why(army, ReasonKind.HolyTown, "holy to his faith");
            True(Reason(army).Place == castle, "names the town");
            Grudges.AddCapture(army.LeaderHero, castle.OwnerClan, CampaignTime.Hour);
            Near(1.5f, Motives.SiegeFactor(army, castle), "not multiplied with revenge");
            Why(army, ReasonKind.HolyTown, "faith is stronger than revenge");
            Hero ruler = Captured(castle.Party, new Hero { Name = "King", MapFaction = Us, Clan = new Clan() });
            Hero before = Us.Leader;
            Us.Leader = ruler;
            Wait(48);
            army.LeaderHero.Honor = 2;
            True(Motives.SiegeFactor(army, castle) > 1.5f, "the captured ruler");
            Why(army, ReasonKind.CaptiveThere, "the ruler is stronger");
            Us.Leader = before;
        });

        Run("faith: sieges and what draws armies, in the log", () =>
        {
            WithFaiths();
            Hero.MainHero.MapFaction = Us;
            Settlement own = Dungeon("Own"), foreign = Fort("Foreign");
            own.IsCastle = foreign.IsCastle = false;
            Holy(own, Sun);
            Holy(foreign, Moon);
            MobileParty army = Believes(Strong(), Sun, "devout");
            ModSettings.OneWarAtATime = false;
            Think(army, Siege(foreign, 10f));
            Why(army, ReasonKind.None, "their bonuses are off");
            FaithsPatches.IsThere = true;
            Wait(1);
            Why(army, ReasonKind.RelicThere, "their relic");
            Near(1f, Motives.SiegeFactor(army, foreign), "we do not add anything");
            True(!Devotions.IsDrawnByRelic(army.LeaderHero, own), "a holy town of his own faith does not draw him");
            Theirs.RelicHolders["Foreign"] = ("", "a band");
            Wait(1);
            Why(army, ReasonKind.None, "the relic is gone");
            Theirs.RelicHolders.Clear();
            Wait(1);
            Besiege(foreign, army);
            _faith.OnSiegeEventStarted(foreign.SiegeEvent);
            Logged("[faith] Lord besieges Foreign with a relic of another faith (sun, devout) | Faiths of Calradia raises this score");
            MobileParty second = Believes(Strong(), Sun, "devout");
            Besiege(own, second);
            _faith.OnSiegeEventStarted(own.SiegeEvent);
            Logged("[faith] Lord besieges Own, holy to his faith (sun, devout) | siege score x1.75");
            _faith.DailyTick();
            Logged("sieges of holy towns 1, sieges for a foreign relic 1, helped a holy town 0");
        });

        Run("faith: they chase whoever carries a relic", () =>
        {
            WithFaiths();
            Hero.MainHero.MapFaction = Us;
            Holy(Fort("Holy"), Sun);
            MobileParty lord = Believes(Lord(), Sun, "practising"), thief = Lord(Them), leader = ArmyOf(Lord(Them), Lord(Them));
            Near(1f, Motives.ChaseFactor(lord, thief), "the relic is at home");
            Theirs.RelicHolders["Holy"] = (thief.LeaderHero.StringId, "Thief");
            Near(1f, Motives.ChaseFactor(lord, thief), "nobody has heard of it yet");
            Wait(1);
            Near(1.3f, Motives.ChaseFactor(lord, thief), "an hour later");
            Near(1f, Motives.ChaseFactor(lord, leader), "somebody else");
            Near(1f, Motives.ChaseFactor(Believes(Lord(), Sun, "lukewarm"), thief), "a lukewarm lord");
            Near(1f, Motives.ChaseFactor(Believes(Lord(), Moon, "devout"), thief), "a lord of another faith");
            Order(lord, thief);
            Why(lord, ReasonKind.RelicWithThem, "the relic");
            True(Reason(lord).Hero == thief.LeaderHero, "names who has it");
            _faith.TickPartialHourlyAi(lord);
            _faith.TickPartialHourlyAi(lord);
            Equal(1, CaiLog.Lines.Count(l => l.Contains("carries a relic of his faith (sun, practising)")), "logged once");
            Grudges.AddCapture(lord.LeaderHero, thief.LeaderHero.Clan, CampaignTime.Hour);
            Near(1.3f, Motives.ChaseFactor(lord, thief), "revenge and the relic count once");
            Why(lord, ReasonKind.Revenge, "both are as strong: revenge is named");

            Hero member = leader.AttachedParties[0].LeaderHero;
            Theirs.RelicHolders["Holy"] = (member.StringId, "Member");
            Wait(1);
            Near(1.3f, Motives.ChaseFactor(lord, leader), "a member of this army");
            True(Devotions.FindRelicCarrier(lord.LeaderHero, leader) == member, "names him");

            MobileParty yours = Lord(Them);
            yours.LeaderHero = Hero.MainHero;
            Theirs.RelicHolders["Holy"] = (Hero.MainHero.StringId, "You");
            Wait(1);
            Near(1.3f, Motives.ChaseFactor(lord, yours), "you, too");

            ModSettings.FreeCaptives = ModSettings.TakeRevenge = false;
            PartyThinkParams options = new();
            options.AddBehaviorScore(Chase(yours, 0.5f));
            _keeper.AiHourlyTick(lord, options);
            True(options.AIBehaviorScores[0].Item2 >= 0.65f - 0.001f, "also with the two other reasons switched off");
        });

        Run("faith: raids by faith", () =>
        {
            WithFaiths();
            Hero.MainHero.MapFaction = Them;
            Settlement village = Raided("Village");
            MobileParty raider = Believes(Raider(village), Sun, "practising");
            ModSettings.OneWarAtATime = false;
            float plain = RaidScore(raider, village);
            foreach ((string people, float factor) in new[] { (Sun, 0.5f), (Moon, 1.3f), (Star, 1f) })
            {
                Theirs.Villages["Village"] = people;
                Theirs.Odds.Add((Moon, Sun));
                Devotions.Clear();
                Near(plain * factor, RaidScore(raider, village), $"people of the faith {people}");
                ModSettings.RaidsFollowCharacter = false;
                Near(10f * factor, RaidScore(raider, village), $"people of the faith {people}, without the rule for character");
                ModSettings.RaidsFollowCharacter = true;
            }

            Theirs.Villages["Village"] = Moon;
            Devotions.Clear();
            GiveOrder(raider, AiBehavior.RaidSettlement, village);
            Why(raider, ReasonKind.HostileFaith, "a hostile faith");
            ModSettings.RaidsFollowCharacter = false;
            Why(raider, ReasonKind.HostileFaith, "also without the rule for character");
            ModSettings.RaidsFollowCharacter = true;
            _faith.OnVillageStateChanged(village.Village, TaleWorlds.CampaignSystem.Settlements.Village.VillageStates.Normal, TaleWorlds.CampaignSystem.Settlements.Village.VillageStates.BeingRaided, raider);
            Logged("[faith] Lord raids Village, a village of a hostile faith (sun, practising) | wish x1.30");

            Theirs.Villages["Village"] = Sun;
            Devotions.Clear();
            float own = RaidScore(raider, village);
            raider.MapEvent = new TaleWorlds.CampaignSystem.MapEvents.MapEvent { IsRaid = true, MapEventSettlement = village };
            True(RaidScore(raider, village) > own, "a raid under way is finished");
            ModSettings.RaidsFollowCharacter = false;
            Near(10f, RaidScore(raider, village), "also without the rule for character");
            True(!Raids.Forbids(raider, village), "faith forbids nothing");
        });

        Run("faith: a ruler wants the holy towns of his faith back", () =>
        {
            WithFaiths();
            Border border = TwoEnemies();
            Settlement town = Holy(Fort("Holy", border.North, isTown: true), Sun);
            ((MBList<Town>)border.North.Fiefs).Add(town.Town);
            Hero ruler = Us.Leader;
            True(WarRules.PointsOf(new EnemyOutlook { OurStrength = 1f, HisStrength = 1f, HolyTownsToRetake = 1 }, 0, 0) == 2f, "a point per town");
            True(WarRules.PointsOf(new EnemyOutlook { OurStrength = 1f, HisStrength = 1f, HolyTownsToRetake = 3, TownsToRetake = 3 }, 0, 0) == 4f, "three at most, with those of our culture");
            True(WarPlans.PlanOf(Us).MainEnemy == Them, "without a faith the first enemy");
            Believes(ruler, Sun, "practising");
            Devotions.Clear();
            WarPlans.Clear();
            True(WarPlans.PlanOf(Us).MainEnemy == border.North, "the one who holds the holy town");
            Logged("most points North with 2.0");
            town.Culture = Us.Culture;
            WarPlans.Clear();
            WarPlans.PlanOf(Us);
            Logged("most points North with 2.0");
            True(!CaiLog.Lines.Any(l => l.Contains("most points North with 3.0")), "a town of our culture counts once");
        });

        Run("faith: with too many enemies a holy town is no conquest", () =>
        {
            WithFaiths();
            Border border = TwoEnemies(strength: 1100f);
            Settlement town = Fort("Holy", Them, isTown: true);
            MobileParty army = Strong();
            True(WarPlans.PlanOf(Us).IsOverrun && WarPlans.Forbids(army, town), "a foreign town");
            Holy(town, Sun);
            Believes(Us.Leader, Sun, "practising");
            Devotions.Clear();
            True(!WarPlans.Forbids(army, town), "holy to the faith of the ruler");
            True(WarPlans.Forbids(army, border.Theirs), "the others stay forbidden");
            Believes(Us.Leader, Sun, "lukewarm");
            Devotions.Clear();
            True(WarPlans.Forbids(army, town), "a lukewarm ruler");
        });

        Run("faith: unhappy lords help a holy town, unless they hate its owner", () =>
        {
            Bonds();
            WithFaiths();
            Settlement town = Holy(Fort("Holy", Us, isTown: true), Sun);
            Hero owner = new() { Name = "Owner", MapFaction = Us };
            town.OwnerClan = owner.Clan = new Clan { Leader = owner };
            MobileParty party = Believes(Lord(), Sun, "practising");
            Hero lord = party.LeaderHero;
            Likes(lord, Us.Leader, -50);
            True(LordParties.IsUnhappy(lord), "unhappy");
            True(!LordParties.RefusesToHelp(lord, town), "he helps");
            True(LordParties.RefusesToHelp(lord, Fort("Other", Us)), "not another place");
            True(LordParties.RefusesToHelp(Unhappy(Believes(Lord(), Sun, "lukewarm")), town), "a lukewarm lord does not");
            Hero.MainHero.MapFaction = Us;
            Besiege(town, Lord(Them));
            Set(party, AiBehavior.DefendSettlement, town, false);
            _keeper.AiHourlyTick(party, new PartyThinkParams());
            Why(party, ReasonKind.HolyTown, "he says why");
            _faith.TickPartialHourlyAi(party);
            Logged("[faith] Lord helps Holy, holy to his faith (sun, practising) | he dislikes his ruler");
            Grudge(lord, owner, 40);
            True(LordParties.RefusesToHelp(lord, town), "he hates the owner");
        });

        Run("faith: a pilgrimage once a season", () =>
        {
            WithFaiths();
            MobileParty p = Believes(Idle(), Sun, "practising");
            Settlement home = Own(p, "Home"), near = Holy(Place("Near", _vale), Sun), far = Holy(Place("Far", _vale), Sun), other = Holy(Place("Other", _vale), Moon), town = Place("Town", _vale);
            p.LeaderHero.HomeSettlement = home;
            near.Position = new CampaignVec2(119f, 0f);
            far.Position = new CampaignVec2(120f, 0f);
            other.Position = town.Position = new CampaignVec2(500f, 0f);
            GoOut(p, Visit(near, 9f), Visit(other, 9f), Visit(town, 9f), Visit(far, 0.1f));
            True(PlanOf(p).Calm is { Step: CalmStep.Pilgrimage } calm && calm.Place == far, "the holy town that is far enough, not " + PlanOf(p).Calm?.Place);
            Is(p, AiBehavior.GoToSettlement, far);
            Why(p, ReasonKind.Pilgrimage, "the reason", isOurs: false);
            Answers(p, TalkTopic.Pilgrimage, far, 0, TalkNext.Home, home);
            Stay(p, far);
            True(PlanOf(p).Calm.EndHour is { } end && end - CampaignTime.Hour is >= 48 and <= 96, "stays two to four days");
            Logged("[faith] Lord was on a pilgrimage in Far (sun, practising)");
            True(!CaiLog.Lines.Any(l => l.Contains("by chance")), "he wanted it");
            Leave(p);
            GoOut(p, Visit(far, 0.1f), Visit(town, 0.1f));
            True(PlanOf(p).Calm.Step == CalmStep.Visit, "not again in this season");
            Wait(21 * 24);
            GoOut(p, Visit(far, 0.1f), Visit(town, 0.1f));
            True(PlanOf(p).Calm.Step == CalmStep.Pilgrimage, "in the next one");
            _faith.DailyTick();
            Logged("pilgrimages 1 wanted and 0 by chance");
        });

        Run("faith: unsafe land is no reason to miss a pilgrimage, and he tells you so", () =>
        {
            WithFaiths();
            TaleWorlds.Core.MBRandom.Fixed = 0.4f;
            MobileParty p = Believes(Idle(), Sun, "practising");
            Settlement home = Own(p, "Home"), v = OwnVillage(p, "V", home), far = Holy(Place("Far", _vale), Sun);
            p.LeaderHero.HomeSettlement = home;
            far.Position = new CampaignVec2(120f, 0f);
            home.Town.Security = 10f;
            RidesOut(p, Patrol(v, 1.5f), Visit(home, 0.1f), Visit(far, 0.1f));
            True(PlanOf(p).Calm is { Step: CalmStep.Patrol, Shortcut: null }, "he will not go straight home");
            RidesOut(p, Patrol(v, 1.5f), Visit(home, 0.1f)); // nothing holy within reach
            True(PlanOf(p).Calm is { Step: CalmStep.Patrol, Shortcut: CalmStep.Home }, "without it he would");
            Wait(24 * 7);
            Think(p, Patrol(v, 1.5f), Visit(home, 0.1f), Visit(far, 0.1f));
            True(PlanOf(p).Calm.Step == CalmStep.Pilgrimage, "it came up while he was riding");
        });

        Run("faith: where nobody goes on a pilgrimage", () =>
        {
            WithFaiths();
            MobileParty p = Believes(Idle(), Sun, "practising");
            Settlement home = Own(p, "Home"), far = Holy(Place("Far", _vale), Sun), town = Place("Town", _vale);
            p.LeaderHero.Clan.HomeSettlement = home; // he has no home of his own
            far.Position = new CampaignVec2(200f, 0f);
            void Goes(bool expected, string what)
            {
                _keeper.OnPartyRemoved(p.Party);
                GoOut(p, Visit(far, 0.1f), Visit(town, 0.1f));
                True((PlanOf(p).Calm?.Step == CalmStep.Pilgrimage) == expected, what);
            }

            Goes(true, "as it should be");
            far.Distance = 73f * 3.36f;
            Goes(false, "more than 72 hours away");
            far.Distance = 71f * 3.36f;
            Goes(true, "71 hours away");
            far.Distance = 40f;
            ((MBList<Settlement>)far.Town.Neighbors).Add(Fort("Enemy", Them));
            _vale.Enemies.Add(Them);
            Goes(false, "next to an enemy");
            _vale.Enemies.Clear();
            Goes(true, "peace");
            p.CurrentSettlement = far;
            Goes(false, "he is there already");
            p.CurrentSettlement = null;
            Believes(p, Sun, "lukewarm");
            Wait(24);
            Goes(false, "a lukewarm lord");
            Stay(p, far);
            Logged("[faith] Lord was on a pilgrimage in Far (sun, not practising) | by chance");
            ModSettings.FollowFaith = false;
            Goes(false, "switched off");
        });

        Run("faith: loaded on the way to a holy town", () =>
        {
            WithFaiths();
            MobileParty p = Believes(Idle(), Sun, "devout");
            Settlement home = Own(p, "Home"), far = Holy(Place("Far", _vale), Sun);
            p.LeaderHero.HomeSettlement = home;
            far.Position = new CampaignVec2(200f, 0f);
            far.Distance = 60f * 3.36f; // too far for a visit
            Set(p, AiBehavior.GoToSettlement, far, false);
            Think(p, Visit(far, 0.3f), Visit(home, 0.5f));
            Is(p, AiBehavior.GoToSettlement, far); // he finishes what he started
            Stay(p, far);
            Logged("[faith] Lord was on a pilgrimage in Far (sun, devout)");
        });

        Run("faith: a holy day in the nearest holy town, six lords at most", () =>
        {
            WithFaiths();
            long today = (long)(CampaignTime.Hour / 24);
            Settlement town = Holy(Place("Holy", _vale), Sun), other = Place("Other", _vale);
            Theirs.Days.Add((Sun, today + 5, "yes"));
            Theirs.Days.Add((Sun, today + 1, "no"));
            Theirs.Days.Add((Sun, today + 2, "home"));
            Theirs.Days.Add((Moon, today + 1, "yes"));
            List<MobileParty> lords = Enumerable.Range(0, 8).Select(_ => Believes(Idle(), Sun, "practising")).ToList();
            GoOut(lords[0], Visit(town, 0.1f), Visit(other, 0.1f));
            True(PlanOf(lords[0]).Calm.Step == CalmStep.Visit, "five days before");
            _keeper.OnPartyRemoved(lords[0].Party);
            Wait(24);
            foreach (MobileParty lord in lords) GoOut(lord, Visit(town, 0.1f), Visit(other, 0.1f));
            Equal(6, lords.Count(l => PlanOf(l).Calm.Step == CalmStep.HolyDay && PlanOf(l).Calm.Place == town), "lords for one holy day");
            MobileParty guest = lords[0];
            Why(guest, ReasonKind.HolyDay, "the reason", isOurs: false);
            Stay(guest, town);
            Near((today + 6) * 24, (float)PlanOf(guest).Calm.EndHour!.Value, "until the day is over");
            Answers(guest, TalkTopic.HolyDay, town, 5, TalkNext.None, null);
            while (CampaignTime.Hour < (today + 6) * 24 - 6)
            {
                Wait(6);
                Think(guest, Visit(town, 0.1f), Visit(other, 0.1f));
                True(PlanOf(guest).Calm is { Step: CalmStep.HolyDay }, "still there");
            }

            Wait(6);
            Think(guest, Visit(town, 0.1f), Visit(other, 0.1f));
            True(PlanOf(guest).Calm?.Step != CalmStep.HolyDay, "over");
            MobileParty late = lords[1];
            Think(late, Visit(town, 0.1f), Visit(other, 0.1f));
            True(PlanOf(late).Calm?.Step != CalmStep.HolyDay, "who is still on his way turns around");
        });

        Run("faith: Lifestyles of Calradia sends its own guests", () =>
        {
            Ours.Connect(typeof(Theirs), hasLifestyles: true);
            Settlement town = Holy(Place("Holy", _vale), Sun), other = Place("Other", _vale);
            Theirs.Days.Add((Sun, (long)(CampaignTime.Hour / 24) + 1, "yes"));
            MobileParty lord = Believes(Idle(), Sun, "devout");
            GoOut(lord, Visit(town, 0.1f), Visit(other, 0.1f));
            True(PlanOf(lord).Calm.Step == CalmStep.Visit, "no holy day of ours");
            _faith.HourlyTick();
            Logged("[faith] Faiths of Calradia API 15 found, all calls are there.");
            Logged("[faith] Lifestyles of Calradia found.");
        });

        Run("faith: every new reason has a name for other mods", () =>
        {
            foreach (ReasonKind kind in Enum.GetValues(typeof(ReasonKind))) True(kind == ReasonKind.None || ApiNames.Of(kind) == kind.ToString(), kind.ToString());
        });

        Run("faith: the daily line counts what is there", () =>
        {
            WithFaiths();
            Hero one = Believes(Lord(), Sun, "devout").LeaderHero, two = Believes(Lord(), Sun, "practising").LeaderHero, three = Believes(Lord(), Moon, "sceptical").LeaderHero;
            Us.AliveLords = new MBList<Hero> { one, two, three };
            Holy(Fort("Holy", isTown: true), Sun);
            Theirs.RelicHolders["Holy"] = (three.StringId, "Three");
            Hero before = Us.Leader;
            Us.Leader = one;
            _faith.DailyTick();
            Us.AliveLords = new MBList<Hero>();
            Us.Leader = before;
            Logged("[faith] lords: devout 1, practising 1, others with a faith 1 | holy towns 1, missed by a ruler 1 | relics on the road 1");
            ModSettings.FollowFaith = false;
            _faith.DailyTick();
            Logged("follow faith: off");
        });
    }

    private static void ResetPart18()
    {
        Ours.Connect((Type)null);
        Theirs.Clear();
        Devotions.Clear();
        FaithLog.Clear();
        FaithsPatches.IsThere = false;
        ModSettings.FollowFaith = true;
        Settlement.All = new MBList<Settlement>();
        Hero.MainHero.HomeSettlement = null;
        Campaign.Current.GameStarted = true;
        _faith = new FaithWatcher();
    }

    private static void WithFaiths() => Ours.Connect(typeof(Theirs));

    private static MobileParty Believes(MobileParty party, string faith, string devotion)
    {
        Believes(party.LeaderHero, faith, devotion);
        return party;
    }

    private static void Believes(Hero hero, string faith, string devotion) => Theirs.Heroes[hero.StringId] = (faith, devotion);

    private static Hero Unhappy(MobileParty party)
    {
        Likes(party.LeaderHero, party.MapFaction.Leader, -50);
        return party.LeaderHero;
    }

    private static Settlement Holy(Settlement place, params string[] faiths)
    {
        Theirs.HolyTowns[place.StringId] = faiths;
        if (!Settlement.All.Contains(place)) ((MBList<Settlement>)Settlement.All).Add(place);
        return place;
    }
}
