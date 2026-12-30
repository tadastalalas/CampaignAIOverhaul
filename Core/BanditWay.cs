using System;
using System.Runtime.CompilerServices;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Core;

// Bandits whose way leads past a town or castle they are afraid of. The game lets everybody walk around an enemy, only bandits run straight back and
// take the same road again. Here they pick a side, keep to it and walk around.
internal static class BanditWay
{
    // order: the place of his order, to notice a new one. goal: where he was going when he got afraid. isLeft: he keeps the place on his right hand.
    private sealed class Way(Settlement place, Vec2 order, Vec2 goal, bool isLeft)
    {
        internal readonly Settlement Place = place;
        internal readonly Vec2 Order = order, Goal = goal;
        internal Vec2 LastPoint = goal;
        internal bool IsLeft = isLeft, HasChangedSide, IsBlocked;
        internal CampaignTime LastStep = CampaignTime.Now;
    }

    // Forgets parties that are gone by itself.
    private static ConditionalWeakTable<MobileParty, Way> _ways = new();

    internal static void Clear() => _ways = new ConditionalWeakTable<MobileParty, Way>();

    // The next piece of his way around. False: there is none, he runs away. behavior: a walk like a flight, or the last steps into a settlement.
    internal static bool TryStep(MobileParty party, Settlement place, out AiBehavior behavior, out CampaignVec2 step)
    {
        behavior = AiBehavior.FleeToPoint;
        step = party.Position;
        Vec2 here = party.Position.ToVec2(), centre = place.GatePosition.ToVec2();
        Way? way = WayOf(party, place, here, centre);
        if (way == null || way.IsBlocked) return false;

        float left = here.Distance(way.Goal), length = party.LastCalculatedBaseSpeed * Balance.Bandits.StepHours;
        if (length <= 0f) return false;

        bool isFree = IsFree(here, way.Goal, centre);
        if (party.DefaultBehavior == AiBehavior.GoToSettlement && isFree && left <= length && party.TargetSettlement != null)
        {
            behavior = AiBehavior.GoToSettlement;
            step = party.TargetSettlement.GatePosition;
            way.LastStep = CampaignTime.Now;
            return true;
        }

        if (left < Balance.Bandits.SamePlace)
        {
            _ways.Remove(party);
            return false;
        }

        bool isOpen = isFree && TryGo(party, (way.Goal - here).Normalized(), Math.Min(length, left), out step)
                      || TryGoAround(party, way, here, centre, length, out step);
        way.LastStep = CampaignTime.Now;
        way.LastPoint = step.ToVec2();
        way.IsBlocked = !isOpen;
        if (ModSettings.LoggingEnabled) BanditLog.AddStep(isOpen);
        return isOpen;
    }

    private static Way? WayOf(MobileParty party, Settlement place, Vec2 here, Vec2 centre)
    {
        bool isKnown = _ways.TryGetValue(party, out Way? way) && way.Place == place && way.LastStep.ElapsedHoursUntilNow < Balance.Bandits.MemoryHours;

        // On the way his point is only the last piece of it. The game may give the same order again: then the point stays as it was.
        Vec2 order = OrderOf(party);
        if (isKnown && way!.Order.Distance(order) < Balance.Bandits.SamePlace
                    && (party.ShortTermBehavior == AiBehavior.FleeToPoint || way.LastPoint.Distance(party.AiBehaviorTarget.ToVec2()) < Balance.Bandits.SamePlace)) return way;
        bool hasGoal = TryFindGoal(party, place, order, here, centre, out Vec2 goal);
        if (hasGoal && isKnown && way!.Goal.Distance(goal) < Balance.Bandits.SamePlace) return way;

        _ways.Remove(party);
        if (!hasGoal) return null;
        // A new patrol point does not send him back to the other side.
        way = isKnown && !way!.IsBlocked
            ? new Way(place, order, goal, way.IsLeft) { HasChangedSide = way.HasChangedSide }
            : new Way(place, order, goal, IsLeftShorter(here, goal, centre));
        _ways.Add(party, way);
        if (ModSettings.LoggingEnabled) BanditLog.AddWay();
        return way;
    }

    private static Vec2 OrderOf(MobileParty party) => (party.TargetSettlement?.GatePosition ?? party.TargetPosition).ToVec2();

    // A settlement may be close to the place, he goes in there. On patrol: the point he is walking to, else the centre, but nothing where he would be afraid.
    // After a new order that point (AiBehaviorTarget) is still the old one, often his own position.
    private static bool TryFindGoal(MobileParty party, Settlement place, Vec2 order, Vec2 here, Vec2 centre, out Vec2 goal)
    {
        goal = order;
        if (party.DefaultBehavior != AiBehavior.PatrolAroundPoint) return order.Distance(centre) >= Balance.Bandits.KeepAway;
        if (party.ShortTermBehavior == AiBehavior.GoToPoint)
        {
            Vec2 point = party.AiBehaviorTarget.ToVec2();
            if (point.Distance(centre) < Balance.Bandits.FearZone)
            {
                // His patrol reaches up to the gate: the next points shall be farther away.
                BanditFears.Add(party, place);
            }
            else if (point.Distance(here) >= Balance.Bandits.SamePlace)
            {
                goal = point;
                return true;
            }
        }

        return order.Distance(centre) >= Balance.Bandits.FearZone;
    }

    // One side first. When it is closed he tries the other one, once.
    private static bool TryGoAround(MobileParty party, Way way, Vec2 here, Vec2 centre, float length, out CampaignVec2 step)
    {
        if (TrySide(party, way.IsLeft, here, centre, length, out step)) return true;
        if (way.HasChangedSide) return false;
        way.HasChangedSide = true;
        way.IsLeft = !way.IsLeft;
        return TrySide(party, way.IsLeft, here, centre, length, out step);
    }

    private static bool TrySide(MobileParty party, bool isLeft, Vec2 here, Vec2 centre, float length, out CampaignVec2 step) =>
        TryGo(party, DirectionAround(here, centre, isLeft, Balance.Bandits.KeepAway), length, out step)
        || TryGo(party, DirectionAround(here, centre, isLeft, Balance.Bandits.WideBerth), length, out step);

    private static bool TryGo(MobileParty party, Vec2 direction, float length, out CampaignVec2 step) =>
        OpenGround.IsOpen(party, direction * length, out step) || OpenGround.IsOpen(party, direction * (length * Balance.Bandits.ShortStep), out step);

    // The straight way to the goal stays far enough from the place, or leads away from it.
    internal static bool IsFree(Vec2 here, Vec2 goal, Vec2 centre)
    {
        Vec2 way = goal - here;
        float part = way.LengthSquared <= 0f ? 0f : (centre - here).DotProduct(way) / way.LengthSquared;
        if (part <= 0f) return true;
        return (here + way * Math.Min(part, 1f)).Distance(centre) >= Balance.Bandits.KeepAway;
    }

    internal static bool IsLeftShorter(Vec2 here, Vec2 goal, Vec2 centre)
    {
        Vec2 from = here - centre, to = goal - centre;
        return from.x * to.y - from.y * to.x < 0f;
    }

    // Past the circle with this radius around the place. Inside of it: along it and outwards.
    internal static Vec2 DirectionAround(Vec2 here, Vec2 centre, bool isLeft, float radius)
    {
        Vec2 outwards = here - centre;
        float distance = outwards.Normalize();
        if (distance <= 0f) return new Vec2(1f, 0f);
        Vec2 along = isLeft ? outwards.RightVec() : outwards.LeftVec();
        float share = radius / distance;
        return share <= 1f
            ? along * share - outwards * (float)Math.Sqrt(1f - share * share)
            : (along + outwards * (share - 1f)).Normalized();
    }
}
