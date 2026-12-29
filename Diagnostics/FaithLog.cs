using System.Collections.Generic;
using CampaignAIOverhaul.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Diagnostics;

// Where the faith of lords (mod Faiths of Calradia) decides something, and how often. Only called while logging is on.
internal static class FaithLog
{
    // The same chase, defence or raid is written once in this time. The game reports the beginning of a raid twice.
    private const double QuietHours = 240;

    private static readonly Dictionary<(object, object), double> Written = new();

    private static int _holySieges;
    private static int _relicSieges;
    private static int _defenses;
    private static int _chases;
    private static int _raidsOnOwnFaith;
    private static int _raidsOnHostileFaith;
    private static int _wantedPilgrimages;
    private static int _otherPilgrimages;

    internal static void Clear()
    {
        Written.Clear();
        _holySieges = _relicSieges = _defenses = _chases = _raidsOnOwnFaith = _raidsOnHostileFaith = _wantedPilgrimages = _otherPilgrimages = 0;
    }

    internal static void AddStart()
    {
        if (FaithsApi.Missing.Count == 0) CaiLog.Debug($"[faith] Faiths of Calradia {FaithsApi.Version} found, all calls are there.");
        else CaiLog.Warn($"[faith] Faiths of Calradia {FaithsApi.Version} found. Missing, the mod goes on without them: {string.Join(", ", FaithsApi.Missing)}");
        if (FaithsApi.HasLifestyles) CaiLog.Debug("[faith] Lifestyles of Calradia found. It sends lords to the holy days, so this mod does not.");
    }

    internal static void NoteSiege(MobileParty attackers, Settlement place)
    {
        Hero lord = attackers.LeaderHero;
        if (Devotions.IsLostHolyTown(lord, place))
        {
            _holySieges++;
            CaiLog.Debug($"[faith] {lord.Name} besieges {place.Name}, holy to his faith ({Describe(lord)}) | siege score x{Devotions.SiegeFactor(lord, place):0.00}");
        }
        else if (Devotions.IsDrawnByRelic(lord, place))
        {
            _relicSieges++;
            CaiLog.Debug($"[faith] {lord.Name} besieges {place.Name} with a relic of another faith ({Describe(lord)}) | Faiths of Calradia raises this score");
        }
    }

    internal static void NoteDefense(Hero lord, Settlement? place)
    {
        if (place is not { IsUnderSiege: true } || place.OwnerClan == lord.Clan || !Devotions.DefendsForFaith(lord, place) || !IsNew(lord, place)) return;
        _defenses++;
        CaiLog.Debug($"[faith] {lord.Name} helps {place.Name}, holy to his faith ({Describe(lord)}){(LordParties.IsUnhappy(lord) ? " | he dislikes his ruler" : "")}");
    }

    internal static void NoteChase(Hero lord, MobileParty enemy)
    {
        if (Devotions.FindRelicCarrier(lord, enemy) is not { } carrier || !IsNew(lord, carrier)) return;
        _chases++;
        CaiLog.Debug($"[faith] {lord.Name} chases {enemy.LeaderHero?.Name}: {carrier.Name} carries a relic of his faith ({Describe(lord)})");
    }

    internal static void NoteRaid(Hero raider, Settlement village)
    {
        float factor = Devotions.RaidFactor(raider, village);
        if (factor == 1f || !IsNew(raider, village)) return;
        if (factor < 1f) _raidsOnOwnFaith++;
        else _raidsOnHostileFaith++;
        CaiLog.Debug($"[faith] {raider.Name} raids {village.Name}, a village of {(factor < 1f ? "his own" : "a hostile")} faith ({Describe(raider)}) | wish x{factor:0.00}");
    }

    // isWanted: he set out for it. Otherwise he was there for another reason.
    internal static void NotePilgrimage(Hero lord, Settlement place, bool isWanted)
    {
        if (isWanted) _wantedPilgrimages++;
        else _otherPilgrimages++;
        CaiLog.Debug($"[faith] {lord.Name} was on a pilgrimage in {place.Name} ({Describe(lord)}){(isWanted ? "" : " | by chance")}");
    }

    internal static void EndDay()
    {
        if (!Devotions.IsOn)
        {
            CaiLog.Debug($"[faith] {CampaignTime.Now} | follow faith: {(ModSettings.FollowFaith ? "on, but Faiths of Calradia is not active" : "off")}");
            return;
        }

        CaiLog.Debug($"[faith] {CampaignTime.Now} | follow faith: on | so far: sieges of holy towns {_holySieges}, sieges for a foreign relic {_relicSieges}, helped a holy town {_defenses}, chased a relic {_chases}, raids on the own faith {_raidsOnOwnFaith}, on a hostile one {_raidsOnHostileFaith}, pilgrimages {_wantedPilgrimages} wanted and {_otherPilgrimages} by chance");
        CaiLog.Debug($"[faith] {CountWorld()}");
    }

    // Tells "nothing decided yet" from "nothing is read".
    private static string CountWorld()
    {
        int believers = 0, practising = 0, devout = 0, lost = 0;
        MBReadOnlyList<Kingdom> realms = Kingdom.All;
        for (int r = 0; r < realms.Count; r++)
        {
            MBReadOnlyList<Hero> lords = realms[r].AliveLords;
            for (int i = 0; i < lords.Count; i++)
            {
                Believer believer = Devotions.Of(lords[i]);
                if (believer.IsDevout) devout++;
                else if (believer.IsPractising) practising++;
                else if (!string.IsNullOrEmpty(believer.Faith)) believers++;
            }

            foreach (Settlement town in Devotions.AllHolyTowns.Keys)
            {
                if (town.MapFaction != realms[r] && Devotions.IsLostHolyTown(realms[r].Leader, town)) lost++;
            }
        }

        return $"lords: devout {devout}, practising {practising}, others with a faith {believers} | holy towns {Devotions.AllHolyTowns.Count}, missed by a ruler {lost} | relics on the road {Devotions.CarriedRelicCount}";
    }

    private static bool IsNew(object one, object other)
    {
        double now = CampaignTime.Now.ToHours;
        if (Written.TryGetValue((one, other), out double before) && now - before < QuietHours) return false;
        Written[(one, other)] = now;
        return true;
    }

    private static string Describe(Hero lord)
    {
        Believer believer = Devotions.Of(lord);
        return $"{believer.Faith}, {(believer.IsDevout ? "devout" : believer.IsPractising ? "practising" : "not practising")}";
    }
}
