using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Core;

// What the politics of Bellum Civile mean for the lords. Its answers are kept for a while: the lords ask far more often than they change.
// Without Bellum Civile everything is unknown. Never saved.
internal static class Politics
{
    private static readonly Dictionary<(Kingdom Realm, Kingdom Enemy), Kept<WarPolitics>> Wars = new();
    private static readonly Dictionary<Kingdom, Kept<RealmPolitics>> Realms = new();
    private static readonly Dictionary<Clan, Kept<ClanPolitics>> Clans = new();
    private static readonly List<Hero> Hostages = new();

    // Its calls must not be used while the game is loading.
    private static bool CanAsk => BellumApi.IsPresent && Campaign.Current.GameStarted;

    internal static void Clear()
    {
        Wars.Clear();
        Realms.Clear();
        Clans.Clear();
        Hostages.Clear();
    }

    // Who sits in a dungeon because of a treaty. Only looks at the list: it must also work while loading.
    internal static IReadOnlyList<Hero> AllHostages => Hostages;

    internal static bool IsHostage(Hero hero) => Hostages.Contains(hero);

    // Asks Bellum Civile and keeps the answer in the list.
    internal static bool CheckHostage(Hero hero)
    {
        if (!CanAsk || !hero.IsPrisoner || !BellumApi.IsInTreatyCustody(hero))
        {
            Hostages.Remove(hero);
            return false;
        }

        if (!Hostages.Contains(hero)) Hostages.Add(hero);
        return true;
    }

    // True: he was one.
    internal static bool ForgetHostage(Hero hero) => Hostages.Remove(hero);

    // The ruler has given this army an order. It is Bellum Civile's from the moment it gathers. Always asked: an order can end at any time.
    internal static bool HasRoyalOrder(MobileParty party) =>
        party.Army is { } army && army.LeaderParty == party && CanAsk && BellumApi.HasActiveRoyalOrders(army);

    // The village a lord holds in person. Null: none, or no longer in his own realm.
    internal static Settlement? VillageOf(Hero lord) =>
        CanAsk && BellumApi.GetLordshipVillage(lord) is { IsVillage: true } village && village.MapFaction == lord.MapFaction ? village : null;

    internal static WarPolitics WarOf(Kingdom realm, Kingdom enemy)
    {
        if (!CanAsk) return WarPolitics.Unknown;
        double now = CampaignTime.Now.ToHours;
        if (Wars.TryGetValue((realm, enemy), out Kept<WarPolitics> kept) && now < kept.UntilHour) return kept.Answer;
        WarPolitics war = ReadWar(realm, enemy);
        Wars[(realm, enemy)] = new Kept<WarPolitics>(war, now + 1);
        return war;
    }

    internal static RealmPolitics RealmOf(Kingdom realm)
    {
        if (!CanAsk) return RealmPolitics.Unknown;
        double now = CampaignTime.Now.ToHours;
        if (Realms.TryGetValue(realm, out Kept<RealmPolitics> kept) && now < kept.UntilHour) return kept.Answer;
        RealmPolitics politics = new()
        {
            Parent = BellumApi.GetParentRealm(realm),
            Suzerain = BellumApi.GetSuzerain(realm),
            IsTemporary = BellumApi.IsTemporaryWarRealm(realm),
            Heir = BellumApi.GetRealmHeir(realm),
            FeudPlaces = BellumApi.GetFeudTargets(realm),
            HoldsFeudPlaces = BellumApi.ControlsFeudTargets(realm),
        };
        Realms[realm] = new Kept<RealmPolitics>(politics, now + 1);
        return politics;
    }

    internal static ClanPolitics ClanOf(Clan clan)
    {
        if (!CanAsk) return ClanPolitics.Unknown;
        double now = CampaignTime.Now.ToHours;
        if (Clans.TryGetValue(clan, out Kept<ClanPolitics> kept) && now < kept.UntilHour) return kept.Answer;
        ClanPolitics politics = new() { WarWill = BellumApi.GetWarWill(clan), Claims = BellumApi.GetClaimedSettlements(clan) };
        Clans[clan] = new Kept<ClanPolitics>(politics, now + Balance.Politics.ClanHours);
        return politics;
    }

    // The houses of a private feud share the foreign wars of their liege, but Bellum Civile keeps only one record of them: his.
    // A client kingdom has a record of its own, but only the one of its suzerain decides the war: its aim, its score and its peace.
    // Raids count in the record of the client, those of a feud house in the one of the suzerain.
    private static WarPolitics ReadWar(Kingdom realm, Kingdom enemy)
    {
        WarPolitics own = Read(realm, enemy);
        Kingdom liege = LiegeOf(realm), enemyLiege = LiegeOf(enemy);
        bool isWithHouse = liege != realm || enemyLiege != enemy;
        if (isWithHouse && (own.IsKnown || liege == enemyLiege)) return own;

        (Kingdom first, Kingdom second) = MainWarOf(liege, enemyLiege);
        if (first == realm && second == enemy) return own;
        WarPolitics main = Read(first, second);
        if (isWithHouse) return main.IsKnown ? main : Read(liege, enemyLiege);
        return main.IsKnown ? main with { RaidedVillages = own.RaidedVillages } : own;
    }

    // The war this one belongs to when a side is a client kingdom, else the same. As Bellum Civile finds it. A rebellion is always its own war.
    private static (Kingdom Realm, Kingdom Enemy) MainWarOf(Kingdom realm, Kingdom enemy)
    {
        RealmPolitics ours = RealmOf(realm), theirs = RealmOf(enemy);
        if (ours.Parent == enemy || theirs.Parent == realm) return (realm, enemy);
        if (ours.Suzerain?.IsAtWarWith(enemy) != true && theirs.Suzerain?.IsAtWarWith(realm) != true) return (realm, enemy);
        Kingdom first = ours.Suzerain ?? realm, second = theirs.Suzerain ?? enemy;
        return first != second && first.IsAtWarWith(second) ? (first, second) : (realm, enemy);
    }

    private static WarPolitics Read(Kingdom realm, Kingdom enemy)
    {
        string? aim = BellumApi.GetWarAimType(realm, enemy);
        float? score = BellumApi.GetWarScore(realm, enemy);
        return new WarPolitics
        {
            Aim = aim,
            Score = score,
            AimPlaces = BellumApi.GetWarAimTargets(realm, enemy),
            RaidedVillages = BellumApi.GetRaidedVillages(realm, enemy),
            IsPeacePending = BellumApi.IsPeacePending(realm, enemy),
        };
    }

    // Rebels are at war with their old realm. They fight for themselves.
    internal static Kingdom LiegeOf(Kingdom realm) => RealmOf(realm).Parent is { } parent && !realm.IsAtWarWith(parent) ? parent : realm;

    private readonly struct Kept<T>
    {
        internal readonly T Answer;
        internal readonly double UntilHour;

        internal Kept(T answer, double untilHour) => (Answer, UntilHour) = (answer, untilHour);
    }
}