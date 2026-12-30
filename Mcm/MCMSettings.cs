using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Data;
using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v2;
using MCM.Abstractions.Base.Global;

namespace CampaignAIOverhaul.Mcm;

// Compiled into CampaignAIOverhaul.MCM.dll (Mcm.targets), which is loaded only when MCM is active. MCM types belong only in this folder.
internal class MCMSettings : AttributeGlobalSettings<MCMSettings>
{
    private const string SaveFormat = "json2";

    // Higher than every gameplay group, so the technical group stays last.
    private const int TechnicalGroupOrder = 100;

    public override string Id => ModInfo.ModuleId;

    public override string DisplayName => Texts.ModName.ToString();

    public override string FolderName => ModInfo.ModuleId;

    public override string FormatType => SaveFormat;

    [SettingPropertyBool(Texts.Ids.KeepGoals, Order = 0, RequireRestart = false, HintText = Texts.Ids.KeepGoalsHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool KeepGoals { get; set; } = ModConfiguration.KeepGoalsDefault;

    [SettingPropertyBool(Texts.Ids.SecureCastles, Order = 1, RequireRestart = false, HintText = Texts.Ids.SecureCastlesHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool SecureCastles { get; set; } = ModConfiguration.SecureCastlesDefault;

    [SettingPropertyBool(Texts.Ids.HelpBesieged, Order = 2, RequireRestart = false, HintText = Texts.Ids.HelpBesiegedHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool HelpBesieged { get; set; } = ModConfiguration.HelpBesiegedDefault;

    [SettingPropertyBool(Texts.Ids.BreakIn, Order = 3, RequireRestart = false, HintText = Texts.Ids.BreakInHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool BreakIn { get; set; } = ModConfiguration.BreakInDefault;

    [SettingPropertyInteger(Texts.Ids.BreakInMaxMen, ModConfiguration.BreakInMaxMenMin, ModConfiguration.BreakInMaxMenMax, Order = 4, RequireRestart = false, HintText = Texts.Ids.BreakInMaxMenHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public int BreakInMaxMen { get; set; } = ModConfiguration.BreakInMaxMenDefault;

    [SettingPropertyBool(Texts.Ids.FightArmies, Order = 5, RequireRestart = false, HintText = Texts.Ids.FightArmiesHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool FightArmies { get; set; } = ModConfiguration.FightArmiesDefault;

    [SettingPropertyBool(Texts.Ids.OneWarAtATime, Order = 6, RequireRestart = false, HintText = Texts.Ids.OneWarAtATimeHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool OneWarAtATime { get; set; } = ModConfiguration.OneWarAtATimeDefault;

    [SettingPropertyBool(Texts.Ids.RecoverFirst, Order = 7, RequireRestart = false, HintText = Texts.Ids.RecoverFirstHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool RecoverFirst { get; set; } = ModConfiguration.RecoverFirstDefault;

    [SettingPropertyBool(Texts.Ids.ReturnWithFewMen, Order = 8, RequireRestart = false, HintText = Texts.Ids.ReturnWithFewMenHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool ReturnWithFewMen { get; set; } = ModConfiguration.ReturnWithFewMenDefault;

    [SettingPropertyBool(Texts.Ids.HireOwnTroops, Order = 9, RequireRestart = false, HintText = Texts.Ids.HireOwnTroopsHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool HireOwnTroops { get; set; } = ModConfiguration.HireOwnTroopsDefault;

    [SettingPropertyBool(Texts.Ids.FreeCaptives, Order = 10, RequireRestart = false, HintText = Texts.Ids.FreeCaptivesHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool FreeCaptives { get; set; } = ModConfiguration.FreeCaptivesDefault;

    [SettingPropertyBool(Texts.Ids.TakeRevenge, Order = 11, RequireRestart = false, HintText = Texts.Ids.TakeRevengeHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool TakeRevenge { get; set; } = ModConfiguration.TakeRevengeDefault;

    [SettingPropertyBool(Texts.Ids.RaidsFollowCharacter, Order = 12, RequireRestart = false, HintText = Texts.Ids.RaidsFollowCharacterHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool RaidsFollowCharacter { get; set; } = ModConfiguration.RaidsFollowCharacterDefault;

    [SettingPropertyBool(Texts.Ids.CalmTimes, Order = 13, RequireRestart = false, HintText = Texts.Ids.CalmTimesHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool CalmTimes { get; set; } = ModConfiguration.CalmTimesDefault;

    [SettingPropertyBool(Texts.Ids.AskLords, Order = 14, RequireRestart = false, HintText = Texts.Ids.AskLordsHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool AskLords { get; set; } = ModConfiguration.AskLordsDefault;

    [SettingPropertyBool(Texts.Ids.ShowReasons, Order = 15, RequireRestart = false, HintText = Texts.Ids.ShowReasonsHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool ShowReasons { get; set; } = ModConfiguration.ShowReasonsDefault;

    [SettingPropertyBool(Texts.Ids.OtherModsInfluence, Order = 16, RequireRestart = false, HintText = Texts.Ids.OtherModsInfluenceHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool OtherModsInfluence { get; set; } = ModConfiguration.OtherModsInfluenceDefault;

    [SettingPropertyBool(Texts.Ids.BanditsRunAway, Order = 17, RequireRestart = false, HintText = Texts.Ids.BanditsRunAwayHint)]
    [SettingPropertyGroup(Texts.Ids.GroupGoals, GroupOrder = 0)]
    public bool BanditsRunAway { get; set; } = ModConfiguration.BanditsRunAwayDefault;

    [SettingPropertyBool(Texts.Ids.FollowWarAims, Order = 0, RequireRestart = false, HintText = Texts.Ids.FollowWarAimsHint)]
    [SettingPropertyGroup(Texts.Ids.GroupBellumCivile, GroupOrder = 1)]
    public bool FollowWarAims { get; set; } = ModConfiguration.FollowWarAimsDefault;

    [SettingPropertyBool(Texts.Ids.FeudsAndRebellions, Order = 1, RequireRestart = false, HintText = Texts.Ids.FeudsAndRebellionsHint)]
    [SettingPropertyGroup(Texts.Ids.GroupBellumCivile, GroupOrder = 1)]
    public bool FeudsAndRebellions { get; set; } = ModConfiguration.FeudsAndRebellionsDefault;

    [SettingPropertyBool(Texts.Ids.WarWill, Order = 2, RequireRestart = false, HintText = Texts.Ids.WarWillHint)]
    [SettingPropertyGroup(Texts.Ids.GroupBellumCivile, GroupOrder = 1)]
    public bool WarWill { get; set; } = ModConfiguration.WarWillDefault;

    [SettingPropertyBool(Texts.Ids.LoveAndHatred, Order = 0, RequireRestart = false, HintText = Texts.Ids.LoveAndHatredHint)]
    [SettingPropertyGroup(Texts.Ids.GroupLoveAndHatred, GroupOrder = 2)]
    public bool LoveAndHatred { get; set; } = ModConfiguration.LoveAndHatredDefault;

    [SettingPropertyBool(Texts.Ids.FollowFaith, Order = 0, RequireRestart = false, HintText = Texts.Ids.FollowFaithHint)]
    [SettingPropertyGroup(Texts.Ids.GroupFaith, GroupOrder = 3)]
    public bool FollowFaith { get; set; } = ModConfiguration.FollowFaithDefault;

    // "Technical settings" is always the last group and "Logging for debugging" its last entry.
    [SettingPropertyBool(Texts.Ids.LoggingEnabled, Order = 0, RequireRestart = false, HintText = Texts.Ids.LoggingEnabledHint)]
    [SettingPropertyGroup(Texts.Ids.GroupTechnical, GroupOrder = TechnicalGroupOrder)]
    public bool LoggingEnabled { get; set; } = ModConfiguration.LoggingEnabledDefault;
}