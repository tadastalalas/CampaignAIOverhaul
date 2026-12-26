using System;
using System.Linq;
using CampaignAIOverhaul.Behaviors;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using Dramalord.World;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;

// Part 12: love and hatred of the mod Dramalord, the relation of the game, surrenders in the siege log.
internal static partial class Program
{
    private static void RunPart12()
    {
        Run("Dramalord: every call is found, and one that fails does not take the other with it", () =>
        {
            Hero one = Lord().LeaderHero, other = Lord().LeaderHero;
            True(!DramalordApi.IsPresent && DramalordApi.BondOf(one, other) == BondKind.None && DramalordApi.ResentmentOf(one, other) == 0, "without Dramalord");
            DramalordApi.Connect();
            True(DramalordApi.IsPresent && DramalordApi.Missing.Count == 0, "found by name");
            Equal(0, DramalordApi.ResentmentOf(one, other), "no campaign there yet");
            DramaWorld.Current = new DramaWorld();
            Equal(0, DramalordApi.ResentmentOf(one, other), "no bond");
            DramaWorld.Current.Between(one, other).Type = BondType.FriendWithBenefits;
            Equal(0, DramalordApi.ResentmentOf(one, other), "a bond without feelings");
            Hates(one, other, 70);
            True(DramalordApi.ResentmentOf(one, other) == 70 && DramalordApi.ResentmentOf(other, one) == 0, "one-sided");
            True(DramalordApi.BondOf(other, one) == BondKind.FriendWithBenefits, "the bond");

            DramaQueries.Fails = true;
            True(DramalordApi.BondOf(one, other) == BondKind.None && DramalordApi.BondOf(one, other) == BondKind.None, "the bond fails");
            Equal(1, CaiLog.Errors.Count, "logged once");
            Equal(70, DramalordApi.ResentmentOf(one, other), "the other call goes on");
            DramaWorld.Fails = true;
            Equal(0, DramalordApi.ResentmentOf(one, other), "now this one, too");
            Equal(2, CaiLog.Errors.Count, "logged");
            CaiLog.Errors.Clear();
        });

        Run("Dramalord: another version", () =>
        {
            Hero one = Lord().LeaderHero, other = Lord().LeaderHero;
            DramalordApi.Connect(typeof(OtherQueries), typeof(OtherWorld));
            True(DramalordApi.IsPresent && DramalordApi.Missing.SequenceEqual(new[] { "BondOf", "Resentment" }), string.Join(", ", DramalordApi.Missing));
            True(DramalordApi.BondOf(one, other) == BondKind.None && DramalordApi.ResentmentOf(one, other) == 0, "no answer instead of a wrong one");
            _politics.HourlyTick();
            Logged("Missing, the mod goes on without them: BondOf, Resentment");
            DramalordApi.Connect(typeof(DramaQueries), null);
            True(DramalordApi.Missing.SequenceEqual(new[] { "Resentment" }), "a type is missing");
        });

        Run("hearts: who is loved, a friend or hated", () =>
        {
            Drama();
            Hero him = Lord().LeaderHero, her = Lord().LeaderHero;
            foreach ((BondType bond, bool isLoved, bool isFriend) in new[]
            {
                (BondType.None, false, false), (BondType.Friend, false, true), (BondType.Lover, true, false), (BondType.Betrothed, true, false), (BondType.Spouse, true, false),
                (BondType.ExLover, false, false), (BondType.Rival, false, false), (BondType.Enemy, false, false), (BondType.FriendWithBenefits, false, true),
            })
            {
                Bonded(him, her, bond);
                Hates(him, her, 49);
                True(Hearts.IsLoved(him, her) == isLoved && Hearts.IsFriend(him, her) == isFriend && !Hearts.Resents(him, her), $"{bond}, resentment 49");
                Hates(him, her, 50);
                True(!Hearts.IsLoved(him, her) && !Hearts.IsFriend(him, her) && Hearts.Resents(him, her), $"{bond}, resentment 50");
                True(Hearts.IsLoved(her, him) == isLoved && !Hearts.Resents(her, him), $"{bond}, what she feels");
            }

            him.Spouse = her;
            True(!Hearts.IsLoved(him, her), "a wife he hates");
            ModSettings.LoveAndHatred = false;
            True(Hearts.IsLoved(him, her) && !Hearts.Resents(him, her), "setting off: his wife");
            him.Spouse = null;
            Bonded(him, her, BondType.Lover);
            True(!Hearts.IsLoved(him, her), "setting off: a lover");
            ModSettings.LoveAndHatred = true;

            him.Father = her.Father = new Hero();
            True(!Hearts.Resents(him, her), "his sister");
            Hates(Hero.MainHero, him, 100);
            True(!Hearts.Resents(Hero.MainHero, him) && !Hearts.KeepApart(him, Hero.MainHero), "nobody asks what the player feels");
        });

        Run("captives: love, hatred and the duty to the ruler", () =>
        {
            Drama();
            MobileParty captor = Lord(Them), lord = Lord();
            Hero hero = lord.LeaderHero, captive = Captured(captor);
            Cares(CaptiveTie.Realm, hero, captive, "a lord of his realm");
            Bonded(hero, captive, BondType.Friend);
            Cares(CaptiveTie.Friend, hero, captive, "a friend with relation 0");
            hero.Relations[captive] = -20;
            Cares(CaptiveTie.None, hero, captive, "a friend with relation -20");
            Bonded(hero, captive, BondType.Lover);
            Cares(CaptiveTie.Relative, hero, captive, "a lover with relation -20");
            Near(2.5f, Motives.ChaseFactor(lord, captor), "he chases the captor");
            Logged("[hearts] Lord wants to free Prisoner: Lover, relation -20");
            Hates(hero, captive, 60);
            Cares(CaptiveTie.None, hero, captive, "a lover he hates");
            hero.Relations[captive] = 40;
            Cares(CaptiveTie.None, hero, captive, "hated, relation 40");
            Hates(hero, captive, 0);
            hero.Relations[captive] = -20;
            Bonded(hero, captive, BondType.None);
            hero.Spouse = captive;
            ModSettings.LoveAndHatred = false;
            Cares(CaptiveTie.Relative, hero, captive, "setting off: his wife from a clan he hates");
            ModSettings.LoveAndHatred = true;
            hero.Spouse = null;

            hero.Relations[captive] = 0;
            hero.Clan = captive.Clan;
            Cares(CaptiveTie.Relative, hero, captive, "his clan");
            Hates(hero, captive, 60);
            Cares(CaptiveTie.None, hero, captive, "hated, his clan");
            CaiLog.Lines.Clear();
            Wait(300); // the last line about these two is long ago
            Near(1f, Motives.ChaseFactor(lord, captor), "he does not chase the captor");
            Near(1f, Motives.ChaseFactor(lord, captor), "again");
            Equal(1, CaiLog.Lines.Count(l => l.Contains("[hearts] Lord does nothing for the captive Prisoner: Lord resents Prisoner (60)")), "written once");
            captive.Father = hero;
            Cares(CaptiveTie.Relative, hero, captive, "hated, his son");

            Hero ruler = Captured(captor, Us.Leader);
            Hates(hero, ruler, 100);
            Cares(CaptiveTie.Ruler, hero, ruler, "the ruler he hates");
            _politics.DailyTick();
            Logged("loved captives to free 1, resented captives left 1");
        });

        Run("break-in: for a loved one and a friend, never for an owner he hates", () =>
        {
            Drama();
            Settlement place = Fort("Home", Us);
            Hero owner = place.OwnerClan.Leader, him = Lord().LeaderHero, her = Lord().LeaderHero;
            Bonded(him, owner, BondType.Friend);
            Tied(BreakInTie.Friend, him, place, "the owner is a friend");
            Bonded(him, owner, BondType.None);
            ((MBList<Hero>)place.HeroesWithoutParty).Add(her);
            Bonded(him, her, BondType.Friend);
            Tied(BreakInTie.Friend, him, place, "a friend is inside");
            him.Relations[owner] = 100;
            Hates(him, owner, 50);
            Tied(BreakInTie.Friend, him, place, "a friend is inside, he hates the owner");
            True(!BreakIns.IsFriendOf(him, owner), "no thanks from the owner");
            Bonded(him, her, BondType.Betrothed);
            Tied(BreakInTie.CloseKinInside, him, place, "she is inside");
            Hates(him, her, 50);
            Tied(BreakInTie.None, him, place, "he hates both");
            Hates(him, owner, 0);
            Hates(him, her, 0);
            him.Relations[owner] = 0;

            ((MBList<Hero>)place.HeroesWithoutParty).Clear();
            Tied(BreakInTie.None, him, place, "she is somewhere else");
            ((MBList<Hero>)place.OwnerClan.AliveLords).Add(her);
            Tied(BreakInTie.Family, him, place, "she is of the owner's clan");
            Hates(him, owner, 50);
            Tied(BreakInTie.None, him, place, "of the owner's clan, not inside, and he hates the owner");
            Hates(him, owner, 0);
            Bonded(him, her, BondType.None);
            him.Spouse = Lord().LeaderHero;
            him.Spouse.Father = her;
            Tied(BreakInTie.Family, him, place, "his wife's family");
            Hates(him, him.Spouse, 50);
            Tied(BreakInTie.None, him, place, "the family of a wife he hates");
        });

        Run("break-in: a friend inside counts like relation 75, and the owner thanks only his own friends", () =>
        {
            Drama();
            Settlement place = Fort("Home", Us);
            MobileParty lord = At(10f), guest = Lord();
            Hero owner = place.OwnerClan.Leader;
            place.Parties.Add(guest);
            Bonded(lord.LeaderHero, guest.LeaderHero, BondType.Friend);
            Besiege(place, Army400());
            lord.Position = new CampaignVec2(50f, 0f);
            Lucky(lord, place);
            ModSettings.BreakIn = true;
            Equal(75, BreakIns.CaseOf(lord, place, BreakInTie.Friend).Relation, "relation");
            lord.LeaderHero.Relations[owner] = 90;
            Equal(90, BreakIns.CaseOf(lord, place, BreakInTie.Friend).Relation, "a better one stays");
            lord.LeaderHero.Relations[owner] = 10;
            Equal(10, BreakIns.CaseOf(lord, place, BreakInTie.Family).Relation, "only for friends");
            Think(lord, Defend(place, 1f));
            True(BreakIns.TargetOf(lord) == place, "he goes");
            lord.Position = place.GatePosition;
            _keeper.TickPartialHourlyAi(lord);
            True(lord.CurrentSettlement == place, "he is inside");
            Equal(10, Relations.Between(lord.LeaderHero, owner), "the owner owes him nothing");
            Logged("[hearts] Lord is in Home for Lord: Friend");
        });

        Run("besieged places: nobody helps an owner he hates, whatever the game thinks of it", () =>
        {
            Drama();
            Settlement place = Fort("Home", Us), other = Fort("Other", Us);
            place.OwnerClan = Lord().LeaderHero.Clan; // not the ruler's
            Hero owner = place.OwnerClan.Leader;
            MobileParty lord = Lord(), guest = Lord();
            Hero hero = lord.LeaderHero;
            place.IsUnderSiege = true;
            Hates(hero, owner, 50);
            foreach (bool help in new[] { true, false })
            {
                ModSettings.HelpBesieged = help;
                Think(lord, Defend(place, 50f), Patrol(other, 1f));
                Is(lord, AiBehavior.PatrolAroundPoint, other);
            }

            Equal(1, CaiLog.Lines.Count(l => l.Contains("[hearts] Lord does not help Home")), "written once");
            StaysAway(true, hero, place, "he hates the owner");
            True(LordParties.RefusesToHelp(hero, place), "he is not counted as help");
            Hates(hero, owner, 49);
            StaysAway(false, hero, place, "resentment 49");
            Hates(hero, owner, 0);
            Hates(owner, hero, 100);
            StaysAway(false, hero, place, "the owner hates him");
            Hates(hero, owner, 100);

            place.Parties.Add(guest);
            StaysAway(true, hero, place, "a stranger is inside");
            Bonded(hero, guest.LeaderHero, BondType.Friend);
            StaysAway(false, hero, place, "a friend is inside");
            guest.LeaderHero.PartyBelongedToAsPrisoner = new PartyBase();
            StaysAway(true, hero, place, "the friend is a prisoner");
            guest.LeaderHero.PartyBelongedToAsPrisoner = null;
            Bonded(hero, guest.LeaderHero, BondType.None);
            guest.LeaderHero.Father = hero;
            StaysAway(false, hero, place, "his son is inside");
            guest.LeaderHero.Father = null;

            Hero ruler = Us.Leader;
            ruler.MapFaction = Us;
            Hates(ruler, owner, 100);
            StaysAway(false, ruler, place, "the ruler himself");
            Hates(hero, ruler, 100);
            place.OwnerClan.Leader = ruler;
            StaysAway(false, hero, place, "the ruler's place");
            place.OwnerClan.Leader = owner;
            hero.Clan = place.OwnerClan;
            StaysAway(false, hero, place, "his own clan");
            hero.Clan = new Clan();
            ModSettings.LoveAndHatred = false;
            StaysAway(false, hero, place, "setting off");
            Think(lord, Defend(place, 50f), Patrol(other, 1f));
            Is(lord, AiBehavior.DefendSettlement, place);
        });

        Run("besieged places: someone dear inside brings a lord who is unhappy with his ruler", () =>
        {
            Settlement place = Fort("Home", Us);
            Hero hero = Lord().LeaderHero, wife = Lord().LeaderHero;
            place.IsUnderSiege = true;
            hero.Relations[Us.Leader] = -20;
            True(LordParties.RefusesToHelp(hero, place), "unhappy");
            ((MBList<Hero>)place.HeroesWithoutParty).Add(wife);
            hero.Spouse = wife;
            True(!LordParties.RefusesToHelp(hero, place), "his wife is inside, without Dramalord");
        });

        Run("army call: nobody marches with someone he hates", () =>
        {
            Drama();
            MobileParty leader = Big(), hater = Big(), hated = Big(), neutral = Big(), brother = Big(), kinsman = Big(), yours = Big();
            yours.ActualClan = yours.LeaderHero.Clan = Clan.PlayerClan;
            kinsman.ActualClan = kinsman.LeaderHero.Clan = leader.LeaderHero.Clan;
            brother.LeaderHero.Father = leader.LeaderHero.Father = new Hero();
            foreach (MobileParty lord in new[] { hater, brother, kinsman, yours }) Hates(lord.LeaderHero, leader.LeaderHero, 50);
            Hates(leader.LeaderHero, hated.LeaderHero, 50);
            Hates(leader.LeaderHero, neutral.LeaderHero, 49);
            MobileParty[] all = { hater, hated, neutral, brother, kinsman, yours };

            // Only the new setting is on: a lord with a besieged home can be called.
            ModSettings.OneWarAtATime = ModSettings.HelpBesieged = false;
            Settlement home = Fort("Home", Us);
            home.OwnerClan = neutral.LeaderHero.Clan;
            ((MBList<Town>)neutral.LeaderHero.Clan.Fiefs).Add(home.Town);
            home.IsUnderSiege = true;
            True(CallArmy(leader, all, out MBList<MobileParty> called) && called.SequenceEqual(new[] { neutral, brother, kinsman, yours }), $"only the two stay: {called.Count}");
            Equal(2, CaiLog.Lines.Count(l => l.Contains("does not call Lord to his army")), "both are in the log");
            ModSettings.OneWarAtATime = ModSettings.HelpBesieged = true;
            True(CallArmy(leader, all, out called) && !called.Contains(neutral) && !called.Contains(hater) && !called.Contains(hated), "with the older settings his home counts, too");
            home.IsUnderSiege = false;

            ModSettings.LoveAndHatred = false;
            True(CallArmy(leader, all, out called) && called.Count == all.Length, "setting off");
            ModSettings.LoveAndHatred = true;
            Hero before = Us.Leader;
            Us.Leader = leader.LeaderHero;
            True(CallArmy(leader, all, out called) && called.Count == all.Length, "the ruler calls");
            Us.Leader = before;
        });

        Run("army screen: a lord who hates you does not come, unless you rule", () =>
        {
            Drama();
            MobileParty lord = Lord();
            Hero you = Hero.MainHero;
            you.MapFaction = Us;
            Comes(true, lord, "no feelings");
            Hates(you, lord.LeaderHero, 100);
            Comes(true, lord, "you hate him");
            Hates(lord.LeaderHero, you, 50);
            Comes(false, lord, "he hates you");
            lord.ActualClan = lord.LeaderHero.Clan = Clan.PlayerClan;
            Comes(true, lord, "a party of your clan");
            lord.ActualClan = lord.LeaderHero.Clan = new Clan();
            ModSettings.LoveAndHatred = false;
            Comes(true, lord, "setting off");
            ModSettings.LoveAndHatred = true;
            Hero before = Us.Leader;
            Us.Leader = you;
            Comes(true, lord, "you rule");
            Us.Leader = before;
        });

        Run("hearts log: counts the feelings within a realm once a day", () =>
        {
            Drama();
            Hero one = Lord().LeaderHero, two = Lord().LeaderHero, three = Lord().LeaderHero, enemy = Lord(Them).LeaderHero;
            Bonded(one, three, BondType.Spouse);
            (Us.AliveLords, Them.AliveLords) = (new MBList<Hero> { one, two, three }, new MBList<Hero> { enemy });
            Bonded(one, two, BondType.Lover);
            Bonded(two, three, BondType.Friend);
            Bonded(one, enemy, BondType.Lover);
            Hates(three, one, 70);
            Hates(two, one, 49);
            _politics.DailyTick();
            Logged("[hearts] feelings within the realms: lovers 1, couples 1, friends 1, resentments from 50 on 1 (highest 70)");
            Us.AliveLords = Them.AliveLords = new MBList<Hero>();
        });

        Run("siege log: a place that surrenders", () =>
        {
            foreach ((bool surrenders, bool isYours, string word) in new[] { (true, false, "surrendered"), (false, false, "fell"), (true, true, "fell") })
            {
                Reset();
                Settlement place = Fort("Home", Us);
                Besiege(place, Lord(Them));
                MapEvent assault = new() { MapEventSettlement = place, IsSiegeAssault = true, IsPlayerMapEvent = isYours };
                assault.DefenderSide.IsSurrendered = surrenders;
                _watcher.OnMapEventEnded(assault);
                EndSiege(place, isTaken: true);
                Logged($"[siege] Home {word} after 0 h");
                _watcher.DailyTick();
                Logged("nobody 1 (fell 1)");
            }
        });
    }

    private static void ResetPart12()
    {
        ModSettings.LoveAndHatred = true;
        DramalordApi.Connect(null, null);
        DramaQueries.Fails = DramaWorld.Fails = false;
        DramaWorld.Current = null;
        HeartsLog.Clear();
    }

    private static void Drama()
    {
        DramalordApi.Connect(typeof(DramaQueries), typeof(DramaWorld));
        DramaWorld.Current = new DramaWorld();
    }

    private static void Bonded(Hero one, Hero other, BondType type) => DramaWorld.Current.Between(one, other).Type = type;

    private static void Hates(Hero one, Hero other, int resentment) => DramaWorld.Current.Between(one, other).Sides[one] = new Feelings { Resentment = resentment };

    private static void Cares(CaptiveTie expected, Hero lord, Hero captive, string what)
    {
        CaptiveTie tie = Captives.TieOf(lord, captive);
        True(tie == expected, $"{what}: expected {expected}, got {tie}");
    }

    private static void StaysAway(bool expected, Hero lord, Settlement place, string what) => True(Hearts.StaysAwayFrom(lord, place) == expected, $"{what}: {(expected ? "stays away" : "comes")}");

    private static void Comes(bool expected, MobileParty lord, string what)
    {
        _armyModel.Initialize(new FixedArmies { Possible = Array.Empty<MobileParty>(), CanCreate = true });
        bool comes = _armyModel.CheckPartyEligibility(lord, out TextObject why);
        True(comes == expected && (comes ? why == null : why?.ToString() == "Lord hates you"), $"{what}: {comes}, {why}");
    }
}
