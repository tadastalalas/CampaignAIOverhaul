using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;

namespace CampaignAIOverhaul.Core;

// What we ask the mod Dramalord, when it is there. It has no API, so its internal code is looked up by name. The findings about it are in
// Docs\Dramalord.md of the workspace. A call that is missing or fails switches off only itself, and its answer is "none" or 0.
// Never ask for GetBond or GetProfile: those create what they do not find.
internal static class DramalordApi
{
    private const string QueriesType = "Dramalord.World.DramaQueries";
    private const string WorldType = "Dramalord.World.DramaWorld";
    private const string BondCall = "BondOf";
    private const string ResentmentCall = "Resentment";
    private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly List<string> MissingCalls = new();

    private static Func<Hero, Hero, int>? _bondOf;
    private static Func<Hero, Hero, int>? _resentmentOf;

    internal static bool IsPresent { get; private set; }

    internal static string Version { get; private set; } = "";

    // Calls this version of Dramalord does not have. For the log.
    internal static IReadOnlyList<string> Missing => MissingCalls;

    // Once per campaign start.
    internal static void Connect()
    {
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < assemblies.Length; i++)
        {
            Type? queries = assemblies[i].GetType(QueriesType, throwOnError: false), world = assemblies[i].GetType(WorldType, throwOnError: false);
            if (queries == null && world == null) continue;
            Connect(queries, world);
            return;
        }

        Connect(null, null);
    }

    internal static void Connect(Type? queries, Type? world)
    {
        MissingCalls.Clear();
        _bondOf = null;
        _resentmentOf = null;
        IsPresent = queries != null || world != null;
        Version = (queries ?? world)?.Assembly.GetName().Version?.ToString() ?? "";
        if (!IsPresent) return;
        _bondOf = FindBondCall(queries);
        _resentmentOf = BuildResentmentCall(world);
        if (_bondOf == null) MissingCalls.Add(BondCall);
        if (_resentmentOf == null) MissingCalls.Add(ResentmentCall);
    }

    // The same in both directions.
    internal static BondKind BondOf(Hero one, Hero other) => (BondKind)Ask(ref _bondOf, BondCall, one, other);

    // What the first one holds against the other, 0 to 100.
    internal static int ResentmentOf(Hero holder, Hero other) => Ask(ref _resentmentOf, ResentmentCall, holder, other);

    private static Func<Hero, Hero, int>? FindBondCall(Type? queries)
    {
        MethodInfo? method = queries?.GetMethod(BondCall, AnyStatic, null, new[] { typeof(Hero), typeof(Hero) }, null);
        if (method == null || !MeansTheSame(method.ReturnType)) return null;
        return Delegate.CreateDelegate(typeof(Func<Hero, Hero, int>), method, throwOnBindFailure: false) as Func<Hero, Hero, int>;
    }

    // The numbers are read, not the names. If an update moves them, no answer is better than a wrong one.
    private static bool MeansTheSame(Type bondType)
    {
        if (!bondType.IsEnum || Enum.GetUnderlyingType(bondType) != typeof(int)) return false;
        foreach (BondKind kind in Enum.GetValues(typeof(BondKind)))
        {
            if (Enum.GetName(bondType, (int)kind) != kind.ToString()) return false;
        }

        return true;
    }

    // DramaWorld.Current?.FindBond(holder, other)?.From(holder)?.Resentment ?? 0. No type of it can be written down here.
    private static Func<Hero, Hero, int>? BuildResentmentCall(Type? world)
    {
        PropertyInfo? current = world?.GetProperty("Current", AnyStatic);
        MethodInfo? findBond = world?.GetMethod("FindBond", AnyInstance, null, new[] { typeof(Hero), typeof(Hero) }, null);
        MethodInfo? from = findBond?.ReturnType.GetMethod("From", AnyInstance, null, new[] { typeof(Hero) }, null);
        PropertyInfo? resentment = from?.ReturnType.GetProperty(ResentmentCall, AnyInstance);
        if (current == null || findBond == null || from == null || resentment == null) return null;
        if (current.PropertyType != world || findBond.ReturnType.IsValueType || from.ReturnType.IsValueType || resentment.PropertyType != typeof(int)) return null;

        ParameterExpression holder = Expression.Parameter(typeof(Hero)), other = Expression.Parameter(typeof(Hero));
        ParameterExpression campaign = Expression.Variable(world), bond = Expression.Variable(findBond.ReturnType), feelings = Expression.Variable(from.ReturnType);
        Expression nothing = Expression.Constant(0);
        Expression body = Expression.Block(
            new[] { campaign, bond, feelings },
            Expression.Assign(campaign, Expression.Property(null, current)),
            Expression.Condition(IsNull(campaign), nothing, Expression.Block(
                Expression.Assign(bond, Expression.Call(campaign, findBond, holder, other)),
                Expression.Condition(IsNull(bond), nothing, Expression.Block(
                    Expression.Assign(feelings, Expression.Call(bond, from, holder)),
                    Expression.Condition(IsNull(feelings), nothing, Expression.Property(feelings, resentment)))))));
        return Expression.Lambda<Func<Hero, Hero, int>>(body, holder, other).Compile();
    }

    private static Expression IsNull(ParameterExpression one) => Expression.ReferenceEqual(one, Expression.Constant(null, one.Type));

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
