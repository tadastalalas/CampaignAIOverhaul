using System;
using System.Linq;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CaiApiProbe;

// The calls of Campaign AI Improvements, found by name. Each one is null when that mod is not there or does not have it.
// Use it for the first time in OnGameStart or later, then all mods are loaded.
internal static class CampaignAi
{
    private static readonly Type? Api = AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(assembly => assembly.GetName().Name == "CampaignAIImprovements")?.GetType("CampaignAIImprovements.CampaignAIIntegration");

    internal static readonly int? Version = Api?.GetField("ApiVersion")?.GetValue(null) as int?;

    internal static readonly Func<MobileParty, string?>? GetGoalKind = Find<Func<MobileParty, string?>>("GetGoalKind");
    internal static readonly Func<MobileParty, Settlement?>? GetGoalTarget = Find<Func<MobileParty, Settlement?>>("GetGoalTarget");
    internal static readonly Func<MobileParty, string?>? GetReasonKind = Find<Func<MobileParty, string?>>("GetReasonKind");
    internal static readonly Func<MobileParty, string?>? GetReasonText = Find<Func<MobileParty, string?>>("GetReasonText");
    internal static readonly Func<Kingdom, IFaction?>? GetMainEnemy = Find<Func<Kingdom, IFaction?>>("GetMainEnemy");

    internal static readonly Func<string, Func<MobileParty, Settlement, string, float>, Func<MobileParty, Settlement, string, string?>?, bool>? RegisterInfluence =
        Find<Func<string, Func<MobileParty, Settlement, string, float>, Func<MobileParty, Settlement, string, string?>?, bool>>("RegisterInfluence");

    internal static readonly Func<string, bool>? RemoveInfluence = Find<Func<string, bool>>("RemoveInfluence");

    private static T? Find<T>(string name) where T : Delegate =>
        Api?.GetMethod(name, BindingFlags.Public | BindingFlags.Static) is { } method ? Delegate.CreateDelegate(typeof(T), method, throwOnBindFailure: false) as T : null;
}
