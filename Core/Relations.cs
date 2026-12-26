using TaleWorlds.CampaignSystem;

namespace CampaignAIOverhaul.Core;

internal static class Relations
{
    // The relation the game works with: between the leaders of two clans. Hero.GetRelation gives the same, but Dramalord can turn it
    // into the bare number of these two, mostly 0. Like there: nobody has a relation with himself.
    internal static int Between(Hero one, Hero other) => one == other ? 0 : Campaign.Current.Models.DiplomacyModel.GetEffectiveRelation(one, other);
}
