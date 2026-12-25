using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace CampaignAIImprovements.Core;

// How a realm fights its wars. Never saved.
internal sealed class WarPlan
{
    // Null = there is nothing to choose: fewer than two enemies, or the player rules.
    internal IFaction? MainEnemy { get; private set; }
    internal double SinceHour { get; private set; }

    // Too many enemies: only defend, and retake (PoliticalAims.IsNoConquest).
    internal bool IsOverrun { get; set; }

    // Clans whose land touches another enemy than the main one.
    internal HashSet<Clan> BorderClans { get; } = new();

    // When to look for peace again, and when to think about everything again.
    internal double NextCheckHour { get; set; }
    internal double NextHour { get; set; }

    internal void Fight(IFaction? enemy, double hour)
    {
        MainEnemy = enemy;
        SinceHour = hour;
    }
}