using System;
using System.IO;
using System.Reflection;
using CampaignAIOverhaul.Data;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.ModuleManager;

namespace CampaignAIOverhaul.Core;

// The way to the settings in Mod Configuration Menu (MCM), which is optional.
// No type of this DLL may be built on an MCM type (base class, field, property, signature): the game reads all types of it at launch and stops
// when MCM is not installed. MCMSettings is therefore in CampaignAIOverhaul.MCM.dll (folder Mcm), which is loaded only when MCM is active.
internal abstract class McmBridge
{
    private const string McmModuleId = "Bannerlord.MBOptionScreen";
    private const string SettingsDllName = ModInfo.ModuleId + ".MCM.dll";
    private const string ReaderTypeName = "CampaignAIOverhaul.Mcm.McmSettingsReader";

    // null = MCM is not there, ModConfiguration.xml is used.
    internal static McmBridge? Current { get; private set; }

    // False when MCM knows no settings of this mod.
    internal abstract bool HasSettings();

    internal abstract bool KeepGoals();

    internal abstract bool SecureCastles();

    internal abstract bool HelpBesieged();

    internal abstract bool BreakIn();

    internal abstract int BreakInMaxMen();

    internal abstract bool FightArmies();

    internal abstract bool OneWarAtATime();

    internal abstract bool RecoverFirst();

    internal abstract bool ReturnWithFewMen();

    internal abstract bool HireOwnTroops();

    internal abstract bool FreeCaptives();

    internal abstract bool TakeRevenge();

    internal abstract bool RaidsFollowCharacter();

    internal abstract bool CalmTimes();

    internal abstract bool AskLords();

    internal abstract bool ShowReasons();

    internal abstract bool OtherModsInfluence();

    internal abstract bool BanditsRunAway();

    internal abstract bool FollowWarAims();

    internal abstract bool FeudsAndRebellions();

    internal abstract bool WarWill();

    internal abstract bool LoveAndHatred();

    internal abstract bool FollowFaith();

    internal abstract bool LoggingEnabled();

    // Called in SubModule.OnSubModuleLoad: MCM looks for settings classes only once, right before the main menu.
    internal static void Load()
    {
        if (Current != null || !ModuleHelper.IsModuleActive(McmModuleId)) return;

        try
        {
            string folder = Path.GetDirectoryName(typeof(McmBridge).Assembly.Location) ?? string.Empty;
            Type reader = Assembly.LoadFrom(Path.Combine(folder, SettingsDllName)).GetType(ReaderTypeName, throwOnError: true)!;
            Current = (McmBridge)Activator.CreateInstance(reader, nonPublic: true)!;
        }
        catch (Exception ex)
        {
            CaiLog.Warn(SettingsDllName + " could not be loaded. Using " + ModInfo.ConfigurationFileName + " instead. Reason: " + ex.GetType().Name + ": " + ex.Message);
        }
    }
}
