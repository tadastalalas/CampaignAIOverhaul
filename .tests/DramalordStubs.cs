// Stand-ins for the parts of the mod Dramalord (6.0.7) that DramalordApi looks up by name: internal like there, same names.
using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace Dramalord.World
{
    internal enum BondType { None, Friend, Lover, Betrothed, Spouse, ExLover, Rival, Enemy, FriendWithBenefits }

    internal static class DramaQueries
    {
        internal static bool Fails;
        internal static BondType BondOf(Hero a, Hero b) => Fails ? throw new InvalidOperationException("bond") : DramaWorld.Current?.FindBond(a, b)?.Type ?? BondType.None;
    }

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
        internal static bool Fails;
        internal static DramaWorld Current { get; set; }
        internal readonly Dictionary<(Hero, Hero), Bond> Bonds = new();

        internal Bond FindBond(Hero a, Hero b) => Fails ? throw new InvalidOperationException("feelings") : Bonds.GetValueOrDefault((a, b)) ?? Bonds.GetValueOrDefault((b, a));

        // Only for the test.
        internal Bond Between(Hero a, Hero b)
        {
            if (FindBond(a, b) is { } known) return known;
            return Bonds[(a, b)] = new Bond();
        }
    }

    // Another version: the enum was sorted anew, and nobody finds a bond any more.
    internal static class OtherQueries
    {
        internal enum BondType { None, Lover, Friend, Betrothed, Spouse, ExLover, Rival, Enemy, FriendWithBenefits }
        internal static BondType BondOf(Hero a, Hero b) => BondType.Lover;
    }

    internal sealed class OtherWorld
    {
        internal static OtherWorld Current => new();
    }
}
