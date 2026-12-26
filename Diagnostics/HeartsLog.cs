using System.Collections.Generic;
using CampaignAIOverhaul.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Diagnostics;

// Where love and hatred of the mod Dramalord decide something, and how often. Writes only while logging is on and Dramalord is there.
internal static class HeartsLog
{
    // Lords decide every few hours, but the same thing is written once in this time. Sieges and captures are shorter.
    private const double QuietHours = 240;

    private static readonly Dictionary<(object, object), double> Written = new();

    private static int _lovedCaptives;
    private static int _leftCaptives;
    private static int _breakIns;
    private static int _avoidedPlaces;
    private static int _notCalled;

    private static bool IsOn => ModSettings.LoggingEnabled && ModSettings.LoveAndHatred && DramalordApi.IsPresent;

    internal static void Clear()
    {
        Written.Clear();
        _lovedCaptives = _leftCaptives = _breakIns = _avoidedPlaces = _notCalled = 0;
    }

    internal static void AddStart()
    {
        if (!DramalordApi.IsPresent) return;
        if (DramalordApi.Missing.Count == 0) CaiLog.Debug($"[hearts] Dramalord {DramalordApi.Version} found, all calls are there.");
        else CaiLog.Warn($"[hearts] Dramalord {DramalordApi.Version} found. Missing, the mod goes on without them: {string.Join(", ", DramalordApi.Missing)}");
    }

    // tie: what he does about this captive. Only what would be different without Dramalord, or without love for a wife of a hated clan.
    internal static void NoteCaptive(Hero lord, Hero captive, CaptiveTie tie)
    {
        if (!IsOn || !ModSettings.FreeCaptives) return;
        bool isHatedClan = Relations.Between(lord, captive) <= Balance.Realm.UnhappyRelation, isSameClan = lord.Clan != null && lord.Clan == captive.Clan;
        if (tie == CaptiveTie.Relative && (isHatedClan || (!isSameClan && lord.Spouse != captive)) && Hearts.IsLoved(lord, captive))
        {
            if (!IsNew(lord, captive)) return;
            _lovedCaptives++;
            CaiLog.Debug($"[hearts] {lord.Name} wants to free {captive.Name}: {Bond(lord, captive)}, relation {Relations.Between(lord, captive)}");
        }
        else if (tie == CaptiveTie.None && !isHatedClan && (isSameClan || lord.MapFaction == captive.MapFaction) && Hearts.Resents(lord, captive))
        {
            if (!IsNew(lord, captive)) return;
            _leftCaptives++;
            CaiLog.Debug($"[hearts] {lord.Name} does nothing for the captive {captive.Name}: {Hatred(lord, captive)}");
        }
    }

    // He goes in now.
    internal static void NoteBreakIn(Hero lord, Settlement place, BreakInTie tie)
    {
        if (!IsOn || tie == BreakInTie.Owner || FindDearOne(lord, place) is not { } dear) return;
        _breakIns++;
        CaiLog.Debug($"[hearts] {lord.Name} is in {place.Name} for {dear.Name}: {Bond(lord, dear)}");
    }

    internal static void NoteAvoided(Hero lord, Settlement place)
    {
        if (!IsOn || place.OwnerClan?.Leader is not { } owner || !IsNew(lord, place)) return;
        _avoidedPlaces++;
        CaiLog.Debug($"[hearts] {lord.Name} does not help {place.Name}: {Hatred(lord, owner)}");
    }

    internal static void NoteNotCalled(Hero leader, Hero lord)
    {
        if (!IsOn || !IsNew(leader, lord)) return;
        _notCalled++;
        CaiLog.Debug($"[hearts] {leader.Name} does not call {lord.Name} to his army: {(Hearts.Resents(lord, leader) ? Hatred(lord, leader) : Hatred(leader, lord))}");
    }

    internal static void EndDay()
    {
        CaiLog.Debug($"[hearts] {CampaignTime.Now} | love and hatred: {(ModSettings.LoveAndHatred ? "on" : "off")} | so far: loved captives to free {_lovedCaptives}, resented captives left {_leftCaptives}, went in for a loved one or friend {_breakIns}, resented owners not helped {_avoidedPlaces}, not called to an army {_notCalled}");
        CaiLog.Debug($"[hearts] {CountFeelings()}");
    }

    // Tells "nothing decided yet" from "nothing is read". Only within a realm: nearly everything they decide is about their own people.
    private static string CountFeelings()
    {
        int lovers = 0, couples = 0, friends = 0, resentments = 0, highest = 0;
        MBReadOnlyList<Kingdom> realms = Kingdom.All;
        for (int r = 0; r < realms.Count; r++)
        {
            MBReadOnlyList<Hero> lords = realms[r].AliveLords;
            for (int i = 0; i < lords.Count; i++)
            {
                for (int j = i + 1; j < lords.Count; j++)
                {
                    BondKind bond = DramalordApi.BondOf(lords[i], lords[j]);
                    if (bond is BondKind.Betrothed or BondKind.Spouse) couples++;
                    else if (bond == BondKind.Lover) lovers++;
                    else if (bond is BondKind.Friend or BondKind.FriendWithBenefits) friends++;
                    AddResentment(lords[i], lords[j]);
                    AddResentment(lords[j], lords[i]);
                }
            }
        }

        return $"feelings within the realms: lovers {lovers}, couples {couples}, friends {friends}, resentments from {Balance.Hearts.Resentment} on {resentments} (highest {highest})";

        void AddResentment(Hero one, Hero other)
        {
            int resentment = DramalordApi.ResentmentOf(one, other);
            if (resentment >= Balance.Hearts.Resentment) resentments++;
            if (resentment > highest) highest = resentment;
        }
    }

    private static bool IsNew(object one, object other)
    {
        double now = CampaignTime.Now.ToHours;
        if (Written.TryGetValue((one, other), out double before) && now - before < QuietHours) return false;
        Written[(one, other)] = now;
        return true;
    }

    private static Hero? FindDearOne(Hero lord, Settlement place)
    {
        for (int i = 0; i < place.Parties.Count; i++)
        {
            if (place.Parties[i].LeaderHero is { } hero && IsDear(lord, hero)) return hero;
        }

        for (int i = 0; i < place.HeroesWithoutParty.Count; i++)
        {
            if (IsDear(lord, place.HeroesWithoutParty[i])) return place.HeroesWithoutParty[i];
        }

        if (place.OwnerClan is not { } clan) return null;
        for (int i = 0; i < clan.AliveLords.Count; i++)
        {
            if (Hearts.IsLoved(lord, clan.AliveLords[i]) && IsDear(lord, clan.AliveLords[i])) return clan.AliveLords[i];
        }

        return clan.Leader is { } owner && IsDear(lord, owner) ? owner : null;
    }

    // Only what Dramalord knows: a wife inside was a reason before.
    private static bool IsDear(Hero lord, Hero other) => !other.IsPrisoner && lord.Spouse != other && (Hearts.IsLoved(lord, other) || Hearts.IsFriend(lord, other));

    private static string Bond(Hero one, Hero other) => one.Spouse == other ? "Spouse" : DramalordApi.BondOf(one, other).ToString();

    private static string Hatred(Hero one, Hero other) => $"{one.Name} resents {other.Name} ({DramalordApi.ResentmentOf(one, other)})";
}
