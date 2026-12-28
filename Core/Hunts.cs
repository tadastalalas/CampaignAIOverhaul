using System;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using static Helpers.DistanceHelper;

namespace CampaignAIOverhaul.Core;

// Enemy armies as the leader of an army sees them. Only reads.
internal static class Hunts
{
    private static float AverageSpeed => Campaign.Current.EstimatedAverageLordPartySpeed;

    // The closest one he can beat and catch. Yours counts like every other. The log hears of those close by that he leaves alone.
    internal static MobileParty? FindFor(MobileParty army, out HuntOdds odds, HuntLog? log = null)
    {
        MobileParty? closest = null;
        odds = default;
        MBReadOnlyList<Kingdom> realms = Kingdom.All;
        for (int i = 0; i < realms.Count; i++)
        {
            if (!army.MapFaction.IsAtWarWith(realms[i])) continue;
            MBReadOnlyList<Army> armies = realms[i].Armies;
            for (int j = 0; j < armies.Count; j++)
            {
                if (armies[j].LeaderParty is not { } enemy) continue;
                HuntBar bar = WhyNot(army, enemy, isUnderWay: false, out HuntOdds one);
                if (bar != HuntBar.None)
                {
                    if (bar is not (HuntBar.Gone or HuntBar.Hidden or HuntBar.TooFar)) log?.AddLeftAlone(army, enemy, bar);
                    continue;
                }

                if (closest != null && one.Hours >= odds.Hours) continue;
                closest = enemy;
                odds = one;
            }
        }

        return closest;
    }

    // From the cheap questions to the expensive ones. None = he goes, or goes on.
    internal static HuntBar WhyNot(MobileParty army, MobileParty enemy, bool isUnderWay, out HuntOdds odds)
    {
        odds = default;
        if (IsGone(army, enemy)) return HuntBar.Gone;
        if (enemy.CurrentSettlement != null || enemy.IsCurrentlyAtSea || enemy.IsTransitionInProgress || enemy.ShouldBeIgnored) return HuntBar.Hidden;

        // The real way is never shorter than the straight line.
        float range = HuntRules.Range(isUnderWay);
        float distance = army.Position.Distance(enemy.Position);
        if (distance > range * AverageSpeed) return HuntBar.TooFar;

        bool isPinned = enemy.BesiegedSettlement != null || enemy.MapEvent != null;
        if (!isUnderWay)
        {
            if (enemy.MapEvent is { IsRaid: false }) return HuntBar.InBattle;
            bool isThreat = PlaceOf(enemy)?.MapFaction == army.MapFaction;
            if (isThreat && ModSettings.HelpBesieged && enemy.BesiegedSettlement != null) return HuntBar.LeftToHelpers;
            if (!isThreat && army.MapFaction is Kingdom realm && PoliticalAims.IsLeavingTheWar(realm, enemy.MapFaction)) return HuntBar.PeaceIsNear;
        }

        // The speed the game compares, too: without the ground each of them happens to stand on.
        float toCatchUp = Math.Min(distance, Balance.Hunt.FleeHours * AverageSpeed);
        if (!HuntRules.CanCatch(isPinned, toCatchUp, army.LastCalculatedBaseSpeed, enemy.LastCalculatedBaseSpeed, isUnderWay)) return HuntBar.TooFast;

        float theirs = StrengthOf(enemy);
        float ours = StrengthAgainst(army, enemy, out float others);
        if (ours < theirs * HuntRules.NeededRatio(army.LeaderHero.GetTraitLevel(DefaultTraits.Valor), isUnderWay)) return HuntBar.TooStrong;
        if (!isUnderWay && others >= theirs * Balance.Hunt.EnoughOthersRatio) return HuntBar.EnoughOthers;

        // Not the way from party to party: closer than 50 the game takes the straight line for it, across mountains and water.
        float hours = FindClosestDistanceFromMobilePartyToPoint(army, enemy.Position, MobileParty.NavigationType.Default) / AverageSpeed;
        odds = new HuntOdds { Ours = ours, Theirs = theirs, Hours = hours, IsPinned = isPinned };
        return hours > range ? HuntBar.TooFar : HuntBar.None;
    }

    internal static bool IsGone(MobileParty army, MobileParty enemy) =>
        !enemy.IsActive || enemy.Army?.LeaderParty != enemy || !army.MapFaction.IsAtWarWith(enemy.MapFaction);

    internal static bool IsAfter(MobileParty army, MobileParty enemy) => army.DefaultBehavior == AiBehavior.GoAroundParty && army.TargetParty == enemy;

    // Where he fights, or goes to fight.
    private static Settlement? PlaceOf(MobileParty enemy) =>
        enemy.MapEvent?.MapEventSettlement ?? enemy.BesiegedSettlement
        ?? (enemy.DefaultBehavior is AiBehavior.BesiegeSettlement or AiBehavior.RaidSettlement ? enemy.TargetSettlement : null);

    // With those who still have to join his army, and everybody of his side around him.
    private static float StrengthOf(MobileParty enemy)
    {
        float strength = 0f, radius = Balance.Hunt.FriendHours * AverageSpeed;
        MBReadOnlyList<WarPartyComponent> parties = enemy.MapFaction.WarPartyComponents;
        for (int i = 0; i < parties.Count; i++)
        {
            MobileParty party = parties[i].MobileParty;
            if (party.IsActive && (party.Army == enemy.Army || party.Position.Distance(enemy.Position) <= radius)) strength += party.Party.EstimatedStrength;
        }

        return strength;
    }

    // Friends count when they are close to the enemy and free to join the battle, but never you: the game does not count on you either
    // (DefaultMobilePartyAIModel). others = armies that go after the enemy already, wherever they are.
    private static float StrengthAgainst(MobileParty army, MobileParty enemy, out float others)
    {
        others = 0f;
        float strength = LordParties.StrengthOf(army), radius = Balance.Hunt.FriendHours * AverageSpeed;
        MBReadOnlyList<WarPartyComponent> parties = army.MapFaction.WarPartyComponents;
        for (int i = 0; i < parties.Count; i++)
        {
            MobileParty party = parties[i].MobileParty;
            if (party == army || !party.IsActive || party.AttachedTo == army) continue;
            if (IsAfter(party, enemy)) others += LordParties.StrengthOf(party);
            if (party.IsMainParty || party.AttachedTo is { IsMainParty: true }) continue;
            if (party.BesiegedSettlement != null || party.CurrentSettlement is { IsUnderSiege: true } || (party.MapEvent != null && party.MapEvent != enemy.MapEvent)) continue;
            if (party.Position.Distance(enemy.Position) <= radius) strength += party.Party.EstimatedStrength;
        }

        return strength;
    }
}
