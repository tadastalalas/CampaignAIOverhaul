using System;
using System.IO;
using CampaignAIOverhaul.Core;

namespace CampaignAIOverhaul.Diagnostics;

// File logger: Modules\CampaignAIOverhaul\logs\CampaignAIOverhaul_<date>.log
// (ProgramData fallback when the module folder is read-only). Never writes to the screen.
internal static class CaiLog
{
    private const string FilePrefix = ModInfo.ModuleId + "_";
    private const string FileDateFormat = "yyyyMMdd";
    private const string FileExtension = ".log";
    private const string FallbackGameFolder = "Mount and Blade II Bannerlord";
    private static readonly object Gate = new();
    private static string? _path;
    private static bool _disabled;

    // Debug detail: written only when "Logging for debugging" is on.
    internal static void Debug(string message)
    {
        if (ModSettings.LoggingEnabled) Write("DEBUG", message);
    }

    // Problems: always written.
    internal static void Warn(string message) => Write("WARN", message);

    internal static void Error(string message, Exception? ex = null) => Write("ERROR", ex == null ? message : message + Environment.NewLine + ex);

    private static void Write(string level, string message)
    {
        if (_disabled) return;
        lock (Gate)
        {
            string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] {message}{Environment.NewLine}";
            if (TryAppend(line)) return;
            _path = null; // somebody may have deleted the folder while the game runs: create it again
            _disabled = !TryAppend(line);
        }
    }

    // Logging must never take the game down.
    private static bool TryAppend(string line)
    {
        try
        {
            _path ??= ResolvePath();
            File.AppendAllText(_path, line);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string ResolvePath()
    {
        string fileName = FilePrefix + DateTime.Now.ToString(FileDateFormat) + FileExtension;
        string moduleLogs = Path.Combine(ModInfo.ModuleRoot, ModInfo.LogFolderName);
        try
        {
            Directory.CreateDirectory(moduleLogs);
            return Path.Combine(moduleLogs, fileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            string fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), FallbackGameFolder, ModInfo.LogFolderName);
            Directory.CreateDirectory(fallback);
            return Path.Combine(fallback, fileName);
        }
    }
}