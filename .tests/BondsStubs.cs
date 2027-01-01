// Stand-ins for the public class of the mod Bonds of Calradia (2.1.241, API 33) that BondsApi looks up by name: same names and answers.
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace RegardStanding
{
    public static class RegardStandingIntegration
    {
        public const int ApiVersion = 19;

        // Only for the test: the call with this name fails.
        internal static string Fails;
        internal static int Asked;
        internal static readonly Dictionary<(string, string), string> Attachments = new();
        internal static readonly Dictionary<Hero, Hero> Lovers = new();
        internal static readonly Dictionary<(string, string), float> Rapport = new();
        internal static readonly Dictionary<(string Holder, string Target), (int Strength, string Why)> Grudges = new();

        public static string AttachmentOf(string heroId, string otherId) => Answer(nameof(AttachmentOf), Either(Attachments, heroId, otherId) ?? "");
        public static Hero LoverOf(Hero hero) => Answer(nameof(LoverOf), Lovers.GetValueOrDefault(hero));
        public static float RapportBetween(string heroId, string otherId) => Answer(nameof(RapportBetween), Either(Rapport, heroId, otherId));

        public static string[] GrudgesOf(string heroId)
        {
            Asked++;
            return Answer(nameof(GrudgesOf), Grudges.Keys.Where(k => k.Holder == heroId).Select(k => k.Target).ToArray());
        }

        public static string[] GrudgeAgainst(string heroId, string targetId) =>
            Answer(nameof(GrudgeAgainst), Grudges.TryGetValue((heroId, targetId), out (int Strength, string Why) g) ? new[] { g.Strength.ToString(), g.Why } : new[] { "0", "" });

        internal static void Clear()
        {
            Fails = null;
            Asked = 0;
            Attachments.Clear();
            Lovers.Clear();
            Rapport.Clear();
            Grudges.Clear();
        }

        private static T Answer<T>(string name, T answer) => Fails == name ? throw new InvalidOperationException(name) : answer;
        private static T Either<T>(Dictionary<(string, string), T> of, string a, string b) => of.TryGetValue((a, b), out T one) ? one : of.GetValueOrDefault((b, a));
    }

    // Another version: other types, one call is gone and one is no longer public.
    public static class OtherIntegration
    {
        public static int AttachmentOf(string heroId, string otherId) => 1;
        public static Hero LoverOf(string heroId) => null;
        public static float RapportBetween(string heroId, string otherId) => 80f;
        internal static string[] GrudgesOf(string heroId) => null;
    }
}
