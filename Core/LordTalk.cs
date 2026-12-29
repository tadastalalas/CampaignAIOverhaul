using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Core;

// What a lord answers when you ask him what he is doing, and whom he answers. Only reads.
internal static class LordTalk
{
    // Lords with a party of their own. Not your enemies, and nobody who dislikes you.
    internal static bool CanBeAsked(Hero lord)
    {
        if (!ModSettings.AskLords || !lord.IsLord || lord.IsPrisoner) return false;
        if (lord.PartyBelongedTo is not { IsLordParty: true, IsMainParty: false } party || party.LeaderHero != lord) return false;
        Hero you = Hero.MainHero;
        if (lord.Clan == you.Clan) return true;
        return !(lord.MapFaction is { } his && you.MapFaction is { } yours && his.IsAtWarWith(yours))
               && !Hearts.Resents(lord, you) && Relations.Between(lord, you) > Balance.Talk.DislikeRelation;
    }

    // Friends and lords of your own realm hide nothing.
    internal static bool IsOpen(Hero lord)
    {
        Hero you = Hero.MainHero;
        return lord.Clan == you.Clan || (you.MapFaction is Kingdom realm && lord.MapFaction == realm)
               || Hearts.IsLoved(lord, you) || Hearts.IsFriend(lord, you) || Relations.Between(lord, you) >= Balance.Talk.FriendRelation;
    }

    // plan: null when another mod or you decide for him. Then only his order counts.
    internal static LordAnswer AnswerOf(MobileParty party, LordPlan? plan)
    {
        if (party.Army is { } army && army.LeaderParty != party)
        {
            bool hasArrived = party.AttachedTo != null; // called lords belong to the army before they reach it
            if (army.LeaderParty.IsMainParty) return new LordAnswer { Topic = hasArrived ? TalkTopic.WithYou : TalkTopic.JoinsYou };
            return new LordAnswer { Topic = hasArrived ? TalkTopic.WithArmy : TalkTopic.JoinsArmy, Hero = army.LeaderParty.LeaderHero };
        }

        LordOrder order = LordOrder.Of(party);
        if (order.Kind == GoalKind.Chase) return new LordAnswer { Topic = party.TargetParty == null ? TalkTopic.Nothing : TalkTopic.Chase, Enemy = party.TargetParty };
        if (LordParties.IsGathering(party)) return new LordAnswer { Topic = TalkTopic.GathersArmy };
        if (plan?.Calm is { } calm) return OfCalm(party, calm);

        Settlement? place = order.Target ?? party.CurrentSettlement;
        if (place == null) return default;
        bool isThere = party.CurrentSettlement == place;
        TalkTopic topic = order.Kind switch
        {
            _ when plan is { IsSecuring: true } => TalkTopic.Secure,
            GoalKind.Siege => party.BesiegedSettlement == place ? TalkTopic.AtTheWalls : TalkTopic.Siege,
            GoalKind.Raid => TalkTopic.Raid,
            GoalKind.Defend => TalkTopic.Defend,
            GoalKind.Patrol => TalkTopic.Patrol,
            _ when plan is { IsRecovering: true } => TalkTopic.Recover,
            _ when isThere => TalkTopic.Rest,
            GoalKind.Visit => TalkTopic.Travel,
            _ => TalkTopic.Nothing,
        };
        return new LordAnswer { Topic = topic, Place = place };
    }

    private static LordAnswer OfCalm(MobileParty party, CalmPlan calm)
    {
        if (calm.Supplies is { } market) return new LordAnswer { Topic = TalkTopic.Supplies, Place = market, Next = TalkNext.Goal, NextPlace = calm.Place };

        Hero lord = party.LeaderHero;
        bool isThere = party.CurrentSettlement == calm.Place;
        Hero? host = calm.Host != null && !Hearts.IsSecretVisit(lord, calm.Host) ? calm.Host : null; // nobody tells you about an affair
        TalkTopic topic = calm.Step switch
        {
            CalmStep.Tournament => TalkTopic.Tournament,
            CalmStep.Pilgrimage => TalkTopic.Pilgrimage,
            CalmStep.HolyDay => TalkTopic.HolyDay,
            _ when host != null => host == Hero.MainHero ? TalkTopic.VisitsYou : TalkTopic.VisitsLord,
            CalmStep.Patrol or CalmStep.Home when calm.Place.IsVillage && Politics.VillageOf(lord) == calm.Place => TalkTopic.OwnVillage,
            CalmStep.Patrol => TalkTopic.Patrol,
            CalmStep.Home when calm.Place.OwnerClan == lord.Clan => isThere ? TalkTopic.AtHome : TalkTopic.Homeward,
            _ => isThere ? TalkTopic.Rest : TalkTopic.Travel,
        };

        Settlement? home = CalmTimes.HomeOf(lord);
        TalkNext next = CalmRules.NextOf(calm.Step) switch
        {
            CalmStep.Patrol when home != null => TalkNext.Patrol,
            CalmStep.Home => home != null ? TalkNext.Home : TalkNext.None,
            _ => TalkNext.Outing,
        };
        return new LordAnswer
        {
            Topic = topic,
            Place = calm.Place,
            Hero = host,
            Days = calm.EndHour is { } end ? Math.Max(1, (int)Math.Round((end - CampaignTime.Now.ToHours) / CampaignTime.HoursInDay)) : 0,
            Next = next,
            NextPlace = next == TalkNext.Home ? home : null,
        };
    }
}
