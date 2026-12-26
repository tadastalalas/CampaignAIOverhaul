using System.Collections.Generic;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Core;

// Captured lords, the player too: where they are, who has heard of it and who cares.
// Never saved: the game itself saves who is captive, where and since when. This is only a short list of them.
// The hostages of a treaty of Bellum Civile are not in it: they are where they should be.
internal static class Captives
{
    private static readonly List<Hero> Held = new();

    internal static IReadOnlyList<Hero> All => Held;

    internal static void Clear() => Held.Clear();

    internal static void Add(Hero hero)
    {
        if (Counts(hero) && !Politics.IsHostage(hero) && !Held.Contains(hero)) Held.Add(hero);
    }

    internal static void Remove(Hero hero) => Held.Remove(hero);

    // A captive who dies is not reported as released.
    internal static void RemoveFreed()
    {
        for (int i = Held.Count - 1; i >= 0; i--)
        {
            if (Held[i].PartyBelongedToAsPrisoner == null) Held.RemoveAt(i);
        }
    }

    internal static void Restore()
    {
        Held.Clear();
        MBReadOnlyList<Hero> heroes = Hero.AllAliveHeroes;
        for (int i = 0; i < heroes.Count; i++)
        {
            if (heroes[i].PartyBelongedToAsPrisoner != null && Counts(heroes[i]) && !Politics.IsHostage(heroes[i])) Held.Add(heroes[i]);
        }
    }

    internal static bool Counts(Hero hero) => hero.IsLord || hero == Hero.MainHero;

    // The town or castle he is held in. Null while a party carries him around.
    internal static Settlement? DungeonOf(Hero captive)
    {
        if (captive.PartyBelongedToAsPrisoner is not { } keeper) return null;
        return keeper.Settlement ?? (keeper.MobileParty is { IsGarrison: true } or { IsMilitia: true } ? keeper.MobileParty.CurrentSettlement : null);
    }

    internal static CaptiveTie TieTo(MobileParty lord, MobileParty captor, out Hero? captive)
    {
        captive = null;
        CaptiveTie best = CaptiveTie.None;
        for (int i = 0; i < Held.Count; i++)
        {
            if (Held[i].PartyBelongedToAsPrisoner?.MobileParty is { } keeper && (keeper == captor || keeper.AttachedTo == captor)) Compare(lord, Held[i], ref best, ref captive);
        }

        return best;
    }

    internal static CaptiveTie TieTo(MobileParty lord, Settlement dungeon, out Hero? captive)
    {
        captive = null;
        CaptiveTie best = CaptiveTie.None;
        for (int i = 0; i < Held.Count; i++)
        {
            if (DungeonOf(Held[i]) == dungeon) Compare(lord, Held[i], ref best, ref captive);
        }

        return best;
    }

    private static void Compare(MobileParty lord, Hero candidate, ref CaptiveTie best, ref Hero? captive)
    {
        CaptiveTie tie = TieOf(lord.LeaderHero, candidate);
        if (ModSettings.LoggingEnabled && HasHeard(lord, candidate)) HeartsLog.NoteCaptive(lord.LeaderHero, candidate, tie);
        if (tie <= best || !HasHeard(lord, candidate)) return;
        best = tie;
        captive = candidate;
    }

    // News travels from the captive to the lord. Nobody rides around with it.
    internal static bool HasHeard(MobileParty lord, Hero captive) =>
        lord.Position.Distance(captive.GetCampaignPosition()) * CampaignTime.HoursInDay <= captive.CaptivityStartTime.ElapsedHoursUntilNow * Balance.News.DistancePerDay;

    internal static CaptiveTie TieOf(Hero lord, Hero captive)
    {
        if (lord == captive || lord.MapFaction == null || captive.MapFaction == null || lord.MapFaction.IsAtWarWith(captive.MapFaction)) return CaptiveTie.None;

        int relation = Relations.Between(lord, captive);
        bool isLoved = Hearts.IsLoved(lord, captive); // love is stronger than the hatred between two clans, blood and friendship are not
        if (relation <= Balance.Realm.UnhappyRelation && !isLoved) return CaptiveTie.None;
        bool isOfRealm = lord.MapFaction == captive.MapFaction;
        if (isOfRealm && captive.MapFaction.Leader == captive) return CaptiveTie.Ruler;
        if (captive.MapFaction is Kingdom realm && isOfRealm && Politics.RealmOf(realm).Heir == captive) return CaptiveTie.Heir;
        if (Hearts.Resents(lord, captive)) return CaptiveTie.None; // ruler and heir are a duty
        if (isLoved || (lord.Clan != null && lord.Clan == captive.Clan) || Kin.AreFamily(lord, captive)) return CaptiveTie.Relative;
        if (relation >= Balance.Captives.FriendRelation || Hearts.IsFriend(lord, captive)) return CaptiveTie.Friend;
        return isOfRealm ? CaptiveTie.Realm : CaptiveTie.None; // also lords who dislike their ruler: they may want new friends
    }
}
