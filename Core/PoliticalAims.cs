using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIImprovements.Core;

// What lords and rulers make of the politics of Bellum Civile: the only place that turns its answers into our rules.
// Without it nothing here changes anything. Owner and war are looked up on every use: some places it names may already be ours.
internal static class PoliticalAims
{
    // For the score of a siege or raid. One that has begun is left alone.
    internal static float ScoreFactor(MobileParty attackers, Settlement place, bool isSiege)
    {
        if (HasBegun(attackers, place, isSiege)) return 1f;
        return Forbids(attackers, place, isSiege) ? Balance.Politics.ForbiddenFactor : FactorOf(attackers, place, isSiege, out _);
    }

    // The same for the log, which also looks at those that have begun.
    internal static float FactorOf(MobileParty attackers, Settlement place, bool isSiege, out PoliticalKind kind)
    {
        kind = KindOf(attackers, place, isSiege);
        return PoliticalRules.ScoreFactor(kind, IsTired(attackers, place));
    }

    // Peace is being negotiated: nobody begins a siege or raid against this enemy.
    internal static bool Forbids(MobileParty attackers, Settlement place, bool isSiege) =>
        attackers.MapFaction is Kingdom realm && IsPeacePending(realm, place.MapFaction) && !HasBegun(attackers, place, isSiege);

    // The first reason that fits, in this order.
    internal static PoliticalKind KindOf(MobileParty attackers, Settlement place, bool isSiege)
    {
        if (attackers.MapFaction is not Kingdom realm || place.MapFaction is not Kingdom enemy || !realm.IsAtWarWith(enemy)) return PoliticalKind.None;

        WarPolitics war = WarOf(realm, enemy);
        if (!isSiege && Contains(war.RaidedVillages, place)) return PoliticalKind.CountedVillage;
        if (IsFeudOpponent(realm, enemy))
        {
            if (!Contains(Politics.RealmOf(realm).FeudPlaces, place)) return PoliticalKind.OtherFeudPlace;
            return isSiege && !HasInvader(realm) ? PoliticalKind.DisputedPlace : PoliticalKind.None;
        }

        if (Contains(war.AimPlaces, place)) return PoliticalKind.WarAim;
        return isSiege && ModSettings.FollowWarAims && attackers.LeaderHero?.Clan is { } clan && Contains(Politics.ClanOf(clan).Claims, place) ? PoliticalKind.Claim : PoliticalKind.None;
    }

    // Too many enemies forbid conquests. This is none: a place of our culture, one we want back, or one of a war at home.
    internal static bool IsNoConquest(Kingdom realm, Settlement place)
    {
        if (place.Culture == realm.Culture) return true;
        if (place.MapFaction is not Kingdom enemy) return false;
        if (IsRebel(realm, enemy) || (IsFeudOpponent(realm, enemy) && Contains(Politics.RealmOf(realm).FeudPlaces, place))) return true;
        WarPolitics war = WarOf(realm, enemy);
        return Contains(war.AimPlaces, place) && (PoliticalRules.IsToWinBack(war.Aim) || Politics.RealmOf(realm).IsTemporary);
    }

    // The place of a private feud, held by this side: every lord of the side defends it like his own.
    internal static bool IsDisputedAndOurs(IFaction? side, Settlement place) =>
        ModSettings.FeudsAndRebellions && side is Kingdom realm && place.MapFaction == realm && Contains(Politics.RealmOf(realm).FeudPlaces, place);

    // Does this lord defend it as his own place?
    internal static bool CountsAsOwn(Hero lord, Settlement place) => place.OwnerClan == lord.Clan || IsDisputedAndOurs(lord.MapFaction, place);

    // What Bellum Civile says about a war. Unknown while our lords do not follow war aims.
    internal static WarPolitics WarOf(Kingdom realm, IFaction enemy) =>
        ModSettings.FollowWarAims && enemy is Kingdom other ? Politics.WarOf(realm, other) : WarPolitics.Unknown;

    internal static EnemyKind EnemyKindOf(Kingdom realm, IFaction enemy)
    {
        if (enemy is Kingdom { Fiefs.Count: > 0 } other)
        {
            if (IsRebel(realm, other)) return EnemyKind.Rebels;
            if (IsFeudOpponent(realm, other)) return EnemyKind.FeudOpponent;
        }

        return IsForeign(realm, enemy) && CountSieges(realm, enemy) > 0 && HasWarAtHome(realm) ? EnemyKind.Invader : EnemyKind.Ordinary;
    }

    // Rebels or the opponent of a feud, and they have land. Without land there is nothing to besiege.
    private static bool HasWarAtHome(Kingdom realm)
    {
        MBReadOnlyList<IFaction> enemies = realm.FactionsAtWarWith;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i] is Kingdom { Fiefs.Count: > 0 } other && !IsForeign(realm, other)) return true;
        }

        return false;
    }

    // With or without land, seen from both sides.
    internal static bool IsInRebellion(Kingdom realm)
    {
        if (!ModSettings.FeudsAndRebellions) return false;
        if (Politics.RealmOf(realm).Parent is { } parent && realm.IsAtWarWith(parent)) return true;
        MBReadOnlyList<IFaction> enemies = realm.FactionsAtWarWith;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i] is Kingdom other && IsRebel(realm, other)) return true;
        }

        return false;
    }

    // They fight against the realm of this side.
    internal static bool IsRebel(Kingdom realm, Kingdom enemy) =>
        ModSettings.FeudsAndRebellions && Politics.RealmOf(enemy).Parent is { } parent && enemy.IsAtWarWith(parent) && parent == Politics.LiegeOf(realm);

    // An enemy we negotiate with is no main enemy, unless he still besieges us.
    internal static bool IsLeavingTheWar(Kingdom realm, IFaction enemy) => IsPeacePending(realm, enemy) && CountSieges(realm, enemy) == 0;

    // Our towns and castles he besieges. For the house of a feud also those of its liege: they share his wars.
    internal static int CountSieges(Kingdom realm, IFaction enemy)
    {
        int count = CountSiegesIn(realm, enemy);
        return ModSettings.FeudsAndRebellions && Politics.LiegeOf(realm) is { } liege && liege != realm ? count + CountSiegesIn(liege, enemy) : count;
    }

    private static int CountSiegesIn(Kingdom land, IFaction enemy)
    {
        int count = 0;
        for (int i = 0; i < land.Fiefs.Count; i++)
        {
            if (land.Fiefs[i].Settlement.SiegeEvent?.BesiegerCamp.MapFaction == enemy) count++;
        }

        return count;
    }

    // Two houses of the same realm that fight each other, but not their liege.
    private static bool IsFeudOpponent(Kingdom realm, Kingdom enemy)
    {
        if (!ModSettings.FeudsAndRebellions) return false;
        RealmPolitics ours = Politics.RealmOf(realm), theirs = Politics.RealmOf(enemy);
        return ours is { IsTemporary: true, Parent: { } liege } && theirs.IsTemporary && theirs.Parent == liege && !realm.IsAtWarWith(liege) && !enemy.IsAtWarWith(liege);
    }

    private static bool IsForeign(Kingdom realm, IFaction enemy) => enemy is not Kingdom other || (!IsRebel(realm, other) && !IsFeudOpponent(realm, other));

    private static bool HasInvader(Kingdom realm)
    {
        MBReadOnlyList<IFaction> enemies = realm.FactionsAtWarWith;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (IsForeign(realm, enemies[i]) && CountSieges(realm, enemies[i]) > 0) return true;
        }

        return false;
    }

    private static bool IsPeacePending(Kingdom realm, IFaction? enemy) =>
        ModSettings.WarWill && enemy is Kingdom other && realm.IsAtWarWith(other) && Politics.WarOf(realm, other).IsPeacePending;

    // Bellum Civile uses the war will only for normal realms.
    private static bool IsTired(MobileParty attackers, Settlement place) =>
        ModSettings.WarWill && attackers.MapFaction is Kingdom realm && place.MapFaction is Kingdom && attackers.LeaderHero?.Clan is { } clan
        && Politics.ClanOf(clan).IsTired && !Politics.RealmOf(realm).IsTemporary;

    private static bool HasBegun(MobileParty attackers, Settlement place, bool isSiege) => isSiege ? place.SiegeEvent != null : attackers.MapEvent != null;

    internal static bool Contains(IReadOnlyList<Settlement> places, Settlement place)
    {
        for (int i = 0; i < places.Count; i++)
        {
            if (places[i] == place) return true;
        }

        return false;
    }
}
