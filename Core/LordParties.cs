using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Core;

// Which parties the mod may touch, and what they are like.
internal static class LordParties
{
    internal static bool IsOfPlayerClan(MobileParty party) => party.ActualClan == Clan.PlayerClan || party.LeaderHero?.Clan == Clan.PlayerClan;

    // Lords and army leaders, yours too. Not army members: they follow their leader.
    internal static bool IsLedByLord(MobileParty party) => IsOfLord(party) && (party.Army == null || party.Army.LeaderParty == party);

    // The same with army members.
    internal static bool IsOfLord(MobileParty party) => party.IsLordParty && party.LeaderHero != null && !party.IsDisbanding;

    // He leads an army and waits for the others he has called.
    internal static bool IsGathering(MobileParty party) => party.Army != null && party.Army.LeaderParty == party && party.Army.IsWaitingForArmyMembers();

    // AI lords and army leaders. Not: the player's clan, army members, quest parties, parties about to disband.
    internal static bool DecidesForHimself(MobileParty party) => IsLedByLord(party) && !IsOfPlayerClan(party) && !party.IsCurrentlyUsedByAQuest;

    // With his army.
    internal static float StrengthOf(MobileParty party) =>
        party.Army != null && party.Army.LeaderParty == party ? party.Army.EstimatedStrength : party.Party.EstimatedStrength;

    // With all parties that march with him.
    internal static bool IsShortOfFood(MobileParty party)
    {
        float food = party.Food;
        for (int i = 0; i < party.AttachedParties.Count; i++) food += party.AttachedParties[i].Food;
        return food < UrgentFoodOf(party);
    }

    // The place sells enough to end the need. Castles sell nothing.
    internal static bool CanFeed(MobileParty party, Settlement place) =>
        (place.IsTown || place.IsVillage) && place.ItemRoster.TotalFood >= UrgentFoodOf(party);

    private static float UrgentFoodOf(MobileParty party)
    {
        float dailyFood = -party.FoodChange;
        for (int i = 0; i < party.AttachedParties.Count; i++) dailyFood -= party.AttachedParties[i].FoodChange;
        return dailyFood * Balance.Goals.UrgentFoodDays;
    }

    // With all parties that march with him.
    internal static PartyShape ShapeOf(MobileParty party)
    {
        float men = 0f, payable = 0f, wounded = 0f, food = 0f, dailyFood = 0f;
        for (int i = -1; i < party.AttachedParties.Count; i++)
        {
            MobileParty one = i < 0 ? party : party.AttachedParties[i];
            men += one.MemberRoster.TotalManCount;
            wounded += one.MemberRoster.TotalWounded;
            payable += one.Party.PartySizeLimit * PartyBaseHelper.FindPartySizeNormalLimit(one); // the game's own estimate from his pay limit
            food += one.Food;
            dailyFood -= one.FoodChange;
        }

        return new PartyShape
        {
            MenShare = payable > 0f ? men / payable : 1f,
            WoundedShare = men > 0f ? wounded / men : 0f,
            FoodDays = dailyFood > 0f ? food / dailyFood : float.MaxValue,
        };
    }

    // Unhappy lords look after their own land first.
    internal static bool IsUnhappy(Hero lord) =>
        lord.MapFaction?.Leader is { } ruler && ruler != lord && Relations.Between(lord, ruler) <= Balance.Realm.UnhappyRelation;

    // Unhappy lords do not ride to a besieged place of another clan. With Bellum Civile, where many lords are at odds with their ruler, they
    // only refuse an owner they dislike as well. Someone dear inside or a town that is holy to them brings them anyway. Nobody helps an owner he hates (Hearts).
    internal static bool RefusesToHelp(Hero lord, Settlement place)
    {
        if (Hearts.StaysAwayFrom(lord, place)) return true;
        if (PoliticalAims.CountsAsOwn(lord, place) || !IsUnhappy(lord) || Hearts.HasSomeoneDearIn(lord, place) || Devotions.IsHolyTo(lord, place)) return false;
        return !BellumApi.IsPresent || (place.OwnerClan?.Leader is { } owner && Relations.Between(lord, owner) <= Balance.Realm.UnhappyRelation);
    }
}
