using CampaignAIImprovements.Behaviors;
using CampaignAIImprovements.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

// Part 6: the reason in the tooltip.
internal static partial class Program
{
    private static void RunPart6()
    {
        Run("reason of a siege: captive, revenge, main enemy", () =>
        {
            Settlement place = TwoEnemies(2000f).Theirs;
            MobileParty army = Marching(5f);
            Think(army, Siege(place, 10f));
            WarPlans.Clear();
            Why(army, ReasonKind.None, "no war plan yet");

            True(WarPlans.PlanOf(Us).MainEnemy == Them, "main enemy Them");
            Why(army, ReasonKind.MainEnemy, "main enemy");
            True(Reason(army).Realm == Them, "names the main enemy");
            ModSettings.OneWarAtATime = false;
            Why(army, ReasonKind.None, "one war at a time off");
            ModSettings.OneWarAtATime = true;

            Grudges.AddCapture(army.LeaderHero, place.OwnerClan, CampaignTime.Hour);
            Why(army, ReasonKind.Revenge, "revenge");
            True(Reason(army).Clan == place.OwnerClan, "names the clan");
            ModSettings.TakeRevenge = false;
            Why(army, ReasonKind.MainEnemy, "revenge off");

            Hero captive = Captured(place.Party);
            Wait(48);
            Why(army, ReasonKind.CaptiveThere, "captive");
            True(Reason(army).Hero == captive, "names the captive");
            ModSettings.TakeRevenge = true;
            Why(army, ReasonKind.CaptiveThere, "as strong as revenge");
            army.LeaderHero.Mercy = -2;
            Why(army, ReasonKind.Revenge, "a cruel lord cares more about revenge");
            ModSettings.TakeRevenge = ModSettings.FreeCaptives = false;
            Why(army, ReasonKind.MainEnemy, "both off");
        });

        Run("reason of a chase: captive or revenge, never a friendly party", () =>
        {
            MobileParty lord = Lord(), enemy = Lord(Them), other = Lord(Them);
            Order(lord, enemy);
            Why(lord, ReasonKind.None, "just an enemy");

            Hero captive = Captured(enemy);
            Wait(48);
            Why(lord, ReasonKind.None, "just any lord of the realm");
            captive.Clan = lord.LeaderHero.Clan;
            Why(lord, ReasonKind.CaptiveWithThem, "relative");
            True(Reason(lord).Hero == captive, "names the captive");

            Grudges.AddCapture(lord.LeaderHero, other.LeaderHero.Clan, CampaignTime.Hour);
            Order(lord, other);
            Why(lord, ReasonKind.Revenge, "revenge");
            lord.ShortTermBehavior = AiBehavior.EngageParty;
            lord.ShortTermTargetParty = other;
            Why(lord, ReasonKind.Revenge, "attacks him");
            lord.ShortTermTargetParty = enemy;
            Why(lord, ReasonKind.None, "attacks somebody else on the way");

            lord.ShortTermBehavior = AiBehavior.Hold;
            other.MapFaction = Us;
            Why(lord, ReasonKind.None, "follows a friendly army");
        });

        Run("reason of a raid: the strongest factor, then the war plan", () =>
        {
            Hero.MainHero.MapFaction = Them; // you are on the side of the raider
            Settlement place = Raided("Village"), rich = Raided("Rich", 600f);
            Raided("Poor", 90f);
            Raided("Other", 210f); // average 300
            MobileParty raider = Raider(place);
            GiveOrder(raider, AiBehavior.RaidSettlement, place);
            ModSettings.OneWarAtATime = false;
            Why(raider, ReasonKind.None, "average village, average lord");

            raider.LeaderHero.Relations[place.OwnerClan.Leader] = -5;
            Why(raider, ReasonKind.None, "a bit of dislike is no reason");
            raider.LeaderHero.Relations[place.OwnerClan.Leader] = -30;
            Why(raider, ReasonKind.BadRelations, "relation -30");
            True(Reason(raider).Hero == place.OwnerClan.Leader, "names the owner");
            raider.LeaderHero.Mercy = -1;
            Why(raider, ReasonKind.CruelCharacter, "cruel counts more than -30");
            Grudges.AddRaid(raider.LeaderHero.Clan, place.OwnerClan, CampaignTime.Hour);
            Why(raider, ReasonKind.Revenge, "fresh grudge");

            raider.LeaderHero.Mercy = 0;
            GiveOrder(raider, AiBehavior.RaidSettlement, rich);
            Why(raider, ReasonKind.RichVillage, "rich");
            ModSettings.RaidsFollowCharacter = false;
            Why(raider, ReasonKind.None, "raids follow character off");
        });

        Run("reason of a defense: own place, enough help", () =>
        {
            Settlement place = Fort("Fort", Us), own = Fort("Own", Us), village = Village("Village");
            MobileParty lord = At(5f), friend = At(5f);
            own.OwnerClan = village.OwnerClan = lord.LeaderHero.Clan;
            foreach (Settlement one in new[] { place, own, village }) one.GatePosition = default;

            GiveOrder(lord, AiBehavior.DefendSettlement, own);
            Why(lord, ReasonKind.None, "the danger is over");
            Besiege(own, Lord(Them));
            Why(lord, ReasonKind.OwnPlaceInDanger, "own castle");
            GiveOrder(lord, AiBehavior.DefendSettlement, village);
            Why(lord, ReasonKind.None, "own village, no raid");
            village.IsUnderRaid = true;
            Why(lord, ReasonKind.OwnPlaceInDanger, "own village");

            GiveOrder(lord, AiBehavior.DefendSettlement, place);
            Besiege(place, Lord(Them));
            Why(lord, ReasonKind.EnoughHelp, "enough");
            ModSettings.HelpBesieged = false;
            Why(lord, ReasonKind.None, "help off");
            ModSettings.HelpBesieged = true;
            place.SiegeEvent.BesiegerCamp.LeaderParty.MemberRoster.AddToCounts(CharacterObject.Recruit, 2000);
            Why(lord, ReasonKind.None, "too few");
            lord.ExtraLandStrength = 5000f;
            Why(lord, ReasonKind.EnoughHelp, "the strength of the score counts");

            // First look in this hour, then the friend is far away: the lords must not go by what the tooltip saw.
            Wait(1);
            Why(lord, ReasonKind.EnoughHelp, "looked at first");
            friend.ExtraWay = 1000f * HourOfMarch;
            Equal(1, Seen(place).LordsOnTheirWay + Seen(place).LordsWhoCouldCome, "only the lord himself");
        });

        Run("reason of a visit: recovery, new castle, next goal", () =>
        {
            Settlement shop = Town("Shop"), place = Dungeon("Target");
            MobileParty lord = Lord();
            Think(lord, Visit(shop, 5f));
            Why(lord, ReasonKind.None, "shopping");
            SetMen(lord, 30);
            Wait(6);
            Think(lord, Visit(shop, 5f), Siege(place, 1f));
            Why(lord, ReasonKind.Recovering, "beaten");

            MobileParty army = Marching(5f);
            army.Army.Waiting = false;
            Think(army, Siege(place, 10f));
            foreach (MobileParty party in army.Army.Parties) party.Food = 10f; // two days
            Wait(6);
            Think(army, Siege(place, 10f), Visit(shop, 12f));
            Is(army, AiBehavior.GoToSettlement, shop);
            Why(army, ReasonKind.NextGoal, "buys food first");
            True(Reason(army).Place == place, "names the next goal");
            place.MapFaction = Us;
            Why(army, ReasonKind.None, "the goal is reached by others");

            ModSettings.SecureCastles = true;
            Settlement castle = Fort("New castle");
            MobileParty winner = Besiegers(castle);
            Capture(castle, winner);
            Why(winner, ReasonKind.Securing, "stays");
        });

        Run("reasons are only told for your side, and only when they fit", () =>
        {
            Settlement place = Dungeon("Dungeon");
            MobileParty army = Marching(5f), member = army.Army.Parties[1];
            Think(army, Siege(place, 10f));
            Captured(place.Party);
            Wait(48);
            Why(army, ReasonKind.CaptiveThere, "your realm");
            Why(member, ReasonKind.CaptiveThere, "marches with the army");

            Hero.MainHero.MapFaction = Allies;
            Why(army, ReasonKind.None, "another realm");
            Allies.Friends.Add(Us);
            Why(army, ReasonKind.CaptiveThere, "ally");
            Hero.MainHero.MapFaction = Them;
            Why(army, ReasonKind.None, "enemy");
            Hero.MainHero.MapFaction = null;
            Why(army, ReasonKind.None, "no realm");
            Hero.MainHero.MapFaction = Us;

            army.ShortTermBehavior = AiBehavior.FleeToPoint;
            Why(army, ReasonKind.None, "flees");
            army.ShortTermBehavior = AiBehavior.Hold;
            army.MapEvent = new MapEvent();
            Why(army, ReasonKind.None, "in a battle on the way");
            army.MapEvent = new MapEvent { MapEventSettlement = place };
            Why(army, ReasonKind.CaptiveThere, "assault");
            army.MapEvent = null;

            Why(Lord(), ReasonKind.None, "a lord nobody has asked yet");
            ThinkDirected(army, Siege(place, 10f));
            Why(army, ReasonKind.None, "another mod leads");
            Think(army, Siege(place, 10f));
            army.LeaderHero.Clan = Clan.PlayerClan;
            Why(army, ReasonKind.None, "your clan");
        });

        Run("looking at a lord changes nothing", () =>
        {
            Settlement place = TwoEnemies(2000f).Theirs;
            MobileParty army = Marching(5f);
            Think(army, Siege(place, 10f));
            double next = WarPlans.PlanOf(Us).NextHour;
            Wait(500);
            Why(army, ReasonKind.MainEnemy, "old plan");
            WarPlan plan = WarPlans.PlanOf(Us); // thinks again only now
            True(plan.NextHour > next + 400, "the plan was still old");
            Is(army, AiBehavior.BesiegeSettlement, place);
        });
    }

    private static LordReason Reason(MobileParty party) => GoalKeeper.Current.ReasonOf(party);

    private static void Why(MobileParty party, ReasonKind expected, string what)
    {
        ReasonKind actual = Reason(party).Kind;
        True(actual == expected, $"{what}: expected {expected}, got {actual}");
    }

    private static void GiveOrder(MobileParty lord, AiBehavior behavior, Settlement place)
    {
        Think(lord, Option(behavior, place, 10f));
        Set(lord, behavior, place, false);
    }

    private static void Order(MobileParty lord, MobileParty enemy)
    {
        Think(lord, Chase(enemy, 10f));
        Set(lord, AiBehavior.GoAroundParty, null, false);
        lord.TargetParty = enemy;
    }

    private static void ResetPart6()
    {
        ModSettings.ShowReasons = true;
        Hero.MainHero.MapFaction = Us;
        Allies.Friends.Clear();
    }
}
