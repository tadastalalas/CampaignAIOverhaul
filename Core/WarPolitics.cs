using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIImprovements.Core;

// What Bellum Civile knows about the war of one realm against one enemy, seen from that realm.
internal sealed record WarPolitics
{
    internal static readonly WarPolitics Unknown = new();

    // Null: no record for these two.
    internal string? Aim { get; init; }
    internal float? Score { get; init; }

    // Some of them may be ours already.
    internal IReadOnlyList<Settlement> AimPlaces { get; init; } = Array.Empty<Settlement>();

    // Villages that already brought war score. They bring it once per war.
    internal IReadOnlyList<Settlement> RaidedVillages { get; init; } = Array.Empty<Settlement>();

    // They negotiate, or the end is being carried out. Nobody knows yet whether they agree.
    internal bool IsPeacePending { get; init; }

    internal bool IsKnown => Aim != null || Score != null;
}