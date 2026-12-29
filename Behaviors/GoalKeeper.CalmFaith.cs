using System.Collections.Generic;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Calm times: pilgrimages and holy days of the mod Faiths of Calradia | gate: setting:FollowFaith and setting:CalmTimes
// Both take the place of an outing. That mod sends nobody on a pilgrimage, it only rewards the lord who happens to come. So we give him the wish.
internal sealed partial class GoalKeeper
{
    // The nearest holy town of his faith, until the holy day is over.
    private CalmPlan? PlanHolyDay(MobileParty party, MBReadOnlyList<(AIBehaviorData, float)> list)
    {
        Hero lord = party.LeaderHero;
        if (Devotions.NextHolyDayOf(lord) is not { } end) return null;
        Settlement? nearest = null;
        float shortest = (float)(end - CampaignTime.Now.ToHours);
        for (int i = 0; i < list.Count; i++)
        {
            if (VisitTo(list[i], party) is not { IsTown: true } town || !Devotions.IsHolyTo(lord, town) || !IsGoodForVisit(party, list, town)) continue;
            float way = Reliefs.MarchHoursTo(party, town);
            if (way >= shortest || CountCelebrating(town) >= Balance.Faith.HolyDayLords) continue;
            nearest = town;
            shortest = way;
        }

        return nearest == null ? null : new CalmPlan(CalmStep.HolyDay, nearest, 0f) { HolyDayEndHour = end };
    }

    // The nearest holy town of his faith that is far enough from his home. After loading a pilgrim is like every other lord on his way: he finishes it.
    private static CalmPlan? PlanPilgrimage(MobileParty party, MBReadOnlyList<(AIBehaviorData, float)> list)
    {
        Hero lord = party.LeaderHero;
        Settlement? nearest = null;
        float shortest = Balance.Faith.PilgrimageWayHours;
        for (int i = 0; i < list.Count; i++)
        {
            if (VisitTo(list[i], party) is not { IsTown: true } town || town == party.CurrentSettlement) continue;
            if (!Devotions.WantsPilgrimageTo(lord, town) || CalmTimes.IsNearWar(party.MapFaction, town)) continue;
            float way = Reliefs.MarchHoursTo(party, town);
            if (way > shortest) continue;
            nearest = town;
            shortest = way;
        }

        return nearest == null ? null : new CalmPlan(CalmStep.Pilgrimage, nearest, DaysFor(lord, CalmStep.Pilgrimage));
    }

    // They count from the moment they decide.
    private int CountCelebrating(Settlement town)
    {
        int lords = 0;
        foreach (LordPlan plan in _plans.Values)
        {
            if (plan.Calm is { Step: CalmStep.HolyDay } calm && calm.Place == town) lords++;
        }

        return lords;
    }

    // Also one that just happened on a visit: that mod counts it, so he needs no other one this season.
    private void NotePilgrimage(MobileParty party, Settlement place)
    {
        if (!Devotions.IsPilgrimage(party, place) || !Devotions.NotePilgrimage(party.LeaderHero) || !ModSettings.LoggingEnabled) return;
        bool isWanted = _plans.TryGetValue(party, out LordPlan plan) && plan.Calm is { Step: CalmStep.Pilgrimage } calm && calm.Place == place;
        FaithLog.NotePilgrimage(party.LeaderHero, place, isWanted);
    }
}
