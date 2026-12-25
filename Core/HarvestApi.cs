using System;
using System.Reflection;
using CampaignAIImprovements.Diagnostics;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;

namespace CampaignAIImprovements.Core;

// What we ask the mod Harvest and Production, when it is there. It has no API for this, so its public methods are looked up by name.
// The findings about it are in Docs\HarvestAndProduction_1.7.4.md of the workspace. Without it everything here says no or 0.
internal static class HarvestApi
{
    private const string RationsType = "HarvestAndProduction.Behaviors.LordCastleResupplyBehavior";
    private const string MarketType = "HarvestAndProduction.Behaviors.TownFoodEconomyBehavior";
    private const string MarketMethod = "EstimateMarketFoodReserves";
    private const string StarveOutType = "HarvestAndProduction.Patches.SiegeStarveOutPatch";
    private const string StarveOutMethod = "Postfix";
    private const string CastleSuppliersType = "HarvestAndProduction.PartyComponents.CastleForagerPartyComponent";
    private const string TownSuppliersType = "HarvestAndProduction.PartyComponents.TownSupplyLinePartyComponent";

    private delegate void StormCheck(BesiegerCamp camp, ref bool isReady);

    private static bool _isPresent;
    private static Func<Settlement, float>? _marketFood;
    private static StormCheck? _stormCheck;
    private static Type? _castleSuppliers;
    private static Type? _townSuppliers;

    // Once per campaign start.
    internal static void Connect()
    {
        Clear();
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < assemblies.Length; i++)
        {
            Assembly mod = assemblies[i];
            if (mod.GetType(RationsType, throwOnError: false) == null) continue;
            _isPresent = true;
            _marketFood = Find<Func<Settlement, float>>(mod, MarketType, MarketMethod);
            _stormCheck = Find<StormCheck>(mod, StarveOutType, StarveOutMethod);
            _castleSuppliers = mod.GetType(CastleSuppliersType, throwOnError: false);
            _townSuppliers = mod.GetType(TownSuppliersType, throwOnError: false);
            if (_marketFood == null || _stormCheck == null || _castleSuppliers == null || _townSuppliers == null) CaiLog.Warn($"Harvest and Production has changed. Found: food on markets {_marketFood != null}, starving places out {_stormCheck != null}, suppliers of castles {_castleSuppliers != null}, of towns {_townSuppliers != null}. The rest works without it.");
            return;
        }
    }

    internal static void Clear()
    {
        _isPresent = false;
        _marketFood = null;
        _stormCheck = null;
        _castleSuppliers = null;
        _townSuppliers = null;
    }

    // It already feeds everybody inside a besieged town, but nobody in castles: it does so once a day for every town.
    internal static bool IsFeedingLordsIn(Settlement place) => _isPresent && place.IsTown;

    // Suppliers of a castle or town. It is their HomeSettlement.
    internal static bool AreSuppliers(MobileParty party) =>
        _isPresent && party.PartyComponent?.GetType() is { } type && (type == _castleSuppliers || type == _townSuppliers);

    // Food a besieged town takes from its own market when the stock runs out. Castles have no market.
    internal static float MarketFood(Settlement place)
    {
        if (_marketFood == null || !place.IsTown) return 0f;
        try
        {
            return _marketFood(place);
        }
        catch (Exception ex)
        {
            _marketFood = null;
            CaiLog.Error("Harvest and Production could not say how much food is on a market. It no longer counts in this session.", ex);
            return 0f;
        }
    }

    // Its patch turns the game's "storm now" into "wait" as long as hunger does the work. Here it is asked what it would do.
    internal static bool IsStarvedOut(BesiegerCamp camp)
    {
        if (_stormCheck == null) return false;
        try
        {
            bool isReady = true;
            _stormCheck(camp, ref isReady);
            return !isReady;
        }
        catch (Exception ex)
        {
            _stormCheck = null;
            CaiLog.Error("Harvest and Production could not say whether besiegers starve a place out. That no longer counts in this session.", ex);
            return false;
        }
    }

    private static T? Find<T>(Assembly mod, string type, string name) where T : Delegate
    {
        ParameterInfo[] asked = typeof(T).GetMethod("Invoke")!.GetParameters();
        MethodInfo? method = mod.GetType(type, throwOnError: false)?.GetMethod(name, Array.ConvertAll(asked, parameter => parameter.ParameterType));
        return method is { IsStatic: true } ? Delegate.CreateDelegate(typeof(T), method, throwOnBindFailure: false) as T : null;
    }
}
