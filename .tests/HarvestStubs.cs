// Stand-ins for the parts of the mod Harvest and Production that HarvestApi looks up by name. Only seen after HarvestApi.Connect().
using System;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;

namespace HarvestAndProduction.Behaviors
{
    public class LordCastleResupplyBehavior { }

    public class TownFoodEconomyBehavior
    {
        internal static float Market;
        internal static bool Fails;
        public static float EstimateMarketFoodReserves(Settlement settlement) => Fails ? throw new InvalidOperationException("market") : Market;
        private void OnDailyTickSettlement(Settlement settlement) { } // new in v1.7.8: feeds the parties in castles
    }
}

namespace HarvestAndProduction.Patches
{
    public static class SiegeStarveOutPatch
    {
        internal static bool Waits;
        internal static float BreachDays = float.MaxValue;
        internal static int Asked;
        public static void Postfix(BesiegerCamp __instance, ref bool __result)
        {
            Asked++;
            __result &= !Waits;
        }

        private static float EstimateDaysToNextBreach(BesiegerCamp camp, Settlement settlement) => BreachDays;
    }
}

namespace HarvestAndProduction.PartyComponents
{
    public class CastleForagerPartyComponent : PartyComponent { }
    public class TownSupplyLinePartyComponent : PartyComponent { }
}
