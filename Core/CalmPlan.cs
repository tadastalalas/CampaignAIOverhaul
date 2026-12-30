using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Core;

// What a lord does now that nothing is urgent. Never saved: after loading his order shows it (GoalKeeper.Resume).
internal sealed class CalmPlan
{
    internal CalmPlan(CalmStep step, Settlement place, float days, Hero? host = null)
    {
        Step = step;
        Place = place;
        Days = days;
        Host = host;
    }

    internal CalmStep Step { get; }

    // Where he stays, or what he rides around right now.
    internal Settlement Place { get; private set; }

    // Whom he visits. Null = nobody.
    internal Hero? Host { get; }

    // How long he stays there, or how long the whole patrol lasts. Not used for a tournament and a holy day.
    internal float Days { get; set; }

    // Security of the least safe land of his clan when he began. Null = his clan has none.
    internal float? LandSecurity { get; set; }

    // He leaves out what usually comes next and does this instead. Decided when he begins, so that he can tell you.
    internal CalmStep? Shortcut { get; set; }

    internal CalmStep Next => Shortcut ?? CalmRules.NextOf(Step);

    // He buys his food where he goes or stays.
    internal bool IsForTown => Supplies != null || (Step != CalmStep.Patrol && Place.IsTown);

    // Null: he is still on his way.
    internal double? EndHour { get; set; }

    // Latest arrival. Null = worked out at his next decision.
    internal double? DeadlineHour { get; set; }

    // The town where he buys food first.
    internal Settlement? Supplies { get; set; }

    // His own village: he looks in once and then rides around it. Nobody can stay in a village.
    internal bool LooksInFirst { get; set; }

    // When the patrol goes on to the next place.
    internal double LegEndHour { get; private set; }

    // When the tournament he goes to began. Another one may follow in the same town.
    internal double TournamentHour { get; set; }

    // When the holy day he goes to is over.
    internal double HolyDayEndHour { get; set; }

    internal void RideAround(Settlement place, double endHour)
    {
        if (place != Place) LooksInFirst = false;
        Place = place;
        LegEndHour = endHour;
    }

    internal void Enter(Settlement place, double hour)
    {
        if (place == Supplies)
        {
            GoOn();
            return;
        }

        if (place != Place || Supplies != null) return;
        LooksInFirst = false;
        if (Step == CalmStep.HolyDay) EndHour ??= HolyDayEndHour;
        else if (Step is CalmStep.Home or CalmStep.Visit or CalmStep.Pilgrimage) EndHour ??= hour + Days * CampaignTime.HoursInDay;
    }

    // With or without food: now he sets out for the place itself.
    internal void GoOn()
    {
        Supplies = null;
        DeadlineHour = null;
    }
}
