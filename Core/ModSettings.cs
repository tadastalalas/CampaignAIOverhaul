using System;
using System.IO;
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
    private static ModConfiguration _xml = new();
    private static XmlSerializer? _serializer;
    private static McmBridge? _mcm;

    internal static bool KeepGoals => _mcm != null ? _mcm.KeepGoals() : _xml.Goals.KeepGoals;

    internal static bool SecureCastles => _mcm != null ? _mcm.SecureCastles() : _xml.Goals.SecureCastles;

    internal static bool HelpBesieged => _mcm != null ? _mcm.HelpBesieged() : _xml.Goals.HelpBesieged;

    internal static bool BreakIn => _mcm != null ? _mcm.BreakIn() : _xml.Goals.BreakIn;

    internal static int BreakInMaxMen => _mcm != null ? _mcm.BreakInMaxMen() : _xml.Goals.BreakInMaxMen;

    internal static bool FightArmies => _mcm != null ? _mcm.FightArmies() : _xml.Goals.FightArmies;

    internal static bool OneWarAtATime => _mcm != null ? _mcm.OneWarAtATime() : _xml.Goals.OneWarAtATime;

    internal static bool RecoverFirst => _mcm != null ? _mcm.RecoverFirst() : _xml.Goals.RecoverFirst;

    internal static bool ReturnWithFewMen => _mcm != null ? _mcm.ReturnWithFewMen() : _xml.Goals.ReturnWithFewMen;

    internal static bool HireOwnTroops => _mcm != null ? _mcm.HireOwnTroops() : _xml.Goals.HireOwnTroops;

    internal static bool FreeCaptives => _mcm != null ? _mcm.FreeCaptives() : _xml.Goals.FreeCaptives;

    internal static bool TakeRevenge => _mcm != null ? _mcm.TakeRevenge() : _xml.Goals.TakeRevenge;

    internal static bool RaidsFollowCharacter => _mcm != null ? _mcm.RaidsFollowCharacter() : _xml.Goals.RaidsFollowCharacter;

    internal static bool CalmTimes => _mcm != null ? _mcm.CalmTimes() : _xml.Goals.CalmTimes;

    internal static bool AskLords => _mcm != null ? _mcm.AskLords() : _xml.Goals.AskLords;

    internal static bool ShowReasons => _mcm != null ? _mcm.ShowReasons() : _xml.Goals.ShowReasons;

    internal static bool OtherModsInfluence => _mcm != null ? _mcm.OtherModsInfluence() : _xml.Goals.OtherModsInfluence;

    internal static bool BanditsRunAway => _mcm != null ? _mcm.BanditsRunAway() : _xml.Goals.BanditsRunAway;

    internal static bool FollowWarAims => _mcm != null ? _mcm.FollowWarAims() : _xml.BellumCivile.FollowWarAims;

    internal static bool FeudsAndRebellions => _mcm != null ? _mcm.FeudsAndRebellions() : _xml.BellumCivile.FeudsAndRebellions;

    internal static bool WarWill => _mcm != null ? _mcm.WarWill() : _xml.BellumCivile.WarWill;

    internal static bool LoveAndHatred => _mcm != null ? _mcm.LoveAndHatred() : _xml.Dramalord.LoveAndHatred;

    internal static bool FollowFaith => _mcm != null ? _mcm.FollowFaith() : _xml.FaithsOfCalradia.FollowFaith;

    internal static bool LoggingEnabled => _mcm != null ? _mcm.LoggingEnabled() : _xml.TechnicalSettings.LoggingEnabled;

    private static XmlSerializer Serializer => _serializer ??= new XmlSerializer(typeof(ModConfiguration));

    // Called on every campaign start.
    internal static void Reload()
    {
        _mcm = null;
        _xml = new ModConfiguration();

        if (McmBridge.Current is { } mcm)
        {
            if (mcm.HasSettings())
            {
                _mcm = mcm;
                CaiLog.Debug("Settings are read from MCM.");
                return;
            }

            CaiLog.Warn("MCM is loaded but returned no settings for this mod. Using " + ModInfo.ConfigurationFileName + " instead.");
        }

        _xml = LoadFromFile();
        CaiLog.Debug("Settings are read from " + ModInfo.ConfigurationFileName + ".");
    }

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