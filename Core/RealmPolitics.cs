using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIImprovements.Core;

// What Bellum Civile knows about one realm.
internal sealed class RealmPolitics
{
    internal static readonly RealmPolitics Unknown = new();

    // The realm that rebels or feud houses belong to.
    internal Kingdom? Parent { get; init; }

    // A client kingdom fights the wars of its suzerain. Null: it is none.
    internal Kingdom? Suzerain { get; init; }

    // A side of a rebellion or private feud, gone when that is over.
    internal bool IsTemporary { get; init; }

    internal Hero? Heir { get; init; }

    // The places a private feud is about, and whether this side holds them. Null: no feud, or nobody holds them.
    internal IReadOnlyList<Settlement> FeudPlaces { get; init; } = Array.Empty<Settlement>();
    internal bool? HoldsFeudPlaces { get; init; }
}