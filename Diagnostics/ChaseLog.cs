using System;
using System.Collections.Generic;
using CampaignAIImprovements.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIImprovements.Diagnostics;

// Why lords go after a captor or somebody they want revenge on, and why not. Looks at every decision, the same way with the settings off.
// NoteOptions and NoteChoice belong together: before and after the goals have changed the scores.
internal sealed class ChaseLog
{
    // TooWeak: his best option, but the game keeps the old order. FirstChoice: the game takes it with a chance as high as the score.
    private enum Outcome { RuledOut, Weaker, HeldBack, TooWeak, FirstChoice }

    // Why the game does not offer a captor who is near, in the order of its own checks (AiEngagePartyBehavior.AiHourlyTick).
    private enum Block { AttackingArmy, Besieged, FarFromHome, NoWar, NoKingdom, Inside, DoesNotFight, Other }

    // The game offers enemies within this many encounter distances (AiEngagePartyBehavior.AiHourlyTick).
    private const float OfferRangeFactor = 45f;

    // It offers none unless a place of his realm is this near: a share of the distance between two towns, and of a day's ride.
    private const float HomeTownShare = 0.76f;
    private const float HomeDayShare = 0.5f;

    // It leaves out parties that are not more aggressive than this.
    private const float LeastAggressiveness = 0.1f;

    // A chase needs a higher score than this, an army less, unless the lord has nothing worth doing (AiPartyThinkBehavior.PartyHourlyAiTick).
    private const float LeastScore = 0.1f;
    private const float ArmyLeastScoreFactor = 0.33f;
    private const float WorthlessObjective = 0.05f;

    // Shares of the best other score, for the total.
    private const float HalfShare = 0.5f;
    private const float TenthShare = 0.1f;

    private readonly Dictionary<MobileParty, (MobileParty Enemy, Outcome Outcome)> _last = new();
    private readonly Tally _captors = new();
    private readonly Tally _revenge = new();
    private int _decisions;
    private int _known;
    private int _near;
    private int _notOffered;
    private readonly int[] _blocks = new int[Enum.GetValues(typeof(Block)).Length];

    // The decision that is being made right now.
    private int _offer = -1;
    private int _rival = -1;
    private float _score;
    private float _rivalScore;
    private bool _isCaptor;

    internal void NoteOptions(MobileParty lord, PartyThinkParams options)
    {
        _offer = _rival = -1;
        _score = _rivalScore = 0f;
        _decisions++;
        MBReadOnlyList<(AIBehaviorData, float)> list = options.AIBehaviorScores;
        for (int i = 0; i < list.Count; i++)
        {
            if (EnemyIn(list[i].Item1) is not { } enemy) continue;
            bool isCaptor = Captives.TieTo(lord, enemy, out _) > CaptiveTie.Realm;
            if (!isCaptor && !Grudges.IsAgainst(lord.LeaderHero, enemy.LeaderHero?.Clan)) continue;
            if (_offer >= 0 && (_isCaptor && !isCaptor || _isCaptor == isCaptor && list[i].Item2 <= _score)) continue; // captors first
            _offer = i;
            _score = list[i].Item2;
            _isCaptor = isCaptor;
        }

        for (int i = 0; i < list.Count; i++)
        {
            if (i == _offer || (_rival >= 0 && list[i].Item2 <= _rivalScore)) continue;
            _rival = i;
            _rivalScore = list[i].Item2;
        }

        NoteCaptorsAround(lord, isOffered: _offer >= 0 && _isCaptor);
    }

    internal void NoteChoice(MobileParty lord, PartyThinkParams options, int picked)
    {
        if (_offer < 0) return;
        MBReadOnlyList<(AIBehaviorData, float)> list = options.AIBehaviorScores;
        MobileParty enemy = EnemyIn(list[_offer].Item1)!;
        Outcome outcome = _score <= 0f ? Outcome.RuledOut
            : picked == _offer ? (IsTaken(lord, options, list[picked].Item2) ? Outcome.FirstChoice : Outcome.TooWeak)
            : _rivalScore >= _score ? Outcome.Weaker
            : Outcome.HeldBack;

        Tally tally = _isCaptor ? _captors : _revenge;
        tally.Offered++;
        tally.Outcomes[(int)outcome]++;
        if (outcome == Outcome.Weaker)
        {
            float share = _score / _rivalScore;
            if (share >= HalfShare) tally.OverHalf++;
            else if (share >= TenthShare) tally.OverTenth++;
            else tally.Tiny++;
            tally.Winners[(int)LordOrder.Of(list[_rival].Item1).Kind]++;
        }

        // One line for the same enemy as long as the answer is the same.
        if (_last.TryGetValue(lord, out (MobileParty Enemy, Outcome Outcome) last) && last.Enemy == enemy && last.Outcome == outcome) return;
        _last[lord] = (enemy, outcome);
        Captives.TieTo(lord, enemy, out Hero? captive);
        string reason = _isCaptor ? $"to free {captive?.Name}" : "for revenge";
        string rival = _rival < 0 ? "nothing" : $"{OrderLog.Describe(LordOrder.Of(list[_rival].Item1))} {_rivalScore:0.000}";
        CaiLog.Debug($"[chase] {lord.LeaderHero.Name} could chase {enemy.LeaderHero?.Name} {reason} | {Describe(outcome)} | score {_score:0.000} (x{Motives.ChaseFactor(lord, enemy):0.00} counted), best other {rival}, his choice {OrderLog.Describe(LordOrder.Of(list[picked].Item1))} | strength {LordParties.StrengthOf(lord):0} against {LordParties.StrengthOf(enemy):0}");
    }

    internal void Forget(MobileParty party) => _last.Remove(party);

    internal void EndDay()
    {
        CaiLog.Debug($"[chases] {CampaignTime.Now} | so far {_decisions} decisions: knew of a captor on the map {_known}, he was near {_near}, near but not offered by the game {_notOffered} (leads an attacking army {_blocks[(int)Block.AttackingArmy]}, besieged {_blocks[(int)Block.Besieged]}, too far from the land of his realm {_blocks[(int)Block.FarFromHome]}, no war {_blocks[(int)Block.NoWar]}, captor of no kingdom {_blocks[(int)Block.NoKingdom]}, captor in a town or castle {_blocks[(int)Block.Inside]}, captor does not fight {_blocks[(int)Block.DoesNotFight]}, other {_blocks[(int)Block.Other]})"
                     + $" | captors {_captors} | revenge {_revenge}");
    }

    // The first step: was there a captor to go after at all? If the game offers none, the closest one tells why.
    private void NoteCaptorsAround(MobileParty lord, bool isOffered)
    {
        MobileParty? near = null;
        float distance = OfferRange(lord);
        bool isKnown = false;
        for (int i = 0; i < Captives.All.Count; i++)
        {
            Hero captive = Captives.All[i];
            if (Captives.DungeonOf(captive) != null || captive.PartyBelongedToAsPrisoner?.MobileParty is not { } keeper) continue;
            if (Captives.TieOf(lord.LeaderHero, captive) <= CaptiveTie.Realm || !Captives.HasHeard(lord, captive)) continue;
            isKnown = true;
            MobileParty captor = keeper.AttachedTo ?? keeper;
            float way = lord.Position.Distance(captor.Position);
            if (way > distance) continue;
            distance = way;
            near = captor;
        }

        if (isKnown) _known++;
        if (near == null) return;
        _near++;
        if (isOffered) return;
        _notOffered++;
        _blocks[(int)BlockOf(lord, near)]++;
    }

    private static Block BlockOf(MobileParty lord, MobileParty captor)
    {
        if (lord.CurrentSettlement?.SiegeEvent != null) return Block.Besieged;
        if (lord.Army is { } army && army.LeaderParty == lord && army.ArmyType != Army.ArmyTypes.Defender) return Block.AttackingArmy;
        if (IsFarFromHome(lord)) return Block.FarFromHome;
        if (captor.MapFaction is not { } side || !side.IsAtWarWith(lord.MapFaction)) return Block.NoWar;
        if (!side.IsKingdomFaction && side != Hero.MainHero?.MapFaction) return Block.NoKingdom;
        if (captor.CurrentSettlement is { IsFortification: true }) return Block.Inside;
        return captor.Aggressiveness <= LeastAggressiveness || captor.ShouldBeIgnored ? Block.DoesNotFight : Block.Other;
    }

    private static bool IsFarFromHome(MobileParty lord)
    {
        MBReadOnlyList<Settlement> places = lord.MapFaction.Settlements;
        if (places.Count == 0) return false;
        float limit = Math.Min(Campaign.Current.GetAverageDistanceBetweenClosestTwoTownsWithNavigationType(lord.NavigationCapability) * HomeTownShare,
            Campaign.Current.EstimatedAverageLordPartySpeed * CampaignTime.HoursInDay * HomeDayShare);
        for (int i = 0; i < places.Count; i++)
        {
            if (places[i].Position.Distance(lord.Position) < limit) return false;
        }

        return true;
    }

    private static bool IsTaken(MobileParty lord, PartyThinkParams options, float score)
    {
        if (lord.DefaultBehavior == AiBehavior.Hold || lord.Ai.RethinkAtNextHourlyTick || options.CurrentObjectiveValue < WorthlessObjective) return true;
        return score > (lord.Army?.LeaderParty == lord ? LeastScore * ArmyLeastScoreFactor : LeastScore);
    }

    private static float OfferRange(MobileParty lord)
    {
        EncounterModel model = Campaign.Current.Models.EncounterModel;
        return OfferRangeFactor * (lord.IsCurrentlyAtSea ? model.NeededMaximumNavalDistanceForEncounteringMobileParty : model.NeededMaximumLandDistanceForEncounteringMobileParty);
    }

    private static MobileParty? EnemyIn(in AIBehaviorData option) => option.AiBehavior == AiBehavior.GoAroundParty ? option.Party as MobileParty : null;

    private static string Describe(Outcome outcome) => outcome switch
    {
        Outcome.RuledOut => "ruled out",
        Outcome.Weaker => "something else is better",
        Outcome.HeldBack => "keeps his goal or helps",
        Outcome.TooWeak => "his best option, but too weak for the game",
        _ => "his first choice",
    };

    private sealed class Tally
    {
        internal readonly int[] Outcomes = new int[Enum.GetValues(typeof(Outcome)).Length];
        internal readonly int[] Winners = new int[Enum.GetValues(typeof(GoalKind)).Length];
        internal int Offered;
        internal int OverHalf;
        internal int OverTenth;
        internal int Tiny;

        public override string ToString() =>
            $"offered {Offered}: first choice {Outcomes[(int)Outcome.FirstChoice]}, best but too weak {Outcomes[(int)Outcome.TooWeak]}, keeps his goal or helps {Outcomes[(int)Outcome.HeldBack]}, ruled out {Outcomes[(int)Outcome.RuledOut]}, something else is better {Outcomes[(int)Outcome.Weaker]}"
            + $" (his score over 50% of it {OverHalf}, 10 to 50% {OverTenth}, less {Tiny}; visit {Winners[(int)GoalKind.Visit]}, patrol {Winners[(int)GoalKind.Patrol]}, raid {Winners[(int)GoalKind.Raid]}, siege {Winners[(int)GoalKind.Siege]}, defend {Winners[(int)GoalKind.Defend]}, another chase {Winners[(int)GoalKind.Chase]})";
    }
}
