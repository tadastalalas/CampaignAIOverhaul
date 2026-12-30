using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Lords free captives: they chase the captor | gate: setting:FreeCaptives
// CAI-FEATURE: Lords take revenge: they chase their enemy | gate: setting:TakeRevenge
// CAI-FEATURE: Lords follow their faith: they chase whoever carries a relic of it | gate: setting:FollowFaith
// CAI-FEATURE: Chase log: why lords go after a captor or an enemy they want revenge on, and why not | gate: setting:LoggingEnabled
internal sealed partial class GoalKeeper
{
    private readonly ChaseLog _chases = new();
    private bool _isChaseNoted;

    // The way AiHourlyTick calls it: the chase log has to look at the scores before the goals change them and once more after it.
    private void DecideAndLog(MobileParty party, PartyThinkParams options)
    {
        _isChaseNoted = false;
        Decide(party, options);
        if (_isChaseNoted) _chases.NoteChoice(party, options, IndexOfBest(options.AIBehaviorScores));
        if (ModSettings.LoggingEnabled) TargetLog.EndDecision(party, options.AIBehaviorScores, IndexOfBest(options.AIBehaviorScores));
    }

    private void ConsiderPersonalEnemies(MobileParty party, PartyThinkParams options)
    {
        if (party.BesiegedSettlement != null || party.MapEvent != null || options.DoNotChangeBehavior) return;
        PreferPersonalEnemies(party, options);
        if (!ModSettings.LoggingEnabled) return;
        _chases.NoteOptions(party, options);
        _isChaseNoted = true;
    }

    // The game only offers a chase for enemies close by. A score of 0 stays 0: beaten lords still recover first.
    private static void PreferPersonalEnemies(MobileParty party, PartyThinkParams options)
    {
        if (!ModSettings.FreeCaptives && !ModSettings.TakeRevenge && !ModSettings.FollowFaith) return;

        MBReadOnlyList<(AIBehaviorData, float)> list = options.AIBehaviorScores;
        for (int i = 0; i < list.Count; i++)
        {
            (AIBehaviorData option, float score) = list[i];
            if (score <= 0f || option.AiBehavior != AiBehavior.GoAroundParty || option.Party is not MobileParty enemy) continue;
            float factor = Motives.ChaseFactor(party, enemy);
            if (factor > 1f) options.SetBehaviorScore(in option, score * factor);
        }
    }
}
