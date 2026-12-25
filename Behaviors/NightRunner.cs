using System;
using System.Collections.Generic;
using CampaignAIImprovements.Core;
using CampaignAIImprovements.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;

namespace CampaignAIImprovements.Behaviors;

// CAI-FEATURE: Patrol parties slip into their besieged town or castle at night, also yours | gate: setting:BreakIn, needs setting:HelpBesieged
// The game does not let them in, they patrol on outside. Inside they defend, and the game gives them no other order until the siege is over.
// CAI-FEATURE: Suppliers of Harvest and Production slip into their besieged castle or town at night | gate: setting:BreakIn, needs setting:HelpBesieged and that mod
// By themselves they circle around the place with their food until the siege is over. Once they are inside, their own mod does the rest
// within the hour: the food goes into the stock, the men go back to the garrison.
// An event receiver like GoalKeeper.
internal sealed class NightRunner : CampaignEventReceiver
{
    // Why a party stayed outside, by its id: one log line per night and reason.
    private readonly Dictionary<string, (int Night, string Reason)> _logged = new();

    private bool _isBroken;

    public override void HourlyTickParty(MobileParty mobileParty)
    {
        if (_isBroken || (!mobileParty.IsPatrolParty && !HarvestApi.AreSuppliers(mobileParty)) || !ModSettings.HelpBesieged || !ModSettings.BreakIn) return;
        try
        {
            if (!Campaign.Current.IsNight || !mobileParty.IsActive || mobileParty.CurrentSettlement != null) return;
            if (mobileParty.HomeSettlement is not { IsFortification: true, SiegeEvent: { } siege } home || mobileParty.MapFaction != home.MapFaction) return;
            int night = BreakInRules.NightOf(siege.SiegeStartTime.ToHours, CampaignTime.Now.ToHours, CampaignTime.SunRise);
            if (ObstacleFor(mobileParty, home, siege, night) is { } obstacle) LogOutside(mobileParty, home, night, obstacle);
            else SlipIn(mobileParty, home, siege, night);
        }
        catch (Exception ex)
        {
            _isBroken = true;
            CaiLog.Error("Patrol parties and suppliers no longer slip into besieged places in this session.", ex);
        }
    }

    private static string? ObstacleFor(MobileParty party, Settlement home, SiegeEvent siege, int night)
    {
        if (party.IsCurrentlyAtSea || party.IsTransitionInProgress) return "at sea";
        if (party.MapEvent != null || home.Party.MapEvent != null || siege.BesiegerCamp.LeaderParty?.MapEvent != null) return "a battle";
        if ((party.IsPatrolParty ? PatrolObstacle(party) : SuppliersObstacle(party, home)) is { } obstacle) return obstacle;
        bool isSure = night >= Balance.NightRun.SureNight;
        if (Reliefs.MarchHoursTo(party, home) > (isSure ? Balance.NightRun.SureMaxHours : Balance.NightRun.MaxHours)) return "too far away";

        // The dice fall the same way all night long, also after loading.
        return isSure || BreakInRules.Dice(party.StringId, home.StringId, (long)siege.SiegeStartTime.ToHours + night - 1) < Balance.NightRun.Chance ? null : "no way in tonight";
    }

    // Coastal patrols sail in through an open port by themselves.
    private static string? PatrolObstacle(MobileParty party) =>
        party.PatrolPartyComponent.IsNaval ? "a coastal patrol" : party.IsDisbanding ? "about to disband" : null;

    // The mod of the suppliers needs a garrison to give the men back to. In castles it unloads the food only for the clan that sent them.
    // Castles also send suppliers out during a siege. These stop before they buy anything: let in, they would only lose men and be sent out again.
    private static string? SuppliersObstacle(MobileParty party, Settlement home)
    {
        if (party.DefaultBehavior != AiBehavior.PatrolAroundPoint || party.TargetSettlement != home) return "not waiting around it";
        if (home.IsCastle && party.ActualClan != home.OwnerClan) return "sent by another clan";
        if (home.IsCastle && party.ItemRoster.TotalFood <= 0) return "no food";
        return home.Town?.GarrisonParty == null ? "no garrison" : null;
    }

    private static void SlipIn(MobileParty party, Settlement home, SiegeEvent siege, int night)
    {
        float share = BreakIns.LossShareOf(party, siege), hours = Reliefs.MarchHoursTo(party, home);
        int men = party.MemberRoster.TotalManCount, food = party.ItemRoster.TotalFood;
        float stock = home.Town.FoodStocks;
        party.MemberRoster.RemoveNumberOfNonHeroTroopsRandomly((int)(share * party.MemberRoster.TotalRegulars));
        LoseFood(party.ItemRoster, share);
        party.SetMoveGoToSettlement(home, MobileParty.NavigationType.Default, false);
        EnterSettlementAction.ApplyForParty(party, home);
        party.RecalculateShortTermBehavior(); // else the game puts them out again on the next frame
        if (ModSettings.LoggingEnabled) CaiLog.Debug($"[siege] {party.Name} slip into {home.Name} with {party.MemberRoster.TotalManCount} of {men} men and {party.ItemRoster.TotalFood} of {food} food, {stock:0} in stock before | night {night}, from {hours:0.0} h away");
    }

    private void LogOutside(MobileParty party, Settlement home, int night, string reason)
    {
        if (!ModSettings.LoggingEnabled) return;
        (int, string) line = (night, reason);
        if (_logged.TryGetValue(party.StringId, out (int, string) before) && before == line) return;
        _logged[party.StringId] = line;
        CaiLog.Debug($"[siege] {party.Name} stay outside {home.Name}: {reason} | night {night}, {Reliefs.MarchHoursTo(party, home):0.0} h away, {party.MemberRoster.TotalManCount} men, {party.ItemRoster.TotalFood} food");
    }

    // From the end: what is used up disappears from the list.
    private static void LoseFood(ItemRoster items, float share)
    {
        for (int i = items.Count - 1; i >= 0; i--)
        {
            ItemRosterElement element = items.GetElementCopyAtIndex(i);
            if (element.EquipmentElement.Item is { IsFood: true }) items.AddToCounts(element.EquipmentElement, -(int)Math.Round(element.Amount * share));
        }
    }
}
