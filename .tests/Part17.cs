using System;
using System.Linq;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using Dramalord.World;
using RegardStanding;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

// Part 17: love, friendship, hatred and revenge of the mod Bonds of Calradia.
internal static partial class Program
{
    private const string DeadBrother = "my brother, Unqid, was killed in battle by Derthert";

    private static void RunPart17()
    {
        Run("Bonds: every call is found, and one that fails does not take the others with it", () =>
        {
            Hero one = Lord().LeaderHero, other = Lord().LeaderHero;
            Courts(one, other, "mutual");
            True(!BondsApi.IsPresent && !BondsApi.AreInLove(one, other) && BondsApi.RapportBetween(one, other) == 0f && BondsGrudges.Of(one).Length == 0, "without the mod");
            BondsApi.Connect();
            True(BondsApi.IsPresent && BondsApi.Missing.Count == 0, "found by name: " + string.Join(", ", BondsApi.Missing));
            Close(one, other, 60f);
            Grudge(one, other, 12);
            (string Call, Func<bool> Works)[] calls =
            [
                ("AttachmentOf", () => BondsApi.AreInLove(one, other)), ("LoverOf", () => BondsApi.LoverOf(one) == other), ("RapportBetween", () => BondsApi.RapportBetween(one, other) == 60f),
                ("GrudgesOf", () => BondsApi.GrudgesOf(one).Length == 1), ("GrudgeAgainst", () => BondsApi.GrudgeAgainst(one, other.StringId, out _) == 12),
            ];
            foreach ((string call, _) in calls)
            {
                Bonds();
                if (call != "AttachmentOf") RegardStandingIntegration.Lovers[one] = other; // else the affair would hide that the attachment fails
                else RegardStandingIntegration.Lovers.Remove(one);
                RegardStandingIntegration.Fails = call;
                foreach ((string name, Func<bool> works) in calls)
                {
                    if (name == "LoverOf" && call == "AttachmentOf") continue;
                    True(works() == (name != call) && works() == (name != call), $"{call} fails, {name} answers");
                }

                Equal(1, CaiLog.Errors.Count, $"{call} logged once");
                CaiLog.Errors.Clear();
            }
        });

        Run("Bonds: another version", () =>
        {
            Hero one = Lord().LeaderHero, other = Lord().LeaderHero;
            BondsApi.Connect(typeof(OtherIntegration));
            True(BondsApi.IsPresent && BondsApi.Missing.SequenceEqual(new[] { "AttachmentOf", "LoverOf", "GrudgesOf", "GrudgeAgainst" }), string.Join(", ", BondsApi.Missing));
            True(!BondsApi.AreInLove(one, other) && BondsApi.RapportBetween(one, other) == 80f && BondsGrudges.Of(one).Length == 0, "only the call that fits");
            _politics.HourlyTick();
            Logged("[hearts] Bonds of Calradia of an unknown version found. Missing, the mod goes on without them: AttachmentOf, LoverOf, GrudgesOf, GrudgeAgainst");
            True(!CaiLog.Lines.Any(l => l.Contains("Dramalord")), "no line about Dramalord");
        });

        Run("Bonds: who is loved, a friend or hated", () =>
        {
            Bonds();
            Hero him = Lord().LeaderHero, her = Lord().LeaderHero;
            foreach ((string attachment, bool isLoved) in new[] { ("fond", false), ("lingering", false), ("courting", true), ("mutual", true), ("", false) })
            {
                Courts(him, her, attachment);
                True(Hearts.IsLoved(him, her) == isLoved && Hearts.IsLoved(her, him) == isLoved && !Hearts.IsFriend(him, her), $"attachment '{attachment}'");
            }

            Affair(him, her);
            True(Hearts.IsLoved(him, her) && Hearts.IsLoved(her, him), "an affair");
            Grudge(him, her, 29);
            True(Hearts.IsLoved(him, her) && !Hearts.Resents(him, her), "grudge 29");
            Grudge(him, her, 30);
            True(!Hearts.IsLoved(him, her) && Hearts.Resents(him, her) && Hearts.IsLoved(her, him) && !Hearts.Resents(her, him), "grudge 30, one-sided");
            ModSettings.LoveAndHatred = false;
            True(!Hearts.Resents(him, her) && !Hearts.IsLoved(her, him), "switched off");
            ModSettings.LoveAndHatred = true;
            him.Father = her.Father = new Hero();
            True(!Hearts.Resents(him, her), "his sister");

            Hero one = Lord().LeaderHero, two = Lord().LeaderHero;
            Close(one, two, 39.9f);
            True(!Hearts.IsFriend(one, two), "rapport below 40");
            Close(one, two, 40f);
            True(Hearts.IsFriend(one, two) && Hearts.IsFriend(two, one), "rapport 40");
            two.IsChild = true;
            True(!Hearts.IsFriend(one, two), "a child");
            two.IsChild = false;
            Grudge(one, two, 30);
            True(!Hearts.IsFriend(one, two) && Hearts.IsFriend(two, one), "rapport 40, but he hates him");
            Clan own = two.Clan;
            two.Clan = one.Clan;
            True(!Hearts.IsFriend(two, one), "the same clan");
            two.Clan = own;
            Close(one, Hero.MainHero, 40f);
            True(Hearts.IsFriend(one, Hero.MainHero), "with you, too");
            Grudge(Hero.MainHero, one, 100);
            True(!Hearts.Resents(Hero.MainHero, one), "nobody asks what the player feels");
        });

        Run("Bonds: a lover is freed, a hated lord is not", () =>
        {
            Bonds();
            MobileParty captor = Lord(Them), lord = Lord();
            Hero hero = lord.LeaderHero, captive = Captured(captor);
            Affair(hero, captive);
            Cares(CaptiveTie.Relative, hero, captive, "a lover");
            Near(2.5f, Motives.ChaseFactor(lord, captor), "he chases the captor");
            Logged("[hearts] Lord wants to free Prisoner: Affair");
            Grudge(hero, captive, 30);
            Cares(CaptiveTie.None, hero, captive, "a lover he hates");
            Wait(300);
            Near(1f, Motives.ChaseFactor(lord, captor), "he does not chase the captor");
            Logged("Lord holds a grudge against Prisoner (30)");
        });

        Run("Bonds: revenge on the clan of whoever a lord holds a grudge against", () =>
        {
            Bonds();
            MobileParty lord = Lord(), enemy = Lord(Them);
            Hero hero = lord.LeaderHero, relative = new() { Name = "Relative", Clan = enemy.LeaderHero.Clan, MapFaction = Them };
            Grudge(hero, relative, 9);
            Near(1f, Motives.ChaseFactor(lord, enemy), "grudge 9");
            Grudge(hero, relative, 10);
            Near(1.3f, Motives.ChaseFactor(lord, enemy), "grudge 10 against another one of the clan");
            Near(1f, Motives.ChaseFactor(Lord(), enemy), "another lord");
            Near(1f, Motives.ChaseFactor(lord, Lord(Them)), "another clan");
            Wait(24 * 60);
            Near(1.3f, Motives.ChaseFactor(lord, enemy), "as long as the grudge lasts");
            Grudges.AddCapture(hero, enemy.LeaderHero.Clan, CampaignTime.Hour);
            Near(1.3f, Motives.ChaseFactor(lord, enemy), "two reasons count once");
            Grudges.Clear();
            hero.Mercy = 1;
            True(Motives.ChaseFactor(lord, enemy) < 1.3f, "a merciful lord is less eager");
            hero.Mercy = 0;

            foreach (Action<bool> set in new Action<bool>[] { on => ModSettings.TakeRevenge = on, on => ModSettings.LoveAndHatred = on })
            {
                set(false);
                True(!Grudges.IsAgainst(hero, enemy.LeaderHero.Clan), "switched off");
                set(true);
                True(Grudges.IsAgainst(hero, enemy.LeaderHero.Clan), "switched on");
            }

            relative.IsAlive = false;
            True(!Grudges.IsAgainst(hero, relative.Clan), "he is dead");
            relative.IsAlive = true;
            hero.Father = relative;
            True(!Grudges.IsAgainst(hero, relative.Clan), "his father");
            hero.Father = null;
            relative.Clan = hero.Clan;
            BondsGrudges.Clear();
            True(!Grudges.IsAgainst(hero, hero.Clan), "his own clan");
            relative.Clan = Clan.PlayerClan;
            True(!Grudges.IsAgainst(hero, Clan.PlayerClan), "never on yours");
            relative.Clan = enemy.LeaderHero.Clan;
            True(Grudges.IsAgainst(hero, relative.Clan), "again");
            Grudges.TurnOff();
            True(!Grudges.IsAgainst(hero, relative.Clan), "after an error");
        });

        Run("Bonds: the tooltip names a dead relative, and no other grudge", () =>
        {
            Bonds();
            MobileParty lord = Lord(), enemy = Lord(Them);
            Hero hero = lord.LeaderHero, killer = enemy.LeaderHero, other = new() { Name = "Other", Clan = killer.Clan, MapFaction = Them };
            Order(lord, enemy);
            foreach ((string why, bool isRelative) in new[]
            {
                (DeadBrother, true), ("my wife, Ira, was murdered by Derthert", true), ("my son, Ulric, was executed by Derthert", true), ("my father, X, was killed in a duel by Derthert", true),
                ("he insulted me", false), ("my brother, Unqid, was wounded", false), ("my friend, Unqid, was killed in battle by Derthert", false), ("", false),
            })
            {
                Grudge(hero, killer, 20, why);
                Why(lord, isRelative ? ReasonKind.RevengeForRelative : ReasonKind.Revenge, $"'{why}'");
                True(Reason(lord).Clan == killer.Clan, "names the clan");
            }

            Grudge(hero, killer, 60, "he insulted me");
            Grudge(hero, other, 10, DeadBrother);
            True(Grudges.FindBondsGrudge(hero, killer.Clan, out BondsGrudge named) && named.Target == other, "the dead relative comes first, not the strongest");
            Grudge(hero, other, 9, DeadBrother);
            Why(lord, ReasonKind.Revenge, "too weak");
            Grudge(hero, killer, 0);
            Grudges.AddCapture(hero, killer.Clan, CampaignTime.Hour);
            Why(lord, ReasonKind.Revenge, "captured, and a grudge that is too weak");
        });

        Run("Bonds: revenge in sieges and raids, with a line in the log", () =>
        {
            Bonds();
            Hero.MainHero.MapFaction = Them;
            Settlement village = Raided("Village");
            MobileParty raider = Raider(village);
            GiveOrder(raider, AiBehavior.RaidSettlement, village);
            ModSettings.OneWarAtATime = false;
            Why(raider, ReasonKind.None, "no grudge");
            float before = RaidScore(raider, village);
            Grudge(raider.LeaderHero, village.OwnerClan.Leader, 15, DeadBrother);
            Why(raider, ReasonKind.RevengeForRelative, "a raid");
            True(RaidScore(raider, village) > before, "he wants the raid more");
            StartRaid(village, raider);
            Logged("[hearts] Lord wants revenge on the clan clan: a grudge against Owner (15, for a dead relative)");

            Hero.MainHero.MapFaction = Us;
            MobileParty army = Strong();
            Settlement castle = Dungeon("Dungeon");
            castle.OwnerClan.Leader = new Hero { Name = "Keeper", Clan = castle.OwnerClan, MapFaction = Them };
            Grudge(army.LeaderHero, castle.OwnerClan.Leader, 11);
            Near(1.3f, Motives.SiegeFactor(army, castle), "a siege");
            Besiege(castle, army);
            _captives.OnSiegeEventStarted(castle.SiegeEvent);
            Logged("a grudge against Keeper (11)");
            _politics.DailyTick();
            Logged("not called to an army 0, revenge for a grudge 2");
        });

        Run("Bonds: nobody tells you about an affair", () =>
        {
            Bonds();
            MobileParty captor = Lord(Them), lord = Lord();
            Hero hero = lord.LeaderHero, captive = Captured(captor);
            Order(lord, captor);
            Wait(48);
            Affair(hero, captive);
            Near(2.5f, Motives.ChaseFactor(lord, captor), "he goes after her");
            Why(lord, ReasonKind.None, "but he does not say why");
            Grudge(hero, captor.LeaderHero, 10);
            Why(lord, ReasonKind.Revenge, "he only names his other reason");
            Grudge(hero, captor.LeaderHero, 0);
            Likes(hero, captive, 30);
            Why(lord, ReasonKind.CaptiveWithThem, "a friend of his, too: nothing to hide");
            Likes(hero, captive, 0);
            RegardStandingIntegration.Lovers.Clear();
            Courts(hero, captive, "courting");
            Why(lord, ReasonKind.CaptiveWithThem, "everybody may know about a courtship");
            hero.Spouse = new Hero();
            Why(lord, ReasonKind.None, "but not when he has a wife");
            hero.Spouse = captive;
            Why(lord, ReasonKind.CaptiveWithThem, "his wife");
        });

        Run("Bonds: a siege for a lover names only captives of the own realm", () =>
        {
            Bonds();
            Settlement place = TwoEnemies(2000f).Theirs;
            MobileParty army = Marching(5f);
            ModSettings.OneWarAtATime = false;
            Think(army, Siege(place, 10f));
            Hero captive = Captured(place.Party);
            Affair(army.LeaderHero, captive);
            Wait(48);
            Why(army, ReasonKind.CaptiveThere, "a lord of his realm, like every army");
            captive.MapFaction = _vale;
            True(Motives.SiegeFactor(army, place) > 1f, "he still wants her free");
            Why(army, ReasonKind.None, "a lord of another realm would give him away");
        });

        Run("Bonds: a visit to a lover looks like a rest, one to you does not", () =>
        {
            Bonds();
            MobileParty p = Idle(), host = Idle();
            Settlement hall = Place("Hall", _vale, isCastle: true), town = Place("Town", _vale);
            Stay(host, hall);
            Affair(p.LeaderHero, host.LeaderHero);
            GoOut(p, Visit(hall, 0.1f), Visit(town, 0.1f));
            True(PlanOf(p).Calm.Host == host.LeaderHero, "he visits her");
            Why(p, ReasonKind.None, "a castle is no friendly town", isOurs: false);
            Answers(p, TalkTopic.Travel, hall, 0, TalkNext.None, null);
            True(_keeper.AnswerOf(p).Hero == null, "her name is not in the answer");
            Close(p.LeaderHero, host.LeaderHero, 40f);
            Why(p, ReasonKind.Visiting, "a friend, too: nothing to hide", isOurs: false);
            RegardStandingIntegration.Rapport.Clear();

            _keeper.OnPartyRemoved(p.Party);
            Stay(host, town);
            GoOut(p, Visit(town, 0.1f));
            True(PlanOf(p).Calm.Host == host.LeaderHero, "he visits her in a town");
            Why(p, ReasonKind.Resting, "a town", isOurs: false);
            Clan his = p.LeaderHero.Clan, hers = p.LeaderHero.Clan = host.LeaderHero.Clan;
            Hero head = hers.Leader;
            hers.Leader = p.LeaderHero;
            Why(p, ReasonKind.Resting, "his brother's wife", isOurs: false);
            True(_keeper.AnswerOf(p).Hero == null, "her name is not in the answer either");
            hers.Leader = host.LeaderHero;
            Why(p, ReasonKind.Visiting, "without land all stay with the leader of their clan", isOurs: false);
            True(_keeper.AnswerOf(p).Hero == host.LeaderHero, "and say so");
            Own(host, "Keep");
            Why(p, ReasonKind.Resting, "with land they have a home of their own", isOurs: false);
            hers.Leader = head;
            p.LeaderHero.Clan = his;
            RegardStandingIntegration.Lovers.Clear();
            Why(p, ReasonKind.Resting, "it ended on the way", isOurs: false);
            Courts(p.LeaderHero, host.LeaderHero, "courting");
            Why(p, ReasonKind.Visiting, "everybody may know about a courtship", isOurs: false);
            RegardStandingIntegration.Attachments.Clear();

            MobileParty.MainParty = Lord(_vale);
            MobileParty.MainParty.LeaderHero = Hero.MainHero;
            Hero.MainHero.PartyBelongedTo = MobileParty.MainParty;
            Stay(MobileParty.MainParty, town);
            Wait(30);
            _keeper.OnPartyRemoved(p.Party);
            RegardStandingIntegration.Lovers.Clear();
            Close(p.LeaderHero, Hero.MainHero, 100f);
            GoOut(p, Visit(town, 0.1f));
            True(PlanOf(p).Calm.Host == Hero.MainHero, "a friend visits you");
            _keeper.OnPartyRemoved(p.Party);
            RegardStandingIntegration.Rapport.Clear();
            Affair(p.LeaderHero, Hero.MainHero);
            GoOut(p, Visit(town, 0.1f));
            True(PlanOf(p).Calm.Host == Hero.MainHero, "a lover visits you");
            Why(p, ReasonKind.Visiting, "what he has with you, you know", isOurs: false);
        });

        Run("Bonds: each lord is asked once an hour", () =>
        {
            Bonds();
            Hero hero = Lord().LeaderHero, enemy = Lord(Them).LeaderHero;
            Grudge(hero, enemy, 20);
            for (int i = 0; i < 5; i++) Grudges.IsAgainst(hero, enemy.Clan);
            Equal(1, RegardStandingIntegration.Asked, "asked");
            RegardStandingIntegration.Grudges.Clear();
            True(Grudges.IsAgainst(hero, enemy.Clan), "the old answer");
            Wait(1);
            True(!Grudges.IsAgainst(hero, enemy.Clan), "an hour later");
            Equal(2, RegardStandingIntegration.Asked, "asked again");
        });

        Run("Bonds: the daily line counts what is there", () =>
        {
            Bonds();
            Hero one = Lord().LeaderHero, two = Lord().LeaderHero, three = Lord().LeaderHero;
            Us.AliveLords = new MBList<Hero> { one, two, three };
            Affair(one, two);
            Close(two, three, 40f);
            Grudge(one, three, 5);
            Grudge(two, three, 12, DeadBrother);
            Grudge(three, one, 44);
            _politics.HourlyTick();
            Logged("[hearts] Bonds of Calradia API 19 found, all calls are there.");
            _politics.DailyTick();
            Us.AliveLords = new MBList<Hero>();
            Logged("[hearts] Bonds of Calradia: lords with an affair 2, pairs within a realm with a rapport from 40 on 1, grudges 3 (from 10 on 2, from 30 on 1, for a dead relative 1, highest 44)");
            True(!CaiLog.Lines.Any(l => l.Contains("feelings within the realms")), "nothing about Dramalord");
        });
    }

    private static void ResetPart17()
    {
        BondsApi.Connect(null);
        BondsGrudges.Clear();
        RegardStandingIntegration.Clear();
        Campaign.Current.CampaignObjectManager.Heroes.Clear();
    }

    private static void Bonds() => BondsApi.Connect(typeof(RegardStandingIntegration));

    private static void Courts(Hero one, Hero other, string attachment) => RegardStandingIntegration.Attachments[(one.StringId, other.StringId)] = attachment;

    private static void Affair(Hero one, Hero other) => (RegardStandingIntegration.Lovers[one], RegardStandingIntegration.Lovers[other]) = (other, one);

    private static void Close(Hero one, Hero other, float rapport) => RegardStandingIntegration.Rapport[(one.StringId, other.StringId)] = rapport;

    private static void Grudge(Hero holder, Hero target, int strength, string why = "he insulted me")
    {
        RegardStandingIntegration.Grudges[(holder.StringId, target.StringId)] = (strength, why);
        Campaign.Current.CampaignObjectManager.Heroes.Add(target);
        BondsGrudges.Clear();
    }
}
