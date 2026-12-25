using System.Collections.Generic;
using System.Text;
using CampaignAIImprovements.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIImprovements.Diagnostics;

// What Bellum Civile says about every war, to compare with what the lords do. Only called while logging is on.
internal static class BellumLog
{
    internal static void AddStart()
    {
        if (!BellumApi.IsPresent)
        {
            CaiLog.Debug("[bellum] Bellum Civile is not loaded. The lords decide without it.");
            return;
        }

        string version = BellumApi.Version?.ToString() ?? "?";
        if (BellumApi.Missing.Count == 0) CaiLog.Debug($"[bellum] Bellum Civile found, calls version {version}, all there.");
        else CaiLog.Warn($"[bellum] Bellum Civile found, calls version {version}. Missing, the mod goes on without them: {string.Join(", ", BellumApi.Missing)}");
    }

    internal static void EndDay()
    {
        CaiLog.Debug($"[bellum] {CampaignTime.Now} | hostages of a treaty: {Names(Politics.AllHostages)}");
        MBReadOnlyList<Kingdom> realms = Kingdom.All;
        for (int i = 0; i < realms.Count; i++)
        {
            if (realms[i].IsEliminated) continue;
            AddRealm(realms[i]);
            for (int k = 0; k < realms.Count; k++)
            {
                if (!realms[k].IsEliminated && realms[i].IsAtWarWith(realms[k])) AddWar(realms[i], realms[k]);
            }
        }
    }

    // For the lines of a siege or raid: what politics do to its score. Empty when they do nothing.
    internal static string FactorText(MobileParty? attackers, Settlement place, bool isSiege)
    {
        if (attackers == null || LordParties.IsOfPlayerClan(attackers)) return "";
        float factor = PoliticalAims.FactorOf(attackers, place, isSiege, out PoliticalKind kind);
        if (factor == 1f) return "";
        string reason = kind switch
        {
            PoliticalKind.CountedVillage => "already brought war score",
            PoliticalKind.DisputedPlace => "disputed place",
            PoliticalKind.OtherFeudPlace => "other place of the feud opponent",
            PoliticalKind.WarAim => "war aim",
            PoliticalKind.Claim => "claim of his clan",
            _ => "tired of the war",
        };
        bool isTiredToo = kind != PoliticalKind.None && factor != PoliticalRules.ScoreFactor(kind, isTired: false);
        return $" | politics x{factor:0.00} ({reason}{(isTiredToo ? ", tired of the war" : "")})";
    }

    private static void AddRealm(Kingdom realm)
    {
        RealmPolitics politics = Politics.RealmOf(realm);
        int tired = 0, unknown = 0, claims = 0;
        for (int i = 0; i < realm.Clans.Count; i++)
        {
            ClanPolitics clan = Politics.ClanOf(realm.Clans[i]);
            if (clan.IsTired) tired++;
            if (clan.WarWill == null) unknown++;
            claims += clan.Claims.Count;
        }

        string parent = politics.Parent == null ? "" : $" ({(realm.IsAtWarWith(politics.Parent) ? "rebels against" : "house of")} {politics.Parent.Name}{(politics.IsTemporary ? ", temporary" : "")})";
        string client = politics.Suzerain == null ? "" : $" (client of {politics.Suzerain.Name})";
        string heir = politics.Heir is { IsPrisoner: true } ? $" | the heir {politics.Heir.Name} is held by {politics.Heir.PartyBelongedToAsPrisoner?.MapFaction?.Name}" : "";
        string feud = politics.FeudPlaces.Count == 0 ? "" : $" | feud about {Names(politics.FeudPlaces)}, held by {(politics.HoldsFeudPlaces switch { true => "us", false => "the opponent", _ => "nobody or both" })}";
        CaiLog.Debug($"[bellum] {realm.Name}{parent}{client} | {realm.Clans.Count} clans, {tired} with a war will under {Balance.Politics.TiredWarWill:0}, {unknown} unknown | {claims} claims{feud}{heir}");
    }

    private static void AddWar(Kingdom realm, Kingdom enemy)
    {
        WarPolitics war = Politics.WarOf(realm, enemy);
        CaiLog.Debug(war.IsKnown
            ? $"[bellum] {realm.Name} against {enemy.Name}: aim {war.Aim ?? "unknown"}, places {Names(war.AimPlaces)} | war score {war.Score?.ToString("0") ?? "unknown"} | villages already counted {war.RaidedVillages.Count}{(war.IsPeacePending ? " | peace pending" : "")}"
            : $"[bellum] {realm.Name} against {enemy.Name}: no record");
    }

    private static string Names(IReadOnlyList<Settlement> places)
    {
        StringBuilder names = new();
        for (int i = 0; i < places.Count; i++) names.Append($"{(i > 0 ? ", " : "")}{places[i].Name} ({places[i].MapFaction?.Name})");
        return names.Length > 0 ? names.ToString() : "none";
    }

    private static string Names(IReadOnlyList<Hero> heroes)
    {
        StringBuilder names = new();
        for (int i = 0; i < heroes.Count; i++) names.Append($"{(i > 0 ? ", " : "")}{heroes[i].Name} ({heroes[i].MapFaction?.Name})");
        return names.Length > 0 ? names.ToString() : "none";
    }
}