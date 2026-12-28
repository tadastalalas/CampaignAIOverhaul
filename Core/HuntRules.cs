using System;
using TaleWorlds.CampaignSystem;

namespace CampaignAIOverhaul.Core;

// Decides whether an army goes after an enemy army.
internal static class HuntRules
{
    // How many times the enemy's strength he wants. Brave lords want less, but never so little that he would stop before the battle: the
    // game's own limit for an attack is about 1. On his way he does not turn around for a small change.
    internal static float NeededRatio(int valor, bool isUnderWay)
    {
        float ratio = Math.Max(Balance.Hunt.LeastRatio, Balance.Hunt.Ratio * (1f - GoalRules.TraitShift(valor)));
        return isUnderWay ? Math.Max(Balance.Hunt.LeastRatioUnderWay, ratio * Balance.Hunt.UnderWayFactor) : ratio;
    }

    internal static float Range(bool isUnderWay) => isUnderWay ? Balance.Hunt.MaxHours * Balance.Hunt.LeashFactor : Balance.Hunt.MaxHours;

    // A weaker army runs away as soon as we are close, so we must catch up with it from there within the time for a chase. On the way it is
    // enough that he does not get away. isPinned = he besieges or raids. The distance and the speeds as on the map.
    internal static bool CanCatch(bool isPinned, float distance, float ourSpeed, float theirSpeed, bool isUnderWay)
    {
        if (isPinned) return true;
        float gain = ourSpeed - theirSpeed;
        return isUnderWay ? gain >= 0f : gain > 0f && distance <= gain * Balance.Hunt.MaxChaseHours;
    }

    // The game pays influence to hold an army together only while its leader has a place as his target (Army.ThinkAboutCohesionBoost), so
    // not during a chase.
    internal static bool HoldsTogether(float cohesion, float dailyChange, double hours) =>
        cohesion + dailyChange * hours / CampaignTime.HoursInDay > Balance.Hunt.LeastCohesion;

    // It came to nothing. Without a rest he would go after the same army, or the next one, for ever.
    internal static bool NeedsRest(HuntBar end) => end is HuntBar.Hidden or HuntBar.TooStrong or HuntBar.TooFar or HuntBar.TookTooLong or HuntBar.TooFast;
}
