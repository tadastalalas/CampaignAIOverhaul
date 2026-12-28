using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;

namespace CampaignAIOverhaul.Core;

// What we ask the mod Bonds of Calradia (module RegardStanding), when it is there: its public class for other mods. The findings about it are
// in Docs\BondsOfCalradia.md of the workspace. A call that is missing or fails switches off only itself, and its answer is "nothing".
// We only read. Never call one of its Add or Lose methods.
internal static class BondsApi
{
    private const string ApiType = "RegardStanding.RegardStandingIntegration";
    private const string ApiVersionField = "ApiVersion";
    private const string AttachmentCall = "AttachmentOf";
    private const string LoverCall = "LoverOf";
    private const string RapportCall = "RapportBetween";
    private const string GrudgeListCall = "GrudgesOf";
    private const string GrudgeCall = "GrudgeAgainst";
    private const string Courting = "courting";
    private const string Mutual = "mutual";

    private static readonly List<string> MissingCalls = new();

    private static Func<string, string, string?>? _attachmentOf;
    private static Func<Hero, Hero?>? _loverOf;
    private static Func<string, string, float>? _rapportBetween;
    private static Func<string, string[]?>? _grudgesOf;
    private static Func<string, string, string[]?>? _grudgeAgainst;

    internal static bool IsPresent { get; private set; }

    // For the log. The version of its DLL is not the one of the module.
    internal static string Version { get; private set; } = "";

    // Calls this version of Bonds of Calradia does not have. For the log.
    internal static IReadOnlyList<string> Missing => MissingCalls;

    // Once per campaign start.
    internal static void Connect()
    {
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < assemblies.Length; i++)
        {
            if (assemblies[i].GetType(ApiType, throwOnError: false) is not { } api) continue;
            Connect(api);
            return;
        }

        Connect(null);
    }

    internal static void Connect(Type? api)
    {
        MissingCalls.Clear();
        IsPresent = api != null;
        Version = api?.GetField(ApiVersionField)?.GetValue(null) is int version ? $"API {version}" : "of an unknown version";
        _attachmentOf = Find<Func<string, string, string?>>(api, AttachmentCall, typeof(string), typeof(string), typeof(string));
        _loverOf = Find<Func<Hero, Hero?>>(api, LoverCall, typeof(Hero), typeof(Hero));
        _rapportBetween = Find<Func<string, string, float>>(api, RapportCall, typeof(float), typeof(string), typeof(string));
        _grudgesOf = Find<Func<string, string[]?>>(api, GrudgeListCall, typeof(string[]), typeof(string));
        _grudgeAgainst = Find<Func<string, string, string[]?>>(api, GrudgeCall, typeof(string[]), typeof(string), typeof(string));
    }

    // A lasting affair, a courtship or a love both know of. Not a secret crush and not an old love that lingers.
    internal static bool AreInLove(Hero one, Hero other) => LoverOf(one) == other || AttachmentOf(one, other) is Courting or Mutual;

    // The one he has an affair with.
    internal static Hero? LoverOf(Hero hero)
    {
        if (_loverOf == null) return null;
        try
        {
            return _loverOf(hero);
        }
        catch (Exception ex)
        {
            _loverOf = null;
            Report(LoverCall, ex);
            return null;
        }
    }

    // What the two went through together, 0 to 100. The same in both directions.
    internal static float RapportBetween(Hero one, Hero other)
    {
        if (_rapportBetween == null) return 0f;
        try
        {
            return _rapportBetween(one.StringId, other.StringId);
        }
        catch (Exception ex)
        {
            _rapportBetween = null;
            Report(RapportCall, ex);
            return 0f;
        }
    }

    // The ids of those he holds a grudge against. Empty when grudges are turned off there, so always ask this before GrudgeAgainst.
    internal static string[] GrudgesOf(Hero holder)
    {
        if (_grudgesOf == null) return Array.Empty<string>();
        try
        {
            return _grudgesOf(holder.StringId) ?? Array.Empty<string>();
        }
        catch (Exception ex)
        {
            _grudgesOf = null;
            Report(GrudgeListCall, ex);
            return Array.Empty<string>();
        }
    }

    // 0 to 100, and what it is about in the words of that mod. 0 = none.
    internal static int GrudgeAgainst(Hero holder, string targetId, out string why)
    {
        why = "";
        if (_grudgeAgainst == null) return 0;
        try
        {
            if (_grudgeAgainst(holder.StringId, targetId) is not { Length: > 1 } grudge) return 0;
            why = grudge[1] ?? "";
            return int.TryParse(grudge[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int strength) ? strength : 0;
        }
        catch (Exception ex)
        {
            _grudgeAgainst = null;
            Report(GrudgeCall, ex);
            return 0;
        }
    }

    private static string AttachmentOf(Hero one, Hero other)
    {
        if (_attachmentOf == null) return "";
        try
        {
            return _attachmentOf(one.StringId, other.StringId) ?? "";
        }
        catch (Exception ex)
        {
            _attachmentOf = null;
            Report(AttachmentCall, ex);
            return "";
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
        CaiLog.Error($"Bonds of Calradia did not answer {name}. The mod goes on without this call for the rest of the session.", ex);
}
