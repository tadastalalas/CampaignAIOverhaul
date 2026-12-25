using System;
using System.Linq;
using CampaignAIImprovements.Behaviors;
using CampaignAIImprovements.Core;
using CampaignAIImprovements.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

// Part 9: new lord parties start with few men in a place of their own, mercenaries in service hire their own troops.
internal static partial class Program
{
    private static ReturnKeeper _returns;
    private static readonly CharacterObject Low = new() { Name = "low", Tier = 1, TroopWage = 2 }, Better = new() { Name = "better", Tier = 2, TroopWage = 3 };
    private static readonly CharacterObject Elite = new() { Name = "elite", Tier = 5, TroopWage = 12 }, Guard = new() { Name = "guard", Tier = 4, TroopWage = 8 };
    private static readonly CharacterObject Volunteer = new() { Name = "volunteer", Tier = 1, TroopWage = 2 };

    private static void RunPart9()
    {
        Run("return: the number of men", () =>
        {
            for (int tier = 0; tier <= 12; tier++)
            {
                for (float luck = 0f; luck <= 1f; luck += 0.05f) True(ReturnRules.MenFor(tier, luck) is >= 7 and <= 20, $"tier {tier}, luck {luck:0.00}: {ReturnRules.MenFor(tier, luck)}");
            }

            True(ReturnRules.MenFor(0, 0f) == 7 && ReturnRules.MenFor(0, 0.99f) == 11, "tier 0");
            True(ReturnRules.MenFor(3, 0f) == 12 && ReturnRules.MenFor(6, 0f) == 16 && ReturnRules.MenFor(6, 1f) == 20, "tiers 3 and 6");
        });

        Run("return: garrison, free men and grain", () =>
        {
            foreach ((int healthy, int wanted, int men) in new[] { (0, 12, 0), (60, 12, 0), (61, 12, 1), (65, 12, 5), (70, 12, 7), (100, 12, 10), (200, 12, 12), (300, 0, 0) })
                True(ReturnRules.FromGarrison(healthy, wanted) == men, $"{healthy} healthy, {wanted} wanted: {ReturnRules.FromGarrison(healthy, wanted)}");
            True(ReturnRules.FromHousehold(0) == 7 && ReturnRules.FromHousehold(5) == 2 && ReturnRules.FromHousehold(7) == 0 && ReturnRules.FromHousehold(15) == 0, "free men fill up to 7");
            True(ReturnRules.BetterMen(7) == 2 && ReturnRules.BetterMen(1) == 0 && ReturnRules.BetterMen(20) == 5, "better men");
            True(ReturnRules.GrainFor(170, 10f) == 13 && ReturnRules.GrainFor(0, 10f) == 5, "grain");
        });

        Run("return: he takes men of his clan's garrison and stands inside", () =>
        {
            MobileParty lord = Returning();
            Settlement far = Home(lord, "far", 90f, 200), home = Home(lord, "home", 10f, 200);
            home.Town.GarrisonParty.MemberRoster.AddToCounts(Guard, 40, false, 40);
            Returns.Start(lord);
            Few(lord, 12);
            True(home.Town.GarrisonParty.MemberRoster.TotalManCount == 228 && home.Town.GarrisonParty.MemberRoster.TotalWounded == 40, "12 healthy men less");
            True(far.Town.GarrisonParty.MemberRoster.TotalManCount == 200, "the other garrison is untouched");
            True(lord.CurrentSettlement == home && lord.DefaultBehavior == AiBehavior.Hold && lord.TargetSettlement == null && lord.Ai.RethinkAtNextHourlyTick, "he waits inside");
            True(lord.PaymentLimit == 10000 && _payLimitInside == 0, "no pay while he enters, then as before");
            True(lord.MemberRoster.NumberOf(lord.LeaderHero.CharacterObject) == 1, "the lord is still there");
            True(lord.ItemRoster.GetItemNumber(DefaultItems.Grain) == 13, "grain he can carry");
            True(lord.LeaderHero.Gold == 60000, "his own men cost nothing");
            True(CaiLog.Lines.Any(l => l.StartsWith("[return]")), "log");
        });

        Run("return: a mix from the garrison", () =>
        {
            int best = 0;
            for (int i = 0; i < 40; i++)
            {
                MobileParty lord = Returning();
                Settlement home = Home(lord, "home", 10f, 100);
                home.Town.GarrisonParty.MemberRoster.AddToCounts(Guard, 100);
                Returns.Start(lord);
                best += lord.MemberRoster.NumberOf(Guard);
            }

            True(best is > 170 and < 310, $"{best} of 480 are guards");
        });

        Run("return: a small garrison, then volunteers", () =>
        {
            MobileParty lord = Returning();
            Settlement home = Home(lord, "home", 10f, 63);
            Settlement village = Bound(home, "village", Us);
            Settlement burnt = Bound(home, "burnt", Us);
            burnt.Village.VillageState = TaleWorlds.CampaignSystem.Settlements.Village.VillageStates.Looted;
            Hero first = Notable(village, 6), second = Notable(village, 6), third = Notable(burnt, 6);
            Returns.Start(lord);
            Few(lord, 12);
            True(home.Town.GarrisonParty.MemberRoster.TotalManCount == 60, "60 men stay");
            True(lord.MemberRoster.NumberOf(Volunteer) == 9 && lord.LeaderHero.Gold == 60000 - 9 * 20, "9 volunteers, all paid");
            True(Left(first) == 1 && Left(second) == 2 && Left(third) == 6, "taken from both notables in turn, not from the burnt village");
            True(CampaignEventDispatcher.Instance.MenRecruited == 9, "the game hears of them, once they are in the party");
        });

        Run("return: volunteers only by rank and for the full price", () =>
        {
            Campaign.Current.Models.VolunteerModel.SlotsOpen = 2;
            MobileParty lord = Returning();
            Notable(Bound(Home(lord, "home", 10f, 0), "village", Us), 6);
            Returns.Start(lord);
            Few(lord, 7);
            True(lord.MemberRoster.NumberOf(Volunteer) == 2, "two slots are open to him");

            MobileParty poor = Returning();
            Hero notable = Notable(Bound(Home(poor, "home", 10f, 0), "village", Us), 6);
            poor.LeaderHero.Gold = 20;
            Returns.Start(poor);
            Few(poor, 7);
            True(poor.MemberRoster.NumberOf(Volunteer) == 0 && poor.LeaderHero.Gold == 20 && Left(notable) == 6, "no gold, no volunteers");
            True(poor.MemberRoster.NumberOf(Low) == 5 && poor.MemberRoster.NumberOf(Better) == 2 && poor.MemberRoster.NumberOf(Elite) == 0, "free men: the lowest, two better, no elite");
        });

        Run("return: where he starts", () =>
        {
            // His own castle is besieged: the closest town or village of the realm. Castles of others do not count.
            MobileParty lord = Returning();
            Settlement home = Home(lord, "home", 5f, 200);
            home.IsUnderSiege = true;
            Settlement castle = Place(Us, "castle", 10f, true), village = Place(Us, "village", 20f), town = Place(Us, "town", 30f, true);
            castle.IsCastle = true;
            Returns.Start(lord);
            Few(lord, 7);
            True(home.Town.GarrisonParty.MemberRoster.TotalManCount == 200, "the besieged garrison stays");
            True(lord.CurrentSettlement == null && _entered == village && lord.Position.Distance(village.GatePosition) == 0f, "at the gate of the village, not inside");
            True(lord.PaymentLimit == 10000 && lord.DefaultBehavior == AiBehavior.Hold, "he waits there");

            village.IsUnderRaid = true;
            True(StartOf(Returning()) == town, "a village under raid");
            town.Party.PlaceEvent = new MapEvent();
            True(StartOf(Returning()) == null, "a battle at the town");

            // Nowhere to go: he stays, with few men.
            MobileParty lost = Returning();
            Returns.Start(lost);
            Few(lost, 7);
            True(lost.CurrentSettlement == null && lost.Position.Distance(new CampaignVec2(0f, 0f)) == 0f, "he stays where he is");
            town.Party.PlaceEvent = null;
            MobileParty sailor = Returning();
            sailor.IsCurrentlyAtSea = true;
            True(StartOf(sailor) == null, "at sea");
            Few(sailor, 7);
        });

        Run("return: minor clans bring their own troops", () =>
        {
            MobileParty lord = Returning();
            lord.ActualClan.IsMinorFaction = true;
            Settlement home = Home(lord, "home", 10f, 200);
            Hero notable = Notable(home, 6);
            Returns.Start(lord);
            Few(lord, 12);
            True(home.Town.GarrisonParty.MemberRoster.TotalManCount == 200 && Left(notable) == 6 && lord.LeaderHero.Gold == 60000, "no garrison, no volunteers");
            True(lord.MemberRoster.NumberOf(Low) == 9 && lord.MemberRoster.NumberOf(Better) == 3, "mostly the lowest troop");

            // In nobody's service: the closest place he is not at war with.
            MobileParty free = Returning();
            free.ActualClan.IsMinorFaction = true;
            free.ActualClan.Kingdom = null;
            free.MapFaction = new Kingdom();
            Settlement hostile = Place(Them, "hostile", 1f, true), friendly = Place(Us, "friendly", 50f, true);
            Them.Enemies.Add(free.MapFaction);
            ((MBList<Settlement>)Settlement.All).AddRange(new[] { friendly, hostile });
            True(StartOf(free) == friendly, "not in the hostile town");
            Them.Enemies.Remove(free.MapFaction);
        });

        Run("return: who is left alone", () =>
        {
            ModSettings.ReturnWithFewMen = false;
            Untouched(Returning(), "switched off");
            ModSettings.ReturnWithFewMen = true;
            MobileParty yours = Returning();
            yours.LeaderHero.Clan = yours.ActualClan = Clan.PlayerClan;
            Untouched(yours, "your clan");
            MobileParty rebel = Returning();
            rebel.ActualClan.IsRebelClan = true;
            Untouched(rebel, "rebels");
            MobileParty quest = Returning();
            quest.IsCurrentlyUsedByAQuest = true;
            Untouched(quest, "a quest");
            Returns.Start(null);
        });

        Run("return: an error keeps the pay limit and the men", () =>
        {
            MobileParty lord = Returning();
            Home(lord, "home", 10f, 200);
            EnterSettlementAction.Entered = (_, _) => throw new InvalidOperationException("test");
            Returns.Start(lord);
            Few(lord, 12);
            True(lord.PaymentLimit == 10000, "pay limit");
            True(CaiLog.Errors.Count == 1, "one error in the log");
            CaiLog.Errors.Clear();
            Untouched(Returning(), "after an error the game does it");
        });

        Run("return: heirs and new companies", () =>
        {
            MobileParty heir = Returning();
            Settlement home = Home(heir, "home", 10f, 200);
            _returns.OnMobilePartyCreated(heir);
            True(heir.MemberRoster.TotalRegulars == 100, "not before he is head of the clan");
            _returns.OnClanLeaderChanged(new Hero(), heir.LeaderHero);
            Few(heir, 12);
            True(heir.CurrentSettlement == home && home.Town.GarrisonParty.MemberRoster.TotalManCount == 188, "like a returning lord");
            Returns.Start(heir);
            True(home.Town.GarrisonParty.MemberRoster.TotalManCount == 188, "only once");

            MobileParty older = Returning();
            _returns.OnMobilePartyCreated(older);
            Wait(1);
            _returns.OnClanLeaderChanged(new Hero(), older.LeaderHero);
            True(older.MemberRoster.TotalRegulars == 100, "he had his party before");

            MobileParty company = Returning();
            company.ActualClan.IsMinorFaction = true;
            company.ActualClan.StringId = "boars";
            company.StringId = $"boars_{company.LeaderHero.StringId}_812_party_1";
            Place(Us, "town", 5f, true);
            Campaign.Current.GameStarted = false;
            _returns.OnMobilePartyCreated(company);
            True(company.MemberRoster.TotalRegulars == 100, "not at the start of a campaign");
            Campaign.Current.GameStarted = true;
            _returns.OnMobilePartyCreated(company);
            Few(company, 12);
            True(company.CurrentSettlement == null && company.Position.Distance(new CampaignVec2(0f, 0f)) == 0f, "it stays where it was put");

            MobileParty other = Returning();
            other.ActualClan.IsMinorFaction = true;
            other.StringId = other.LeaderHero.StringId;
            _returns.OnMobilePartyCreated(other);
            True(other.MemberRoster.TotalRegulars == 100, "other minor clans come through the patch");
        });

        Run("recruiters: chance and number", () =>
        {
            Near(0.9f, ReturnRules.HireChance(10, 100, 1001), "nearly empty and rich enough");
            Near(0.45f, ReturnRules.HireChance(10, 100, 250), "a quarter of the gold");
            Near(0.2f, ReturnRules.HireChance(80, 100, 7001), "nearly full");
            Near(0.5f, ReturnRules.HireChance(50, 100, 4001), "half full");
            Near(0f, ReturnRules.HireChance(100, 100, 90000), "full");
            Near(0f, ReturnRules.HireChance(10, 100, 0), "no gold");
            True(ReturnRules.MenToHire(7, 5, 1000, 2, 1000, 20) == 5, "room");
            True(ReturnRules.MenToHire(7, 50, 9, 2, 1000, 20) == 4, "pay");
            True(ReturnRules.MenToHire(7, 50, 1000, 2, 59, 20) == 2, "gold");
            True(ReturnRules.MenToHire(7, 50, -3, 2, 1000, 20) == 0, "over the pay limit");
        });

        Run("recruiters: once a day, in towns, only in service", () =>
        {
            Settlement town = Place(Us, "town", 5f, true);
            MobileParty lord = Mercenary();
            _returns.OnSettlementEntered(lord, town, lord.LeaderHero);
            int hired = lord.MemberRoster.NumberOf(Low);
            True(hired is >= 3 and <= 7 && lord.LeaderHero.Gold == 60000 - hired * 20, $"{hired} men, paid");
            True(CampaignEventDispatcher.Instance.MenRecruited == hired, "the game hears of them");
            Wait(23);
            _returns.OnSettlementEntered(lord, town, lord.LeaderHero);
            True(lord.MemberRoster.NumberOf(Low) == hired, "not twice a day");
            Wait(1);
            _returns.OnSettlementEntered(lord, town, lord.LeaderHero);
            True(lord.MemberRoster.NumberOf(Low) > hired, "the next day");

            Refused(town, "switched off", _ => ModSettings.HireOwnTroops = false);
            ModSettings.HireOwnTroops = true;
            Refused(Place(Us, "village", 5f), "a village", _ => { });
            Refused(town, "in nobody's service", p => p.ActualClan.Kingdom = null);
            Refused(town, "a noble clan", p => p.ActualClan.IsMinorFaction = false);
            Refused(town, "your clan", p => p.LeaderHero.Clan = p.ActualClan = Clan.PlayerClan);
            Refused(town, "above his pay limit", p => p.PaymentLimit = 10);
            Refused(town, "full", p => p.Party.PartySizeLimit = 30);
            Refused(town, "cannot pay one man", p => p.LeaderHero.Gold = 19);
            MBRandom.Fixed = 0.99f;
            Refused(town, "bad luck", _ => { });
        });
    }

    private static Settlement _entered;
    private static int _payLimitInside;

    private static void ResetPart9()
    {
        ModSettings.ReturnWithFewMen = ModSettings.HireOwnTroops = true;
        Returns.Clear();
        _returns = new ReturnKeeper();
        _entered = null;
        _payLimitInside = -1;
        MBRandom.Dice = new Random(1);
        MBRandom.Fixed = 0f;
        Settlement.All = new MBList<Settlement>();
        Us.Settlements = new MBList<Settlement>();
        Campaign.Current.GameStarted = true;
        Campaign.Current.Models.VolunteerModel.SlotsOpen = 6;
        CampaignEventDispatcher.Instance.MenRecruited = 0;
        Action<MobileParty, Settlement> before = EnterSettlementAction.Entered;
        EnterSettlementAction.Entered = (party, place) =>
        {
            _entered = place;
            _payLimitInside = party.PaymentLimit;
            before(party, place);
            _returns.OnSettlementEntered(party, place, party.LeaderHero);
        };
    }

    // A noble lord of tier 3 with the 100 men of the game and 25 grain. Without luck he gets 12.
    private static MobileParty Returning()
    {
        MobileParty party = Lord();
        party.ActualClan.Tier = 3;
        party.ActualClan.Kingdom = Us;
        party.ActualClan.BasicTroop = Low;
        party.ActualClan.DefaultPartyTemplate = new PartyTemplateObject();
        foreach (CharacterObject troop in new[] { Elite, Better, Low, Guard }) party.ActualClan.DefaultPartyTemplate.Stacks.Add(new PartyTemplateStack { Character = troop, MinValue = 1, MaxValue = 9 });
        party.LeaderHero.CharacterObject = new CharacterObject { Name = "lord", IsHero = true };
        party.LeaderHero.PartyBelongedTo = party;
        party.MemberRoster.AddToCounts(party.LeaderHero.CharacterObject, 1);
        party.ItemRoster.AddToCounts(DefaultItems.Grain, 25);
        return party;
    }

    private static MobileParty Mercenary()
    {
        MobileParty party = Returning();
        party.ActualClan.IsMinorFaction = true;
        party.StringId = "mercenary_" + party.LeaderHero.StringId;
        party.MemberRoster.AddToCounts(CharacterObject.Recruit, -70);
        return party;
    }

    private static Settlement Place(Kingdom owner, string name, float x, bool isTown = false)
    {
        Settlement place = isTown ? Town(name, owner) : Village(name, owner);
        place.GatePosition = new CampaignVec2(x, 0f);
        if (isTown) place.Town = new Town { Settlement = place };
        if (owner == Us) ((MBList<Settlement>)Us.Settlements).Add(place);
        return place;
    }

    private static Settlement Home(MobileParty lord, string name, float x, int garrison)
    {
        Settlement place = Place(Us, name, x, true);
        place.OwnerClan = lord.ActualClan;
        ((MBList<Town>)lord.ActualClan.Fiefs).Add(place.Town);
        place.Town.GarrisonParty = new MobileParty { IsGarrison = true, IsLordParty = false };
        place.Town.GarrisonParty.MemberRoster.AddToCounts(CharacterObject.Recruit, garrison - 100);
        return place;
    }

    private static Settlement Bound(Settlement town, string name, Kingdom owner)
    {
        Settlement village = Village(name, owner);
        village.Village.Settlement = village;
        town.Town.Villages.Add(village.Village);
        return village;
    }

    private static Hero Notable(Settlement place, int volunteers)
    {
        Hero notable = new();
        for (int i = 0; i < volunteers; i++) notable.VolunteerTypes[i] = Volunteer;
        ((MBList<Hero>)place.Notables).Add(notable);
        return notable;
    }

    private static int Left(Hero notable) => notable.VolunteerTypes.Count(t => t != null);

    private static Settlement StartOf(MobileParty party)
    {
        _entered = null;
        Returns.Start(party);
        return _entered;
    }

    private static void Few(MobileParty party, int men) =>
        True(party.MemberRoster.TotalRegulars == men, $"expected {men} men, got {party.MemberRoster.TotalRegulars}");

    private static void Untouched(MobileParty party, string what)
    {
        Returns.Start(party);
        True(party.MemberRoster.TotalRegulars == 100 && party.ItemRoster.TotalFood == 25 && party.CurrentSettlement == null, $"{what}: untouched");
    }

    private static void Refused(Settlement place, string what, Action<MobileParty> change)
    {
        MobileParty party = Mercenary();
        change(party);
        int gold = party.LeaderHero.Gold;
        _returns.OnSettlementEntered(party, place, party.LeaderHero);
        True(party.MemberRoster.NumberOf(Low) == 0 && party.LeaderHero.Gold == gold, $"{what}: nobody hired");
    }
}
