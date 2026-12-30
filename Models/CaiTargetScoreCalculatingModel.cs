using System;
using CampaignAIOverhaul.Behaviors;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Models;

// CAI-FEATURE: Lords finish what they start: no turning back from a siege when a few more men enter the place | gate: setting:KeepGoals | Wrapper: the game's own siege score, asked again with a lower limit
// CAI-FEATURE: Lords secure what they capture: fewer sieges of places they could not hold | gate: setting:SecureCastles | Wrapper: lowers the siege score by the garrison the attackers could leave behind
// CAI-FEATURE: Lords help besieged places: they go when all together are enough | gate: setting:HelpBesieged | Wrapper: the game's own defense score, asked again with the men of everybody who could come
// CAI-FEATURE: Lords help besieged places: attackers expect that help | gate: setting:HelpBesieged | Wrapper: lowers the siege score by the men who could come to help
// CAI-FEATURE: Realms fight one war at a time: sieges and raids | gate: setting:OneWarAtATime | Wrapper: raises the scores against the main enemy, lowers the others
// CAI-FEATURE: Lords free captives: armies prefer the place they are held in | gate: setting:FreeCaptives | Wrapper: raises the siege score of that place
// CAI-FEATURE: Lords take revenge: armies prefer the places of that clan | gate: setting:TakeRevenge | Wrapper: raises the siege score of its places
// CAI-FEATURE: Raids follow character and anger | gate: setting:RaidsFollowCharacter | Wrapper: the raid score times mercy, anger at the owner and wealth of the village
// CAI-FEATURE: Lords follow their faith (Faiths of Calradia) | gate: setting:FollowFaith | Wrapper: raises the siege score of lost holy towns, lowers raids on villages of the own faith and raises those on a hostile one
// CAI-FEATURE: Lords follow the war aims of Bellum Civile | gate: setting:FollowWarAims | Wrapper: raises the scores of places of the aim and of own claims, lowers villages that already brought war score
// CAI-FEATURE: Feuds and rebellions of Bellum Civile come first | gate: setting:FeudsAndRebellions | Wrapper: raises the siege, help and patrol score of the disputed place, lowers the other places of the feud opponent
// CAI-FEATURE: Clans tired of a war of Bellum Civile fight less, nobody attacks while peace is negotiated | gate: setting:WarWill | Wrapper: lowers the siege and raid scores
// None of our rules returns 0: Bellum Civile takes that for "too weak" and ends a royal order. What they forbid gets a tiny score, and
// GoalKeeper takes it out of the choice of the AI lords.
internal sealed class CaiTargetScoreCalculatingModel : TargetScoreCalculatingModel
{
    private bool _isBroken;

    public override float TravelingToAssignmentFactor => BaseModel.TravelingToAssignmentFactor;

    public override float BesiegingFactor => BaseModel.BesiegingFactor;

    public override float AssaultingTownFactor => BaseModel.AssaultingTownFactor;

    public override float RaidingFactor => BaseModel.RaidingFactor;

    public override float DefendingFactor => BaseModel.DefendingFactor;

    public override float GetDefensivePatrollingFactor(bool isNavalPatrolling) => BaseModel.GetDefensivePatrollingFactor(isNavalPatrolling);

    public override float GetOffensivePatrollingFactor(bool isNavalPatrolling) => BaseModel.GetOffensivePatrollingFactor(isNavalPatrolling);

    public override float CalculateDefensivePatrollingScoreForSettlement(Settlement settlement, bool isTargetingPort, MobileParty mobileParty)
    {
        float score = BaseModel.CalculateDefensivePatrollingScoreForSettlement(settlement, isTargetingPort, mobileParty);
        if (score <= 0f || _isBroken || LordParties.IsOfPlayerClan(mobileParty)) return score;
        try
        {
            return score * DisputedDefenseFactor(settlement, mobileParty);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
            return score;
        }
    }

    public override float CalculateOffensivePatrollingScoreForSettlement(Settlement settlement, bool isTargetingPort, MobileParty mobileParty) =>
        BaseModel.CalculateOffensivePatrollingScoreForSettlement(settlement, isTargetingPort, mobileParty);

    public override float CurrentObjectiveValue(MobileParty mobileParty) => BaseModel.CurrentObjectiveValue(mobileParty);

    public override float GetTargetScoreForFaction(Settlement targetSettlement, Army.ArmyTypes missionType, MobileParty mobileParty, float ourStrength)
    {
        float score = BaseModel.GetTargetScoreForFaction(targetSettlement, missionType, mobileParty, ourStrength);
        if (_isBroken || LordParties.IsOfPlayerClan(mobileParty)) return score;

        try
        {
            if (score <= 0f && missionType == Army.ArmyTypes.Besieger) score = KeepGoingScore(targetSettlement, mobileParty, ourStrength);
            if (score <= 0f)
            {
                if (missionType == Army.ArmyTypes.Besieger && ModSettings.LoggingEnabled) NoteTooStrong(targetSettlement, mobileParty, ourStrength);
                return score;
            }

            return missionType switch
            {
                Army.ArmyTypes.Besieger => SiegeScore(targetSettlement, mobileParty, ourStrength, score),
                Army.ArmyTypes.Raider => RaidScore(targetSettlement, mobileParty, score),
                Army.ArmyTypes.Defender => HelpScore(targetSettlement, mobileParty, ourStrength, score),
                _ => score,
            };
        }
        catch (Exception ex)
        {
            TurnOff(ex);
            return score;
        }
    }

    private void TurnOff(Exception ex)
    {
        _isBroken = true;
        CaiLog.Error("The scores of sieges, raids and help are no longer changed in this session.", ex);
    }

    // The game says no. If only his strength is in the way and he has set out for this place already, a lower limit counts.
    // Still 0 = even that is too much, or the game has another reason.
    private float KeepGoingScore(Settlement place, MobileParty attackers, float strength)
    {
        if (!ModSettings.KeepGoals || place.SiegeEvent != null || GoalKeeper.Current?.HasSetOutToBesiege(attackers, place) != true) return 0f;

        const float Allowance = Balance.Goals.SetOutRatio / Balance.Goals.KeepGoingRatio;
        float score = BaseModel.GetTargetScoreForFaction(place, Army.ArmyTypes.Besieger, attackers, strength * Allowance) / Allowance;
        if (score > 0f && ModSettings.LoggingEnabled) TargetLog.AddKept(attackers, place, strength);
        return score;
    }

    private static float SiegeScore(Settlement place, MobileParty attackers, float strength, float score)
    {
        // A siege that is already going on is finished or helped as before.
        if (place.Town == null || place.SiegeEvent != null) return score;
        SiegeScoreParts parts = PartsOf(place, attackers, strength, score);
        if (ModSettings.LoggingEnabled) TargetLog.AddLook(attackers, place, strength, parts);

        // Garrison and help: the worse reason counts, not both.
        return parts.Game * parts.Politics * parts.War * parts.Motives * Math.Min(parts.Garrison, parts.Help);
    }

    private static SiegeScoreParts PartsOf(Settlement place, MobileParty attackers, float strength, float score)
    {
        SiegeScoreParts parts = new(score) { Politics = PoliticalAims.ScoreFactor(attackers, place, isSiege: true) };
        if (attackers.MapFaction.Fiefs.Count == 0) return parts; // apart from its politics, a realm without land takes what it can get
        return parts with
        {
            War = ModSettings.OneWarAtATime ? WarPlans.ScoreFactor(attackers, place, isSiege: true) : 1f,
            Motives = Motives.SiegeFactor(attackers, place),
            Garrison = ModSettings.SecureCastles ? Garrisons.OutlookFor(attackers, strength, place).SiegeScoreFactor : 1f,
            Help = ModSettings.HelpBesieged ? ReliefRules.SiegeScoreFactor(Reliefs.HelpFor(place), strength) : 1f,
        };
    }

    private static void NoteTooStrong(Settlement place, MobileParty attackers, float strength)
    {
        if (place.Town != null && place.SiegeEvent == null) TargetLog.AddLook(attackers, place, strength, new SiegeScoreParts(0f));
    }

    // War plan and politics do not stop a raid that is already going on.
    private static float RaidScore(Settlement village, MobileParty raiders, float score)
    {
        score *= PoliticalAims.ScoreFactor(raiders, village, isSiege: false);
        if (ModSettings.OneWarAtATime && raiders.MapEvent == null) score *= WarPlans.ScoreFactor(raiders, village, isSiege: false);
        return score * Raids.ScoreFactor(raiders, village);
    }

    // The game compares only this lord and those already on their way with the besiegers. So everybody waits for somebody else.
    private float HelpScore(Settlement place, MobileParty lord, float strength, float score) =>
        CalledScore(place, lord, strength, score) * DisputedDefenseFactor(place, lord);

    private float CalledScore(Settlement place, MobileParty lord, float strength, float score)
    {
        if (!ModSettings.HelpBesieged || place.SiegeEvent == null || !LordParties.DecidesForHimself(lord)) return score;
        if (!Reliefs.CallsFor(lord, place, strength, out ReliefOutlook outlook)) return score;
        return Math.Max(score, BaseModel.GetTargetScoreForFaction(place, Army.ArmyTypes.Defender, lord, strength + outlook.UnseenByGame));
    }

    // The side that holds the disputed place of a private feud keeps an eye on it.
    private static float DisputedDefenseFactor(Settlement place, MobileParty lord) =>
        PoliticalAims.IsDisputedAndOurs(lord.MapFaction, place) ? Balance.Politics.DisputedDefenseFactor : 1f;
}
