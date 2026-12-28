using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.LogEntries;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Core;

// Who wants revenge on which clan: a lord on the one that captured him, a whole clan on the one that raided its village.
// Only the last one counts. Never saved: the game's own records hold captures for 84 days, raids and releases for 7.
// A clan with a blood feud with the player wants revenge on his clan as long as the feud lasts. The game itself starts, saves and ends it.
// With Bonds of Calradia a lord also wants revenge on the clan of whoever he holds a grudge against there, as long as it lasts. Never on yours.
internal static class Grudges
{
    private static readonly Dictionary<Hero, (Clan Enemy, double Hour)> Captures = new();
    private static readonly Dictionary<Clan, (Clan Enemy, double Hour)> Raids = new();

    private static bool _isOff;

    internal static void Clear()
    {
        Captures.Clear();
        Raids.Clear();
        _isOff = false;
    }

    // After an error: nobody wants revenge for the rest of the session.
    internal static void TurnOff()
    {
        Clear();
        _isOff = true;
    }

    internal static void AddCapture(Hero victim, Clan? captor, double hour)
    {
        if (captor is { IsBanditFaction: false } && captor != victim.Clan && Captives.Counts(victim)) Captures[victim] = (captor, hour);
    }

    // He was no captive but the hostage of a treaty.
    internal static void ForgetCapture(Hero victim) => Captures.Remove(victim);

    // The time runs from the day he is free: before that he cannot take revenge.
    internal static void NoteRelease(Hero victim, double hour)
    {
        if (Captures.TryGetValue(victim, out (Clan Enemy, double Hour) grudge)) Captures[victim] = (grudge.Enemy, hour);
    }

    internal static void AddRaid(Clan? victims, Clan? raiders, double hour)
    {
        if (victims != null && raiders is { IsBanditFaction: false } && victims != raiders) Raids[victims] = (raiders, hour);
    }

    internal static bool IsAgainst(Hero lord, Clan? enemy) =>
        enemy != null
        && (HasBloodFeud(lord.Clan, enemy)
            || (Captures.TryGetValue(lord, out (Clan Enemy, double Hour) capture) && capture.Enemy == enemy && IsFresh(capture.Hour))
            || (lord.Clan != null && Raids.TryGetValue(lord.Clan, out (Clan Enemy, double Hour) raid) && raid.Enemy == enemy && IsFresh(raid.Hour))
            || FindBondsGrudge(lord, enemy, out _));

    // For the tooltip. A dead relative says more than a prison or a village.
    internal static LordReason ReasonAgainst(Hero lord, Clan? enemy) =>
        new(enemy != null && FindBondsGrudge(lord, enemy, out BondsGrudge grudge) && grudge.IsForRelative ? ReasonKind.RevengeForRelative : ReasonKind.Revenge, enemy);

    // The raids ask for a grudge without the setting for revenge, so this one looks at it itself.
    internal static bool FindBondsGrudge(Hero lord, Clan enemy, out BondsGrudge grudge)
    {
        grudge = default;
        return !_isOff && ModSettings.TakeRevenge && ModSettings.LoveAndHatred && enemy != Clan.PlayerClan && enemy != lord.Clan && BondsGrudges.FindRevenge(lord, enemy, out grudge);
    }

    private static bool HasBloodFeud(Clan? clan, Clan enemy) => !_isOff && enemy == Clan.PlayerClan && clan is { HasBloodFeudWithPlayer: true };

    // For the log. Only those who can take revenge.
    internal static (int Lords, int Clans, int Feuds) Count()
    {
        int lords = 0, clans = 0, feuds = 0;
        foreach (KeyValuePair<Hero, (Clan Enemy, double Hour)> grudge in Captures) lords += grudge.Key.IsAlive && !grudge.Key.IsPrisoner && IsFresh(grudge.Value.Hour) ? 1 : 0;
        foreach ((Clan Enemy, double Hour) grudge in Raids.Values) clans += IsFresh(grudge.Hour) ? 1 : 0;
        for (int i = 0; i < Clan.All.Count; i++) feuds += !Clan.All[i].IsEliminated && HasBloodFeud(Clan.All[i], Clan.PlayerClan) ? 1 : 0;
        return (lords, clans, feuds);
    }

    // A garrison or militia has no leader and no clan, only an owner.
    internal static Clan? ClanOf(PartyBase captor) =>
        captor.LeaderHero?.Clan ?? captor.Settlement?.OwnerClan ?? captor.MobileParty?.ActualClan ?? captor.MobileParty?.Owner?.Clan;

    // After loading. The entries are in order of time.
    internal static void Restore()
    {
        Clear();
        MBReadOnlyList<LogEntry> entries = Campaign.Current.LogEntryHistory.GameActionLogs;
        for (int i = 0; i < entries.Count; i++)
        {
            double hour = entries[i].GameTime.ToHours;
            switch (entries[i])
            {
                case TakePrisonerLogEntry { Prisoner: { } victim } capture:
                    AddCapture(victim, capture.CapturerHero?.Clan ?? capture.CapturerSettlement?.OwnerClan, hour);
                    break;
                case EndCaptivityLogEntry { Prisoner: { } freed }:
                    NoteRelease(freed, hour);
                    break;
                case VillageStateChangedLogEntry { NewState: Village.VillageStates.Looted, Village: { } village } raid:
                    AddRaid(village.Settlement.OwnerClan, raid.RaidLeader?.Clan, hour);
                    break;
            }
        }
    }

    private static bool IsFresh(double hour) => CampaignTime.Now.ToHours - hour <= Balance.Revenge.Days * CampaignTime.HoursInDay;
}
