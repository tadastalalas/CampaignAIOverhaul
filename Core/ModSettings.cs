using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;
using CampaignAIOverhaul.Data;
using CampaignAIOverhaul.Diagnostics;

namespace CampaignAIOverhaul.Core;

// The only place mod code reads settings from. MCM loaded -> MCM. MCM not loaded -> ModConfiguration.xml.
internal static class ModSettings
{
    private const string McmAssemblyName = "MCMv5";

    private static ModConfiguration _xml = new();
    private static XmlSerializer? _serializer;
    private static bool _useMcm;

    internal static bool KeepGoals => _useMcm ? McmKeepGoals() : _xml.Goals.KeepGoals;

    internal static bool SecureCastles => _useMcm ? McmSecureCastles() : _xml.Goals.SecureCastles;

    internal static bool HelpBesieged => _useMcm ? McmHelpBesieged() : _xml.Goals.HelpBesieged;

    internal static bool BreakIn => _useMcm ? McmBreakIn() : _xml.Goals.BreakIn;

    internal static int BreakInMaxMen => _useMcm ? McmBreakInMaxMen() : _xml.Goals.BreakInMaxMen;

    internal static bool FightArmies => _useMcm ? McmFightArmies() : _xml.Goals.FightArmies;

    internal static bool OneWarAtATime => _useMcm ? McmOneWarAtATime() : _xml.Goals.OneWarAtATime;

    internal static bool RecoverFirst => _useMcm ? McmRecoverFirst() : _xml.Goals.RecoverFirst;

    internal static bool ReturnWithFewMen => _useMcm ? McmReturnWithFewMen() : _xml.Goals.ReturnWithFewMen;

    internal static bool HireOwnTroops => _useMcm ? McmHireOwnTroops() : _xml.Goals.HireOwnTroops;

    internal static bool FreeCaptives => _useMcm ? McmFreeCaptives() : _xml.Goals.FreeCaptives;

    internal static bool TakeRevenge => _useMcm ? McmTakeRevenge() : _xml.Goals.TakeRevenge;

    internal static bool RaidsFollowCharacter => _useMcm ? McmRaidsFollowCharacter() : _xml.Goals.RaidsFollowCharacter;

    internal static bool CalmTimes => _useMcm ? McmCalmTimes() : _xml.Goals.CalmTimes;

    internal static bool AskLords => _useMcm ? McmAskLords() : _xml.Goals.AskLords;

    internal static bool ShowReasons => _useMcm ? McmShowReasons() : _xml.Goals.ShowReasons;

    internal static bool OtherModsInfluence => _useMcm ? McmOtherModsInfluence() : _xml.Goals.OtherModsInfluence;

    internal static bool FollowWarAims => _useMcm ? McmFollowWarAims() : _xml.BellumCivile.FollowWarAims;

    internal static bool FeudsAndRebellions => _useMcm ? McmFeudsAndRebellions() : _xml.BellumCivile.FeudsAndRebellions;

    internal static bool WarWill => _useMcm ? McmWarWill() : _xml.BellumCivile.WarWill;

    internal static bool LoveAndHatred => _useMcm ? McmLoveAndHatred() : _xml.Dramalord.LoveAndHatred;

    internal static bool FollowFaith => _useMcm ? McmFollowFaith() : _xml.FaithsOfCalradia.FollowFaith;

    internal static bool LoggingEnabled => _useMcm ? McmLoggingEnabled() : _xml.TechnicalSettings.LoggingEnabled;

    private static XmlSerializer Serializer => _serializer ??= new XmlSerializer(typeof(ModConfiguration));

    // Called on every campaign start.
    internal static void Reload()
    {
        _useMcm = false;
        _xml = new ModConfiguration();

        if (IsMcmLoaded())
        {
            if (McmHasSettings())
            {
                _useMcm = true;
                CaiLog.Debug("Settings are read from MCM.");
                return;
            }

            CaiLog.Warn("MCM is loaded but returned no settings for this mod. Using " + ModInfo.ConfigurationFileName + " instead.");
        }

        _xml = LoadFromFile();
        CaiLog.Debug("Settings are read from " + ModInfo.ConfigurationFileName + ".");
    }

    private static bool IsMcmLoaded()
    {
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < assemblies.Length; i++)
        {
            if (assemblies[i].GetName().Name == McmAssemblyName) return true;
        }

        return false;
    }

    // Every method that touches MCMSettings must be NoInlining and may only be called when MCM is loaded.
    // Otherwise the game tries to load MCM's classes and crashes when MCM is not installed.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmHasSettings() => MCMSettings.Instance != null;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmKeepGoals() => MCMSettings.Instance?.KeepGoals ?? ModConfiguration.KeepGoalsDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmSecureCastles() => MCMSettings.Instance?.SecureCastles ?? ModConfiguration.SecureCastlesDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmHelpBesieged() => MCMSettings.Instance?.HelpBesieged ?? ModConfiguration.HelpBesiegedDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmBreakIn() => MCMSettings.Instance?.BreakIn ?? ModConfiguration.BreakInDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int McmBreakInMaxMen() => MCMSettings.Instance?.BreakInMaxMen ?? ModConfiguration.BreakInMaxMenDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmFightArmies() => MCMSettings.Instance?.FightArmies ?? ModConfiguration.FightArmiesDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmOneWarAtATime() => MCMSettings.Instance?.OneWarAtATime ?? ModConfiguration.OneWarAtATimeDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmRecoverFirst() => MCMSettings.Instance?.RecoverFirst ?? ModConfiguration.RecoverFirstDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmReturnWithFewMen() => MCMSettings.Instance?.ReturnWithFewMen ?? ModConfiguration.ReturnWithFewMenDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmHireOwnTroops() => MCMSettings.Instance?.HireOwnTroops ?? ModConfiguration.HireOwnTroopsDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmFreeCaptives() => MCMSettings.Instance?.FreeCaptives ?? ModConfiguration.FreeCaptivesDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmTakeRevenge() => MCMSettings.Instance?.TakeRevenge ?? ModConfiguration.TakeRevengeDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmRaidsFollowCharacter() => MCMSettings.Instance?.RaidsFollowCharacter ?? ModConfiguration.RaidsFollowCharacterDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmCalmTimes() => MCMSettings.Instance?.CalmTimes ?? ModConfiguration.CalmTimesDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmAskLords() => MCMSettings.Instance?.AskLords ?? ModConfiguration.AskLordsDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmShowReasons() => MCMSettings.Instance?.ShowReasons ?? ModConfiguration.ShowReasonsDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmOtherModsInfluence() => MCMSettings.Instance?.OtherModsInfluence ?? ModConfiguration.OtherModsInfluenceDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmFollowWarAims() => MCMSettings.Instance?.FollowWarAims ?? ModConfiguration.FollowWarAimsDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmFeudsAndRebellions() => MCMSettings.Instance?.FeudsAndRebellions ?? ModConfiguration.FeudsAndRebellionsDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmWarWill() => MCMSettings.Instance?.WarWill ?? ModConfiguration.WarWillDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmLoveAndHatred() => MCMSettings.Instance?.LoveAndHatred ?? ModConfiguration.LoveAndHatredDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmFollowFaith() => MCMSettings.Instance?.FollowFaith ?? ModConfiguration.FollowFaithDefault;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool McmLoggingEnabled() => MCMSettings.Instance?.LoggingEnabled ?? ModConfiguration.LoggingEnabledDefault;

    private static ModConfiguration LoadFromFile()
    {
        string path = Path.Combine(ModInfo.ModuleRoot, ModInfo.ConfigurationFileName);
        ModConfiguration configuration = new();

        if (!File.Exists(path))
        {
            CaiLog.Warn(ModInfo.ConfigurationFileName + " was missing. Created it with the default settings.");
            TryWrite(path, configuration);
            return configuration;
        }

        try
        {
            configuration = Read(path);
            if (!HasEverySetting(path, configuration))
            {
                CaiLog.Warn(ModInfo.ConfigurationFileName + " had missing settings. Added them with their default values.");
                TryWrite(path, configuration);
            }

            // In memory only, the file stays as the player wrote it.
            configuration.Goals.BreakInMaxMen = Math.Max(ModConfiguration.BreakInMaxMenMin, Math.Min(ModConfiguration.BreakInMaxMenMax, configuration.Goals.BreakInMaxMen));
        }
        catch (Exception ex) when (ex is InvalidOperationException or XmlException)
        {
            CaiLog.Warn(ModInfo.ConfigurationFileName + " was broken and was replaced with the default settings. Reason: " + (ex.InnerException?.Message ?? ex.Message));
            configuration = new ModConfiguration();
            TryWrite(path, configuration);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            CaiLog.Warn(ModInfo.ConfigurationFileName + " could not be opened. Using the default settings. Reason: " + ex.Message);
            configuration = new ModConfiguration();
        }

        return configuration;
    }

    private static ModConfiguration Read(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Serializer.Deserialize(stream) as ModConfiguration ?? new ModConfiguration();
    }

    private static void TryWrite(string path, ModConfiguration configuration)
    {
        try
        {
            XmlWriterSettings writerSettings = new() { Indent = true, Encoding = Encoding.UTF8 };
            using XmlWriter writer = XmlWriter.Create(path, writerSettings);
            Serializer.Serialize(writer, configuration, NoNamespaces());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            CaiLog.Warn(ModInfo.ConfigurationFileName + " could not be written. The settings are kept in memory for this session. Reason: " + ex.Message);
        }
    }

    private static bool HasEverySetting(string path, ModConfiguration configuration)
    {
        XDocument complete = new();
        using (XmlWriter writer = complete.CreateWriter())
        {
            Serializer.Serialize(writer, configuration, NoNamespaces());
        }

        XElement? fileRoot = XDocument.Load(path).Root;
        return fileRoot != null && complete.Root != null && ContainsEveryElement(fileRoot, complete.Root);
    }

    private static bool ContainsEveryElement(XElement actual, XElement expected)
    {
        foreach (XElement expectedChild in expected.Elements())
        {
            XElement? actualChild = actual.Element(expectedChild.Name);
            if (actualChild == null || !ContainsEveryElement(actualChild, expectedChild)) return false;
        }

        return true;
    }

    private static XmlSerializerNamespaces NoNamespaces()
    {
        XmlSerializerNamespaces namespaces = new();
        namespaces.Add(string.Empty, string.Empty);
        return namespaces;
    }
}