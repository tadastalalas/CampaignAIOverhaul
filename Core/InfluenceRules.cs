using System;

namespace CampaignAIImprovements.Core;

// How far other mods may shift what a lord wants. The plan is in Docs\GoalsSpec.md, section 17. No game types.
internal static class InfluenceRules
{
    // Everything a mod may have an opinion about. Not: chases, staying in a new castle.
    internal static bool CanBeInfluenced(GoalKind kind) => kind is GoalKind.Siege or GoalKind.Raid or GoalKind.Defend or GoalKind.Visit or GoalKind.Patrol;

    // Only a new siege or raid. What has begun is finished.
    internal static bool CanForbid(GoalKind kind, bool hasBegun) => !hasBegun && kind is GoalKind.Siege or GoalKind.Raid;

    // False also for "not a number".
    internal static bool IsSensible(float factor) => factor >= 0f && !float.IsInfinity(factor);

    internal static float LimitOne(float factor) => Math.Max(Balance.Influence.MinPerMod, Math.Min(Balance.Influence.MaxPerMod, factor));

    internal static float LimitTogether(float factor) => Math.Max(Balance.Influence.MinTogether, Math.Min(Balance.Influence.MaxTogether, factor));

    // The game would read a brace in it as a variable.
    internal static bool CanBeShown(string? text) => !string.IsNullOrWhiteSpace(text) && text!.IndexOf('{') < 0 && text.IndexOf('}') < 0;
}
