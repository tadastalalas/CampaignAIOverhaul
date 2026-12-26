using System;
using System.Collections.Generic;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace CampaignAIOverhaul.Behaviors;

// CAI-FEATURE: Heirs and the new mercenary companies of Bellum Civile start with few men | gate: setting:ReturnWithFewMen
// All other new lords: HeroSpawnCampaignBehaviorPatch. These parties are made elsewhere.
// CAI-FEATURE: Mercenaries in service hire their own troops in towns | gate: setting:HireOwnTroops
// The game only gives them their own troops while they serve nobody.
// An event receiver like GoalKeeper.
internal sealed class ReturnKeeper : CampaignEventReceiver
{
    // When the recruiters of a party last tried, by its id. Not saved: after loading they may try once more.
    private readonly Dictionary<string, double> _triedAt = new();

    // The game makes the party of an heir first and names him head of the clan right after it.
    private MobileParty? _newest;
    private double _newestHour;

    private bool _isBroken;
    private bool _isLogBroken;

    public override void OnMobilePartyCreated(MobileParty party)
    {
        if (party is not { IsLordParty: true } || !Campaign.Current.GameStarted) return;
        _newest = party;
        _newestHour = CampaignTime.Now.ToHours;
        if (IsNewCompany(party)) Returns.OnlyLowerMen(party);
    }

    public override void OnClanLeaderChanged(Hero oldLeader, Hero newLeader)
    {
        if (_newest != null && newLeader?.PartyBelongedTo == _newest && _newestHour == CampaignTime.Now.ToHours) Returns.Start(_newest);
        _newest = null;
    }

    public override void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
    {
        if (_isBroken || party == null || !settlement.IsTown || !ModSettings.HireOwnTroops) return;
        try
        {
            if (!HasRecruiters(party) || settlement.IsUnderSiege || settlement.MapFaction.IsAtWarWith(party.MapFaction)) return;
            if (party.IsWageLimitExceeded()) return; // also while a new party is put inside
            double now = CampaignTime.Now.ToHours;
            if (_triedAt.TryGetValue(party.StringId, out double before) && now - before < Balance.Recruiters.HoursBetween) return;
            _triedAt[party.StringId] = now;
            Hire(party, settlement);
        }
        catch (Exception ex)
        {
            _isBroken = true;
            CaiLog.Error("Mercenaries no longer hire their own troops in towns in this session.", ex);
        }
    }

    public override void OnPartyRemoved(PartyBase party)
    {
        if (party.MobileParty is not { } mobileParty) return;
        _triedAt.Remove(mobileParty.StringId);
        if (_newest == mobileParty) _newest = null;
    }

    public override void DailyTick()
    {
        if (_isLogBroken || !ModSettings.LoggingEnabled) return;
        try
        {
            ReturnLog.EndDay();
        }
        catch (Exception ex)
        {
            _isLogBroken = true;
            CaiLog.Error("The daily totals about new parties are turned off for this session. Everything else goes on.", ex);
        }
    }

    // Bellum Civile names their parties "<clan>_<lord>_<day>_party_<number>" (DynamicMercenaryBandService).
    private static bool IsNewCompany(MobileParty party) =>
        party.ActualClan is { IsMinorFaction: true } clan && party.LeaderHero is { } lord
        && party.StringId.StartsWith($"{clan.StringId}_{lord.StringId}_", StringComparison.Ordinal);

    private static bool HasRecruiters(MobileParty party) =>
        party.ActualClan is { IsMinorFaction: true, IsRebelClan: false, Kingdom: not null } && LordParties.IsOfLord(party)
        && !LordParties.IsOfPlayerClan(party) && !party.IsCurrentlyUsedByAQuest && party.MapEvent == null;

    // Chance, number and price are the game's own (RecruitmentCampaignBehavior.HourlyTickParty).
    private static void Hire(MobileParty party, Settlement town)
    {
        int size = party.Party.NumberOfAllMembers, limit = party.Party.PartySizeLimit, gold = party.PartyTradeGold;
        if (MBRandom.RandomFloat >= ReturnRules.HireChance(size, limit, gold) || party.ActualClan.BasicTroop is not { } troop) return;
        int price = Campaign.Current.Models.PartyWageModel.GetTroopRecruitmentCost(troop, party.LeaderHero).RoundedResultNumber;
        int wage = Campaign.Current.Models.PartyWageModel.GetCharacterWage(troop);
        int offered = MBRandom.RandomInt(Balance.Recruiters.MinMen, Balance.Recruiters.MaxMen + 1);
        int men = ReturnRules.MenToHire(offered, limit - size, party.GetAvailableWageBudget(), wage, gold, price);
        if (men == 0) return;
        GiveGoldAction.ApplyBetweenCharacters(party.LeaderHero, null, men * price, true);
        party.MemberRoster.AddToCounts(troop, men);
        CampaignEventDispatcher.Instance.OnTroopRecruited(party.LeaderHero, town, null, troop, men);
        if (ModSettings.LoggingEnabled) ReturnLog.AddHire(party, town, troop, men, men * price);
    }
}
