using System;
using System.Collections.Generic;
using System.Reflection;
using CampaignAIOverhaul.Diagnostics;

namespace CampaignAIOverhaul.Core;

// What we ask the mod Faiths of Calradia, when it is there: its public class for other mods. The findings about it are in
// Docs\FaithsOfCalradia.md of the workspace. A call that is missing or fails switches off only itself, and its answer is "nothing".
// We only read. Never call one of its Try, Add or Steal methods. The answers are kept in Devotions, so nobody else should ask here.
internal static class FaithsApi
{
    private const string ApiType = "Faiths.FaithsApi";
    private const string ApiVersionField = "ApiVersion";
    private const string LifestylesType = "LifestylesOfCalradia.LifestylesApi";
    private const string ActiveCall = "IsActive";
    private const string FaithCall = "HeroFaithId";
    private const string DevotionCall = "Devotion";
    private const string HolyPlaceCall = "HolySiteFaiths";
    private const string PeopleCall = "SettlementFaiths";
    private const string OddsCall = "FaithsAtOdds";
    private const string RelicsCall = "Relics";
    private const string HolyDaysCall = "HolyDaysAhead";

    private static readonly List<string> MissingCalls = new();

    private static Func<bool>? _isActive;
    private static Func<string, string?>? _faithOf;
    private static Func<string, string?>? _devotionOf;
    private static Func<string, string[]?>? _faithsOfHolyPlace;
    private static Func<string, string[]?>? _faithsOfPeople;
    private static Func<string, string, bool>? _areAtOdds;
    private static Func<string[]?>? _relics;
    private static Func<int, string[][]?>? _holyDaysAhead;

    internal static bool IsPresent { get; private set; }

    // The mod Lifestyles of Calradia sends lords to the holy days itself.
    internal static bool HasLifestyles { get; private set; }

    // For the log. The version of its DLL is not the one of the module.
    internal static string Version { get; private set; } = "";

    // Calls this version of Faiths of Calradia does not have. For the log.
    internal static IReadOnlyList<string> Missing => MissingCalls;

    // Once per campaign start.
    internal static void Connect()
    {
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        Type? api = null, lifestyles = null;
        for (int i = 0; i < assemblies.Length; i++)
        {
            api ??= assemblies[i].GetType(ApiType, throwOnError: false);
            lifestyles ??= assemblies[i].GetType(LifestylesType, throwOnError: false);
        }

        Connect(api, hasLifestyles: lifestyles != null);
    }

    internal static void Connect(Type? api, bool hasLifestyles = false)
    {
        MissingCalls.Clear();
        IsPresent = api != null;
        HasLifestyles = hasLifestyles;
        Version = api?.GetField(ApiVersionField)?.GetValue(null) is int version ? $"API {version}" : "of an unknown version";
        _isActive = Find<Func<bool>>(api, ActiveCall, typeof(bool));
        _faithOf = Find<Func<string, string?>>(api, FaithCall, typeof(string), typeof(string));
        _devotionOf = Find<Func<string, string?>>(api, DevotionCall, typeof(string), typeof(string));
        _faithsOfHolyPlace = Find<Func<string, string[]?>>(api, HolyPlaceCall, typeof(string[]), typeof(string));
        _faithsOfPeople = Find<Func<string, string[]?>>(api, PeopleCall, typeof(string[]), typeof(string));
        _areAtOdds = Find<Func<string, string, bool>>(api, OddsCall, typeof(bool), typeof(string), typeof(string));
        _relics = Find<Func<string[]?>>(api, RelicsCall, typeof(string[]));
        _holyDaysAhead = Find<Func<int, string[][]?>>(api, HolyDaysCall, typeof(string[][]), typeof(int));
    }

    // False while no campaign runs, and with the mod Banner Kings, which has faiths of its own.
    internal static bool IsActive()
    {
        if (_isActive == null) return false;
        try
        {
            return _isActive();
        }
        catch (Exception ex)
        {
            _isActive = null;
            Report(ActiveCall, ex);
            return false;
        }
    }

    // "" = none, for example you before you have chosen one.
    internal static string FaithOf(string heroId)
    {
        if (_faithOf == null) return "";
        try
        {
            return _faithOf(heroId) ?? "";
        }
        catch (Exception ex)
        {
            _faithOf = null;
            Report(FaithCall, ex);
            return "";
        }
    }

    // "sceptical", "lukewarm", "practising" or "devout".
    internal static string DevotionOf(string heroId)
    {
        if (_devotionOf == null) return "";
        try
        {
            return _devotionOf(heroId) ?? "";
        }
        catch (Exception ex)
        {
            _devotionOf = null;
            Report(DevotionCall, ex);
            return "";
        }
    }

    // The faiths this town is holy to. Empty for nearly all places.
    internal static string[] FaithsOfHolyPlace(string settlementId)
    {
        if (_faithsOfHolyPlace == null) return Array.Empty<string>();
        try
        {
            return _faithsOfHolyPlace(settlementId) ?? Array.Empty<string>();
        }
        catch (Exception ex)
        {
            _faithsOfHolyPlace = null;
            Report(HolyPlaceCall, ex);
            return Array.Empty<string>();
        }
    }

    // What the people of a town or village believe, the largest faith first: "faith id|name|share|rite".
    internal static string[] FaithsOfPeople(string settlementId)
    {
        if (_faithsOfPeople == null) return Array.Empty<string>();
        try
        {
            return _faithsOfPeople(settlementId) ?? Array.Empty<string>();
        }
        catch (Exception ex)
        {
            _faithsOfPeople = null;
            Report(PeopleCall, ex);
            return Array.Empty<string>();
        }
    }

    // Hostile to each other. Other faiths just live side by side.
    internal static bool AreAtOdds(string faith, string other)
    {
        if (_areAtOdds == null) return false;
        try
        {
            return _areAtOdds(faith, other);
        }
        catch (Exception ex)
        {
            _areAtOdds = null;
            Report(OddsCall, ex);
            return false;
        }
    }

    // The relics of the holy towns: "relic|settlement id|holder hero id|holder name|bonus|amount". Without a holder it is at home.
    internal static string[] Relics()
    {
        if (_relics == null) return Array.Empty<string>();
        try
        {
            return _relics() ?? Array.Empty<string>();
        }
        catch (Exception ex)
        {
            _relics = null;
            Report(RelicsCall, ex);
            return Array.Empty<string>();
        }
    }

    // The holy days this many days from now, only that one day: faith id, day id, name, text, gathering ("yes", "no", "home"), and more.
    internal static string[][] HolyDaysAhead(int days)
    {
        if (_holyDaysAhead == null) return Array.Empty<string[]>();
        try
        {
            return _holyDaysAhead(days) ?? Array.Empty<string[]>();
        }
        catch (Exception ex)
        {
            _holyDaysAhead = null;
            Report(HolyDaysCall, ex);
            return Array.Empty<string[]>();
        }
    }

    // Only with exactly these types: a wrong answer would be worse than none.
    private static T? Find<T>(Type? api, string name, Type answer, params Type[] asked) where T : Delegate
    {
        if (api == null) return null;
        MethodInfo? method = api.GetMethod(name, BindingFlags.Static | BindingFlags.Public, null, asked, null);
        T? call = method?.ReturnType == answer ? Delegate.CreateDelegate(typeof(T), method, throwOnBindFailure: false) as T : null;
        if (call == null) MissingCalls.Add(name);
        return call;
    }

    private static void Report(string name, Exception ex) =>
        CaiLog.Error($"Faiths of Calradia did not answer {name}. The mod goes on without this call for the rest of the session.", ex);
}
