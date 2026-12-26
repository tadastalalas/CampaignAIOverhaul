using System;
using System.Collections.Generic;
using System.Reflection;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Core;

// The official calls of the mod Bellum Civile (its class BellumIntegration, version 1). They are looked up by name, because the mod may
// not be there. A call that is missing or fails switches off only itself, and its answer is "unknown". Never call this while loading.
internal static class BellumApi
{
    private const string ApiType = "BellumCivile.BellumIntegration";
    private const string ClientsType = "BellumCivile.Behaviors.ClientKingdomBehavior";

    private const string LordshipsType = "BellumCivile.Behaviors.LordshipBehavior";
    private const string LordshipVillageCall = "GetLordshipVillage";

    private static readonly List<string> MissingCalls = new();

    private static Func<Hero, object?>? _getHostageStatus;
    private static PropertyInfo? _inTreatyCustody;
    private static Func<Army, bool>? _hasActiveRoyalOrders;
    private static Func<Kingdom, bool>? _isTemporaryWarRealm;
    private static Func<Kingdom, Kingdom?>? _getParentRealm;
    private static Func<Kingdom, Kingdom?>? _getSuzerain;
    private static Func<Hero, Settlement?>? _getLordshipVillage;
    private static Func<Kingdom, Hero?>? _getRealmHeir;
    private static Func<Kingdom, bool?>? _controlsFeudTargets;
    private static Func<Kingdom, IReadOnlyList<Settlement>?>? _getFeudTargets;
    private static Func<Clan, IReadOnlyList<Settlement>?>? _getClaimedSettlements;
    private static Func<Clan, float>? _getWarWill;
    private static Func<Kingdom, Kingdom, float?>? _getWarScore;
    private static Func<Kingdom, Kingdom, string?>? _getWarAimType;
    private static Func<Kingdom, Kingdom, IReadOnlyList<Settlement>?>? _getWarAimTargets;
    private static Func<Kingdom, Kingdom, bool>? _isPeacePending;
    private static Func<Kingdom, Kingdom, IReadOnlyList<Settlement>?>? _getRaidedVillages;

    internal static bool IsPresent { get; private set; }

    // Null: Bellum Civile is not there, or it does not tell.
    internal static int? Version { get; private set; }

    // Calls this version of Bellum Civile does not have. For the log.
    internal static IReadOnlyList<string> Missing => MissingCalls;

    internal static void Connect()
    {
        Type? api = Find();
        Connect(api, api?.Assembly.GetType(ClientsType, throwOnError: false), api?.Assembly.GetType(LordshipsType, throwOnError: false));
    }

    internal static void Connect(Type? api, Type? clients = null, Type? lordships = null)
    {
        MissingCalls.Clear();
        IsPresent = api != null;
        Version = api?.GetField("ApiVersion")?.GetValue(null) as int?;
        _getHostageStatus = Bind<Func<Hero, object?>>(api, "GetHostageStatus");
        _inTreatyCustody = _getHostageStatus?.Method.ReturnType.GetProperty("InTreatyCustody");
        if (_getHostageStatus != null && _inTreatyCustody == null) MissingCalls.Add("InTreatyCustody");
        _hasActiveRoyalOrders = Bind<Func<Army, bool>>(api, "HasActiveRoyalOrders");
        _isTemporaryWarRealm = Bind<Func<Kingdom, bool>>(api, "IsTemporaryWarRealm");
        _getParentRealm = Bind<Func<Kingdom, Kingdom?>>(api, "GetParentRealm");
        _getSuzerain = BindSuzerain(api, clients);
        _getLordshipVillage = BindLordshipVillage(api, lordships);
        _getRealmHeir = Bind<Func<Kingdom, Hero?>>(api, "GetRealmHeir");
        _controlsFeudTargets = Bind<Func<Kingdom, bool?>>(api, "ControlsFeudTargets");
        _getFeudTargets = Bind<Func<Kingdom, IReadOnlyList<Settlement>?>>(api, "GetFeudTargets");
        _getClaimedSettlements = Bind<Func<Clan, IReadOnlyList<Settlement>?>>(api, "GetClaimedSettlements");
        _getWarWill = Bind<Func<Clan, float>>(api, "GetWarWill");
        _getWarScore = Bind<Func<Kingdom, Kingdom, float?>>(api, "GetWarScore");
        _getWarAimType = Bind<Func<Kingdom, Kingdom, string?>>(api, "GetWarAimType");
        _getWarAimTargets = Bind<Func<Kingdom, Kingdom, IReadOnlyList<Settlement>?>>(api, "GetWarAimTargets");
        _isPeacePending = Bind<Func<Kingdom, Kingdom, bool>>(api, "IsPeacePending");
        _getRaidedVillages = Bind<Func<Kingdom, Kingdom, IReadOnlyList<Settlement>?>>(api, "GetRaidedVillages");
    }

    // He sits where a peace treaty put him. False: a normal prisoner, or none.
    internal static bool IsInTreatyCustody(Hero hero) =>
        _inTreatyCustody != null && Ask(ref _getHostageStatus, "GetHostageStatus", hero) is { } status && _inTreatyCustody.GetValue(status) is true;

    internal static bool HasActiveRoyalOrders(Army army) => Ask(ref _hasActiveRoyalOrders, "HasActiveRoyalOrders", army);

    // A side of a rebellion or private feud, gone when that is over.
    internal static bool IsTemporaryWarRealm(Kingdom realm) => Ask(ref _isTemporaryWarRealm, "IsTemporaryWarRealm", realm);

    internal static Kingdom? GetParentRealm(Kingdom realm) => Ask(ref _getParentRealm, "GetParentRealm", realm);

    // Null: no client kingdom.
    internal static Kingdom? GetSuzerain(Kingdom realm) => Ask(ref _getSuzerain, "GetSuzerain", realm);

    // The village this lord was given in person. Null: none.
    internal static Settlement? GetLordshipVillage(Hero lord) => Ask(ref _getLordshipVillage, LordshipVillageCall, lord);

    internal static Hero? GetRealmHeir(Kingdom realm) => Ask(ref _getRealmHeir, "GetRealmHeir", realm);

    // Null: no feud, or neither side holds the disputed places.
    internal static bool? ControlsFeudTargets(Kingdom realm) => Ask(ref _controlsFeudTargets, "ControlsFeudTargets", realm);

    internal static IReadOnlyList<Settlement> GetFeudTargets(Kingdom realm) => Ask(ref _getFeudTargets, "GetFeudTargets", realm) ?? Array.Empty<Settlement>();

    internal static IReadOnlyList<Settlement> GetClaimedSettlements(Clan clan) => Ask(ref _getClaimedSettlements, "GetClaimedSettlements", clan) ?? Array.Empty<Settlement>();

    internal static float? GetWarWill(Clan clan)
    {
        float will = Ask(ref _getWarWill, "GetWarWill", clan);
        return _getWarWill == null ? null : will; // unknown is not 0
    }

    // Null: no record for these two.
    internal static float? GetWarScore(Kingdom realm, Kingdom enemy) => Ask(ref _getWarScore, "GetWarScore", realm, enemy);

    internal static string? GetWarAimType(Kingdom realm, Kingdom enemy) => Ask(ref _getWarAimType, "GetWarAimType", realm, enemy);

    internal static IReadOnlyList<Settlement> GetWarAimTargets(Kingdom realm, Kingdom enemy) =>
        Ask(ref _getWarAimTargets, "GetWarAimTargets", realm, enemy) ?? Array.Empty<Settlement>();

    internal static bool IsPeacePending(Kingdom realm, Kingdom enemy) => Ask(ref _isPeacePending, "IsPeacePending", realm, enemy);

    // Villages of the enemy that already brought this realm war score.
    internal static IReadOnlyList<Settlement> GetRaidedVillages(Kingdom realm, Kingdom enemy) =>
        Ask(ref _getRaidedVillages, "GetRaidedVillages", realm, enemy) ?? Array.Empty<Settlement>();

    private static Type? Find()
    {
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < assemblies.Length; i++)
        {
            if (assemblies[i].GetType(ApiType, throwOnError: false) is { } api) return api;
        }

        return null;
    }

    // TODO-CAI: Bellum Civile has no official call for this yet, so its internal code is asked. Once BellumIntegration.GetSuzerain exists
    // it is used by itself: then replace this method with a normal Bind and remove ClientsType.
    private static Func<Kingdom, Kingdom?>? BindSuzerain(Type? api, Type? clients)
    {
        if (api == null) return null;
        if (Find<Func<Kingdom, Kingdom?>>(api, "GetSuzerain") is { } official) return official;
        PropertyInfo? instance = clients?.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
        MethodInfo? method = clients?.GetMethod("GetSuzerain", new[] { typeof(Kingdom) });
        if (instance == null || method is not { IsStatic: false } || method.ReturnType != typeof(Kingdom))
        {
            MissingCalls.Add("GetSuzerain");
            return null;
        }

        // The instance is a new one in every campaign.
        return realm => instance.GetValue(null) is { } behavior ? (Kingdom?)method.Invoke(behavior, new object[] { realm }) : null;
    }

    // TODO-CAI: no official call for this yet either, only for the village of the player. So: LordshipBehavior.GetGrant(lord)?.Village.
    // Once BellumIntegration.GetLordshipVillage exists: a normal Bind, and remove LordshipsType.
    private static Func<Hero, Settlement?>? BindLordshipVillage(Type? api, Type? lordships)
    {
        if (api == null) return null;
        if (Find<Func<Hero, Settlement?>>(api, LordshipVillageCall) is { } official) return official;
        PropertyInfo? instance = lordships?.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
        MethodInfo? method = lordships?.GetMethod("GetGrant", new[] { typeof(Hero) });
        FieldInfo? village = method?.ReturnType.GetField("Village");
        if (instance == null || method is not { IsStatic: false } || village?.FieldType != typeof(Settlement))
        {
            MissingCalls.Add(LordshipVillageCall);
            return null;
        }

        return lord => instance.GetValue(null) is { } behavior && method.Invoke(behavior, new object[] { lord }) is { } grant ? (Settlement?)village.GetValue(grant) : null;
    }

    private static TCall? Bind<TCall>(Type? api, string name) where TCall : Delegate
    {
        if (api == null) return null;
        TCall? call = Find<TCall>(api, name);
        if (call == null) MissingCalls.Add(name);
        return call;
    }

    private static TCall? Find<TCall>(Type api, string name) where TCall : Delegate
    {
        ParameterInfo[] asked = typeof(TCall).GetMethod("Invoke")!.GetParameters();
        MethodInfo? method = api.GetMethod(name, Array.ConvertAll(asked, parameter => parameter.ParameterType));
        // Not by name: that refuses an answer whose type this mod does not know (the status of a hostage).
        return method is { IsStatic: true } ? Delegate.CreateDelegate(typeof(TCall), method, throwOnBindFailure: false) as TCall : null;
    }

    private static TAnswer? Ask<T, TAnswer>(ref Func<T, TAnswer>? call, string name, T about)
    {
        if (call == null) return default;
        try
        {
            return call(about);
        }
        catch (Exception ex)
        {
            call = null;
            NoteFailure(name, ex);
            return default;
        }
    }

    private static TAnswer? Ask<T, TAnswer>(ref Func<T, T, TAnswer>? call, string name, T about, T other)
    {
        if (call == null) return default;
        try
        {
            return call(about, other);
        }
        catch (Exception ex)
        {
            call = null;
            NoteFailure(name, ex);
            return default;
        }
    }

    private static void NoteFailure(string name, Exception ex) =>
        CaiLog.Error($"Bellum Civile did not answer {name}. The mod goes on without this call for the rest of the session.", ex);
}