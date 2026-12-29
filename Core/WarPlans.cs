using System;
using System.Collections.Generic;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Core;

// The war plan of every realm. Worked out when somebody asks, at most every few hours. Never saved: after loading, the main enemy is
// the one the realm's army marches against.
internal static class WarPlans
{
    private static readonly Dictionary<Kingdom, WarPlan> Plans = new();

    // Work lists: enemies whose land touches ours, and where. With Bellum Civile also rebels, feud opponents and invaders from further away.
    private static readonly List<IFaction> Enemies = new();
    private static readonly List<(Clan Clan, IFaction Enemy)> Borders = new();

    internal static void Clear() => Plans.Clear();

    // For the score of a siege or raid. 1 = the plan does not matter here.
    internal static float ScoreFactor(MobileParty attackers, Settlement target, bool isSiege)
    {
        if (attackers.MapFaction is not Kingdom realm) return 1f;
        return ScoreFactor(realm, PlanOf(realm), target, isSiege);
    }

    private static float ScoreFactor(Kingdom realm, WarPlan plan, Settlement target, bool isSiege) =>
        plan.MainEnemy == null ? 1f : WarRules.ScoreFactor(target.MapFaction == plan.MainEnemy, plan.IsOverrun, isSiege, IsConquest(realm, plan, target));

    // Only looked up when it matters.
    private static bool IsConquest(Kingdom realm, WarPlan plan, Settlement target) => plan.IsOverrun && !PoliticalAims.IsNoConquest(realm, target) && !Devotions.IsLostHolyTown(realm.Leader, target);

    // A siege that no lord of this realm begins now. One that is going on is finished, and a realm without land takes what it can get.
    internal static bool Forbids(MobileParty attackers, Settlement target) =>
        ModSettings.OneWarAtATime && target.Town != null && target.SiegeEvent == null
        && attackers.MapFaction is Kingdom { Fiefs.Count: > 0 } realm && PlanOf(realm) is { MainEnemy: not null } plan
        && WarRules.IsForbidden(plan.IsOverrun, isSiege: true, IsConquest(realm, plan, target));

    // For the tooltip: did the plan raise this score? Only looks at the plan there is: a tooltip must not make a ruler think again.
    internal static bool IsAgainstMainEnemy(Kingdom realm, Settlement target, bool isSiege) =>
        Plans.TryGetValue(realm, out WarPlan plan) && target.MapFaction == plan.MainEnemy && ScoreFactor(realm, plan, target, isSiege) > 1f;

    // For other mods. Also only looks at the plan there is, which may be some hours old: that war can be over by now.
    internal static IFaction? MainEnemyOf(Kingdom realm) =>
        ModSettings.OneWarAtATime && Plans.TryGetValue(realm, out WarPlan plan) && plan.MainEnemy is { } enemy && realm.IsAtWarWith(enemy) ? enemy : null;

    internal static WarPlan PlanOf(Kingdom realm)
    {
        if (!Plans.TryGetValue(realm, out WarPlan plan)) Plans[realm] = plan = new WarPlan();
        double now = CampaignTime.Now.ToHours;
        if (now < plan.NextCheckHour) return plan; // asked for every enemy place at every decision of every lord

        plan.NextCheckHour = now + 1;
        bool isPeace = plan.MainEnemy != null && (!realm.IsAtWarWith(plan.MainEnemy) || PoliticalAims.IsLeavingTheWar(realm, plan.MainEnemy));
        if (now < plan.NextHour && !isPeace) return plan;

        plan.NextHour = now + Balance.Wars.RethinkHours;
        Rethink(realm, plan, now);
        return plan;
    }

    // Does this lord look after his own land when an army is called? Nobody is called away from his clan's besieged town or castle.
    // The rest belongs to the war plan. Unhappy lords still follow the leader of their own clan. With Bellum Civile it decides whom a lord
    // follows, and its permission already counts what he thinks of the caller.
    internal static bool StaysAtHome(Kingdom realm, Hero lord, Clan callingClan) =>
        IsHomeBesieged(lord.Clan)
        || (ModSettings.OneWarAtATime && (IsHomeThreatened(realm, lord.Clan) || (lord.Clan != callingClan && !BellumApi.IsPresent && LordParties.IsUnhappy(lord))));

    // A town or castle of this clan is besieged, or its land touches another enemy than the main one.
    internal static bool IsHomeThreatened(Kingdom realm, Clan clan) => IsHomeBesieged(clan) || PlanOf(realm).BorderClans.Contains(clan);

    private static bool IsHomeBesieged(Clan clan)
    {
        for (int i = 0; i < clan.Fiefs.Count; i++)
        {
            if (clan.Fiefs[i].Settlement.IsUnderSiege) return true;
        }

        return false;
    }

    private static void Rethink(Kingdom realm, WarPlan plan, double now)
    {
        Enemies.Clear();
        Borders.Clear();
        plan.BorderClans.Clear();

        // If you rule, your war strategy in the kingdom screen decides. The game does the rest.
        if (realm.Leader is { } ruler && ruler != Hero.MainHero)
        {
            FindEnemiesAtTheBorders(realm);
            AddUrgentEnemies(realm);
            DropLeavingEnemies(realm);
        }

        if (Enemies.Count < 2)
        {
            if (plan.MainEnemy != null && ModSettings.LoggingEnabled) WarLog.AddNoChoice(realm, plan.MainEnemy, PoliticalAims.IsLeavingTheWar(realm, plan.MainEnemy));
            plan.Fight(null, now);
            plan.IsOverrun = false;
            return;
        }

        Choose(realm, plan, now);
        if (PoliticalAims.IsInRebellion(realm)) return; // then only a besieged place of his own keeps a lord at home
        for (int i = 0; i < Borders.Count; i++)
        {
            if (Borders[i].Enemy != plan.MainEnemy) plan.BorderClans.Add(Borders[i].Clan);
        }
    }

    private static void Choose(Kingdom realm, WarPlan plan, double now)
    {
        Hero ruler = realm.Leader;
        int honor = ruler.GetTraitLevel(DefaultTraits.Honor), valor = ruler.GetTraitLevel(DefaultTraits.Valor);
        IFaction? current = plan.MainEnemy != null && Enemies.Contains(plan.MainEnemy) ? plan.MainEnemy : null;
        IFaction best = Enemies[0];
        EnemyKind bestKind = EnemyKind.Ordinary, currentKind = EnemyKind.Ordinary;
        float bestPoints = -1f, currentPoints = 0f, strength = 0f;
        for (int i = 0; i < Enemies.Count; i++)
        {
            IFaction enemy = Enemies[i];
            float points = WarRules.PointsOf(OutlookFor(realm, enemy), honor, valor);
            strength += enemy.CurrentTotalStrength / CountWars(enemy); // he cannot be everywhere, either
            EnemyKind kind = PoliticalAims.EnemyKindOf(realm, enemy);
            if (enemy == current) (currentKind, currentPoints) = (kind, points);
            if (kind < bestKind || (kind == bestKind && points <= bestPoints)) continue;
            best = enemy;
            bestKind = kind;
            bestPoints = points;
        }

        bool wasOverrun = plan.IsOverrun;
        plan.IsOverrun = WarRules.IsOverrun(realm.CurrentTotalStrength, strength, valor, wasOverrun);

        IFaction next = best;
        if (current == null) next = (bestKind == EnemyKind.Ordinary ? FindEnemyOfTheArmy(realm) : null) ?? best;
        else if (currentKind == bestKind && now - plan.SinceHour < Balance.Wars.KeepDays * CampaignTime.HoursInDay && !WarRules.Switches(currentPoints, bestPoints, ruler.GetTraitLevel(DefaultTraits.Calculating))) next = current;

        bool isNew = next != plan.MainEnemy;
        if (ModSettings.LoggingEnabled && (isNew || plan.IsOverrun != wasOverrun)) WarLog.AddChoice(realm, plan.MainEnemy, next, best, bestPoints, Enemies.Count, strength, plan.IsOverrun, PoliticalAims.EnemyKindOf(realm, next));
        if (isNew || now - plan.SinceHour >= Balance.Wars.KeepDays * CampaignTime.HoursInDay) plan.Fight(next, now);
    }

    private static void FindEnemiesAtTheBorders(Kingdom realm)
    {
        for (int i = 0; i < realm.Fiefs.Count; i++)
        {
            Town fief = realm.Fiefs[i];
            MBReadOnlyList<Settlement> neighbors = fief.GetNeighborFortifications(MobileParty.NavigationType.All);
            for (int k = 0; k < neighbors.Count; k++)
            {
                IFaction other = neighbors[k].MapFaction;
                if (other == realm || !realm.IsAtWarWith(other)) continue;
                if (!Enemies.Contains(other)) Enemies.Add(other);
                Borders.Add((fief.OwnerClan, other));
            }
        }
    }

    // They may come before all others, also without a common border.
    private static void AddUrgentEnemies(Kingdom realm)
    {
        MBReadOnlyList<IFaction> enemies = realm.FactionsAtWarWith;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (PoliticalAims.EnemyKindOf(realm, enemies[i]) != EnemyKind.Ordinary && !Enemies.Contains(enemies[i])) Enemies.Add(enemies[i]);
        }
    }

    // While peace is negotiated nobody attacks them. As the main enemy they would only hold back the other wars.
    private static void DropLeavingEnemies(Kingdom realm)
    {
        for (int i = Enemies.Count - 1; i >= 0; i--)
        {
            IFaction enemy = Enemies[i];
            if (!PoliticalAims.IsLeavingTheWar(realm, enemy)) continue;
            Enemies.RemoveAt(i);
            Borders.RemoveAll(border => border.Enemy == enemy);
        }
    }

    // Does the aim of this war name one of his towns or castles next to our land?
    private static bool IsAimAtTheBorder(Kingdom realm, IFaction enemy, IReadOnlyList<Settlement> places)
    {
        for (int i = 0; i < realm.Fiefs.Count && places.Count > 0; i++)
        {
            MBReadOnlyList<Settlement> neighbors = realm.Fiefs[i].GetNeighborFortifications(MobileParty.NavigationType.All);
            for (int k = 0; k < neighbors.Count; k++)
            {
                if (neighbors[k].MapFaction == enemy && PoliticalAims.Contains(places, neighbors[k])) return true;
            }
        }

        return false;
    }

    private static EnemyOutlook OutlookFor(Kingdom realm, IFaction enemy)
    {
        int towns = 0, castles = 0, holyTowns = 0, lords = 0;
        bool isRulerCaptured = false, isHeirCaptured = false;
        Hero? heir = Politics.RealmOf(realm).Heir;
        for (int i = 0; i < enemy.Fiefs.Count; i++)
        {
            Town fief = enemy.Fiefs[i];
            if (fief.Culture != realm.Culture)
            {
                if (Devotions.IsLostHolyTown(realm.Leader, fief.Settlement)) holyTowns++;
            }
            else if (fief.IsTown) towns++;
            else castles++;
        }

        for (int i = 0; i < realm.AliveLords.Count; i++)
        {
            Hero lord = realm.AliveLords[i];
            if (!lord.IsPrisoner || lord.PartyBelongedToAsPrisoner?.MapFaction != enemy || Politics.IsHostage(lord)) continue;
            if (lord == realm.Leader) isRulerCaptured = true;
            else if (lord == heir) isHeirCaptured = true;
            else lords++;
        }

        WarPolitics war = PoliticalAims.WarOf(realm, enemy);

        return new EnemyOutlook
        {
            PlacesBesieged = PoliticalAims.CountSieges(realm, enemy),
            TownsToRetake = towns,
            CastlesToRetake = castles,
            HolyTownsToRetake = holyTowns,
            LordsCaptured = lords,
            IsHeirCaptured = isHeirCaptured,
            IsRulerCaptured = isRulerCaptured,
            IsAimAtTheBorder = IsAimAtTheBorder(realm, enemy, war.AimPlaces),
            WarScore = war.Score,
            OurStrength = realm.CurrentTotalStrength,
            HisStrength = enemy.CurrentTotalStrength,
        };
    }

    // Wars against somebody with land. Bandits and wandering clans do not count.
    private static int CountWars(IFaction side)
    {
        int wars = 0;
        MBReadOnlyList<IFaction> enemies = side.FactionsAtWarWith;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i].IsMapFaction && enemies[i].Fiefs.Count > 0) wars++;
        }

        return Math.Max(1, wars);
    }

    private static IFaction? FindEnemyOfTheArmy(Kingdom realm)
    {
        IFaction? found = null;
        float strongest = 0f;
        for (int i = 0; i < realm.Armies.Count; i++)
        {
            MobileParty leader = realm.Armies[i].LeaderParty;
            Settlement? target = leader.BesiegedSettlement;
            if (target == null && leader.DefaultBehavior is AiBehavior.BesiegeSettlement or AiBehavior.RaidSettlement) target = leader.TargetSettlement;
            if (target == null || !Enemies.Contains(target.MapFaction) || realm.Armies[i].EstimatedStrength <= strongest) continue;
            found = target.MapFaction;
            strongest = realm.Armies[i].EstimatedStrength;
        }

        return found;
    }
}