using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Core;

// Who attacks a village, or has just left the siege of a town or castle: the game remembers him for a day. Places under siege: Reliefs.
internal static class Attackers
{
    // He besieges or raids the place right now.
    internal static bool IsAtWork(MobileParty attacker, Settlement place) =>
        attacker.BesiegedSettlement == place || attacker.MapEvent?.MapEventSettlement == place;

    // The one a defender does not run from, for the game's own question (MobilePartyAi.GetBehaviors). Himself = nobody: null would be equal to
    // "no enemy", and the game flees from a storm without one.
    internal static MobileParty? StoodUpToBy(MobileParty defender)
    {
        Settlement place = defender.TargetSettlement;
        MobileParty? attacker = place.LastAttackerParty;
        return attacker == null || !ModSettings.HelpBesieged || IsAtWork(attacker, place) ? attacker : defender;
    }

    // This lord and those who help him cannot beat him. countsOnOthers: also on those who could come, but only before he sets out.
    internal static bool IsTooStrongFor(MobileParty lord, Settlement place, bool countsOnOthers, out float ours, out float theirs)
    {
        ours = theirs = 0f;
        if (!ModSettings.HelpBesieged || place.IsUnderSiege || place.LastAttackerParty is not { IsActive: true } attacker) return false;
        bool isOnHisWay = Reliefs.IsHeadingTo(lord, place);
        theirs = Raids.StrengthAround(attacker);
        ours = StrengthAgainst(attacker, place, lord, countsOnOthers && !isOnHisWay);
        return ours < theirs * ReliefRules.NeededAgainstRaider(lord.LeaderHero.GetTraitLevel(DefaultTraits.Valor), isOnHisWay);
    }

    // Those who fight there or are on their way. Before he sets out also those close by who could come, or two who are only strong enough
    // together would wait for each other. Once he is on his way, only those who really come.
    // You count like at a besieged place: only when you are close, because nobody knows where you are going.
    private static float StrengthAgainst(MobileParty attacker, Settlement place, MobileParty lord, bool countsOnOthers)
    {
        float strength = LordParties.StrengthOf(lord);
        MBReadOnlyList<WarPartyComponent> parties = lord.MapFaction.WarPartyComponents;
        for (int i = 0; i < parties.Count; i++)
        {
            MobileParty party = parties[i].MobileParty;
            if (party == lord || !party.IsActive || party.AttachedTo != null) continue;
            if (IsHelping(party, attacker, place) || (countsOnOthers && CouldHelp(party, place))) strength += LordParties.StrengthOf(party);
        }

        return strength;
    }

    private static bool IsHelping(MobileParty party, MobileParty attacker, Settlement place)
    {
        if (party.MapEvent != null) return party.MapEvent == attacker.MapEvent;
        if (party.IsMainParty) return Reliefs.IsFreeToFight(party) && Reliefs.MarchHoursTo(party, place) <= Balance.Relief.NearHours;
        return Reliefs.IsHeadingTo(party, place);
    }

    // Armies never turn aside for a village, and nobody does while he rests after a capture (the game switches his AI off).
    private static bool CouldHelp(MobileParty party, Settlement place) =>
        party.Army == null && !party.Ai.IsDisabled && Reliefs.CanLeaveFor(party, place) && Reliefs.MarchHoursTo(party, place) <= Balance.Relief.RaidHelpHours;
}
