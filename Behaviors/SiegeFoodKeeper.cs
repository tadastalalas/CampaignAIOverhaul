using System;
using CampaignAIImprovements.Core;
using CampaignAIImprovements.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace CampaignAIImprovements.Behaviors;

// CAI-FEATURE: Lords break into besieged places: the stock of the place feeds the parties inside, yours too | gate: setting:BreakIn, needs setting:HelpBesieged
// The game feeds them from their own food only. Here they get grain from the stock when their own is about to run out, an hour before the
// meal at the latest: once the player's party starves, new food would make it eat a whole day at once. An event receiver like GoalKeeper.
internal sealed class SiegeFoodKeeper : CampaignEventReceiver
{
    private bool _isBroken;

    public override void HourlyTickSettlement(Settlement settlement)
    {
        if (_isBroken || settlement.Town == null || !settlement.IsUnderSiege || !ModSettings.HelpBesieged || !ModSettings.BreakIn || HarvestApi.IsFeedingLordsIn(settlement)) return;
        try
        {
            for (int i = 0; i < settlement.Parties.Count; i++) Feed(settlement.Parties[i], settlement);
        }
        catch (Exception ex)
        {
            _isBroken = true;
            CaiLog.Error("Besieged places no longer feed the parties inside in this session.", ex);
        }
    }

    private static void Feed(MobileParty party, Settlement place)
    {
        if (!party.IsActive || (!party.IsMainParty && !LordParties.IsOfLord(party)) || (party.IsMainParty && party.Party.IsStarving)) return;
        int food = RationRules.FoodFor(party.Food, -party.FoodChange, place.Town.FoodStocks);
        if (food <= 0) return;
        party.ItemRoster.AddToCounts(DefaultItems.Grain, food);
        place.Town.FoodStocks -= food;
        if (ModSettings.LoggingEnabled) CaiLog.Debug($"[siege] {place.Name} gives {food} food to {party.LeaderHero?.Name}, {place.Town.FoodStocks:0} left");
    }
}
