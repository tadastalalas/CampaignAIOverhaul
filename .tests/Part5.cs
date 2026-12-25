using System;
using System.Linq;
using CampaignAIImprovements.Behaviors;
using CampaignAIImprovements.Core;
using CampaignAIImprovements.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using VillageStates = TaleWorlds.CampaignSystem.Settlements.Village.VillageStates;

// Part 5: raided villages.
internal static partial class Program
{
    private static RaidWatcher _raids = new();

    private static void RunPart5()
    {
        Run("wish to raid: every factor at its limits", () =>
        {
            float[] byMercy = [1.8f, 1.5f, 1f, 0.5f, 0.3f];
            for (int mercy = -2; mercy <= 2; mercy++) Near(byMercy[mercy + 2], RaidRules.CharacterFactor(mercy), $"mercy {mercy}");

            Near(1f, RaidRules.AngerFactor(false, 100), "friend");
            Near(1f, RaidRules.AngerFactor(false, 0), "stranger");
            Near(1.25f, RaidRules.AngerFactor(false, -25), "relation -25");
            Near(1.5f, RaidRules.AngerFactor(false, -50), "relation -50");
            Near(1.5f, RaidRules.AngerFactor(false, -100), "relation -100");
            Near(1.5f, RaidRules.AngerFactor(true, 100), "fresh grudge");

            foreach (float average in new[] { 300f, 1000f })
            {
                Near(0f, RaidRules.WealthFactor(10f, average), "looted before");
                Near(0f, RaidRules.WealthFactor(average * 0.33f, average), "just under a third");
                Near(0.4f, RaidRules.WealthFactor(average * 0.334f, average), "a third");
                Near(0.7f, RaidRules.WealthFactor(average * 2f / 3f, average), "two thirds");
                Near(1f, RaidRules.WealthFactor(average, average), "average");
                Near(1.15f, RaidRules.WealthFactor(average * 1.5f, average), "one and a half");
                Near(1.3f, RaidRules.WealthFactor(average * 2f, average), "twice");
                Near(1.3f, RaidRules.WealthFactor(average * 9f, average), "very rich");
            }

            Near(1f, RaidRules.WealthFactor(300f, 0f), "no villages at all");
        });

        Run("raid score: character, anger and wealth", () =>
        {
            Settlement place = Raided("Village"), rich = Raided("Rich", 600f), poor = Raided("Poor", 90f);
            Raided("Other", 210f); // average 300
            MobileParty cruel = Raider(place, mercy: -1), neutral = Raider(place), merciful = Raider(place, mercy: 1);
            Near(15f, RaidScore(cruel, place), "cruel");
            Near(10f, RaidScore(neutral, place), "neutral");
            Near(5f, RaidScore(merciful, place), "merciful");
            Near(13f, RaidScore(neutral, rich), "rich village");
            Near(0.1f, RaidScore(cruel, poor), "very poor village");
            Near(10f, SiegeByGame(cruel, place, Army.ArmyTypes.Defender), "defense is not changed");

            neutral.LeaderHero.Relations[place.OwnerClan.Leader] = -50;
            Near(15f, RaidScore(neutral, place), "hates the owner");
            neutral.LeaderHero.Relations.Clear();
            Grudges.AddCapture(neutral.LeaderHero, place.OwnerClan, CampaignTime.Now.ToHours);
            Near(15f, RaidScore(neutral, place), "was captured by the owner");
            Near(13f, RaidScore(neutral, rich), "a grudge is only against that clan");

            cruel.ActualClan = Clan.PlayerClan;
            Near(10f, RaidScore(cruel, place), "a party of your clan");
            MobileParty nobody = Raider(place, mercy: -1);
            nobody.LeaderHero = null;
            Near(10f, RaidScore(nobody, place), "without a leader");
            ModSettings.RaidsFollowCharacter = false;
            Near(10f, RaidScore(merciful, place), "setting off");
            Near(10f, RaidScore(merciful, poor), "setting off, poor village");
        });

        Run("raid score: a raid that is going on is finished", () =>
        {
            Settlement place = Raided("Village"), other = Raided("Other");
            MobileParty cruel = Raider(place, mercy: -1), merciful = Raider(place, mercy: 1);
            cruel.MapEvent = merciful.MapEvent = new MapEvent { MapEventSettlement = place };
            Near(15f, RaidScore(cruel, other), "in a battle that is no raid, other villages count");
            cruel.MapEvent = merciful.MapEvent = new MapEvent { IsRaid = true, MapEventSettlement = place };
            Near(0.1f, RaidScore(cruel, other), "cruel: does not leave for another village");
            Near(0.1f, RaidScore(merciful, other), "merciful: does not leave for another village");
            place.Village.Hearth = 20f;
            Near(15f, RaidScore(cruel, place), "cruel: as eager as when he set out");
            Near(10f, RaidScore(merciful, place), "merciful: not less than the game");
            ModSettings.RaidsFollowCharacter = false;
            Near(10f, RaidScore(cruel, other), "off: like the game");
            ModSettings.RaidsFollowCharacter = true;
            cruel.MapEvent = null;
            Near(0.1f, RaidScore(cruel, place), "nobody starts a new one there");
            Near(15f, RaidScore(cruel, other), "afterwards other villages count again");
        });

        Run("the militia fight and the looting are one raid", () =>
        {
            Settlement place = Raided("Rich", 600f), other = Raided("Poor", 0f);
            MobileParty raider = Raider(place, mercy: -1);
            raider.LeaderHero.Relations[place.OwnerClan.Leader] = -50;
            StartRaid(place, raider);
            Logged("Rich (clan, Us) raided by Lord (Them), cruel, strength 100 | hearths 600, average 300 | mercy -1, relation -50, grudge no | wish x2.93 = character x1.50, anger x1.50, wealth x1.30");
            Wait(5);
            SetState(place, VillageStates.Normal, null);
            _raids.HourlyTick();
            Wait(1);
            StartRaid(place, raider);
            Wait(30);
            place.Village.Hearth = 200f;
            SetState(place, VillageStates.Looted, raider);
            Logged("Rich by Lord: looted after 36 h | hearths 600 -> 200");
            Totals("1 raids: cruel 1", "looted 1, raider beaten 0, left 0, going on 0", "looted by: cruel 1");
        });

        Run("a raider who gives up and one who is beaten", () =>
        {
            Settlement left = Raided("Left"), beaten = Raided("Beaten"), again = Raided("Again"), gone = Raided("Gone");
            MobileParty quitter = Raider(left), loser = Raider(beaten, mercy: 1), first = Raider(again), dead = Raider(gone);
            StartRaid(left, quitter);
            StartRaid(beaten, loser);
            StartRaid(again, first);
            StartRaid(gone, dead);
            Wait(4);
            SetState(left, VillageStates.Normal, null);
            Set(quitter, AiBehavior.PatrolAroundPoint, Town("Home", Them), false);
            EndBattle(left, BattleSideEnum.None);
            Wait(3);
            _raids.HourlyTick();
            Logged("Left by Lord: raider left after 4 h");

            EndBattle(beaten, BattleSideEnum.Defender);
            SetState(beaten, VillageStates.Normal, null);
            Logged("Beaten by Lord: raider beaten after 7 h");

            SetState(again, VillageStates.Normal, null);
            StartRaid(again, Raider(again));
            Logged("Again by Lord: raider left after 7 h");

            SetState(gone, VillageStates.Normal, null);
            dead.IsActive = false;
            _raids.HourlyTick();
            Logged("Gone by Lord: raider beaten after 7 h");
            Totals("5 raids: cruel 0, neutral 4, merciful 1", "looted 0, raider beaten 2, left 2, going on 1");
        });

        Run("raid orders by character, once per order", () =>
        {
            Settlement a = Raided("A"), b = Raided("B"), burnt = Raided("Burnt", 0f);
            MobileParty cruel = Raider(a, mercy: -2), ruler = Raider(a), mine = Raider(a), patrol = Lord(Them);
            Hero before = Them.Leader;
            Them.Leader = ruler.LeaderHero;
            mine.ActualClan = Clan.PlayerClan;
            void Hour() { foreach (MobileParty party in new[] { cruel, ruler, mine, patrol }) _raids.TickPartialHourlyAi(party); }
            Hour();
            Hour();
            Set(cruel, AiBehavior.RaidSettlement, b, false);
            Hour();
            Set(cruel, AiBehavior.PatrolAroundPoint, a, false);
            Hour();
            Set(cruel, AiBehavior.RaidSettlement, burnt, false);
            Hour();
            Them.Leader = before;
            Totals("4 orders to raid: cruel 3, neutral 1, merciful 0; by rulers 1", "never wanted 1");
        });

        Run("bandits and your clan have their own count", () =>
        {
            Settlement a = Raided("A"), b = Raided("B");
            MobileParty bandits = new() { Name = "Looters", IsBandit = true, IsLordParty = false, MapFaction = Them };
            MobileParty mine = Raider(b);
            mine.ActualClan = Clan.PlayerClan;
            StartRaid(a, bandits);
            StartRaid(b, mine);
            Logged("raided by Looters (Them), bandits");
            True(!CaiLog.Lines.Any(l => l.Contains("wish x") && l.Contains("[raid] ")), "no wish for them");
            Totals("your clan 1, bandits 1");
        });

        Run("armies close to a raid and what holds them back", () =>
        {
            (string Answer, Action<MobileParty, MobileParty> Setup)[] cases =
            [
                ("attacks the raider", (army, raider) => { army.ShortTermBehavior = AiBehavior.EngageParty; army.ShortTermTargetParty = raider; }),
                ("attacks the raider", (army, raider) => army.MapEvent = raider.MapEvent = new MapEvent()),
                ("free but goes past", (_, _) => { }),
                ("free but goes past", (army, _) => Set(army, AiBehavior.BesiegeSettlement, Town("Far", Them), false)),
                ("does not decide for himself", (army, _) => army.ActualClan = Clan.PlayerClan),
                ("does not decide for himself", (army, _) => army.Ai.DoNotMakeNewDecisions = true),
                ("in another battle", (army, _) => army.MapEvent = new MapEvent()),
                ("in a besieged place", (army, _) => army.CurrentSettlement = new Settlement { IsFortification = true, IsUnderSiege = true }),
                ("besieges", (army, _) => army.BesiegedSettlement = Town("Walls", Them)),
                ("still gathering", (army, _) => army.Army.Waiting = true),
                ("relieves a siege", (army, _) => Set(army, AiBehavior.DefendSettlement, new Settlement { IsFortification = true, IsUnderSiege = true }, false)),
                ("follows another party", (army, _) => army.DefaultBehavior = AiBehavior.GoAroundParty),
                ("chases somebody else", (army, _) => { army.ShortTermBehavior = AiBehavior.EngageParty; army.ShortTermTargetParty = Lord(Them); }),
                ("flees", (army, _) => army.ShortTermBehavior = AiBehavior.FleeToPoint),
                ("rests", (army, _) => army.Ai.IsDisabled = true),
                ("the game forbids it", (_, _) => Campaign.Current.Models.MobilePartyAIModel.IsAttackAllowed = false),
                ("too weak", (_, raider) => raider.MemberRoster.AddToCounts(CharacterObject.Recruit, 67)), // 200 against 167
                ("too weak", (_, raider) => Lord(Them).Position = new CampaignVec2(6f, 0f)), // 200 against 100 + 100
                ("free but goes past", (_, raider) => Lord(Them).Position = new CampaignVec2(7f, 0f)),
            ];
            foreach ((string answer, Action<MobileParty, MobileParty> setup) in cases)
            {
                Reset();
                Settlement place = Raided("Village");
                MobileParty raider = Raider(place), army = Marching(2.5f);
                setup(army, raider);
                StartRaid(place, raider);
                SetState(place, VillageStates.Looted, raider);
                Logged($"was 2.5 h away | {answer} |");
                Totals($"{answer} 1");
            }
        });

        Run("an army counts once per raid, with the best it did", () =>
        {
            Settlement place = Raided("Village");
            MobileParty raider = Raider(place), army = Marching(2f);
            Marching(3.1f);
            MobileParty byAir = Marching(1f);
            byAir.Position = new CampaignVec2(11f, 0f); // 3.3 h in a straight line
            army.Army.Waiting = true;
            StartRaid(place, raider);
            _raids.HourlyTick();
            army.Army.Waiting = false;
            army.ExtraWay += HourOfMarch / 2f;
            _raids.HourlyTick();
            army.Army.Waiting = true;
            army.ExtraWay -= HourOfMarch;
            _raids.HourlyTick();
            SetState(place, VillageStates.Looted, raider);
            Logged("armies of the realm within 3 h: 1");
            Logged("was 2.5 h away | free but goes past | strength 200 against 100");
            Totals("within 3 h: 1, an army was free but none attacked 1", "free but goes past 1", "still gathering 0");
        });

        Run("an army that comes and wins within the same hour", () =>
        {
            Settlement place = Raided("Village");
            MobileParty raider = Raider(place), army = Marching(5f), other = Marching(5f);
            StartRaid(place, raider);
            _raids.HourlyTick();
            army.ExtraWay = other.ExtraWay = -PlaceDistance;
            army.MapEvent = new MapEvent { IsRaid = true, MapEventSettlement = place, WinningSide = BattleSideEnum.Defender };
            raider.MemberRoster.AddToCounts(CharacterObject.Recruit, -100);
            raider.IsActive = false;
            _raids.OnMapEventEnded(army.MapEvent);
            Logged("attacks the raider | strength 200 against 100");
            Totals("raider beaten 1", "within 3 h: 1, an army was free but none attacked 0", "attacks the raider 1");
        });

        Run("a raid that was going on when the game was saved", () =>
        {
            Settlement place = Raided("Village"), quiet = Raided("Quiet");
            MobileParty raider = Raider(place);
            place.Village.VillageState = VillageStates.BeingRaided;
            place.Party.PlaceEvent = new MapEvent { IsRaid = true, MapEventSettlement = place, AttackerSide = new MapEventSide { LeaderParty = raider.Party } };
            _raids.OnSessionStart(new CampaignGameStarter());
            Logged("already going on when loaded");
            Wait(10);
            SetState(place, VillageStates.Looted, raider);
            Logged("looted after more than 10 h");
            Totals("1 raids", "looted 1");
        });

        Run("the log off: nothing starts, but an open raid still ends", () =>
        {
            Settlement place = Raided("Village"), later = Raided("Later");
            MobileParty raider = Raider(place), other = Raider(later);
            StartRaid(place, raider);
            ModSettings.LoggingEnabled = false;
            StartRaid(later, other);
            _raids.TickPartialHourlyAi(raider);
            SetState(place, VillageStates.Looted, raider);
            ModSettings.LoggingEnabled = true;
            Totals("0 orders to raid", "1 raids", "looted 1", "going on 0");
        });
    }

    private static Settlement Raided(string name, float hearths = 300f)
    {
        Settlement place = Village(name);
        place.OwnerClan.Leader = new Hero { Name = "Owner", Clan = place.OwnerClan, MapFaction = Us };
        place.Village.Settlement = place;
        place.Village.Hearth = hearths;
        place.Distance = PlaceDistance;
        ((MBList<Village>)TaleWorlds.CampaignSystem.Settlements.Village.All).Add(place.Village);
        return place;
    }

    private static MobileParty Raider(Settlement place, int mercy = 0)
    {
        MobileParty raider = Lord(Them);
        raider.Position = default;
        raider.LeaderHero.Mercy = mercy;
        Set(raider, AiBehavior.RaidSettlement, place, false);
        return raider;
    }

    // An army of our realm with 200 men, this many hours of march away.
    private static MobileParty Marching(float hours)
    {
        MobileParty army = ArmyOf(At(hours), Lord());
        ((MBList<Army>)Us.Armies).Add(army.Army);
        return army;
    }

    private static float RaidScore(MobileParty raider, Settlement place) => SiegeByGame(raider, place, Army.ArmyTypes.Raider);

    private static void StartRaid(Settlement place, MobileParty raider) => SetState(place, VillageStates.BeingRaided, raider);

    private static void SetState(Settlement place, VillageStates state, MobileParty raider)
    {
        VillageStates before = place.Village.VillageState;
        place.Village.VillageState = state;
        _raids.OnVillageStateChanged(place.Village, before, state, raider);
    }

    private static void EndBattle(Settlement place, BattleSideEnum winner) =>
        _raids.OnMapEventEnded(new MapEvent { IsRaid = true, MapEventSettlement = place, WinningSide = winner });

    private static void Totals(params string[] texts)
    {
        _raids.DailyTick();
        string line = CaiLog.Lines.Last();
        foreach (string text in texts) True(line.Contains(text), $"no '{text}' in: {line}");
    }

    private static void ResetPart5()
    {
        ModSettings.RaidsFollowCharacter = true;
        Raids.Clear();
        TaleWorlds.CampaignSystem.Settlements.Village.All = new MBList<Village>();
        ((MBList<Army>)Us.Armies).Clear();
        Campaign.Current.Models.MobilePartyAIModel = new MobilePartyAIModel();
        _raids = new RaidWatcher();
    }
}
