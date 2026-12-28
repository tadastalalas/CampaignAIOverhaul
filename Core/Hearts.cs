using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Core;

// CAI-FEATURE: Dramalord and Bonds of Calradia: lovers count like a wife, and nobody helps whom he hates | gate: setting:LoveAndHatred (the official spouse always)
// The one place that knows both mods. With both the stronger answer counts.
// Hatred wins over love, marriage and friendship, never over parents, children, brothers and sisters.
// "Resents" and not "grudge": Grudges are about revenge on a clan.
internal static class Hearts
{
    internal static bool IsPresent => DramalordApi.IsPresent || BondsApi.IsPresent;

    // Spouse, betrothed or lover. The spouse the game knows counts with the setting off and without the two mods, too.
    internal static bool IsLoved(Hero one, Hero other)
    {
        if (one == other) return false;
        if (one.Spouse != other && (!ModSettings.LoveAndHatred || !AreInLove(one, other))) return false;
        return !Resents(one, other);
    }

    // A friend in one of the two mods. A good relation is something else.
    internal static bool IsFriend(Hero one, Hero other) => one != other && ModSettings.LoveAndHatred && AreFriends(one, other) && !Resents(one, other);

    // One-sided: what the first one feels. Nobody asks what the player feels, he decides for himself.
    internal static bool Resents(Hero one, Hero other) =>
        ModSettings.LoveAndHatred && one != other && one != Hero.MainHero
        && (DramalordApi.ResentmentOf(one, other) >= Balance.Hearts.Resentment || BondsGrudges.Against(one, other) >= Balance.Hearts.BondsHatred)
        && !Kin.AreFamily(one, other);

    // Is there anything between the two that the game itself does not know?
    internal static bool HasBond(Hero one, Hero other) =>
        DramalordApi.BondOf(one, other) != BondKind.None || BondsApi.AreInLove(one, other) || AreFriends(one, other);

    // Bonds of Calradia keeps affairs secret until somebody finds out, so our texts must not give them away. When everybody would do the same
    // for a relative or friend, there is nothing to hide. Courting is no secret, and what a lord has with you, you know.
    internal static bool IsSecretLove(Hero one, Hero other) =>
        other != Hero.MainHero && one.Spouse != other && IsHidden(one, other)
        && (one.Clan == null || one.Clan != other.Clan) && !Kin.AreFamily(one, other)
        && !IsFriend(one, other) && Relations.Between(one, other) < Balance.Calm.FriendRelation;

    // The same for a visit. Lords visit nobody of their own clan but a wife or lover, so there it does give them away. Only a clan without land
    // stays with its leader anyway. Without any other reason the visit stays a secret, too: the affair may have ended since he set out.
    internal static bool IsSecretVisit(Hero guest, Hero host) =>
        BondsApi.IsPresent && host != Hero.MainHero && guest.Spouse != host && !IsFriend(guest, host)
        && !(guest.Clan is { } clan && clan.Leader == host && clan.Fiefs.Count == 0)
        && (guest.Clan == host.Clan || Relations.Between(guest, host) < Balance.Calm.FriendRelation)
        && (!AreInLove(guest, host) || IsHidden(guest, host));

    private static bool IsHidden(Hero one, Hero other) =>
        BondsApi.AreInLove(one, other) && (BondsApi.LoverOf(one) == other || one.Spouse != null || other.Spouse != null);

    private static bool AreInLove(Hero one, Hero other) =>
        DramalordApi.BondOf(one, other) is BondKind.Lover or BondKind.Betrothed or BondKind.Spouse || BondsApi.AreInLove(one, other);

    // In Bonds of Calradia a clan that lives together grows close by itself. Such lords belong together anyway, so only others count.
    private static bool AreFriends(Hero one, Hero other) =>
        DramalordApi.BondOf(one, other) is BondKind.Friend or BondKind.FriendWithBenefits
        || (!one.IsChild && !other.IsChild && (one.Clan == null || one.Clan != other.Clan) && BondsApi.RapportBetween(one, other) >= Balance.Hearts.BondsRapport);

    // They do not march in one army. A clan stands together.
    internal static bool KeepApart(Hero one, Hero other) => (one.Clan == null || one.Clan != other.Clan) && (Resents(one, other) || Resents(other, one));

    // He does not help a place whose owner he hates. A ruler always does, everybody helps the ruler, and nobody leaves his own people there.
    internal static bool StaysAwayFrom(Hero lord, Settlement place) =>
        place.OwnerClan is { Leader: { } owner } clan
        && lord.Clan != clan
        && Resents(lord, owner)
        && lord.MapFaction?.Leader != lord
        && place.MapFaction?.Leader != owner
        && !HasSomeoneDearIn(lord, place);

    // Family, a loved one or a friend. Not prisoners: they do not gain by it.
    internal static bool HasSomeoneDearIn(Hero lord, Settlement place)
    {
        for (int i = 0; i < place.Parties.Count; i++)
        {
            if (IsDearGuest(lord, place.Parties[i].LeaderHero)) return true;
        }

        for (int i = 0; i < place.HeroesWithoutParty.Count; i++)
        {
            if (IsDearGuest(lord, place.HeroesWithoutParty[i])) return true;
        }

        return false;
    }

    private static bool IsDearGuest(Hero lord, Hero? guest) =>
        guest != null && guest != lord && !guest.IsPrisoner && (Kin.AreFamily(lord, guest) || IsLoved(lord, guest) || IsFriend(lord, guest));
}
