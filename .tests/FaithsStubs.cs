// Stand-ins for the public class of the mod Faiths of Calradia (1.0.168) that FaithsApi looks up by name: same names and answers.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Faiths
{
    public static class FaithsApi
    {
        public const int ApiVersion = 15;

        // Only for the test: the call with this name fails.
        internal static string Fails;
        internal static bool Active = true;
        internal static int Asked;
        internal static readonly Dictionary<string, (string Faith, string Devotion)> Heroes = new();
        internal static readonly Dictionary<string, string[]> HolyTowns = new();
        internal static readonly Dictionary<string, string> Villages = new();
        internal static readonly HashSet<(string, string)> Odds = new();
        internal static readonly Dictionary<string, (string HolderId, string HolderName)> RelicHolders = new(); // by holy town, only those that are away
        internal static readonly List<(string Faith, long Day, string Gathering)> Days = new();

        public static bool IsActive() => Answer(nameof(IsActive), Active);
        public static string HeroFaithId(string heroId) => Answer(nameof(HeroFaithId), Heroes.GetValueOrDefault(heroId).Faith ?? "");

        public static string Devotion(string heroId)
        {
            Asked++;
            return Answer(nameof(Devotion), Heroes.GetValueOrDefault(heroId).Devotion ?? "lukewarm");
        }

        public static string[] HolySiteFaiths(string settlementId) => Answer(nameof(HolySiteFaiths), HolyTowns.GetValueOrDefault(settlementId) ?? Array.Empty<string>());
        public static string[] SettlementFaiths(string settlementId) => Answer(nameof(SettlementFaiths), Villages.TryGetValue(settlementId, out string faith) ? new[] { $"{faith}|Name|0.8|Rite", "other|Other|0.2|" } : Array.Empty<string>());
        public static bool FaithsAtOdds(string faithA, string faithB) => Answer(nameof(FaithsAtOdds), Odds.Contains((faithA, faithB)) || Odds.Contains((faithB, faithA)));

        public static string[] Relics() => Answer(nameof(Relics), HolyTowns.Keys.Select(town =>
        {
            (string id, string name) = RelicHolders.GetValueOrDefault(town);
            return $"The relic of {town}|{town}|{id}|{name}|morale|5";
        }).ToArray());

        // Only the holy days of that one day.
        public static string[][] HolyDaysAhead(int days) => Answer(nameof(HolyDaysAhead), Days
            .Where(d => d.Day == (long)(TaleWorlds.CampaignSystem.CampaignTime.Now.ToHours / 24) + days)
            .Select(d => new[] { d.Faith, "day", "Name", "Text", d.Gathering, "", "", "" }).ToArray());

        internal static void Clear()
        {
            Fails = null;
            Active = true;
            Asked = 0;
            Heroes.Clear();
            HolyTowns.Clear();
            Villages.Clear();
            Odds.Clear();
            RelicHolders.Clear();
            Days.Clear();
        }

        private static T Answer<T>(string name, T answer) => Fails == name ? throw new InvalidOperationException(name) : answer;
    }

    // Another version: other types, and two calls are gone.
    public static class OtherFaithsApi
    {
        public static bool IsActive() => true;
        public static string HeroFaithId(string heroId) => "sun";
        public static string Devotion(string heroId) => "devout";
        public static string HolySiteFaiths(string settlementId) => "sun";
        public static string[] SettlementFaiths(string settlementId) => null;
        public static string[] Relics(int days) => null;
    }
}
