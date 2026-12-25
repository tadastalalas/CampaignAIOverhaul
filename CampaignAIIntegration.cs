using System;
using CampaignAIImprovements.Behaviors;
using CampaignAIImprovements.Core;
using CampaignAIImprovements.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIImprovements;

// CAI-FEATURE: API for other mods | gate: reading: always, influence: setting:OtherModsInfluence
// The guide for authors is Docs\Api.md. Only types of the game and of .NET in the signatures, so other mods can find the calls by name and
// do not need our DLL. Public for good: calls may be added, but none is ever changed. Nothing in here throws. Unknown = null.
// Never a second call with the same name: other mods look them up by name only, and that fails when there are two.
// Only for the thread the campaign runs on.
public static class CampaignAIIntegration
{
    // Not a const: that would be copied into the DLL of the other mod.
    public static readonly int ApiVersion = 1;

    private static bool _hasFailed;

    // What a lord is after: Siege, Raid, Defend, Visit, Patrol, Secure or Chase. Members of an army get the answer for its leader.
    // Null = no goal, a party of the player's clan, or one this mod does not steer.
    public static string? GetGoalKind(MobileParty party) => Ask(party, (keeper, lord) => ApiNames.Of(keeper.GoalOf(lord).Kind));

    // Null also for a chase.
    public static Settlement? GetGoalTarget(MobileParty party) => Ask(party, (keeper, lord) => keeper.GoalOf(lord) is { Kind: not GoalKind.Chase } goal ? goal.Target : null);

    // Why he follows his present order, for example Revenge or MainEnemy. All names are in Docs\Api.md.
    public static string? GetReasonKind(MobileParty party) => Ask(party, (keeper, lord) => ApiNames.Of(keeper.FindReason(lord).Kind));

    // The same as a sentence in the language of the player. Also for realms whose reasons the tooltips keep to themselves.
    public static string? GetReasonText(MobileParty party) => Ask(party, (keeper, lord) => Texts.ForReason(keeper.FindReason(lord))?.ToString());

    // The enemy this realm fights first. Null = it has no choice to make, or the setting for it is off.
    public static IFaction? GetMainEnemy(Kingdom realm)
    {
        if (realm == null || Campaign.Current == null) return null;
        try
        {
            return WarPlans.MainEnemyOf(realm);
        }
        catch (Exception ex)
        {
            NoteFailure(ex);
            return null;
        }
    }

    // factor: lord, target, kind (Siege, Raid, Defend, Visit, Patrol) -> how much more he wants to go there. 1 = no opinion, 0 = forbid
    // (only a new siege or raid). One mod counts from 0.5 to 2. reason: the same -> a translated sentence for the tooltip, or null.
    // Best called in OnGameStart. A second registration with the same id replaces the first.
    public static bool RegisterInfluence(string modId, Func<MobileParty, Settlement, string, float> factor, Func<MobileParty, Settlement, string, string?>? reason)
    {
        if (string.IsNullOrWhiteSpace(modId) || factor == null) return false;
        Influences.Add(new Influencer(modId, factor, reason));
        return true;
    }

    // False = it was not registered.
    public static bool RemoveInfluence(string modId) => Influences.Remove(modId);

    private static T? Ask<T>(MobileParty? party, Func<GoalKeeper, MobileParty, T?> question) where T : class
    {
        if (party == null || Campaign.Current == null || GoalKeeper.Current is not { } keeper) return null;
        try
        {
            return question(keeper, party.Army?.LeaderParty ?? party);
        }
        catch (Exception ex)
        {
            NoteFailure(ex);
            return null;
        }
    }

    // Once: other mods may ask very often.
    private static void NoteFailure(Exception ex)
    {
        if (_hasFailed) return;
        _hasFailed = true;
        CaiLog.Error("A question of another mod about a lord or realm could not be answered. Further failures are not logged.", ex);
    }
}
