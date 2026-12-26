using System;
using System.Collections.Generic;
using CampaignAIOverhaul.Core;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Lords who wait outside a besieged place run inside when they are chased | gate: setting:BreakIn, needs setting:HelpBesieged
// The game never lets anybody flee into a besieged place (MobilePartyAi.GetBehaviorForNearbySettlementToFlee), he runs around until he is
// caught. He starts to flee only when the enemy is about 3 away and is out of reach of the gate within the hour, so this looks every frame.
internal sealed partial class GoalKeeper
{
    // Lords with the order to defend a besieged town or castle. Few, and brought up to date every hour.
    private readonly List<MobileParty> _defenders = new();

    public override void Tick(float dt)
    {
        if (_isBroken || _defenders.Count == 0) return;
        try
        {
            for (int i = _defenders.Count - 1; i >= 0; i--)
            {
                // Who finds no way in is asked again at his next hour, not in every frame.
                if (IsChased(_defenders[i]) && !TakesShelter(_defenders[i])) _defenders.RemoveAt(i);
            }
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    private void NoteDefender(MobileParty party)
    {
        bool isDefender = AreBreakInsOn && party.TargetSettlement is { IsFortification: true, IsUnderSiege: true } place && Reliefs.IsHeadingTo(party, place);
        if (!isDefender) _defenders.Remove(party);
        else if (!_defenders.Contains(party)) _defenders.Add(party);
    }

    // From a storm at sea he flees without an enemy. A free town or castle nearby, to which the game sends him, is better than a besieged one.
    private static bool IsChased(MobileParty party) =>
        party.ShortTermBehavior is AiBehavior.FleeToPoint or AiBehavior.FleeToParty && party.CurrentSettlement == null && party.ShortTermTargetParty != null;

    // False = not here and now.
    private bool TakesShelter(MobileParty party)
    {
        if (!AreBreakInsOn || !party.IsActive || !LordParties.DecidesForHimself(party) || party.Army != null) return false;
        if (party.TargetSettlement is not { IsFortification: true, IsUnderSiege: true } place || place.MapFaction != party.MapFaction || !Reliefs.IsHeadingTo(party, place)) return false;
        if (!IsWayInOpen(party, place)) return true; // he may still come closer

        BreakInCase one = BreakIns.CaseOf(party, place, BreakIns.TieOf(party.LeaderHero, place));
        if (!BreakInRules.FindsShelter(one))
        {
            if (ModSettings.LoggingEnabled) _sieges.AddNoShelter(party, place, one, party.ShortTermTargetParty);
            return false;
        }

        BreakIn(party, place, one, party.ShortTermTargetParty);
        return true;
    }
}
