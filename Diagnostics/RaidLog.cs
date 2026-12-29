using System;
using System.Collections.Generic;
using CampaignAIOverhaul.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Diagnostics;

// Who raids which village, how it ends, and which armies pass by. Counts the same way with all settings off.
// The fight with the militia and the looting are two battles for the game, but one raid here.
internal sealed class RaidLog
{
    private enum RaiderKind { Cruel, Neutral, Merciful, YourClan, Bandits, NoLeader }

    private enum Result { Looted, Beaten, Left }

    private static readonly int RaiderCount = Enum.GetValues(typeof(RaiderKind)).Length;

    private readonly List<Raid> _open = new();
    private readonly Dictionary<MobileParty, Settlement> _orders = new();
    private readonly int[] _ordersBy = new int[RaiderCount];
    private readonly int[] _raidsBy = new int[RaiderCount];
    private readonly int[] _lootedBy = new int[RaiderCount];
    private readonly int[] _results = new int[Enum.GetValues(typeof(Result)).Length];
    private readonly int[] _answers = new int[Enum.GetValues(typeof(RaidAnswer)).Length];
    private int _orderCount;
    private int _ordersOfRulers;
    private int _ordersNeverWanted;
    private float _wishSum;
    private int _raidCount;
    private int _raidsNearArmy;
    private int _raidsNobodyStopped;

    // Every hour for every lord. An order is new when he did not have it the last time.
    internal void NoteOrder(MobileParty lord)
    {
        if (lord.DefaultBehavior != AiBehavior.RaidSettlement || lord.TargetSettlement is not { IsVillage: true } place)
        {
            _orders.Remove(lord);
            return;
        }

        if (_orders.TryGetValue(lord, out Settlement? last) && last == place) return;
        _orders[lord] = place;
        float wish = Raids.WishOf(lord.LeaderHero, place).Total;
        _orderCount++;
        _ordersBy[(int)KindOf(lord)]++;
        _wishSum += wish;
        if (wish <= 0f) _ordersNeverWanted++;
        if (lord.MapFaction?.Leader == lord.LeaderHero) _ordersOfRulers++;
    }

    internal void Forget(MobileParty party) => _orders.Remove(party);

    // isStartKnown = false: it was already going on when the game was loaded.
    internal void Start(Settlement place, MobileParty raider, double hour, bool isStartKnown = true)
    {
        if (IndexOf(place) is int index and >= 0)
        {
            if (_open[index].Raider == raider)
            {
                _open[index].StoppedAt = null; // the second battle of the same raid
                return;
            }

            End(index, Result.Left, hour);
        }

        Raid raid = new(place, raider) { Kind = KindOf(raider), Hour = hour, IsStartKnown = isStartKnown, Hearths = place.Village.Hearth };
        _open.Add(raid);
        NoteArmies(raid);
        _raidCount++;
        _raidsBy[(int)raid.Kind]++;
        if (raid.Kind <= RaiderKind.Merciful) HeartsLog.NoteRevenge(raider.LeaderHero, place.OwnerClan);
        CaiLog.Debug($"[raid] {place.Name} ({place.OwnerClan?.Name}, {place.MapFaction?.Name}) raided by {raid.Name} ({raider.MapFaction?.Name}), {Describe(raid.Kind)}, strength {raider.Party.EstimatedStrength:0}"
                     + $" | hearths {raid.Hearths:0}, average {Raids.AverageHearths():0}{DescribeWish(raider, raid.Kind, place)}{BellumLog.FactorText(raider, place, isSiege: false)}{(isStartKnown ? "" : " | already going on when loaded")}");
    }

    // The village is no longer being raided. Not the end yet: the looting may still follow.
    internal void Stop(Settlement place, bool isLooted, double hour)
    {
        if (IndexOf(place) is not (int index and >= 0)) return;
        if (!isLooted)
        {
            _open[index].StoppedAt = hour;
            return;
        }

        NoteArmies(_open[index]);
        End(index, Result.Looted, hour);
    }

    // The winners are still in the battle: an army may have come and won since the last full hour.
    internal void Beat(Settlement place, double hour)
    {
        if (IndexOf(place) is not (int index and >= 0)) return;
        NoteArmies(_open[index], isBeaten: true);
        End(index, Result.Beaten, hour);
    }

    // Once an hour: raids whose raider has given up or is gone.
    internal void CloseLeft()
    {
        for (int i = _open.Count - 1; i >= 0; i--)
        {
            Raid raid = _open[i];
            if (raid.StoppedAt is not { } hour) continue;
            if (!raid.Raider.IsActive) End(i, Result.Beaten, hour);
            else if (raid.Raider.DefaultBehavior != AiBehavior.RaidSettlement || raid.Raider.TargetSettlement != raid.Place) End(i, Result.Left, hour);
        }
    }

    // Once an hour, and when a raid starts and ends.
    internal void NoteArmies()
    {
        for (int i = 0; i < _open.Count; i++) NoteArmies(_open[i]);
    }

    // Armies of the realm the village belongs to. Of a beaten raider nobody can say how strong he was, and only the winners matter.
    private static void NoteArmies(Raid raid, bool isBeaten = false)
    {
        if (raid.Place.MapFaction is not Kingdom realm || (!isBeaten && !raid.Raider.IsActive)) return;
        if (!isBeaten) raid.Against = Raids.StrengthAround(raid.Raider);
        MBReadOnlyList<Army> armies = realm.Armies;
        for (int i = 0; i < armies.Count; i++)
        {
            if (armies[i].LeaderParty is not { IsActive: true } leader || !Raids.IsNear(leader, raid.Place, out float hours)) continue;
            RaidAnswer answer = Raids.AnswerOf(leader, raid.Raider, raid.Place, raid.Against);
            if (!isBeaten || answer == RaidAnswer.Attacks) NoteArmy(raid, leader, answer, hours);
        }
    }

    internal void EndDay()
    {
        float wish = _orderCount > 0 ? _wishSum / _orderCount : 0f;
        CaiLog.Debug($"[raids] {CampaignTime.Now} | follow character: {(ModSettings.RaidsFollowCharacter ? "on" : "off")} | so far {_orderCount} orders to raid: {Describe(_ordersBy, RaiderKind.Merciful)}; by rulers {_ordersOfRulers}; wish on average x{wish:0.00}, never wanted {_ordersNeverWanted}"
                     + $" | {_raidCount} raids: {Describe(_raidsBy, RaiderKind.NoLeader)}; looted {_results[(int)Result.Looted]}, raider beaten {_results[(int)Result.Beaten]}, left {_results[(int)Result.Left]}, going on {_open.Count}"
                     + $" | looted by: {Describe(_lootedBy, RaiderKind.NoLeader)}"
                     + $" | raids over with an army of the realm within {Balance.Raids.HelpHours:0} h: {_raidsNearArmy}, an army was free but none attacked {_raidsNobodyStopped}; armies: {DescribeAnswers()}");
    }

    // One entry per army and raid: attacking counts most, then being free to go, then what held it back when it was closest.
    private static void NoteArmy(Raid raid, MobileParty leader, RaidAnswer answer, float hours)
    {
        Passer? passer = null;
        for (int i = 0; i < raid.Armies.Count && passer == null; i++)
        {
            if (raid.Armies[i].Leader == leader) passer = raid.Armies[i];
        }

        if (passer == null) raid.Armies.Add(passer = new Passer(leader));
        else if (Rank(answer) > Rank(passer.Answer) || (Rank(answer) == Rank(passer.Answer) && hours >= passer.Hours)) return;
        passer.Answer = answer;
        passer.Hours = hours;
        passer.Strength = LordParties.StrengthOf(leader);
        passer.Against = raid.Against;
        passer.Order = LordOrder.Of(leader);
    }

    private void End(int index, Result result, double hour)
    {
        Raid raid = _open[index];
        _open.RemoveAt(index);
        _results[(int)result]++;
        if (result == Result.Looted) _lootedBy[(int)raid.Kind]++;
        CaiLog.Debug($"[raid] {raid.Place.Name} by {raid.Name}: {Describe(result)} after {(raid.IsStartKnown ? "" : "more than ")}{hour - raid.Hour:0} h | hearths {raid.Hearths:0} -> {raid.Place.Village.Hearth:0} | armies of the realm within {Balance.Raids.HelpHours:0} h: {raid.Armies.Count}");

        bool isAttacked = false, isFree = false;
        for (int i = 0; i < raid.Armies.Count; i++)
        {
            Passer army = raid.Armies[i];
            _answers[(int)army.Answer]++;
            isAttacked |= army.Answer == RaidAnswer.Attacks;
            isFree |= army.Answer == RaidAnswer.Free;
            CaiLog.Debug($"[raid] {raid.Place.Name}: the army of {army.Name} was {army.Hours:0.0} h away | {Describe(army.Answer)} | strength {army.Strength:0} against {army.Against:0} | its order: {OrderLog.Describe(army.Order)}");
        }

        if (raid.Armies.Count > 0) _raidsNearArmy++;
        if (isFree && !isAttacked) _raidsNobodyStopped++;
    }

    private int IndexOf(Settlement place)
    {
        for (int i = 0; i < _open.Count; i++)
        {
            if (_open[i].Place == place) return i;
        }

        return -1;
    }

    private static int Rank(RaidAnswer answer) => Math.Min((int)answer, (int)RaidAnswer.Free + 1);

    private static RaiderKind KindOf(MobileParty raider)
    {
        if (raider.IsBandit) return RaiderKind.Bandits;
        if (LordParties.IsOfPlayerClan(raider)) return RaiderKind.YourClan;
        if (raider.LeaderHero is not { } hero) return RaiderKind.NoLeader;
        int mercy = hero.GetTraitLevel(DefaultTraits.Mercy);
        return mercy < 0 ? RaiderKind.Cruel : mercy > 0 ? RaiderKind.Merciful : RaiderKind.Neutral;
    }

    private static object? NameOf(MobileParty party) => party.LeaderHero?.Name ?? party.Name;

    // Only for lords who follow the rule: bandits and you raid as before.
    private static string DescribeWish(MobileParty raider, RaiderKind kind, Settlement place)
    {
        if (kind > RaiderKind.Merciful) return "";
        Hero hero = raider.LeaderHero;
        RaidWish wish = Raids.WishOf(hero, place);
        return $" | mercy {hero.GetTraitLevel(DefaultTraits.Mercy)}, relation {Raids.RelationTo(hero, place)}, grudge {(Grudges.IsAgainst(hero, place.OwnerClan) ? "yes" : "no")} | wish x{wish.Total:0.00} = character x{wish.Character:0.00}, anger x{wish.Anger:0.00}, wealth x{wish.Wealth:0.00}, faith x{wish.Faith:0.00}";
    }

    private static string Describe(int[] counts, RaiderKind last)
    {
        string text = "";
        for (int i = 0; i <= (int)last; i++) text += $"{(i > 0 ? ", " : "")}{Describe((RaiderKind)i)} {counts[i]}";
        return text;
    }

    private string DescribeAnswers()
    {
        string text = "";
        for (int i = 0; i < _answers.Length; i++) text += $"{(i > 0 ? ", " : "")}{Describe((RaidAnswer)i)} {_answers[i]}";
        return text;
    }

    private static string Describe(RaiderKind kind) => kind switch
    {
        RaiderKind.Cruel => "cruel",
        RaiderKind.Neutral => "neutral",
        RaiderKind.Merciful => "merciful",
        RaiderKind.YourClan => "your clan",
        RaiderKind.Bandits => "bandits",
        _ => "without a leader",
    };

    private static string Describe(Result result) => result switch
    {
        Result.Looted => "looted",
        Result.Beaten => "raider beaten",
        _ => "raider left",
    };

    private static string Describe(RaidAnswer answer) => answer switch
    {
        RaidAnswer.Attacks => "attacks the raider",
        RaidAnswer.Free => "free but goes past",
        RaidAnswer.NotHisChoice => "does not decide for himself",
        RaidAnswer.InBattle => "in another battle",
        RaidAnswer.Besieged => "in a besieged place",
        RaidAnswer.Besieges => "besieges",
        RaidAnswer.Gathers => "still gathering",
        RaidAnswer.Relieves => "relieves a siege",
        RaidAnswer.FollowsParty => "follows another party",
        RaidAnswer.Chases => "chases somebody else",
        RaidAnswer.Flees => "flees",
        RaidAnswer.Rests => "rests",
        RaidAnswer.NotAllowed => "the game forbids it",
        _ => "too weak",
    };

    private sealed class Raid(Settlement place, MobileParty raider)
    {
        internal readonly List<Passer> Armies = new();
        internal readonly Settlement Place = place;
        internal readonly MobileParty Raider = raider;
        internal readonly object? Name = NameOf(raider);
        internal RaiderKind Kind;
        internal double Hour;
        internal double? StoppedAt;
        internal bool IsStartKnown;
        internal float Hearths;
        internal float Against;
    }

    private sealed class Passer(MobileParty leader)
    {
        internal readonly MobileParty Leader = leader;
        internal readonly object? Name = NameOf(leader);
        internal RaidAnswer Answer;
        internal float Hours;
        internal float Strength;
        internal float Against;
        internal LordOrder Order;
    }
}
