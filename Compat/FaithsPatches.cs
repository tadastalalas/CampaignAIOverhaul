using System;
using System.Reflection;
using CampaignAIOverhaul.Diagnostics;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;

namespace CampaignAIOverhaul.Compat;

// Did Faiths of Calradia patch the score of sieges and defences? Then it pulls lords to relics. It patches the class of the model that is on
// top when a campaign starts, normally ours, and not at all when its bonuses of holy places are turned off. We only look.
internal static class FaithsPatches
{
    private const string TheirHarmonyId = "tashmetu.FaithsOfCalradia";

    private static bool _isBroken;

    // Asked once an hour (Devotions).
    internal static bool PullToRelics()
    {
        if (_isBroken) return false;
        try
        {
            MethodInfo? score = AccessTools.Method(Campaign.Current.Models.TargetScoreCalculatingModel.GetType(), nameof(TargetScoreCalculatingModel.GetTargetScoreForFaction));
            return score != null && HasPostfixOfTheirs(AccessTools.GetDeclaredMember(score));
        }
        catch (Exception ex)
        {
            _isBroken = true;
            CaiLog.Error("The patch of Faiths of Calradia could not be looked up. Lords do not name relics as their reason in this session. Everything else goes on.", ex);
            return false;
        }
    }

    private static bool HasPostfixOfTheirs(MethodBase score)
    {
        if (Harmony.GetPatchInfo(score)?.Postfixes is not { } postfixes) return false;
        for (int i = 0; i < postfixes.Count; i++)
        {
            if (postfixes[i].owner == TheirHarmonyId) return true;
        }

        return false;
    }
}
