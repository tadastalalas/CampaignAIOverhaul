using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIImprovements.Core;

// What Bellum Civile knows about one clan.
internal sealed class ClanPolitics
{
    internal static readonly ClanPolitics Unknown = new();

    // 0 to 100. Null: unknown.
    internal float? WarWill { get; init; }

    // Towns and castles it has a claim on.
    internal IReadOnlyList<Settlement> Claims { get; init; } = Array.Empty<Settlement>();

    internal bool IsTired => WarWill < Balance.Politics.TiredWarWill;
}