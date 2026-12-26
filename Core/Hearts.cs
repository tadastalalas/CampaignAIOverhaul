using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Core;

// CAI-FEATURE: Dramalord: lovers count like a wife, and nobody helps whom he hates | gate: setting:LoveAndHatred (the official spouse always)
// Hatred wins over love, marriage and friendship, never over parents, children, brothers and sisters.
// "Resents" and not "grudge": Grudges are about captured lords and raided villages.
internal static class Hearts
{
    // Spouse, betrothed or lover. The spouse the game knows counts with the setting off and without Dramalord, too.
    internal static bool IsLoved(Hero one, Hero other)
    {
        if (one == other) return false;
        if (one.Spouse != other && (!ModSettings.LoveAndHatred || DramalordApi.BondOf(one, other) is not (BondKind.Lover or BondKind.Betrothed or BondKind.Spouse))) return false;
        return !Resents(one, other);
    }

    // A friend in Dramalord. A good relation is something else.
    internal static bool IsFriend(Hero one, Hero other) =>
        one != other && ModSettings.LoveAndHatred && (DramalordApi.BondOf(one, other) is BondKind.Friend or BondKind.FriendWithBenefits) && !Resents(one, other);

    // One-sided: what the first one feels. Nobody asks what the player feels, he decides for himself.
    internal static bool Resents(Hero one, Hero other) =>
        ModSettings.LoveAndHatred && one != other && one != Hero.MainHero && DramalordApi.ResentmentOf(one, other) >= Balance.Hearts.Resentment && !Kin.AreFamily(one, other);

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
