using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Core;

// Raids as the lords see them: who wants to raid, and which army could stop it. Never saved.
internal static class Raids
{
    private static long _day = -1;
    private static float _averageHearths;

    internal static void Clear() => _day = -1;

    // Of all villages, worked out once a day.
    internal static float AverageHearths()
    {
        long day = (long)(CampaignTime.Now.ToHours / CampaignTime.HoursInDay);
        if (day == _day) return _averageHearths;
        _day = day;
        MBReadOnlyList<Village> villages = Village.All;
        float sum = 0f;
        for (int i = 0; i < villages.Count; i++) sum += villages[i].Hearth;
        _averageHearths = villages.Count > 0 ? sum / villages.Count : 0f;
        return _averageHearths;
    }

    internal static RaidWish WishOf(Hero raider, Settlement village) => new()
    {
        Character = RaidRules.CharacterFactor(raider.GetTraitLevel(DefaultTraits.Mercy)),
        Anger = RaidRules.AngerFactor(Grudges.IsAgainst(raider, village.OwnerClan), RelationTo(raider, village)),
        Wealth = RaidRules.WealthFactor(village.Village.Hearth, AverageHearths()),
        Faith = Devotions.RaidFactor(raider, village),
    };

    // For the score of a raid. 1 = like the game.
    internal static float ScoreFactor(MobileParty raider, Settlement village)
    {
        if (!ModSettings.RaidsFollowCharacter) return raider.LeaderHero is { } hero && raider.MapEvent == null ? Devotions.RaidFactor(hero, village) : 1f;
        float factor = WishTo(raider, village);
        return factor > 0f ? factor : Balance.Politics.ForbiddenFactor;
    }

    // A village that he does not raid now, whatever else there is.
    internal static bool Forbids(MobileParty raider, Settlement village) => ModSettings.RaidsFollowCharacter && WishTo(raider, village) <= 0f;

    // 0 = never. While he raids, no other village counts: he does not leave one half looted for the next. Nobody raids the poorest ones.
    private static float WishTo(MobileParty raider, Settlement village)
    {
        if (raider.LeaderHero is not { } hero) return 1f;
        RaidWish wish = WishOf(hero, village);
        if (raider.MapEvent is not { IsRaid: true } raid) return wish.Total;
        return raid.MapEventSettlement == village ? wish.Underway : 0f;
    }

    internal static int RelationTo(Hero raider, Settlement village) =>
        village.OwnerClan?.Leader is { } owner ? Relations.Between(raider, owner) : 0;

    // Is the village close enough for an army to turn aside? The real way is never shorter than the straight line.
    internal static bool IsNear(MobileParty army, Settlement village, out float hours)
    {
        hours = float.MaxValue;
        if (army.Position.Distance(village.GatePosition) > Balance.Raids.HelpHours * Campaign.Current.EstimatedAverageLordPartySpeed) return false;
        hours = Reliefs.MarchHoursTo(army, village);
        return hours <= Balance.Raids.HelpHours;
    }

    // Enough others of his side are on their way to this raided village, or fight there already. The game offers its defence to everybody all
    // the same, so two dozen lords would ride out for a few bandits.
    internal static bool HasEnoughHelp(MobileParty lord, Settlement village)
    {
        if (village.IsUnderSiege || village.LastAttackerParty is not { IsActive: true } raider) return false;
        float needed = LordParties.StrengthOf(raider) * Balance.Raids.EnoughHelpRatio;
        MBReadOnlyList<WarPartyComponent> parties = lord.MapFaction.WarPartyComponents;
        for (int i = 0; i < parties.Count && needed > 0f; i++)
        {
            MobileParty other = parties[i].MobileParty;
            if (other == lord || !other.IsActive || other.AttachedTo != null) continue;
            if (Reliefs.IsHeadingTo(other, village) || other.MapEvent?.MapEventSettlement == village) needed -= LordParties.StrengthOf(other);
        }

        return needed <= 0f;
    }

    // army = the leader. What he does already comes first, then what holds him back.
    // against = the strength around the raider.
    internal static RaidAnswer AnswerOf(MobileParty army, MobileParty raider, Settlement village, float against)
    {
        if (army.ShortTermBehavior == AiBehavior.EngageParty && army.ShortTermTargetParty == raider) return RaidAnswer.Attacks;
        if (army.MapEvent is { } battle) return battle == raider.MapEvent || (battle.IsRaid && battle.MapEventSettlement == village) ? RaidAnswer.Attacks : RaidAnswer.InBattle;
        if (army.CurrentSettlement is { IsUnderSiege: true }) return RaidAnswer.Besieged;
        if (army.BesiegedSettlement != null) return RaidAnswer.Besieges;
        if (army.Ai.IsDisabled) return RaidAnswer.Rests;
        if (!LordParties.DecidesForHimself(army) || army.Ai.DoNotMakeNewDecisions) return RaidAnswer.NotHisChoice;
        if (LordParties.IsGathering(army)) return RaidAnswer.Gathers;
        if (army.DefaultBehavior == AiBehavior.DefendSettlement && army.TargetSettlement is { IsFortification: true, IsUnderSiege: true }) return RaidAnswer.Relieves;
        if (army.DefaultBehavior == AiBehavior.GoAroundParty) return RaidAnswer.FollowsParty;
        if (army.ShortTermBehavior == AiBehavior.EngageParty) return RaidAnswer.Chases;
        if (MobileParty.IsFleeBehavior(army.ShortTermBehavior)) return RaidAnswer.Flees;
        if (!Campaign.Current.Models.MobilePartyAIModel.ShouldConsiderAttacking(army, raider)) return RaidAnswer.NotAllowed;
        return LordParties.StrengthOf(army) >= against * Balance.Raids.HelpRatio ? RaidAnswer.Free : RaidAnswer.TooWeak;
    }

    // With everybody of his side who is close enough to help him.
    internal static float StrengthAround(MobileParty raider)
    {
        float strength = raider.Party.EstimatedStrength;
        if (raider.MapFaction is not { } side) return strength;
        float radius = Campaign.Current.Models.EncounterModel.GetEncounterJoiningRadius * Balance.Raids.FriendRadiusFactor;
        MBReadOnlyList<WarPartyComponent> parties = side.WarPartyComponents;
        for (int i = 0; i < parties.Count; i++)
        {
            MobileParty party = parties[i].MobileParty;
            if (party != raider && party.IsActive && party.Position.Distance(raider.Position) <= radius) strength += party.Party.EstimatedStrength;
        }

        return strength;
    }
}
