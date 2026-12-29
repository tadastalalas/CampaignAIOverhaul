using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Core;

// Finds the reason behind the order of a lord, from the same facts that change his scores. Only reads: looking at a lord must never
// change what he does.
internal static class Reasons
{
    // Your realm and its allies. Nobody tells you what the others are up to.
    internal static bool IsToldToPlayer(MobileParty party) =>
        Hero.MainHero?.MapFaction is Kingdom ours && party.MapFaction is Kingdom theirs && (theirs == ours || ours.IsAllyWith(theirs));

    // The game shows what he does this moment. When that is not his order, a reason for the order would be a wrong one.
    internal static bool FollowsHisOrder(MobileParty lord)
    {
        if (MobileParty.IsFleeBehavior(lord.ShortTermBehavior) || MobileParty.IsFleeBehavior(lord.DefaultBehavior)) return false;
        if (lord.MapEvent != null && (lord.TargetSettlement == null || lord.MapEvent.MapEventSettlement != lord.TargetSettlement)) return false;
        return lord.ShortTermBehavior != AiBehavior.EngageParty || (lord.DefaultBehavior == AiBehavior.GoAroundParty && lord.TargetParty == lord.ShortTermTargetParty);
    }

    internal static LordReason Of(MobileParty lord, LordPlan plan)
    {
        LordOrder order = LordOrder.Of(lord);
        if (plan.IsSecuring && (order.Serves(plan.Goal!.Order) || lord.CurrentSettlement == plan.Goal.Order.Target)) return new LordReason(ReasonKind.Securing);
        if (plan.Calm is { Supplies: null } calm && (order.IsSameAs(LordOrder.Visit(calm.Place)) || order.IsSameAs(LordOrder.Patrol(calm.Place)) || lord.CurrentSettlement == calm.Place)) return OfCalm(lord, calm);
        if (order.Kind == GoalKind.Chase) return lord.TargetParty is { } enemy && AreAtWar(lord, enemy.MapFaction) ? OfChase(lord, enemy, plan) : default;
        if (order.Target is not { } place) return default;
        return order.Kind switch
        {
            GoalKind.Siege when AreAtWar(lord, place.MapFaction) => OfSiege(lord, place),
            GoalKind.Raid when AreAtWar(lord, place.MapFaction) => OfRaid(lord, place),
            GoalKind.Defend => OfDefense(lord, place),
            GoalKind.Visit when plan.IsRecovering => new LordReason(ReasonKind.Recovering),
            _ => default,
        };
    }

    private static LordReason OfChase(MobileParty lord, MobileParty enemy, LordPlan plan)
    {
        LordReason personal = Motives.ChaseReason(lord, enemy);
        return personal.Kind == ReasonKind.None && plan.Hunt?.Enemy == enemy ? new LordReason(ReasonKind.BeatsArmy) : personal;
    }

    // An ordinary patrol speaks for itself.
    private static LordReason OfCalm(MobileParty lord, CalmPlan calm) => calm.Step switch
    {
        CalmStep.Tournament => new LordReason(ReasonKind.Tournament, calm.Place),
        CalmStep.Pilgrimage => new LordReason(ReasonKind.Pilgrimage, calm.Place),
        CalmStep.HolyDay => new LordReason(ReasonKind.HolyDay, calm.Place),
        _ when calm.Host != null && !Hearts.IsSecretVisit(lord.LeaderHero, calm.Host) => new LordReason(ReasonKind.Visiting, calm.Host),
        _ when calm.Host != null && calm.Place.IsCastle => default, // the text for a rest names a town
        CalmStep.Patrol or CalmStep.Home when calm.Place.IsVillage => Politics.VillageOf(lord.LeaderHero) == calm.Place ? new LordReason(ReasonKind.OwnVillage) : default,
        CalmStep.Patrol => default,
        CalmStep.Home when calm.Place.OwnerClan == lord.LeaderHero.Clan => new LordReason(ReasonKind.AtHome),
        _ => new LordReason(ReasonKind.Resting),
    };

    private static LordReason OfSiege(MobileParty lord, Settlement place)
    {
        LordReason personal = Motives.SiegeReason(lord, place);
        if (personal.Kind != ReasonKind.None) return personal;
        return Devotions.IsDrawnByRelic(lord.LeaderHero, place) ? new LordReason(ReasonKind.RelicThere, place) : OfPolitics(lord, place, isSiege: true);
    }

    // The strongest one of those that raised the score of this village.
    private static LordReason OfRaid(MobileParty lord, Settlement village)
    {
        Hero hero = lord.LeaderHero;
        if (ModSettings.RaidsFollowCharacter)
        {
            RaidWish wish = Raids.WishOf(hero, village);
            float best = Balance.Reasons.RaidFactor;
            LordReason reason = default;
            if (wish.Anger > best)
            {
                best = wish.Anger;
                reason = Grudges.IsAgainst(hero, village.OwnerClan) ? Grudges.ReasonAgainst(hero, village.OwnerClan) : new LordReason(ReasonKind.BadRelations, village.OwnerClan?.Leader);
            }

            if (wish.Character > best)
            {
                best = wish.Character;
                reason = new LordReason(ReasonKind.CruelCharacter);
            }

            if (wish.Faith > best)
            {
                best = wish.Faith;
                reason = new LordReason(ReasonKind.HostileFaith);
            }

            if (wish.Wealth > best) reason = new LordReason(ReasonKind.RichVillage);
            if (reason.Kind != ReasonKind.None) return reason;
        }
        else if (Devotions.RaidFactor(hero, village) > Balance.Reasons.RaidFactor)
        {
            return new LordReason(ReasonKind.HostileFaith);
        }

        return OfPolitics(lord, village, isSiege: false);
    }

    private static LordReason OfPolitics(MobileParty lord, Settlement target, bool isSiege) => PoliticalAims.KindOf(lord, target, isSiege) switch
    {
        PoliticalKind.DisputedPlace => new LordReason(ReasonKind.DisputedPlace),
        PoliticalKind.WarAim => new LordReason(ReasonKind.WarAim),
        PoliticalKind.Claim => new LordReason(ReasonKind.ClanClaim),
        _ => OfWarPlan(lord, target, isSiege),
    };

    private static LordReason OfWarPlan(MobileParty lord, Settlement target, bool isSiege)
    {
        if (!ModSettings.OneWarAtATime || lord.MapFaction is not Kingdom realm || !WarPlans.IsAgainstMainEnemy(realm, target, isSiege)) return default;
        bool isRebel = target.MapFaction is Kingdom enemy && PoliticalAims.IsRebel(realm, enemy);
        return new LordReason(isRebel ? ReasonKind.AgainstRebels : ReasonKind.MainEnemy, target.MapFaction);
    }

    private static LordReason OfDefense(MobileParty lord, Settlement place)
    {
        if (!place.IsUnderSiege && !place.IsUnderRaid) return default;
        if (BreakIns.IsOnHisWay(lord, place)) return new LordReason(ReasonKind.BreaksIn);
        if (place.OwnerClan == lord.LeaderHero.Clan) return new LordReason(ReasonKind.OwnPlaceInDanger);
        if (PoliticalAims.IsDisputedAndOurs(lord.MapFaction, place)) return new LordReason(ReasonKind.DisputedPlace);
        if (place.IsUnderSiege && Devotions.DefendsForFaith(lord.LeaderHero, place)) return new LordReason(ReasonKind.HolyTown, place);
        // The strength the game uses for his score (AiMilitaryBehavior).
        return ModSettings.HelpBesieged && place is { IsFortification: true, IsUnderSiege: true } && Reliefs.CallsFor(lord, place, lord.GetTotalLandStrengthWithFollowers(), out _, isGlance: true)
            ? new LordReason(ReasonKind.EnoughHelp)
            : default;
    }

    // Bellum Civile lets armies follow a friendly one with the order for a chase.
    private static bool AreAtWar(MobileParty lord, IFaction? other) => other != null && lord.MapFaction.IsAtWarWith(other);
}
