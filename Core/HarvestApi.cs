using System;
using System.Reflection;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;

namespace CampaignAIOverhaul.Core;

// What we ask the mod Harvest and Production, when it is there. It has no API for this, so its methods are looked up by name.
// The findings about it are in Docs\HarvestAndProduction.md of the workspace. Without it everything here says no or 0.
internal static class HarvestApi
{
    private const string RationsType = "HarvestAndProduction.Behaviors.LordCastleResupplyBehavior";
    private const string MarketType = "HarvestAndProduction.Behaviors.TownFoodEconomyBehavior";
    private const string MarketMethod = "EstimateMarketFoodReserves";
    private const string CastleRationsMethod = "OnDailyTickSettlement";
    private const string StarveOutType = "HarvestAndProduction.Patches.SiegeStarveOutPatch";
    private const string StarveOutMethod = "Postfix";
    private const string BreachMethod = "EstimateDaysToNextBreach";
    private const string CastleSuppliersType = "HarvestAndProduction.PartyComponents.CastleForagerPartyComponent";
    private const string TownSuppliersType = "HarvestAndProduction.PartyComponents.TownSupplyLinePartyComponent";

    private delegate void StormCheck(BesiegerCamp camp, ref bool isReady);

    private static bool _isPresent;
    private static bool _isFeedingCastles;
    private static Func<Settlement, float>? _marketFood;
    private static StormCheck? _stormCheck;
    private static Func<BesiegerCamp, Settlement, float>? _breachDays;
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
            _isFeedingCastles = mod.GetType(MarketType, throwOnError: false)?.GetMethod(CastleRationsMethod, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null;
            _marketFood = Find<Func<Settlement, float>>(mod, MarketType, MarketMethod);
            _stormCheck = Find<StormCheck>(mod, StarveOutType, StarveOutMethod);
            _breachDays = Find<Func<BesiegerCamp, Settlement, float>>(mod, StarveOutType, BreachMethod);
            _castleSuppliers = mod.GetType(CastleSuppliersType, throwOnError: false);
            _townSuppliers = mod.GetType(TownSuppliersType, throwOnError: false);
            if (_marketFood == null || _stormCheck == null || _breachDays == null || _castleSuppliers == null || _townSuppliers == null) CaiLog.Warn($"Harvest and Production has changed. Found: food on markets {_marketFood != null}, waiting besiegers {_stormCheck != null}, days until a wall falls {_breachDays != null} (new in v1.7.5), suppliers of castles {_castleSuppliers != null}, of towns {_townSuppliers != null}. The rest works without it.");
            return;
        }
    }

    internal static void Clear()
    {
        _isPresent = false;
        _isFeedingCastles = false;
        _marketFood = null;
        _stormCheck = null;
        _breachDays = null;
        _castleSuppliers = null;
        _townSuppliers = null;
    }

    // It already feeds everybody inside a besieged place, once a day. In castles only since v1.7.8: before, it asked for that at an event
    // the game raises for towns only.
    internal static bool IsFeedingLordsIn(Settlement place) => place.IsTown ? _isPresent : _isFeedingCastles;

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

    // Its patch turns the game's "storm now" into "wait": for hunger, for siege engines or for the next wall to fall. Here it is asked what
    // it would do. Once a wall is down they may storm at once, so the wait counts only until then. 0 = they do not wait.
    internal static float HoursOfWait(BesiegerCamp camp, Settlement place, float atMost)
    {
        if (_stormCheck == null) return 0f;
        try
        {
            bool isReady = true;
            _stormCheck(camp, ref isReady);
            if (isReady) return 0f;
            return _breachDays == null ? atMost : Math.Min(atMost, _breachDays(camp, place) * CampaignTime.HoursInDay);
        }
        catch (Exception ex)
        {
            _stormCheck = null;
            CaiLog.Error("Harvest and Production could not say whether besiegers wait. That no longer counts in this session.", ex);
            return 0f;
        }
    }

    private static T? Find<T>(Assembly mod, string type, string name) where T : Delegate
    {
        ParameterInfo[] asked = typeof(T).GetMethod("Invoke")!.GetParameters();
        MethodInfo? method = mod.GetType(type, throwOnError: false)?.GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Array.ConvertAll(asked, parameter => parameter.ParameterType), null);
        return method != null ? Delegate.CreateDelegate(typeof(T), method, throwOnBindFailure: false) as T : null;
    }
}
