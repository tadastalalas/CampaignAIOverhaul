using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace CampaignAIOverhaul.Core;

// The grudges of the mod Bonds of Calradia. That mod walks through all grudges of the world for every question, so each lord is asked once an
// hour at most. Never saved: that mod saves them.
internal static class BondsGrudges
{
    private const double FreshHours = 1;

    // How that mod begins the reason for a dead relative: "my son, Unqid, was killed in battle by Derthert". Always English there. Other words
    // after an update only cost the more exact line in the tooltip.
    private static readonly string[] Relatives = { "my husband, ", "my wife, ", "my son, ", "my daughter, ", "my father, ", "my mother, ", "my brother, ", "my sister, " };
    private static readonly string[] Deaths = { ", was killed ", ", was murdered ", ", was executed " };

    private static readonly Dictionary<Hero, (double Hour, BondsGrudge[] Grudges)> Known = new();
    private static readonly Dictionary<string, Hero> Heroes = new();

    internal static void Clear()
    {
        Known.Clear();
        Heroes.Clear();
    }

    // Only against the living.
    internal static BondsGrudge[] Of(Hero holder)
    {
        if (!BondsApi.IsPresent) return Array.Empty<BondsGrudge>();
        double now = CampaignTime.Now.ToHours;
        if (Known.TryGetValue(holder, out (double Hour, BondsGrudge[] Grudges) known) && now - known.Hour < FreshHours) return known.Grudges;
        BondsGrudge[] grudges = Ask(holder);
        Known[holder] = (now, grudges);
        return grudges;
    }

    internal static int Against(Hero holder, Hero target)
    {
        BondsGrudge[] grudges = Of(holder);
        for (int i = 0; i < grudges.Length; i++)
        {
            if (grudges[i].Target == target) return grudges[i].Strength;
        }

        return 0;
    }

    // The strongest one that is worth a revenge on this clan. One for a dead relative comes first. Nobody takes revenge on his own family.
    internal static bool FindRevenge(Hero holder, Clan enemy, out BondsGrudge found)
    {
        found = default;
        BondsGrudge[] grudges = Of(holder);
        for (int i = 0; i < grudges.Length; i++)
        {
            BondsGrudge grudge = grudges[i];
            if (grudge.Strength < Balance.Hearts.BondsRevenge || grudge.Target.Clan != enemy || !grudge.Target.IsAlive || Kin.AreFamily(holder, grudge.Target)) continue;
            if (found.Target == null || (grudge.IsForRelative && !found.IsForRelative) || (grudge.IsForRelative == found.IsForRelative && grudge.Strength > found.Strength)) found = grudge;
        }

        return found.Target != null;
    }

    private static BondsGrudge[] Ask(Hero holder)
    {
        string[] ids = BondsApi.GrudgesOf(holder);
        if (ids.Length == 0) return Array.Empty<BondsGrudge>();
        List<BondsGrudge> grudges = new(ids.Length);
        for (int i = 0; i < ids.Length; i++)
        {
            int strength = BondsApi.GrudgeAgainst(holder, ids[i], out string why);
            if (strength > 0 && HeroOf(ids[i]) is { IsAlive: true } target) grudges.Add(new BondsGrudge(target, strength, IsForRelative(why)));
        }

        return grudges.ToArray();
    }

    // The game walks through all heroes to find one, so everybody is looked up once.
    private static Hero? HeroOf(string id)
    {
        if (Heroes.TryGetValue(id, out Hero known)) return known;
        if (Campaign.Current.CampaignObjectManager.Find<Hero>(id) is not { } hero) return null;
        Heroes[id] = hero;
        return hero;
    }

    private static bool IsForRelative(string why)
    {
        for (int i = 0; i < Relatives.Length; i++)
        {
            if (!why.StartsWith(Relatives[i], StringComparison.Ordinal)) continue;
            for (int j = 0; j < Deaths.Length; j++)
            {
                if (why.IndexOf(Deaths[j], StringComparison.Ordinal) >= 0) return true;
            }
        }

        return false;
    }
}
