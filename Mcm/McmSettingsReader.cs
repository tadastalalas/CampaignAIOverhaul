using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Data;

namespace CampaignAIOverhaul.Mcm;

// Created by McmBridge.Load. Reads the live values, players change them in the middle of a game.
internal sealed class McmSettingsReader : McmBridge
{
    internal override bool HasSettings() => MCMSettings.Instance != null;

    internal override bool KeepGoals() => MCMSettings.Instance?.KeepGoals ?? ModConfiguration.KeepGoalsDefault;

    internal override bool SecureCastles() => MCMSettings.Instance?.SecureCastles ?? ModConfiguration.SecureCastlesDefault;

    internal override bool HelpBesieged() => MCMSettings.Instance?.HelpBesieged ?? ModConfiguration.HelpBesiegedDefault;

    internal override bool BreakIn() => MCMSettings.Instance?.BreakIn ?? ModConfiguration.BreakInDefault;

    internal override int BreakInMaxMen() => MCMSettings.Instance?.BreakInMaxMen ?? ModConfiguration.BreakInMaxMenDefault;

    internal override bool FightArmies() => MCMSettings.Instance?.FightArmies ?? ModConfiguration.FightArmiesDefault;

    internal override bool OneWarAtATime() => MCMSettings.Instance?.OneWarAtATime ?? ModConfiguration.OneWarAtATimeDefault;

    internal override bool RecoverFirst() => MCMSettings.Instance?.RecoverFirst ?? ModConfiguration.RecoverFirstDefault;

    internal override bool ReturnWithFewMen() => MCMSettings.Instance?.ReturnWithFewMen ?? ModConfiguration.ReturnWithFewMenDefault;

    internal override bool HireOwnTroops() => MCMSettings.Instance?.HireOwnTroops ?? ModConfiguration.HireOwnTroopsDefault;

    internal override bool FreeCaptives() => MCMSettings.Instance?.FreeCaptives ?? ModConfiguration.FreeCaptivesDefault;

    internal override bool TakeRevenge() => MCMSettings.Instance?.TakeRevenge ?? ModConfiguration.TakeRevengeDefault;

    internal override bool RaidsFollowCharacter() => MCMSettings.Instance?.RaidsFollowCharacter ?? ModConfiguration.RaidsFollowCharacterDefault;

    internal override bool CalmTimes() => MCMSettings.Instance?.CalmTimes ?? ModConfiguration.CalmTimesDefault;

    internal override bool AskLords() => MCMSettings.Instance?.AskLords ?? ModConfiguration.AskLordsDefault;

    internal override bool ShowReasons() => MCMSettings.Instance?.ShowReasons ?? ModConfiguration.ShowReasonsDefault;

    internal override bool OtherModsInfluence() => MCMSettings.Instance?.OtherModsInfluence ?? ModConfiguration.OtherModsInfluenceDefault;

    internal override bool BanditsRunAway() => MCMSettings.Instance?.BanditsRunAway ?? ModConfiguration.BanditsRunAwayDefault;

    internal override bool FollowWarAims() => MCMSettings.Instance?.FollowWarAims ?? ModConfiguration.FollowWarAimsDefault;

    internal override bool FeudsAndRebellions() => MCMSettings.Instance?.FeudsAndRebellions ?? ModConfiguration.FeudsAndRebellionsDefault;

    internal override bool WarWill() => MCMSettings.Instance?.WarWill ?? ModConfiguration.WarWillDefault;

    internal override bool LoveAndHatred() => MCMSettings.Instance?.LoveAndHatred ?? ModConfiguration.LoveAndHatredDefault;

    internal override bool FollowFaith() => MCMSettings.Instance?.FollowFaith ?? ModConfiguration.FollowFaithDefault;

    internal override bool LoggingEnabled() => MCMSettings.Instance?.LoggingEnabled ?? ModConfiguration.LoggingEnabledDefault;
}
