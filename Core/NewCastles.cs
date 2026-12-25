using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.LogEntries;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIImprovements.Core;

// Towns and castles taken by siege in the last days, with the hour of the capture.
// Never saved: the game writes a SiegeAftermathLogEntry for every siege, saves it and keeps it for 7 days.
internal static class NewCastles
{
    private static readonly Dictionary<Settlement, double> CaptureHours = new();

    private static double MemoryHours => Balance.Castles.MemoryDays * CampaignTime.HoursInDay;

    internal static void Clear() => CaptureHours.Clear();

    internal static void Add(Settlement settlement, double hour) => CaptureHours[settlement] = hour;

    internal static bool TryGetCaptureHour(Settlement settlement, out double hour) => CaptureHours.TryGetValue(settlement, out hour);

    internal static bool WasTakenWithin(Settlement settlement, double hours) =>
        CaptureHours.TryGetValue(settlement, out double hour) && CampaignTime.Now.ToHours - hour <= hours;

    internal static bool IsNew(Settlement settlement) => WasTakenWithin(settlement, MemoryHours);

    // After loading: read the sieges of the last days from the game's own records.
    internal static void Restore()
    {
        CaptureHours.Clear();
        double oldest = CampaignTime.Now.ToHours - MemoryHours;
        MBReadOnlyList<LogEntry> entries = Campaign.Current.LogEntryHistory.GameActionLogs;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i] is not SiegeAftermathLogEntry { CapturedSettlement: { } settlement } entry) continue;
            double hour = entry.GameTime.ToHours;
            if (hour >= oldest) CaptureHours[settlement] = hour; // the entries are in order of time: the last siege counts
        }
    }
}
