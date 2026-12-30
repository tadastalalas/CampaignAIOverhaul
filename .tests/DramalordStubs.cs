// Stand-ins for the mod Dramalord (6.0.9): the public class our DramalordApi looks up by name, and the world behind it.
using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace Dramalord
{
    using Dramalord.World;

    public static class DramalordApi
    {
        internal static bool BondFails;
        internal static bool ResentmentFails;

        public static int GetBond(Hero a, Hero b) => BondFails ? throw new InvalidOperationException("bond") : (int)(DramaWorld.Current?.FindBond(a, b)?.Type ?? BondType.None);

        public static int GetResentment(Hero from, Hero to) => ResentmentFails ? throw new InvalidOperationException("feelings") : DramaWorld.Current?.FindBond(from, to)?.From(from)?.Resentment ?? 0;
    }

    // Another version: one call is gone, the other one answers something else.
    public static class OtherApi
    {
        public static string GetBond(Hero a, Hero b) => "Lover";
    }
}

namespace Dramalord.World
{
    internal enum BondType { None, Friend, Lover, Betrothed, Spouse, ExLover, Rival, Enemy, FriendWithBenefits }

    internal sealed class Feelings
    {
        internal int Resentment { get; set; }
    }

    internal sealed class Bond
    {
        internal BondType Type;
        internal readonly Dictionary<Hero, Feelings> Sides = new();
        internal Feelings From(Hero hero) => Sides.GetValueOrDefault(hero);
    }

    internal sealed class DramaWorld
    {
        internal static DramaWorld Current { get; set; }
        internal readonly Dictionary<(Hero, Hero), Bond> Bonds = new();

        internal Bond FindBond(Hero a, Hero b) => Bonds.GetValueOrDefault((a, b)) ?? Bonds.GetValueOrDefault((b, a));

        // Only for the test.
        internal Bond Between(Hero a, Hero b)
        {
            if (FindBond(a, b) is { } known) return known;
            return Bonds[(a, b)] = new Bond();
        }
    }
}
