using System;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Lords help besieged places: who is called drops his goal, the army turns back from the walls or stops gathering, beaten lords help first | gate: setting:HelpBesieged
// CAI-FEATURE: Lords who help do not let themselves be caught one by one: they go to a village only when they can beat the raider | gate: setting:HelpBesieged
// CAI-FEATURE: Lords help besieged places: a battle at the walls sends no helper home | gate: setting:HelpBesieged
// CAI-FEATURE: Lords help besieged places: rebels and other clans without a kingdom defend their own places, too | gate: setting:HelpBesieged
internal sealed partial class GoalKeeper
{
    // When the attacker of a place is one of its helpers, the game sees no enemy there any more: it offers nobody to defend the place, and
    // those on their way go home. Up to 1.5.7 a helper who began a battle at the walls became the attacker. Since 1.5.8 only an attack on
    // the place itself counts (MapEvent.Initialize), so this is for the cases below. Lords make no decisions during a battle: it comes in time.
    public override void OnMapEventStarted(MapEvent mapEvent, PartyBase attackerParty, PartyBase defenderParty)
    {
        if (mapEvent.MapEventSettlement is { } place) KeepAttacker(place);
        if (_isBroken) return;
        try
        {
            NoteBattle(mapEvent, attackerParty, defenderParty);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // For a save of 1.5.7 from the middle of such a battle, and when the lord who began the siege leaves the others.
    public override void HourlyTickSettlement(Settlement settlement) => KeepAttacker(settlement);

    public override void OnSiegeEventEnded(SiegeEvent siegeEvent) => BreakIns.Forget(siegeEvent.BesiegedSettlement);

    // As long as a siege lasts, the attacker of the place is one of the besiegers.
    private void KeepAttacker(Settlement place)
    {
        if (_isBroken || place.SiegeEvent == null || !ModSettings.HelpBesieged) return;
        try
        {
            if (place.LastAttackerParty?.BesiegedSettlement != place && place.SiegeEvent.BesiegerCamp.LeaderParty is { } besieger) place.LastAttackerParty = besieger;
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // Rebels hold their town as a clan of their own, and the game offers only the lords of kingdoms to defend anything (AiMilitaryBehavior.
    // AiHourlyTick). So they would ride around their besieged town until it falls. Here the game itself is asked for the missing offers, with
    // its own ways and scores. From then on they are lords like all others.
    private static void OfferOwnDefense(MobileParty party, PartyThinkParams options)
    {
        if (!ModSettings.HelpBesieged || options.DoNotChangeBehavior || party.MapFaction.IsKingdomFaction || party.CurrentSettlement is { IsUnderSiege: true }) return;
        if (!IsAnyBesieged(party.MapFaction.Fiefs) || Campaign.Current.GetCampaignBehavior<AiMilitaryBehavior>() is not { } military) return;

        // As the game does it for everybody else who defends: he does not run into the besiegers.
        if (party.DefaultBehavior == AiBehavior.DefendSettlement) party.Ai.SetInitiative(Balance.Relief.DefenderAttackInitiative, Balance.Relief.DefenderAvoidInitiative, Balance.Relief.DefenderInitiativeHours);
        military.FindBestTargetAndItsValueForFaction(Army.ArmyTypes.Defender, options, party.GetTotalLandStrengthWithFollowers());
    }

    private static bool IsAnyBesieged(MBReadOnlyList<Town> fiefs)
    {
        for (int i = 0; i < fiefs.Count; i++)
        {
            if (fiefs[i].Settlement.IsUnderSiege) return true;
        }

        return false;
    }

    // The game lowers its points for a defence against a stronger attacker, but never to 0. So a weak lord rides to a raided village, or stays
    // close to an enemy who has just left a siege, whenever he has nothing better to do. His own goals would even keep him there.
    private static bool IsTooStrongFor(MobileParty party, LordPlan plan, Settlement place, double now)
    {
        if (!Attackers.IsTooStrongFor(party, place, !plan.WasLeftAlone(now), out float ours, out float theirs)) return false;
        if (!Reliefs.IsHeadingTo(party, place)) return true;
        plan.NoteLeftAlone(now);
        if (ModSettings.LoggingEnabled) CaiLog.Debug($"[raid] {party.LeaderHero.Name} gives up {place.Name}: {ours:0} against {theirs:0} of {place.LastAttackerParty.LeaderHero?.Name}");
        return true;
    }

    // A besieged place of his realm that all together can save.
    private static bool IsCalledTo(MobileParty party, Settlement? target) =>
        ModSettings.HelpBesieged && target is { IsFortification: true, IsUnderSiege: true }
        && Reliefs.CallsFor(party, target, LordParties.StrengthOf(party), out _);

    // He is on his way to save a place that nobody can save any more. For his own clan's place and the disputed one of a feud he stays anyway.
    private static bool IsHopeless(MobileParty party, in LordOrder order) =>
        ModSettings.HelpBesieged && order.Kind == GoalKind.Defend && order.Target is { IsFortification: true, IsUnderSiege: true } place
        && !PoliticalAims.CountsAsOwn(party.LeaderHero, place)
        && ReliefRules.IsHopeless(Reliefs.OutlookFor(place, party, LordParties.StrengthOf(party)));

    // Three kinds of lords go whatever else scores better. Works with KeepGoals off, too.
    // - At the walls the game counts its own siege x4, so no call for help could ever win.
    // - Beaten lords help first and recover afterwards. The game gives small parties low scores for fights and high ones for visits.
    // - While an army gathers, the game changes no order of its leader. He goes with those who have arrived, the others follow him.
    private bool AnswersCall(MobileParty party, LordPlan plan, PartyThinkParams options)
    {
        bool isGathering = LordParties.IsGathering(party);
        if (!ModSettings.HelpBesieged || party.MapEvent != null || options.AIBehaviorScores.Count == 0) return false; // an assault
        if (options.DoNotChangeBehavior && !isGathering) return false; // another mod leads
        Settlement? target = party.BesiegedSettlement;
        if (target == null && ((!plan.IsRecovering && !isGathering) || plan.IsSecuring || LordParties.IsShortOfFood(party))) return false;

        MBReadOnlyList<(AIBehaviorData, float)> list = options.AIBehaviorScores;
        int call = -1;
        for (int i = 0; i < list.Count; i++)
        {
            float score = list[i].Item2;
            if (score <= 0f || (call >= 0 && score <= list[call].Item2)) continue;
            LordOrder order = LordOrder.Of(list[i].Item1);
            if (order.Kind != GoalKind.Defend || !IsCalledTo(party, order.Target)) continue;
            if (target == null || IsWorthTurningBack(party, target, order.Target!)) call = i;
        }

        if (call < 0) return false;
        Settlement place = LordOrder.Of(list[call].Item1).Target!;
        plan.DropGoals();
        plan.Reason = PoliticalAims.CountsAsOwn(party.LeaderHero, place) ? ChangeReason.OwnFortBesieged : ChangeReason.CalledForHelp;
        MakeWin(options, call, IndexOfBest(list));
        if (target != null) LeaveTheWalls(party, target, place);
        if (!isGathering) return true;

        options.DoNotChangeBehavior = false;
        if (ModSettings.LoggingEnabled && !Reliefs.IsHeadingTo(party, place)) _sieges.AddFromGathering(party, place);
        return true;
    }

    // An army that left its meeting place to save a town or castle goes on gathering when that is over or hopeless. By itself it would
    // stand there until everybody has arrived, or for good if it never reached its meeting place: the game changes no order before.
    // Without an order, the game sends it to a meeting place within the hour (Army.MoveLeaderToGatheringLocationIfNeeded).
    private static void GoOnGathering(MobileParty party)
    {
        if (!LordParties.IsGathering(party) || party.MapEvent != null || party.DefaultBehavior != AiBehavior.DefendSettlement) return;
        bool isOver = party.TargetSettlement is not { IsUnderSiege: true } place || place.MapFaction != party.MapFaction;
        if (isOver || IsHopeless(party, LordOrder.Of(party))) party.SetMoveModeHold();
    }

    // He leaves the camp before he gets the new order, like the game does it when an army goes from one siege to the next
    // (MobileParty.SetMoveBesiegeSettlement). Afterwards, leaving would wipe the order (BesiegerCamp.OnPartyLeftSiege) and the army
    // would stand there until its next decision.
    private void LeaveTheWalls(MobileParty party, Settlement target, Settlement place)
    {
        if (ModSettings.LoggingEnabled) _sieges.AddTurnBack(party, target, place);
        party.BesiegerCamp = null;
    }

    private static bool IsWorthTurningBack(MobileParty party, Settlement target, Settlement place) => ReliefRules.TurnsBack(new TurnBackChoice
    {
        HoursToFinish = Reliefs.HoursLeft(party.SiegeEvent),
        Way = Reliefs.HoursTo(party, place),
        HoursLeft = Reliefs.HoursLeft(place.SiegeEvent),
        WorthHere = target.GetSettlementValueForFaction(party.MapFaction),
        WorthThere = place.GetSettlementValueForFaction(party.MapFaction),
        IsOwnPlace = PoliticalAims.CountsAsOwn(party.LeaderHero, place),
        Calculating = party.LeaderHero.GetTraitLevel(DefaultTraits.Calculating),
    });
}