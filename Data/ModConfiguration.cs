namespace CampaignAIOverhaul.Data;

// Shape of ModConfiguration.xml and the only place where defaults and ranges live (MCMSettings uses them too).
public class ModConfiguration
{
    public const bool KeepGoalsDefault = true;
    public const bool SecureCastlesDefault = true;
    public const bool HelpBesiegedDefault = true;
    public const bool BreakInDefault = true;
    public const int BreakInMaxMenDefault = 200;
    public const int BreakInMaxMenMin = 50;
    public const int BreakInMaxMenMax = 1000;
    public const bool FightArmiesDefault = true;
    public const bool OneWarAtATimeDefault = true;
    public const bool RecoverFirstDefault = true;
    public const bool ReturnWithFewMenDefault = true;
    public const bool HireOwnTroopsDefault = true;
    public const bool FreeCaptivesDefault = true;
    public const bool TakeRevengeDefault = true;
    public const bool RaidsFollowCharacterDefault = true;
    public const bool CalmTimesDefault = true;
    public const bool AskLordsDefault = true;
    public const bool ShowReasonsDefault = true;
    public const bool OtherModsInfluenceDefault = true;
    public const bool BanditsRunAwayDefault = true;
    public const bool FollowWarAimsDefault = true;
    public const bool FeudsAndRebellionsDefault = true;
    public const bool WarWillDefault = true;
    public const bool LoveAndHatredDefault = true;
    public const bool FollowFaithDefault = true;
    public const bool LoggingEnabledDefault = false;

    public GoalsSection Goals { get; set; } = new();

    public BellumCivileSection BellumCivile { get; set; } = new();

    public DramalordSection Dramalord { get; set; } = new();

    public FaithsOfCalradiaSection FaithsOfCalradia { get; set; } = new();

    // Always the last section.
    public TechnicalSettingsSection TechnicalSettings { get; set; } = new();

    public class GoalsSection
    {
        public bool KeepGoals { get; set; } = KeepGoalsDefault;
        public bool SecureCastles { get; set; } = SecureCastlesDefault;
        public bool HelpBesieged { get; set; } = HelpBesiegedDefault;
        public bool BreakIn { get; set; } = BreakInDefault;
        public int BreakInMaxMen { get; set; } = BreakInMaxMenDefault;
        public bool FightArmies { get; set; } = FightArmiesDefault;
        public bool OneWarAtATime { get; set; } = OneWarAtATimeDefault;
        public bool RecoverFirst { get; set; } = RecoverFirstDefault;
        public bool ReturnWithFewMen { get; set; } = ReturnWithFewMenDefault;
        public bool HireOwnTroops { get; set; } = HireOwnTroopsDefault;
        public bool FreeCaptives { get; set; } = FreeCaptivesDefault;
        public bool TakeRevenge { get; set; } = TakeRevengeDefault;
        public bool RaidsFollowCharacter { get; set; } = RaidsFollowCharacterDefault;
        public bool CalmTimes { get; set; } = CalmTimesDefault;
        public bool AskLords { get; set; } = AskLordsDefault;
        public bool ShowReasons { get; set; } = ShowReasonsDefault;
        public bool OtherModsInfluence { get; set; } = OtherModsInfluenceDefault;
        public bool BanditsRunAway { get; set; } = BanditsRunAwayDefault;
    }

    // Only works with the mod Bellum Civile.
    public class BellumCivileSection
    {
        public bool FollowWarAims { get; set; } = FollowWarAimsDefault;
        public bool FeudsAndRebellions { get; set; } = FeudsAndRebellionsDefault;
        public bool WarWill { get; set; } = WarWillDefault;
    }

    // Only works with the mod Dramalord or Bonds of Calradia. The name stays: it is in the files of the players.
    public class DramalordSection
    {
        public bool LoveAndHatred { get; set; } = LoveAndHatredDefault;
    }

    // Only works with the mod Faiths of Calradia.
    public class FaithsOfCalradiaSection
    {
        public bool FollowFaith { get; set; } = FollowFaithDefault;
    }

    public class TechnicalSettingsSection
    {
        // Always the last entry.
        public bool LoggingEnabled { get; set; } = LoggingEnabledDefault;
    }
}