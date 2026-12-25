using System;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIImprovements.Core;

// How many men a town or castle can keep and how many a party can spare for it.
// The limits are the game's own. GarrisonTroopsCampaignBehavior works them out the same way, but only in private code.
internal static class Garrisons
{
    internal static GarrisonLimits LimitsOf(Settlement settlement) => new()
    {
        Room = RoomIn(settlement),
        Food = FoodFor(settlement.Town),
        Pay = PayFor(settlement, settlement.MapFaction),
    };

    // Regular soldiers a party can leave behind and still be a party.
    internal static int SpareMen(MobileParty party)
    {
        int keep = Math.Max(Balance.Castles.PartyKeepMen, (int)(party.Party.PartySizeLimit * Balance.Castles.PartyKeepShare));
        return Math.Max(0, party.MemberRoster.TotalRegulars - keep);
    }

    // attackers = an army leader or a lone lord. strength = everybody who would take part in the siege.
    internal static GarrisonOutlook OutlookFor(MobileParty attackers, float strength, Settlement target)
    {
        IFaction side = attackers.MapFaction;
        if (side.Fiefs.Count == 0) return new GarrisonOutlook(0f, 0f); // a realm without land takes what it can get

        float men = 0f;
        if (attackers.Army != null)
        {
            MBReadOnlyList<MobileParty> parties = attackers.Army.Parties;
            for (int i = 0; i < parties.Count; i++) men += SpareMen(parties[i]);
        }
        else
        {
            // Before he calls an army, the strength already counts everybody he would call. They are taken to be like him.
            float own = attackers.Party.EstimatedStrength;
            men = SpareMen(attackers) * (own > 0f ? Math.Max(1f, strength / own) : 1f);
        }

        float payable = PayFor(target, side) / Campaign.Current.AverageWage;
        float minimum = target.IsTown ? Balance.Castles.MinGarrisonTown : Balance.Castles.MinGarrisonCastle;
        float solid = Math.Max(minimum, Math.Min(RoomIn(target), payable));
        return new GarrisonOutlook(men - CountDefenders(target) * Balance.Castles.SiegeLossPerDefender, solid);
    }

    private static int RoomIn(Settlement settlement) =>
        (int)Campaign.Current.Models.PartySizeLimitModel.CalculateGarrisonPartySizeLimit(settlement).ResultNumber;

    // The townsfolk do not count: the garrison starves only when it eats more than the land brings in
    // (SettlementHelper.IsGarrisonStarving).
    // Never less than the game itself allows a place just taken: with Harvest and Production the food comes in deliveries, so the
    // land brings in nothing and the income alone would leave every place without a garrison.
    private static int FoodFor(Town town)
    {
        SettlementFoodModel food = Campaign.Current.Models.SettlementFoodModel;
        float surplus = food.CalculateTownFoodStocksChange(town).ResultNumber + town.Prosperity / food.NumberOfProsperityToEatOneFood;
        int men = town.GarrisonParty?.MemberRoster.TotalRegulars ?? 0;
        float minimum = MBMath.Map(town.Prosperity, 0f, Balance.Castles.FoodRichProsperity, Balance.Castles.FoodMinMen, Balance.Castles.FoodMinMenRich);
        return Math.Max((int)minimum, men + (int)(surplus * food.NumberOfMenOnGarrisonToEatOneFood));
    }

    // What an average clan of the realm pays for this garrison per day. The game sets the pay limit of every AI garrison
    // this way each day (ClanVariablesCampaignBehavior), and a quarter of the men above it desert per day.
    private static float PayFor(Settlement settlement, IFaction side)
    {
        Kingdom? kingdom = side as Kingdom;
        Clan? clan = side.Leader?.Clan;
        return FactionHelper.FindIdealGarrisonStrengthPerWalledCenter(kingdom, clan)
               * Balance.Castles.GarrisonPayFactor
               * (kingdom != null ? AverageWealth(kingdom) : FactionHelper.OwnerClanEconomyEffectOnGarrisonSizeConstant(clan))
               * FactionHelper.SettlementProsperityEffectOnGarrisonSizeConstant(settlement.Town)
               * FactionHelper.SettlementFoodPotentialEffectOnGarrisonSizeConstant(settlement)
               * Campaign.Current.AverageWage;
    }

    private static float AverageWealth(Kingdom kingdom)
    {
        MBReadOnlyList<Clan> clans = kingdom.Clans;
        if (clans.Count == 0) return 1f;
        float sum = 0f;
        for (int i = 0; i < clans.Count; i++) sum += FactionHelper.OwnerClanEconomyEffectOnGarrisonSizeConstant(clans[i]);
        return sum / clans.Count;
    }

    private static int CountDefenders(Settlement settlement)
    {
        int men = 0;
        MBReadOnlyList<MobileParty> parties = settlement.Parties;
        for (int i = 0; i < parties.Count; i++)
        {
            MobileParty party = parties[i];
            if (party.IsGarrison || party.IsMilitia || (party.IsLordParty && party.MapFaction == settlement.MapFaction)) men += party.Party.NumberOfHealthyMembers;
        }

        return men;
    }
}
