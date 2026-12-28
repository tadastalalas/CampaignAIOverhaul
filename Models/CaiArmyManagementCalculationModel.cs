using System;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace CampaignAIOverhaul.Models;

// CAI-FEATURE: Realms fight one war at a time: who stays at home when the army is called | gate: setting:OneWarAtATime | Wrapper: takes lords with a threatened home and unhappy lords off the list
// CAI-FEATURE: Lords help besieged places: nobody is called away from his own clan's besieged town or castle | gate: setting:HelpBesieged | Wrapper: takes these lords off the list
// CAI-FEATURE: Dramalord and Bonds of Calradia: nobody marches with someone he hates | gate: setting:LoveAndHatred | Wrapper: takes these lords off the list of AI armies; in your army screen a lord who hates you cannot be called, unless you rule
// Bellum Civile's army model asks the earlier one and takes everybody off the list who refuses to come. This mod loads after it
// (_Module\SubModule.xml), so ours only shortens that list.
internal sealed class CaiArmyManagementCalculationModel : ArmyManagementCalculationModel
{
    private bool _isBroken;

    public override float AIMobilePartySizeRatioToCallToArmy => BaseModel.AIMobilePartySizeRatioToCallToArmy;

    public override float PlayerMobilePartySizeRatioToCallToArmy => BaseModel.PlayerMobilePartySizeRatioToCallToArmy;

    public override float MinimumNeededFoodInDaysToCallToArmy => BaseModel.MinimumNeededFoodInDaysToCallToArmy;

    public override float MaximumDistanceToCallToArmy => BaseModel.MaximumDistanceToCallToArmy;

    public override int InfluenceValuePerGold => BaseModel.InfluenceValuePerGold;

    public override int AverageCallToArmyCost => BaseModel.AverageCallToArmyCost;

    public override int CohesionThresholdForDispersion => BaseModel.CohesionThresholdForDispersion;

    public override float MaximumWaitTime => BaseModel.MaximumWaitTime;

    public override bool CanPlayerCreateArmy(out TextObject disabledReason) => BaseModel.CanPlayerCreateArmy(out disabledReason);

    public override int CalculatePartyInfluenceCost(MobileParty armyLeaderParty, MobileParty party) => BaseModel.CalculatePartyInfluenceCost(armyLeaderParty, party);

    public override float DailyBeingAtArmyInfluenceAward(MobileParty armyMemberParty) => BaseModel.DailyBeingAtArmyInfluenceAward(armyMemberParty);

    public override int CalculateTotalInfluenceCost(Army army, float percentage) => BaseModel.CalculateTotalInfluenceCost(army, percentage);

    public override float GetPartySizeScore(MobileParty party) => BaseModel.GetPartySizeScore(party);

    // Your army screen.
    public override bool CheckPartyEligibility(MobileParty party, out TextObject explanation)
    {
        if (!BaseModel.CheckPartyEligibility(party, out explanation)) return false;
        if (_isBroken || party.LeaderHero is not { } lord || LordParties.IsOfPlayerClan(party) || Hero.MainHero.MapFaction?.Leader == Hero.MainHero) return true;
        try
        {
            if (!Hearts.Resents(lord, Hero.MainHero)) return true;
            explanation = Texts.HatesYou(lord);
            return false;
        }
        catch (Exception ex)
        {
            TurnOff(ex);
            return true;
        }
    }

    public override int GetPartyRelation(Hero hero) => BaseModel.GetPartyRelation(hero);

    public override ExplainedNumber CalculateDailyCohesionChange(Army army, bool includeDescriptions = false) => BaseModel.CalculateDailyCohesionChange(army, includeDescriptions);

    public override int CalculateNewCohesion(Army army, PartyBase newParty, int calculatedCohesion, int sign) => BaseModel.CalculateNewCohesion(army, newParty, calculatedCohesion, sign);

    public override int GetCohesionBoostInfluenceCost(Army army, int percentageToBoost = 100) => BaseModel.GetCohesionBoostInfluenceCost(army, percentageToBoost);

    // Only the armies of AI lords. You choose the parties of your own armies yourself.
    public override bool CanLordCreateArmy(MobileParty leaderParty, out MBList<MobileParty> possibleArmyMembers)
    {
        bool canCreate = BaseModel.CanLordCreateArmy(leaderParty, out possibleArmyMembers);
        if (!canCreate || _isBroken || leaderParty.MapFaction is not Kingdom realm || LordParties.IsOfPlayerClan(leaderParty)) return canCreate;
        if (!ModSettings.OneWarAtATime && !ModSettings.HelpBesieged && !ModSettings.LoveAndHatred) return true;
        try
        {
            return LeaveSomeAtHome(realm, leaderParty, possibleArmyMembers);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
            return canCreate;
        }
    }

    private void TurnOff(Exception ex)
    {
        _isBroken = true;
        CaiLog.Error("Everybody may be called to an army again in this session.", ex);
    }

    // False = without those who stay at home it is no army any more. Then the game expects an empty list.
    private static bool LeaveSomeAtHome(Kingdom realm, MobileParty leader, MBList<MobileParty> members)
    {
        int called = members.Count;
        bool someStayAtHome = ModSettings.OneWarAtATime || ModSettings.HelpBesieged;
        bool isOfRuler = realm.Leader == leader.LeaderHero; // his call is a duty
        for (int i = called - 1; i >= 0; i--)
        {
            if (members[i].LeaderHero is not { } lord || LordParties.IsOfPlayerClan(members[i])) continue;
            if (someStayAtHome && WarPlans.StaysAtHome(realm, lord, leader.LeaderHero.Clan))
            {
                members.RemoveAt(i);
            }
            else if (!isOfRuler && Hearts.KeepApart(leader.LeaderHero, lord))
            {
                HeartsLog.NoteNotCalled(leader.LeaderHero, lord);
                members.RemoveAt(i);
            }
        }

        if (members.Count == called) return true;
        if (members.Count > 0)
        {
            if (realm.Fiefs.Count == 0) return true; // for a realm without land the game asks for no smallest strength
            float strength = SiegeStrengthOf(leader);
            for (int i = 0; i < members.Count; i++) strength += SiegeStrengthOf(members[i]);
            if (strength >= Balance.Wars.MinArmyStrength) return true;
        }

        members.Clear();
        return false;
    }

    private static float SiegeStrengthOf(MobileParty party) => party.Party.GetCustomStrength(BattleSideEnum.Attacker, MapEvent.PowerCalculationContext.Siege);
}