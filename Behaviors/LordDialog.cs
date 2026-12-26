using System;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Lords answer what they are doing | gate: setting:AskLords
// An event receiver like GoalKeeper: a behavior would write an entry into the save.
internal sealed class LordDialog : CampaignEventReceiver
{
    private const string QuestionId = "cai_ask_plans";
    private const string AnswerId = "cai_ask_plans_answer";
    private const string OptionsToken = "hero_main_options"; // the game's list of questions
    private const string BackToken = "lord_pretalk"; // "Anything else?"
    private const string AnswerVariable = "CAI_ANSWER";
    private const string AnswerText = "{=!}{" + AnswerVariable + "}";

    private bool _isBroken;

    // The game adds its own dialogs at the same moment.
    public override void OnSessionStart(CampaignGameStarter campaignGameStarter)
    {
        campaignGameStarter.AddPlayerLine(QuestionId, OptionsToken, AnswerId, Texts.Ids.AskPlans, cai_ask_plans_on_condition, null);
        campaignGameStarter.AddDialogLine(AnswerId, AnswerId, BackToken, AnswerText, cai_ask_plans_answer_on_condition, null);
    }

    private bool cai_ask_plans_on_condition()
    {
        if (_isBroken) return false;
        try
        {
            return Hero.OneToOneConversationHero is { } lord && GoalKeeper.Current != null && LordTalk.CanBeAsked(lord);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
            return false;
        }
    }

    // Always true: without an answer the conversation would hang.
    private bool cai_ask_plans_answer_on_condition()
    {
        LordAnswer answer = default;
        bool isOpen = false;
        try
        {
            Hero lord = Hero.OneToOneConversationHero;
            answer = GoalKeeper.Current!.AnswerOf(lord.PartyBelongedTo);
            isOpen = LordTalk.IsOpen(lord);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }

        MBTextManager.SetTextVariable(AnswerVariable, Texts.ForAnswer(answer, isOpen));
        return true;
    }

    private void TurnOff(Exception ex)
    {
        _isBroken = true;
        CaiLog.Error("The question about the plans of a lord is turned off for this session. Everything else goes on.", ex);
    }
}
