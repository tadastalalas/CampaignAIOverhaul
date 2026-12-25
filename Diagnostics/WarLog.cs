using System.Collections.Generic;
using System.Text;
using CampaignAIImprovements.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIImprovements.Diagnostics;

// Which enemy every realm fights first, and whom its sieges really hit. Written the same way with the setting on and off, to compare
// both. Only called while logging is on.
internal sealed class WarLog
{
    private int _againstMainEnemy;
    private int _againstOthers;
    private int _withoutChoice;
    private int _againstTooMany;
    private int _armies;
    private int _partiesInArmies;
    private int _complete;
    private double _hoursOfGathering;

    // Armies called in this session that are not complete yet, and since when.
    private readonly Dictionary<Army, double> _gathering = new();

    internal static void AddChoice(Kingdom realm, IFaction? before, IFaction next, IFaction best, float bestPoints, int enemies, float strength, bool isOverrun, EnemyKind kind)
    {
        string why = kind switch { EnemyKind.Rebels => " (rebels)", EnemyKind.FeudOpponent => " (feud)", EnemyKind.Invader => " (invader)", _ => "" };
        string change = before == null || before == next ? "" : $" instead of {before.Name}";
        CaiLog.Debug($"[war] {realm.Name}: main enemy {next.Name}{why}{change} | {enemies} enemies at the borders, most points {best.Name} with {bestPoints:0.0} | strength {realm.CurrentTotalStrength:0} against {strength:0} = {(strength > 0f ? realm.CurrentTotalStrength / strength : 0f):0.00}{(isOverrun ? ", too many: only defend and retake" : "")}");
    }

    internal static void AddNoChoice(Kingdom realm, IFaction before, bool isLeaving) =>
        CaiLog.Debug($"[war] {realm.Name}: no main enemy any more (was {before.Name}), {(isLeaving ? "peace with him is negotiated and there is only one other enemy or none" : "fewer than two enemies at the borders")}");

    internal void AddSiege(IFaction? attackers, Settlement place)
    {
        if (attackers is not Kingdom realm) return;
        WarPlan plan = WarPlans.PlanOf(realm);
        if (plan.MainEnemy == null) _withoutChoice++;
        else if (plan.MainEnemy == place.MapFaction) _againstMainEnemy++;
        else _againstOthers++;
        if (plan.IsOverrun && !PoliticalAims.IsNoConquest(realm, place)) _againstTooMany++;
    }

    // Who is not in the new army: lords with a threatened home and unhappy lords who are on their own.
    internal void AddArmy(Army army, double hour)
    {
        if (army.LeaderParty.MapFaction is not Kingdom realm) return;
        _gathering[army] = hour;
        _armies++;
        _partiesInArmies += army.Parties.Count;
        int threatened = 0, unhappy = 0;
        MBReadOnlyList<WarPartyComponent> parties = realm.WarPartyComponents;
        for (int i = 0; i < parties.Count; i++)
        {
            MobileParty party = parties[i].MobileParty;
            if (party.Army != null || !LordParties.DecidesForHimself(party)) continue;
            if (WarPlans.IsHomeThreatened(realm, party.LeaderHero.Clan)) threatened++;
            else if (LordParties.IsUnhappy(party.LeaderHero)) unhappy++;
        }

        CaiLog.Debug($"[war] {army.LeaderParty.LeaderHero?.Name} ({realm.Name}) calls an army of {army.Parties.Count} parties | not in it: {threatened} with a threatened home, {unhappy} unhappy");
    }

    // Every hour for every army.
    internal void NoteMarch(Army army, double hour)
    {
        if (!_gathering.TryGetValue(army, out double since) || army.IsWaitingForArmyMembers()) return;
        _gathering.Remove(army);
        _complete++;
        _hoursOfGathering += hour - since;
        CaiLog.Debug($"[war] {army.LeaderParty.LeaderHero?.Name} ({army.LeaderParty.MapFaction?.Name}) has gathered his army after {hour - since:0} h | {army.LeaderParty.AttachedParties.Count + 1} of {army.Parties.Count} parties with {army.EstimatedStrength:0}");
    }

    internal void Forget(Army army) => _gathering.Remove(army);

    internal void EndDay(bool oneWarAtATime)
    {
        int several = 0, overrun = 0;
        StringBuilder enemies = new();
        MBReadOnlyList<Kingdom> realms = Kingdom.All;
        for (int i = 0; i < realms.Count; i++)
        {
            if (realms[i].IsEliminated) continue;
            WarPlan plan = WarPlans.PlanOf(realms[i]);
            if (plan.MainEnemy == null) continue;
            several++;
            if (plan.IsOverrun) overrun++;
            enemies.Append($"{(enemies.Length > 0 ? ", " : "")}{realms[i].Name} against {plan.MainEnemy.Name}{(plan.IsOverrun ? " (too many)" : "")}");
        }

        CaiLog.Debug($"[wars] {CampaignTime.Now} | one war at a time: {(oneWarAtATime ? "on" : "off")} | realms with several enemies at the borders {several}, with too many {overrun} | sieges started against the main enemy {_againstMainEnemy}, against others {_againstOthers}, only one enemy {_withoutChoice} | on foreign land with too many enemies {_againstTooMany} | armies called {_armies} with {(_armies == 0 ? 0f : (float)_partiesInArmies / _armies):0.0} parties, {_complete} complete after {(_complete == 0 ? 0 : _hoursOfGathering / _complete):0} h on average | main enemies: {(enemies.Length > 0 ? enemies.ToString() : "none")}");
    }
}