using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Lords break into besieged places when nobody can save them from outside | gate: setting:BreakIn, needs setting:HelpBesieged
// He rides there with the game's own order to defend, so the enemy can catch him. With that order the game lets him wait outside. At the
// walls he looks again and goes in. Inside a besieged place the game asks him nothing, so he stays until the siege is over.
internal sealed partial class GoalKeeper
{
    private static bool AreBreakInsOn => ModSettings.HelpBesieged && ModSettings.BreakIn;

    public override void OnSiegeEventStarted(SiegeEvent siegeEvent) => BreakIns.Begin(siegeEvent.BesiegedSettlement);

    // Works with KeepGoals off, too. Never for armies and their members.
    private bool GoesToBreakIn(MobileParty party, LordPlan plan, PartyThinkParams options)
    {
        if (options.AIBehaviorScores.Count == 0 || party.MapEvent != null || party.CurrentSettlement is { IsUnderSiege: true }) return false;
        if (!AreBreakInsOn || options.DoNotChangeBehavior || party.Army != null || party.BesiegedSettlement != null || plan.IsSecuring)
        {
            BreakIns.GiveUp(party);
            return false;
        }

        Settlement? before = BreakIns.TargetOf(party);
        if (before == null && LordParties.IsShortOfFood(party)) return false;

        int picked = FindBreakIn(party, options.AIBehaviorScores, out BreakInTie tie);
        if (picked < 0)
        {
            BreakIns.GiveUp(party);
            return false;
        }

        BreakIns.SetOut(party, LordOrder.Of(options.AIBehaviorScores[picked].Item1).Target!, tie);
        plan.DropGoals();
        plan.Reason = ChangeReason.BreaksIn;
        MakeWin(options, picked, IndexOfBest(options.AIBehaviorScores));
        return true;
    }

    // The place he is closest to by blood, then the one the game likes best. Or -1.
    private int FindBreakIn(MobileParty party, MBReadOnlyList<(AIBehaviorData, float)> list, out BreakInTie tie)
    {
        int picked = -1;
        tie = BreakInTie.None;
        for (int i = 0; i < list.Count; i++)
        {
            float score = list[i].Item2;
            if (score <= 0f) continue;
            LordOrder order = LordOrder.Of(list[i].Item1);
            if (order.Kind != GoalKind.Defend || order.Target is not { IsFortification: true, IsUnderSiege: true } place || place.MapFaction != party.MapFaction) continue;
            if (order.ByPort && !IsPortClosed(place)) continue;
            BreakInTie found = BreakIns.TieOf(party.LeaderHero, place);
            if (found == BreakInTie.None || found < tie || (found == tie && score <= list[picked].Item2)) continue;
            if (Ask(party, place, found, out _) != BreakInAnswer.Goes) continue;
            picked = i;
            tie = found;
        }

        return picked;
    }

    // A lord with ships gets every order to defend a port as one by port. Through an open port the game lets him in, and during a battle
    // for the blockade that order sends him into it.
    private static bool IsPortClosed(Settlement place) =>
        place.SiegeEvent is { IsBlockadeActive: true } siege && siege.BesiegerCamp.LeaderParty is { MapEvent: null };

    private BreakInAnswer Ask(MobileParty party, Settlement place, BreakInTie tie, out BreakInCase one)
    {
        one = BreakIns.CaseOf(party, place, tie);
        BreakInAnswer answer = BreakInRules.Judge(one);
        if (ModSettings.LoggingEnabled) _sieges.AddAnswer(party, place, one, answer);
        return answer;
    }

    // Every hour. Not during a battle: an assault counts only those who are inside when it begins.
    private void BreakInAtTheWalls(MobileParty party)
    {
        if (BreakIns.TargetOf(party) is not { } place) return;
        if (!AreBreakInsOn || !LordParties.DecidesForHimself(party) || party.Army != null || !Reliefs.IsHeadingTo(party, place) || !place.IsUnderSiege || place.MapFaction != party.MapFaction)
        {
            BreakIns.GiveUp(party);
            return;
        }

        if (!IsWayInOpen(party, place)) return;

        BreakInTie tie = BreakIns.TieOf(party.LeaderHero, place);
        if (Ask(party, place, tie, out BreakInCase one) == BreakInAnswer.Goes) BreakIn(party, place, one);
        else BreakIns.GiveUp(party);
    }

    // He is at the walls and nobody fights there. Through an open port the game itself lets him in.
    private static bool IsWayInOpen(MobileParty party, Settlement place)
    {
        MobileParty? besieger = place.SiegeEvent.BesiegerCamp.LeaderParty;
        if (party.IsCurrentlyAtSea && !place.SiegeEvent.IsBlockadeActive) return false;
        return party.MapEvent == null && place.Party.MapEvent == null && besieger?.MapEvent == null && IsAtTheWalls(party, place, besieger);
    }

    private static bool IsAtTheWalls(MobileParty party, Settlement place, MobileParty? besieger)
    {
        float reach = Campaign.Current.Models.MobilePartyAIModel.SettlementDefendingWaitingPositionRadius * Balance.BreakIn.WallsDistanceFactor;
        if (party.IsCurrentlyAtSea) return place.HasPort && party.Position.Distance(place.PortPosition) <= reach * Balance.BreakIn.PortDistanceFactor;
        return party.Position.Distance(place.GatePosition) <= reach || (besieger != null && party.Position.Distance(besieger.Position) <= reach);
    }

    // chaser: he does not come to help, he runs from this enemy.
    private void BreakIn(MobileParty party, Settlement place, in BreakInCase one, MobileParty? chaser = null)
    {
        party.MemberRoster.RemoveNumberOfNonHeroTroopsRandomly(one.Losses);
        if (ModSettings.LoggingEnabled) HeartsLog.NoteBreakIn(party.LeaderHero, place, one.Tie);
        BreakIns.NoteEntry(party, place); // before he enters: the game tells OnSettlementEntered at once
        EnterSettlementAction.ApplyForParty(party, place);
        party.RecalculateShortTermBehavior(); // else the game puts him out again on the next frame
        if (ModSettings.LoggingEnabled) _sieges.AddEntry(party, place, one.Losses, chaser);
        if (BreakIns.ConcernsPlayer(place)) Notices.BrokeIn(party.LeaderHero, place, one.Losses);
        // Not when he came only for a friend inside, or to save himself.
        if (chaser == null && one.Tie == BreakInTie.Friend && place.OwnerClan?.Leader is { } owner && BreakIns.IsFriendOf(party.LeaderHero, owner)) ChangeRelationAction.ApplyRelationChangeBetweenHeroes(party.LeaderHero, owner, Balance.BreakIn.Thanks);
    }

    // Through an open port the game itself lets lords in. They count, too.
    private void NoteWhoSailsIn(MobileParty party, Settlement place)
    {
        if (!AreBreakInsOn || !place.IsFortification || !place.IsUnderSiege || !LordParties.IsLedByLord(party)) return;
        if (BreakIns.NoteEntry(party, place) && ModSettings.LoggingEnabled) _sieges.AddEntry(party, place, 0);
    }
}
