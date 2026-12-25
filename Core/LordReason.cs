using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIImprovements.Core;

// A reason and whom or what it is about. Which one is set depends on the kind. default = no reason.
internal readonly struct LordReason
{
    internal LordReason(ReasonKind kind) => Kind = kind;

    internal LordReason(ReasonKind kind, Hero? hero) : this(kind) => Hero = hero;

    internal LordReason(ReasonKind kind, Clan? clan) : this(kind) => Clan = clan;

    internal LordReason(ReasonKind kind, IFaction? realm) : this(kind) => Realm = realm;

    internal LordReason(ReasonKind kind, Settlement? place) : this(kind) => Place = place;

    internal ReasonKind Kind { get; }
    internal Hero? Hero { get; }
    internal Clan? Clan { get; }
    internal IFaction? Realm { get; }
    internal Settlement? Place { get; }
}
