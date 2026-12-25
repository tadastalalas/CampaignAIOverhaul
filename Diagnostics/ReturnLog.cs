using CampaignAIImprovements.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIImprovements.Diagnostics;

// With how many men new lord parties start and where these come from, and whom recruiters bring. Only called while logging is on.
internal static class ReturnLog
{
    private static int _parties, _outside, _garrison, _volunteers, _household, _gold;
    private static int _hires, _hired, _hireGold;

    internal static void Clear() =>
        _parties = _outside = _garrison = _volunteers = _household = _gold = _hires = _hired = _hireGold = 0;

    internal static void AddReturn(MobileParty party, Settlement? place, float distance, int garrison, int volunteers, int household, int gold)
    {
        _parties++;
        if (place == null) _outside++;
        _garrison += garrison;
        _volunteers += volunteers;
        _household += household;
        _gold += gold;
        string start = place == null ? "stays where he is" : $"starts {(place.IsVillage ? "at" : "in")} {place.Name}, {distance:0} away";
        CaiLog.Debug($"[return] {party.LeaderHero.Name} of {party.ActualClan.Name} {start} | {party.MemberRoster.TotalRegulars} men: garrison {garrison}, volunteers {volunteers}, household {household} | paid {gold}, has {party.LeaderHero.Gold} left | {party.ItemRoster.TotalFood} food");
    }

    internal static void AddHire(MobileParty party, Settlement town, CharacterObject troop, int men, int gold)
    {
        _hires++;
        _hired += men;
        _hireGold += gold;
        CaiLog.Debug($"[hire] {party.LeaderHero.Name} of {party.ActualClan.Name} hires {men} {troop.Name} in {town.Name} for {gold} | now {party.Party.NumberOfAllMembers} of {party.Party.PartySizeLimit} men");
    }

    internal static void EndDay() =>
        CaiLog.Debug($"[returns] {CampaignTime.Now} | few men: {(ModSettings.ReturnWithFewMen ? "on" : "off")}, own troops: {(ModSettings.HireOwnTroops ? "on" : "off")} | so far {_parties} parties, {_outside} without a place, men: garrison {_garrison}, volunteers {_volunteers}, household {_household}, paid {_gold} | {_hires} times own troops, {_hired} men, paid {_hireGold}");
}
