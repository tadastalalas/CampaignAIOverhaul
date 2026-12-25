using System.Collections.Generic;
using CampaignAIImprovements.Core;
using TaleWorlds.CampaignSystem;

namespace CampaignAIImprovements.Diagnostics;

// What other mods answered when they were asked about the targets of lords. Only called while logging is on.
internal static class InfluenceLog
{
    internal static void EndDay()
    {
        IReadOnlyList<Influencer> mods = Influences.Mods;
        for (int i = 0; i < mods.Count; i++)
        {
            Influencer mod = mods[i];
            CaiLog.Debug($"[influence] {CampaignTime.Now} | {mod.ModId} | other mods: {(ModSettings.OtherModsInfluence ? "on" : "off")} | today asked {mod.Asked}, raised {mod.Raised}, lowered {mod.Lowered}, forbidden {mod.Forbidden}{(mod.IsOff ? " | not asked any more after an error" : "")}");
            mod.StartCounting();
        }
    }
}
