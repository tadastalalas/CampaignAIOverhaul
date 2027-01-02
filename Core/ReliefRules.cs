using System;

namespace CampaignAIOverhaul.Core;

// Who helps a besieged town or castle. No game types.
internal static class ReliefRules
{
    // A place is saved in one of two ways, and the better one counts. Those outside attack: the game counts only them, whoever is inside. Or
    // everybody comes out and fights together with them: for that the game wants more men (SallyOutsCampaignBehavior), of the besiegers of today.
    // The second way is converted into the first one, so one number can be compared with what is needed outside.
    internal static float WorthOf(float outside, float sally, float besiegers, float expectedBesiegers) =>
        sally <= 0f || besiegers <= 0f ? outside : Math.Max(outside, (outside + sally) * Balance.Relief.AttackRatio / Balance.Relief.SallyRatio * expectedBesiegers / besiegers);

    // He goes when all together are enough. Once enough are there or on their way nobody else is called.
    internal static bool AnswersCall(in ReliefOutlook outlook, float neededRatio)
    {
        float needed = outlook.ExpectedBesiegers * neededRatio;
        return outlook.IsInTime && outlook.Ready < needed && outlook.Together >= needed;
    }

    // Lords outside can still beat the besiegers. Different from the call: also when enough are on their way already, and a cautious lord
    // does not wait for more than the others need.
    internal static bool CanBeSaved(in ReliefOutlook outlook, float neededRatio) =>
        outlook.Together >= outlook.ExpectedBesiegers * Math.Min(Balance.Relief.EnoughRatio, neededRatio);

    internal static float ExpectedBesiegers(float strengthToday) => strengthToday * (1f - Balance.Relief.BesiegerLossShare);

    // How many times the besiegers' strength he wants to see before he sets out.
    internal static float NeededRatio(int valor, int honor, bool isOwnPlace, bool isOnHisWay)
    {
        // Brave lords take a risk. Honorable lords keep their duty to others, for their own place everybody does.
        float ratio = Balance.Relief.EnoughRatio * (1f - GoalRules.TraitShift(valor));
        if (!isOwnPlace) ratio *= 1f - GoalRules.TraitShift(honor);

        // Under this the game does not let them attack. On his way he goes on as long as it is reached.
        return isOnHisWay ? Balance.Relief.AttackRatio : Math.Max(Balance.Relief.AttackRatio, ratio);
    }

    // The same against the attacker of a village: with him no walls and no garrison, so nobody waits for more.
    internal static float NeededAgainstRaider(int valor, bool isOnHisWay) => isOnHisWay
        ? Balance.Relief.RaiderAttackRatio
        : Math.Max(Balance.Relief.RaiderAttackRatio, Balance.Relief.RaiderEnoughRatio * (1f - GoalRules.TraitShift(valor)));

    // Even with everybody who could still come they would be weaker than the besiegers.
    internal static bool IsHopeless(in ReliefOutlook outlook) => outlook.Together < outlook.ExpectedBesiegers;

    // An army at the walls is called to a place of its own realm: does it give up its siege?
    internal static bool TurnsBack(in TurnBackChoice choice)
    {
        if (choice.HoursToFinish + Balance.Relief.RestHours + choice.Way <= choice.HoursLeft) return false; // takes this place first, then helps

        // Calculating lords see a good siege through, impulsive ones run to help.
        return choice.IsOwnPlace || choice.WorthHere <= choice.WorthThere * Balance.Relief.TurnBackWorthRatio * (1f - GoalRules.TraitShift(choice.Calculating));
    }

    // Attackers expect that help. Never 0: a siege is not forbidden, only less attractive than one far away from the enemy's lords.
    internal static float SiegeScoreFactor(float help, float attackers)
    {
        if (attackers <= 0f) return 1f;
        float share = help / (attackers * Balance.Relief.EnoughRatio);
        float fear = (share - Balance.Relief.HarmlessHelpShare) / (Balance.Relief.TooMuchHelpShare - Balance.Relief.HarmlessHelpShare);
        return 1f - (1f - Balance.Relief.TooMuchHelpFactor) * Math.Max(0f, Math.Min(1f, fear));
    }
}
