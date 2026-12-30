using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Core;

// Towns and castles that scared bandits away. Many looters have the centre of their patrol next to a gate, so the game sends them back at once. For some
// time they patrol farther away instead.
internal static class BanditFears
{
    private sealed class Fear(Settlement place)
    {
        internal readonly Settlement Place = place;
        internal CampaignTime Since = CampaignTime.Now;
        internal CampaignTime? NothingFoundAt;
        internal bool IsOver => Since.ElapsedHoursUntilNow >= Balance.Bandits.FearHours;
        internal bool HasJustSearched => NothingFoundAt is { } time && time.ElapsedHoursUntilNow < Balance.Bandits.SearchAgainHours;
    }

    // Forgets parties that are gone by itself.
    private static ConditionalWeakTable<MobileParty, List<Fear>> _fears = new();

    internal static void Clear() => _fears = new ConditionalWeakTable<MobileParty, List<Fear>>();

    internal static void Add(MobileParty party, Settlement place)
    {
        List<Fear> fears = _fears.GetOrCreateValue(party);
        fears.RemoveAll(static fear => fear.IsOver);
        Fear? known = fears.Find(fear => fear.Place == place);
        if (known == null) fears.Add(new Fear(place));
        else known.Since = CampaignTime.Now;
    }

    // Called whenever bandits on patrol think. point: where the game sends him. True: it is too close to a place he is afraid of, he patrols at better instead.
    internal static bool TryMove(MobileParty party, CampaignVec2 point, out CampaignVec2 better)
    {
        better = point;
        if (!_fears.TryGetValue(party, out List<Fear> fears) || FearedNear(fears, point.ToVec2()) is not { HasJustSearched: false } feared) return false;
        Vec2 here = party.Position.ToVec2(), centre = feared.Place.GatePosition.ToVec2(), outwards = (here - centre).Normalized();
        for (int i = 0; i < Balance.Bandits.PatrolTries; i++)
        {
            Vec2 direction = Turned(outwards, (MBRandom.RandomFloat * 2f - 1f) * Balance.Bandits.PatrolAngle);
            float distance = Balance.Bandits.PatrolMinDistance + MBRandom.RandomFloat * (Balance.Bandits.PatrolMaxDistance - Balance.Bandits.PatrolMinDistance);
            Vec2 there = centre + direction * distance;
            if (there.Distance(here) < Balance.Bandits.SamePlace || FearedNear(fears, there) != null || !OpenGround.IsOpen(party, there - here, out better)) continue;
            if (ModSettings.LoggingEnabled) BanditLog.AddMoved(true);
            return true;
        }

        better = point;
        feared.NothingFoundAt = CampaignTime.Now;
        if (ModSettings.LoggingEnabled) BanditLog.AddMoved(false);
        return false;
    }

    private static Fear? FearedNear(List<Fear> fears, Vec2 point)
    {
        foreach (Fear fear in fears)
        {
            if (!fear.IsOver && fear.Place.GatePosition.ToVec2().Distance(point) < Balance.Bandits.FearZone) return fear;
        }

        return null;
    }

    private static Vec2 Turned(Vec2 direction, float angle)
    {
        float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
        return new Vec2(direction.x * cos - direction.y * sin, direction.x * sin + direction.y * cos);
    }
}
