using System.Linq;
using CampaignAIImprovements.Behaviors;
using CampaignAIImprovements.Core;
using CampaignAIImprovements.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.LogEntries;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

// Part 4: news, freeing captives, revenge.
internal static partial class Program
{
    private static CaptiveKeeper _captives = new();

    private static void RunPart4()
    {
        Run("a friend chases the captor instead of going on with his siege plan", () =>
        {
            Settlement target = Fort("Target");
            MobileParty friend = Lord(), captor = Lord(Them);
            Hero captive = Captured(captor);
            friend.LeaderHero.Relations[captive] = 20;
            Think(friend, Siege(target, 1f));
            Wait(6);
            Think(friend, Siege(target, 1f), Chase(captor, 1.1f));
            True(friend.TargetParty == captor, "the friend chases");
            _captives.TickPartialHourlyAi(friend);
            _captives.TickPartialHourlyAi(friend);
            Logged("chases");
            True(CaiLog.Lines.Count(l => l.Contains("to free Prisoner (Friend)")) == 1, "one chase, logged once");

            MobileParty stranger = Lord();
            Think(stranger, Siege(target, 1f));
            Wait(6);
            Think(stranger, Siege(target, 1f), Chase(captor, 1.1f));
            Is(stranger, AiBehavior.BesiegeSettlement, target);

            ModSettings.FreeCaptives = ModSettings.TakeRevenge = false;
            MobileParty off = Lord();
            off.LeaderHero.Relations[captive] = 20;
            Think(off, Siege(target, 1f));
            Wait(6);
            Think(off, Siege(target, 1f), Chase(captor, 1.1f));
            Is(off, AiBehavior.BesiegeSettlement, target);
        });

        Run("who cares about a captive, and how much", () =>
        {
            MobileParty captor = Lord(Them), lord = Lord();
            Hero hero = lord.LeaderHero, captive = Captured(captor);
            Near(1f, Motives.ChaseFactor(lord, captor), "just a lord of his realm");
            captive.Father = new Hero();
            hero.Father = captive.Father;
            Near(2.5f, Motives.ChaseFactor(lord, captor), "brother");
            hero.Mercy = 2;
            Near(3.025f, Motives.ChaseFactor(lord, captor), "merciful brother");
            hero.Relations[captive] = -20;
            Near(1f, Motives.ChaseFactor(lord, captor), "brother who hates him");

            hero.Relations[captive] = 20;
            hero.Father = null;
            hero.Honor = -1;
            Near(2.275f, Motives.ChaseFactor(lord, captor), "friend without honor");
            captive.MapFaction = Allies;
            Near(2.275f, Motives.ChaseFactor(lord, captor), "friend from another realm");
            Us.Enemies.Add(Allies);
            Near(1f, Motives.ChaseFactor(lord, captor), "friend from an enemy realm");

            MobileParty other = Lord(Them), army = ArmyOf(Lord(Them), other);
            Captured(other, Us.Leader);
            Near(2.275f, Motives.ChaseFactor(lord, army), "the ruler, held by a party of this army");
            hero.Relations[Us.Leader] = -20;
            Near(1f, Motives.ChaseFactor(lord, army), "the ruler, but he dislikes him");
        });

        Run("the player is a captive like every other", () =>
        {
            MobileParty captor = Lord(Them), lord = Lord();
            Hero.MainHero.IsLord = false;
            Captured(captor, Hero.MainHero).MapFaction = Us;
            Near(1f, Motives.ChaseFactor(lord, captor), "stranger");
            lord.LeaderHero.Relations[Hero.MainHero] = 30;
            Near(2.5f, Motives.ChaseFactor(lord, captor), "friend of the player");
            Captives.Remove(Hero.MainHero);
            Hero notable = new() { IsLord = false, PartyBelongedToAsPrisoner = captor.Party };
            _captives.OnHeroPrisonerTaken(captor.Party, notable);
            Equal(0, Captives.All.Count, "captives who count");
        });

        Run("news needs a day for 120 map units", () =>
        {
            MobileParty captor = Lord(Them), lord = Lord();
            captor.Position = new CampaignVec2(240f, 0f);
            Hero captive = Captured(captor);
            lord.LeaderHero.Clan = captive.Clan;
            Wait(47);
            Near(1f, Motives.ChaseFactor(lord, captor), "after 47 hours");
            Wait(1);
            Near(2.5f, Motives.ChaseFactor(lord, captor), "after 48 hours");
        });

        Run("armies prefer the place where a lord is held, most of all the ruler", () =>
        {
            Settlement place = Dungeon("Dungeon"), other = Dungeon("Other");
            MobileParty army = Strong();
            Near(10f, SiegeByGame(army, place), "nobody is held there");
            Hero captive = Captured(place.Party);
            Near(13f, SiegeByGame(army, place), "a lord of the realm");
            Near(10f, SiegeByGame(army, other), "the place next to it");
            Captured(place.Party, Us.Leader);
            Near(15f, SiegeByGame(army, place), "the ruler");

            army.LeaderHero.Relations[Us.Leader] = -50;
            Near(13f, SiegeByGame(army, place), "an unhappy leader does not come for the ruler, but for the lord");
            army.LeaderHero.Relations[captive] = -20;
            Near(10f, SiegeByGame(army, place), "an unhappy leader who dislikes the lord, too");
            army.LeaderHero.Relations[captive] = 40;
            Near(13f, SiegeByGame(army, place), "an unhappy leader, but his friend is there");
            ModSettings.FreeCaptives = false;
            Near(10f, SiegeByGame(army, place), "setting off");
        });

        Run("a garrison or militia is a captor like every other", () =>
        {
            Settlement place = Dungeon("Dungeon");
            foreach (bool isMilitia in new[] { false, true })
            {
                MobileParty guards = new() { IsLordParty = false, IsGarrison = !isMilitia, IsMilitia = isMilitia, MapFaction = Them, CurrentSettlement = place, Owner = new Hero { Clan = place.OwnerClan } };
                MobileParty army = Strong(), victim = Lord();
                Hero captive = Captured(guards, victim.LeaderHero);
                True(Captives.DungeonOf(captive) == place, "he is held in the place");
                Near(13f, SiegeByGame(army, place), "armies come for him");
                Release(captive);
                True(Grudges.IsAgainst(captive, place.OwnerClan), "he wants revenge on the owner");
            }
        });

        Run("the chase log knows why a lord goes or does not go", () =>
        {
            Settlement target = Fort("Target"), home = Town("Home");
            MobileParty captor = Lord(Them), far = Lord(Them), lord = Lord();
            Hero captive = Captured(captor);
            captive.Clan = lord.LeaderHero.Clan;
            Wait(1);

            Think(lord, Patrol(home, 1f), Chase(captor, 0.16f)); // 0.4 with the factor
            Logged("could chase Lord to free Prisoner | something else is better | score 0.400 (x2.50 counted), best other patrol Home 1.000, his choice patrol Home");
            Think(lord, Patrol(home, 1f), Chase(captor, 0.16f));
            Equal(1, CaiLog.Lines.Count(l => l.Contains("[chase] ")), "the same answer is logged once");

            MobileParty planner = Lord();
            planner.LeaderHero.Clan = captive.Clan;
            Think(planner, Siege(target, 1f));
            Wait(6);
            Think(planner, Siege(target, 1f), Chase(captor, 0.6f)); // better, but not twice as good
            Is(planner, AiBehavior.BesiegeSettlement, target);
            Logged("keeps his goal or helps | score 1.500");
            Think(planner, Siege(target, 1f), Chase(captor, 2f));
            Logged("| his first choice | score 5.000");

            Think(lord, Patrol(home, 1f), Chase(captor, 0f));
            Logged("| ruled out | score 0.000");
            Think(lord, Patrol(home, 1f), Chase(far, 0.5f)); // near, but the game does not offer him
            captor.CurrentSettlement = Town("Shelter", Them);
            Think(lord, Patrol(home, 1f));
            captor.Position = new CampaignVec2(23f, 0f);
            Wait(24);
            Think(lord, Patrol(home, 1f));
            Think(Lord(), Patrol(home, 1f), Chase(captor, 1f)); // no reason of his own

            _keeper.DailyTick();
            Logged("so far 10 decisions: knew of a captor on the map 9, he was near 8, near but not offered by the game 3 (leads an attacking army 0, besieged 0, too far from the land of his realm 0, no war 0, captor of no kingdom 0, captor in a town or castle 1, captor does not fight 0, other 2)");
            Logged("captors offered 5: first choice 1, best but too weak 0, keeps his goal or helps 1, ruled out 1, something else is better 2 (his score over 50% of it 0, 10 to 50% 2, less 0; visit 0, patrol 2,");
            Logged("| revenge offered 0:");
        });

        Run("the chase log knows why the game does not offer a captor, and when it does not take the best chase", () =>
        {
            Settlement home = Town("Home");
            MobileParty captor = Lord(Them), lord = Lord();
            Captured(captor).Clan = lord.LeaderHero.Clan;
            Wait(1);
            Think(lord, Patrol(home, 1f));

            // The last chase was worth something, so the game wants more than 0.1.
            Think(lord, Patrol(home, 0.01f), Chase(captor, 0.03f), Chase(0.06f));
            Logged("| his best option, but too weak for the game | score 0.075");
            Think(lord, Patrol(home, 0.01f), Chase(captor, 0.06f));
            Logged("| his first choice | score 0.150");

            Us.Settlements = new MBList<Settlement> { home };
            home.Position = new CampaignVec2(39f, 0f); // the limit is 0.76 x 50
            Think(lord, Patrol(home, 1f));
            home.Position = new CampaignVec2(37f, 0f);
            captor.Aggressiveness = 0f;
            Think(lord, Patrol(home, 1f));
            captor.MapFaction = new Kingdom { IsKingdomFaction = false };
            Think(lord, Patrol(home, 1f));
            ((Kingdom)captor.MapFaction).Enemies.Add(Us);
            Think(lord, Patrol(home, 1f));
            Us.Settlements = new MBList<Settlement>();

            _keeper.DailyTick();
            Logged("not offered by the game 5 (leads an attacking army 0, besieged 0, too far from the land of his realm 1, no war 1, captor of no kingdom 1, captor in a town or castle 0, captor does not fight 1, other 1)");
        });

        Run("captives do not lead an army into a second war", () =>
        {
            Border border = TwoEnemies(700f);
            MobileParty army = Strong();
            Settlement[] places = { border.Theirs, border.Norths };
            float[] before = places.Select(p => SiegeByGame(army, p)).ToArray();
            for (int i = 0; i < places.Length; i++)
            {
                Captured(places[i].Party, Us.Leader);
                Near(before[i] * 1.5f, SiegeByGame(army, places[i]), places[i].Name);
            }

            True(before.All(score => score < 1f), "the war plan forbids both");
        });

        Run("whoever was captured wants revenge for 21 days after he is free", () =>
        {
            MobileParty captor = Lord(Them), lord = Lord(), sameClan = Lord(Them), army = Strong();
            sameClan.LeaderHero.Clan = captor.LeaderHero.Clan;
            Settlement place = Dungeon("Theirs");
            place.OwnerClan = captor.LeaderHero.Clan;
            Captured(captor, lord.LeaderHero);
            Captured(captor, army.LeaderHero);
            Wait(40 * 24);
            Release(lord.LeaderHero);
            Release(army.LeaderHero);

            Near(1.3f, Motives.ChaseFactor(lord, captor), "the captor");
            Near(1.3f, Motives.ChaseFactor(lord, sameClan), "his clan");
            Near(1f, Motives.ChaseFactor(lord, Lord(Them)), "somebody else");
            Near(1f, Motives.ChaseFactor(Lord(), captor), "a lord without a reason");
            Near(13f, SiegeByGame(army, place), "a place of that clan");
            lord.LeaderHero.Mercy = 1;
            Near(1.255f, Motives.ChaseFactor(lord, captor), "a merciful lord");
            ModSettings.TakeRevenge = false;
            Near(1f, Motives.ChaseFactor(lord, captor), "setting off");
            ModSettings.TakeRevenge = true;
            Wait(21 * 24 + 1);
            Near(1f, Motives.ChaseFactor(lord, captor), "22 days later");
        });

        Run("a raided clan wants revenge, bandits are not worth it", () =>
        {
            MobileParty raider = Lord(Them), lord = Lord(), bandit = Lord(Them);
            bandit.LeaderHero.Clan.IsBanditFaction = true;
            Village village = VillageOf(lord.LeaderHero.Clan);
            _captives.OnVillageStateChanged(village, TaleWorlds.CampaignSystem.Settlements.Village.VillageStates.Normal, TaleWorlds.CampaignSystem.Settlements.Village.VillageStates.BeingRaided, raider);
            Near(1f, Motives.ChaseFactor(lord, raider), "during the raid");
            Loot(village, raider);
            _captives.OnVillageStateChanged(village, TaleWorlds.CampaignSystem.Settlements.Village.VillageStates.Looted, TaleWorlds.CampaignSystem.Settlements.Village.VillageStates.Normal, null);
            Loot(village, bandit);
            Near(1.3f, Motives.ChaseFactor(lord, raider), "the raider");
            Near(1f, Motives.ChaseFactor(lord, bandit), "the bandit");

            Hero captive = Captured(raider);
            captive.Clan = lord.LeaderHero.Clan;
            Near(2.5f, Motives.ChaseFactor(lord, raider), "revenge and a captive: the stronger reason, not both");
        });

        Run("beaten lords, besiegers and parties of other mods do not run after a captor", () =>
        {
            MobileParty captor = Lord(Them), lord = Lord();
            Captured(captor).Clan = lord.LeaderHero.Clan;
            Near(0f, ScoreOf(lord, captor, 0f), "a score of 0 stays 0");
            Near(2.5f, ScoreOf(lord, captor, 1f), "a free lord");
            Near(1f, ScoreOf(lord, captor, 1f, true), "a party of another mod");
            lord.BesiegedSettlement = Fort("Target");
            Near(1f, ScoreOf(lord, captor, 1f), "a besieger");
        });

        Run("captives and revenge are known again after loading", () =>
        {
            MobileParty captor = Lord(Them), lord = Lord(), late = Lord();
            Hero captive = Captured(captor);
            captive.Clan = lord.LeaderHero.Clan;
            ((MBList<Hero>)Hero.AllAliveHeroes).AddRange(new[] { captive, lord.LeaderHero });
            double now = CampaignTime.Hour;
            Record(new TakePrisonerLogEntry { Prisoner = lord.LeaderHero, CapturerHero = captor.LeaderHero }, now - 40 * 24);
            Record(new TakePrisonerLogEntry { Prisoner = late.LeaderHero, CapturerSettlement = new Settlement { OwnerClan = captor.LeaderHero.Clan } }, now - 40 * 24);
            Record(new VillageStateChangedLogEntry { Village = VillageOf(Us.Leader.Clan), NewState = TaleWorlds.CampaignSystem.Settlements.Village.VillageStates.Looted, RaidLeader = captor.LeaderHero }, now - 5 * 24);
            Record(new EndCaptivityLogEntry { Prisoner = lord.LeaderHero }, now - 3 * 24);
            Captives.Clear();
            Grudges.Clear();
            _captives.OnSessionStart(null);
            Equal(1, Captives.All.Count, "captives");
            True(Grudges.IsAgainst(lord.LeaderHero, captor.LeaderHero.Clan), "free for 3 days");
            True(!Grudges.IsAgainst(late.LeaderHero, captor.LeaderHero.Clan), "captured 40 days ago, release forgotten");
            True(Grudges.IsAgainst(Us.Leader, captor.LeaderHero.Clan), "raided 5 days ago");
        });

        Run("the captive log follows a lord from the battle to his freedom, settings off", () =>
        {
            ModSettings.FreeCaptives = ModSettings.TakeRevenge = false;
            Settlement place = Dungeon("Dungeon");
            MobileParty captor = Lord(Them);
            Hero first = Captured(captor), second = Captured(captor), dead = Captured(captor);
            Logged("[captive] Prisoner (Us) taken by Lord (Them)");
            _captives.HourlyTick();
            first.PartyBelongedToAsPrisoner = place.Party;
            _captives.HourlyTick();
            _captives.HourlyTick();
            True(CaiLog.Lines.Count(l => l.Contains("is now held in Dungeon (Them)")) == 1, "the new place is logged once");
            dead.PartyBelongedToAsPrisoner = null;
            dead.IsAlive = false;
            _captives.HourlyTick();

            MobileParty army = Strong();
            Besiege(place, army);
            _captives.OnSiegeEventStarted(place.SiegeEvent);
            Logged("Lord besieges Dungeon (Them) to free Prisoner (Realm) | siege score x1.00");
            Wait(48);
            Release(first);
            Release(second, EndCaptivityDetail.ReleasedAfterEscape);
            Logged("is free after 2.0 days: ReleasedAfterBattle | was held in Dungeon");
            _captives.DailyTick();
            Logged("free captives: off, revenge: off | held now 0: 0 in dungeons, 0 with parties, 0 of them rulers | so far taken 3, free again 2 after 2.0 days on average: battle 0, their place fell 1, escaped 1, ransom 0, peace 0, other 0 | died 1");
            Logged("sieges 1: where captives are held 1, for revenge 0 | want revenge: 2 lords, 0 clans");
        });
    }

    private static Hero Captured(MobileParty captor, Hero hero = null) => Captured(captor.Party, hero);

    private static Hero Captured(PartyBase captor, Hero hero = null)
    {
        hero ??= new Hero { Name = "Prisoner", MapFaction = Us, Clan = new Clan() };
        hero.PartyBelongedToAsPrisoner = captor;
        hero.CaptivityStartTime = CampaignTime.Now;
        _captives.OnHeroPrisonerTaken(captor, hero);
        return hero;
    }

    private static void Release(Hero hero, EndCaptivityDetail detail = EndCaptivityDetail.ReleasedAfterBattle)
    {
        PartyBase captor = hero.PartyBelongedToAsPrisoner;
        hero.PartyBelongedToAsPrisoner = null;
        _captives.OnHeroPrisonerReleased(hero, captor, captor.MapFaction, detail);
    }

    // A castle no other rule of the mod has an opinion about.
    private static Settlement Dungeon(string name)
    {
        ModSettings.SecureCastles = ModSettings.HelpBesieged = ModSettings.OneWarAtATime = false;
        if (Us.Fiefs.Count == 0) ((MBList<Town>)Us.Fiefs).Add(Fort("Home", Us).Town);
        return Fort(name);
    }

    private static MobileParty Strong() => ArmyOf(Lord(), Lord(), Lord());

    private static Village VillageOf(Clan owner)
    {
        Settlement place = Village("Village");
        place.OwnerClan = owner;
        place.Village.Settlement = place;
        return place.Village;
    }

    private static void Loot(Village village, MobileParty raider) =>
        _captives.OnVillageStateChanged(village, TaleWorlds.CampaignSystem.Settlements.Village.VillageStates.BeingRaided, TaleWorlds.CampaignSystem.Settlements.Village.VillageStates.Looted, raider);

    private static void Record(LogEntry entry, double hour)
    {
        entry.GameTime = new CampaignTime(hour);
        ((MBList<LogEntry>)Campaign.Current.LogEntryHistory.GameActionLogs).Add(entry);
    }

    private static float ScoreOf(MobileParty lord, MobileParty enemy, float score, bool directed = false)
    {
        PartyThinkParams options = new() { DoNotChangeBehavior = directed };
        options.AddBehaviorScore(Chase(enemy, score));
        _keeper.AiHourlyTick(lord, options);
        return options.AIBehaviorScores[0].Item2;
    }

    private static void ResetPart4()
    {
        ModSettings.FreeCaptives = true;
        ModSettings.TakeRevenge = true;
        Captives.Clear();
        Grudges.Clear();
        Hero.AllAliveHeroes = new MBList<Hero>();
        _captives = new CaptiveKeeper();
    }
}
