using System.Collections.Generic;
using CampaignAIImprovements.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIImprovements.Behaviors;

// CAI-FEATURE: Other mods may influence lords: their opinion about the options of the game | gate: setting:OtherModsInfluence
internal sealed partial class GoalKeeper
{
    private readonly List<AIBehaviorData> _forbidden = new();

    // After our own rules: what they ruled out has a score of 0 and nobody is asked about it, so nobody can bring it back.
    private void ApplyInfluences(MobileParty party, LordPlan plan, PartyThinkParams options)
    {
        if (!Influences.IsAnybodyThere || !ModSettings.OtherModsInfluence) return;

        // He finishes a siege or battle he is in. A gathering army waits, and a party that another mod leads is left alone.
        if (options.DoNotChangeBehavior || party.BesiegedSettlement != null || party.MapEvent != null) return;

        _forbidden.Clear();
        bool isArmy = party.Army != null && party.Army.LeaderParty == party;
        LordOrder present = LordOrder.Of(party);
        bool isAnythingLeft = false;
        bool? hasUrgentNeed = null;
        MBReadOnlyList<(AIBehaviorData, float)> list = options.AIBehaviorScores;
        for (int i = 0; i < list.Count; i++)
        {
            (AIBehaviorData option, float score) = list[i];
            if (score <= 0f) continue;
            LordOrder order = LordOrder.Of(option);
            if (order.Target is not { } place || !InfluenceRules.CanBeInfluenced(order.Kind))
            {
                isAnythingLeft = true;
                continue;
            }

            // An army that suddenly has nothing good left to do is disbanded. At sea "go ashore" would win, with the same end.
            bool isTargetOfArmy = isArmy && (order.IsSameAs(present) || (plan.Goal is { } goal && order.Serves(goal.Order)));
            bool canForbid = InfluenceRules.CanForbid(order.Kind, HasBegun(order.Kind, place)) && !(isTargetOfArmy && party.IsCurrentlyAtSea);
            float factor = Influences.FactorFor(party, place, order.Kind, canForbid);
            if (factor <= 0f)
            {
                _forbidden.Add(option);
                continue;
            }

            isAnythingLeft = true;
            if (factor < 1f && (isTargetOfArmy || IsOwnDuty(party, plan, order, ref hasUrgentNeed))) continue;
            if (factor != 1f) options.SetBehaviorScore(in option, score * factor);
        }

        if (!isAnythingLeft) return; // the game would take the first one anyway
        for (int i = 0; i < _forbidden.Count; i++)
        {
            AIBehaviorData option = _forbidden[i];
            options.SetBehaviorScore(in option, 0f);
        }
    }

    private static bool HasBegun(GoalKind kind, Settlement place) => kind == GoalKind.Siege ? place.SiegeEvent != null : place.IsUnderRaid;

    // Nobody talks him out of saving a place of his own, or of food and rest when he needs them.
    private static bool IsOwnDuty(MobileParty party, LordPlan plan, in LordOrder order, ref bool? hasUrgentNeed) => order.Kind switch
    {
        GoalKind.Defend => IsOwnFortBesieged(party, order.Target),
        GoalKind.Visit => plan.IsRecovering || (hasUrgentNeed ??= HasUrgentNeed(party, countWounded: !plan.IsSecuring)),
        _ => false,
    };
}
