using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;

namespace CampaignAIImprovements.Core;

// Will a besieged place hold? The game's own storm check (BesiegerCamp) turned around: at 1 or more the besiegers do not storm yet.
// Only for places under siege.
internal static class SiegeOdds
{
    // With the engines that will stand when the storm comes.
    internal static float For(Settlement place, float inside, float besiegers) =>
        BreakInRules.Odds(inside, WallAdvantage(place), BreakInRules.WallPower(place.SiegeEvent.SiegeStartTime.ElapsedHoursUntilNow), besiegers);

    // The same some hours from now, if nobody comes or falls until then.
    internal static float In(float hours, Settlement place) =>
        BreakInRules.Odds(StrengthInside(place), WallAdvantage(place), BreakInRules.WallPower(place.SiegeEvent.SiegeStartTime.ElapsedHoursUntilNow + hours), StrengthOfBesiegers(place.SiegeEvent));

    // As the game sees it this moment. Only for the log.
    internal static float Today(Settlement place, float inside, float besiegers)
    {
        float power = BreakInRules.WallPowerToday(place.SiegeEvent.SiegeStartTime.ElapsedHoursUntilNow, WorksOf(place.SiegeEvent));
        return BreakInRules.Odds(inside, Campaign.Current.Models.CombatSimulationModel.GetSettlementAdvantage(place), power, besiegers);
    }

    internal static float WallAdvantage(Settlement place) =>
        BreakInRules.WallAdvantage(place.Town?.GetWallLevel() ?? 1, place.SettlementTotalWallHitPoints < Balance.BreakIn.FallenWallsPoints, WorksOf(place.SiegeEvent));

    // Garrison, militia and lords.
    internal static float StrengthInside(Settlement place)
    {
        float strength = 0f;
        IFaction? besiegers = place.SiegeEvent.BesiegerCamp.MapFaction;
        for (int i = 0; i < place.Parties.Count; i++)
        {
            MobileParty party = place.Parties[i];
            if (!party.IsActive || party.IsVillager || party.IsCaravan || besiegers == null || !party.MapFaction.IsAtWarWith(besiegers)) continue;
            if (party.Aggressiveness > Balance.BreakIn.MinAggressiveness || party.IsMilitia || party.IsGarrison) strength += party.Party.CalculateCurrentStrength();
        }

        return strength * InsideFactor(place);
    }

    // The game's own handicap for the player's battles.
    internal static float InsideFactor(Settlement place) => MobileParty.MainParty?.CurrentSettlement == place ? Balance.BreakIn.PlayerInsideFactor : 1f;

    internal static float StrengthOfBesiegers(SiegeEvent siege)
    {
        float strength = 0f;
        int index = -1;
        while (siege.BesiegerCamp.GetNextInvolvedPartyForEventType(ref index) is { } party) strength += party.CalculateCurrentStrength();
        return strength;
    }

    private static SiegeWorks WorksOf(SiegeEvent siege)
    {
        SiegeWorks works = default;
        foreach (SiegeEvent.SiegeEngineConstructionProgress engine in siege.GetSiegeEventSide(BattleSideEnum.Attacker).SiegeEngines.AllSiegeEngines())
        {
            if (!engine.IsConstructed) continue;
            SiegeEngineType type = engine.SiegeEngine;
            if (type == DefaultSiegeEngineTypes.Ram) works.HasRam = true;
            else if (type == DefaultSiegeEngineTypes.ImprovedRam) works.HasRam = works.HasImprovedRam = true;
            else if (type == DefaultSiegeEngineTypes.SiegeTower) works.Towers++;
            else if (type == DefaultSiegeEngineTypes.Trebuchet || type == DefaultSiegeEngineTypes.Onager || type == DefaultSiegeEngineTypes.Ballista) works.Engines++;
            else if (type == DefaultSiegeEngineTypes.FireOnager || type == DefaultSiegeEngineTypes.FireBallista) works.FireEngines++;
        }

        return works;
    }
}
