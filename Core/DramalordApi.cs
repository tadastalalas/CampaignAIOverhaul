using System;
using System.Collections.Generic;
using System.Reflection;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;

namespace CampaignAIOverhaul.Core;

// The official calls of the mod Dramalord (its class DramalordApi, since 6.0.9). They are looked up by name, because the mod may not be there.
// A call that is missing or fails switches off only itself, and its answer is "none" or 0. The findings about Dramalord are in
// Docs\Dramalord.md of the workspace.
internal static class DramalordApi
{
    private const string ModAssembly = "Dramalord";
    private const string ApiType = "Dramalord.DramalordApi";
    private const string BondCall = "GetBond";
    private const string ResentmentCall = "GetResentment";

    private static readonly List<string> MissingCalls = new();

    private static Func<Hero, Hero, int>? _getBond;
    private static Func<Hero, Hero, int>? _getResentment;

    internal static bool IsPresent { get; private set; }

    internal static string Version { get; private set; } = "";

    // Calls this version of Dramalord does not have: both before 6.0.9. For the log.
    internal static IReadOnlyList<string> Missing => MissingCalls;

    // Once per campaign start.
    internal static void Connect()
    {
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < assemblies.Length; i++)
        {
            Type? api = assemblies[i].GetType(ApiType, throwOnError: false);
            if (api == null && assemblies[i].GetName().Name != ModAssembly) continue;
            Connect(assemblies[i], api);
            return;
        }

        Connect(null, null);
    }

    internal static void Connect(Assembly? mod, Type? api)
    {
        MissingCalls.Clear();
        IsPresent = mod != null;
        Version = mod?.GetName().Version?.ToString() ?? "";
        _getBond = Find(api, BondCall);
        _getResentment = Find(api, ResentmentCall);
    }

    // The same in both directions.
    internal static BondKind BondOf(Hero one, Hero other) => (BondKind)Ask(ref _getBond, BondCall, one, other);

    // What the first one holds against the other, 0 to 100.
    internal static int ResentmentOf(Hero holder, Hero other) => Ask(ref _getResentment, ResentmentCall, holder, other);

    private static Func<Hero, Hero, int>? Find(Type? api, string name)
    {
        MethodInfo? method = api?.GetMethod(name, BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(Hero), typeof(Hero) }, null);
        if (method != null && method.ReturnType == typeof(int)) return (Func<Hero, Hero, int>)Delegate.CreateDelegate(typeof(Func<Hero, Hero, int>), method);
        if (IsPresent) MissingCalls.Add(name);
        return null;
    }

    private static int Ask(ref Func<Hero, Hero, int>? call, string name, Hero one, Hero other)
    {
        if (call == null) return 0;
        try
        {
            return call(one, other);
        }
        catch (Exception ex)
        {
            call = null;
            CaiLog.Error($"Dramalord did not answer {name}. The mod goes on without this call for the rest of the session.", ex);
            return 0;
        }
    }
}
