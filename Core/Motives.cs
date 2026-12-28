using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Core;

// Personal reasons to go after an enemy: freeing a captive and revenge. The stronger reason counts, not both.
internal static class Motives
{
    internal static float ChaseFactor(MobileParty lord, MobileParty enemy) =>
        Math.Max(CaptiveChaseFactor(lord, enemy, out _), RevengeFactor(lord.LeaderHero, enemy.LeaderHero?.Clan));

    // For the tooltip: the one that counted.
    internal static LordReason ChaseReason(MobileParty lord, MobileParty enemy)
    {
        float factor = CaptiveChaseFactor(lord, enemy, out Hero? captive);
        return Stronger(factor, new LordReason(ReasonKind.CaptiveWithThem, captive), lord.LeaderHero, enemy.LeaderHero?.Clan);
    }

    internal static LordReason SiegeReason(MobileParty attackers, Settlement place)
    {
        float factor = CaptiveSiegeFactor(attackers, place, out Hero? captive);
        return Stronger(factor, new LordReason(ReasonKind.CaptiveThere, captive), attackers.LeaderHero, place.OwnerClan);
    }

    private static LordReason Stronger(float captiveFactor, LordReason captive, Hero hero, Clan? enemy)
    {
        float revengeFactor = RevengeFactor(hero, enemy);
        if (captiveFactor > 1f && captiveFactor >= revengeFactor && !GivesLoveAway(captive, hero)) return captive;
        return revengeFactor > 1f ? Grudges.ReasonAgainst(hero, enemy) : default;
    }

    // Armies free every lord of their realm, so naming him tells nothing. A chase, or a captive of another realm, would.
    private static bool GivesLoveAway(LordReason reason, Hero hero) =>
        reason.Hero is { } captive
        && !(reason.Kind == ReasonKind.CaptiveThere && captive.MapFaction == hero.MapFaction)
        && Captives.TieOf(hero, captive) == CaptiveTie.Relative
        && Hearts.IsSecretLove(hero, captive);

    internal static float SiegeFactor(MobileParty attackers, Settlement place)
    {
        Hero hero = attackers.LeaderHero;
        return hero == null ? 1f : Math.Max(CaptiveSiegeFactor(attackers, place, out _), RevengeFactor(hero, place.OwnerClan));
    }

    private static float CaptiveChaseFactor(MobileParty lord, MobileParty enemy, out Hero? captive)
    {
        captive = null;
        return ModSettings.FreeCaptives ? ChaseFactor(lord.LeaderHero, Captives.TieTo(lord, enemy, out captive)) : 1f;
    }

    private static float CaptiveSiegeFactor(MobileParty attackers, Settlement place, out Hero? captive)
    {
        captive = null;
        return ModSettings.FreeCaptives ? SiegeFactor(attackers.LeaderHero, Captives.TieTo(attackers, place, out captive)) : 1f;
    }

    // For just any lord of the realm nobody leaves his way.
    private static float ChaseFactor(Hero hero, CaptiveTie tie) => tie > CaptiveTie.Realm ? Shifted(Balance.Captives.ChaseFactor, TraitFor(hero, tie)) : 1f;

    private static float SiegeFactor(Hero hero, CaptiveTie tie) => tie switch
    {
        CaptiveTie.None => 1f,
        CaptiveTie.Heir => Shifted(Balance.Captives.HeirSiegeFactor, TraitFor(hero, tie)),
        CaptiveTie.Ruler => Shifted(Balance.Captives.RulerSiegeFactor, TraitFor(hero, tie)),
        _ => Shifted(Balance.Captives.SiegeFactor, TraitFor(hero, tie)),
    };

    // Merciful lords forgive sooner.
    private static float RevengeFactor(Hero hero, Clan? enemy) =>
        ModSettings.TakeRevenge && Grudges.IsAgainst(hero, enemy) ? Shifted(Balance.Revenge.ScoreFactor, -hero.GetTraitLevel(DefaultTraits.Mercy)) : 1f;

    // Family is a matter of the heart, everything else one of honor.
    private static int TraitFor(Hero hero, CaptiveTie tie) => hero.GetTraitLevel(tie == CaptiveTie.Relative ? DefaultTraits.Mercy : DefaultTraits.Honor);

    private static float Shifted(float factor, int traitLevel) => 1f + (factor - 1f) * (1f + GoalRules.TraitShift(traitLevel));
}
