using System;
using System.Collections.Generic;
using CampaignAIImprovements.Diagnostics;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIImprovements.Core;

// The mods that have a say in where lords go, and their answers. Registrations stay for the whole session: nobody knows which mod starts
// first. Whatever goes wrong in their code stays in here: one exception outside would turn off all goals or all reasons.
internal static class Influences
{
    // Never changed, only replaced: a mod may register or remove itself while it is asked.
    private static Influencer[] _mods = Array.Empty<Influencer>();

    // Their code may call our API, which would ask them again without end.
    private static bool _isAsking;

    internal static bool IsAnybodyThere => _mods.Length > 0;

    internal static IReadOnlyList<Influencer> Mods => _mods;

    // The second registration of a mod replaces its first one.
    internal static void Add(Influencer mod)
    {
        Remove(mod.ModId);
        Influencer[] mods = new Influencer[_mods.Length + 1];
        _mods.CopyTo(mods, 0);
        mods[_mods.Length] = mod;
        _mods = mods;
    }

    internal static bool Remove(string modId)
    {
        int index = Array.FindIndex(_mods, mod => mod.ModId == modId);
        if (index < 0) return false;
        _mods[index].IsOff = true; // it may still be on the list of the question that is asked right now
        _mods = Array.FindAll(_mods, mod => mod.ModId != modId);
        return true;
    }

    // On every campaign start: those that failed get a new chance.
    internal static void ForgetErrors()
    {
        foreach (Influencer mod in _mods)
        {
            mod.IsOff = false;
            mod.StartCounting();
        }
    }

    // All opinions about this target together, within the limits. 1 = no opinion, 0 = forbidden, only where that is allowed.
    internal static float FactorFor(MobileParty lord, Settlement target, GoalKind kind, bool canForbid)
    {
        if (_isAsking || ApiNames.Of(kind) is not { } name) return 1f;
        float together = 1f;
        foreach (Influencer mod in _mods)
        {
            if (Ask(mod, lord, target, name) is not { } factor) continue;
            bool isForbidden = canForbid && factor == 0f;
            if (ModSettings.LoggingEnabled) mod.Count(factor, isForbidden);
            if (isForbidden) return 0f;
            together *= InfluenceRules.LimitOne(factor);
        }

        return InfluenceRules.LimitTogether(together);
    }

    // What the mod that wants this most says about it. Null = nobody raises it, or nobody has a text.
    internal static string? ReasonFor(MobileParty lord, Settlement target, GoalKind kind)
    {
        if (_isAsking || !ModSettings.OtherModsInfluence || ApiNames.Of(kind) is not { } name) return null;
        string? best = null;
        float bestFactor = 0f;
        foreach (Influencer mod in _mods)
        {
            if (mod.Reason == null || Ask(mod, lord, target, name) is not { } answer) continue;
            float factor = InfluenceRules.LimitOne(answer);
            if (factor < Balance.Influence.ReasonFactor || factor <= bestFactor) continue;
            if (AskWhy(mod, lord, target, name) is not { } text || !InfluenceRules.CanBeShown(text)) continue;
            best = text;
            bestFactor = factor;
        }

        return best;
    }

    // Null = it does not count.
    private static float? Ask(Influencer mod, MobileParty lord, Settlement target, string kind)
    {
        if (mod.IsOff) return null;
        _isAsking = true;
        try
        {
            float factor = mod.Factor(lord, target, kind);
            if (InfluenceRules.IsSensible(factor)) return factor;
            TurnOff(mod, $"answered {factor}", null);
        }
        catch (Exception ex)
        {
            TurnOff(mod, "failed", ex);
        }
        finally
        {
            _isAsking = false;
        }

        return null;
    }

    private static string? AskWhy(Influencer mod, MobileParty lord, Settlement target, string kind)
    {
        if (mod.IsOff) return null;
        _isAsking = true;
        try
        {
            return mod.Reason!(lord, target, kind);
        }
        catch (Exception ex)
        {
            TurnOff(mod, "failed to give its reason", ex);
            return null;
        }
        finally
        {
            _isAsking = false;
        }
    }

    private static void TurnOff(Influencer mod, string what, Exception? ex)
    {
        mod.IsOff = true;
        CaiLog.Error($"The mod \"{mod.ModId}\" {what} when it was asked about the target of a lord. It is not asked again until the next campaign start. Everything else works.", ex);
    }
}
