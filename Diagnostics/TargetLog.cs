using System;
using System.Collections.Generic;
using System.Text;
using CampaignAIOverhaul.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CampaignAIOverhaul.Diagnostics;

// CAI-FEATURE: Target log: which place a lord wants to besiege, which ones he passed over, and why nobody besieges any | gate: setting:LoggingEnabled
// The score model tells which places a lord looks at, right before he decides. The game never asks it about places out of reach.
// Only called while logging is on.
internal static class TargetLog
{
    private const int PlacesShown = 3;

    // What the lord who decides now has looked at.
    private static readonly List<Look> Looks = new();
    private static MobileParty? _lord;
    private static bool _isOff;

    // Per realm and place, for the day.
    private static readonly Dictionary<IFaction, Dictionary<Settlement, Tally>> Today = new();

    // The last line about a lord today, not one at every decision.
    private static readonly Dictionary<MobileParty, Settlement> Told = new();
    private static readonly HashSet<(MobileParty, Settlement)> Kept = new();

    internal static void Clear()
    {
        _isOff = false;
        Looks.Clear();
        _lord = null;
        Today.Clear();
        Told.Clear();
        Kept.Clear();
    }

    // He would have turned back in the unmodded game. Once per day.
    internal static void AddKept(MobileParty lord, Settlement place, float strength)
    {
        if (_isOff) return;
        try
        {
            if (Kept.Add((lord, place))) CaiLog.Debug($"[target] {lord.LeaderHero?.Name} ({lord.MapFaction?.Name}) goes on to {place.Name}: {strength:0} against {InsideOf(place):0} inside, too few to set out but enough to go on");
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // He is asked up to twice: alone and with the army he could call. The better answer counts. score 0 = the game says too strong for him.
    internal static void AddLook(MobileParty lord, Settlement place, float strength, in SiegeScoreParts parts)
    {
        if (_isOff) return;
        try
        {
            NoteLook(lord, place, strength, parts);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    private static void NoteLook(MobileParty lord, Settlement place, float strength, in SiegeScoreParts parts)
    {
        if (_lord != lord)
        {
            Looks.Clear();
            _lord = lord;
        }

        Look look = new(place, strength, parts);
        int known = Looks.FindIndex(l => l.Place == place);
        if (known < 0) Looks.Add(look);
        else if (parts.Game > Looks[known].Parts.Game || (parts.Game <= 0f && strength > Looks[known].Strength)) Looks[known] = look;
    }

    // Everything is weighed, the game picks the best option now.
    internal static void EndDecision(MobileParty lord, MBReadOnlyList<(AIBehaviorData, float)> options, int best)
    {
        if (_isOff) return;
        try
        {
            NoteDecision(lord, options, best);
        }
        catch (Exception ex)
        {
            TurnOff(ex);
        }
    }

    // Only the log. What the lords decide must never depend on it.
    private static void TurnOff(Exception ex)
    {
        _isOff = true;
        CaiLog.Error("The log about siege targets is turned off for this session. Everything else goes on.", ex);
    }

    private static void NoteDecision(MobileParty lord, MBReadOnlyList<(AIBehaviorData, float)> options, int best)
    {
        if (_lord != lord || Looks.Count == 0) return;
        for (int i = 0; i < Looks.Count; i++) Looks[i].Final = FinalScoreOf(Looks[i].Place, options);
        Looks.Sort((a, b) => b.Final != a.Final ? b.Final.CompareTo(a.Final) : b.Strength.CompareTo(a.Strength));

        LordOrder picked = best < options.Count && options[best].Item2 > 0f ? LordOrder.Of(options[best].Item1) : default;
        AddToDay(lord, picked, options.Count > 0 ? options[best].Item2 : 0f);
        if (picked.Kind == GoalKind.Siege && picked.Target is { IsUnderSiege: false } target && (!Told.TryGetValue(lord, out Settlement last) || last != target))
        {
            Told[lord] = target;
            Tell(lord, target);
        }

        Looks.Clear();
        _lord = null;
    }

    internal static void EndDay()
    {
        if (_isOff) return;
        foreach (KeyValuePair<IFaction, Dictionary<Settlement, Tally>> realm in Today)
        {
            List<KeyValuePair<Settlement, Tally>> places = new(realm.Value);
            places.Sort((a, b) => b.Value.Best.Final.CompareTo(a.Value.Best.Final));
            StringBuilder text = new($"[targets] {CampaignTime.Now} | {realm.Key.Name}: in reach {places.Count} of {CountEnemyForts(realm.Key)} enemy places");
            for (int i = 0; i < places.Count && i < PlacesShown; i++)
            {
                Tally tally = places[i].Value;
                text.Append($" | {places[i].Key.Name}: looked at {tally.Looks} times, too strong {tally.TooStrong}, best {Describe(tally.Best)} by {tally.Lord?.LeaderHero?.Name}, who took {tally.Picked}");
            }

            CaiLog.Debug(text.ToString());
        }

        // Realms at war that never got to look at a place.
        MBReadOnlyList<Kingdom> realms = Kingdom.All;
        for (int i = 0; i < realms.Count; i++)
        {
            if (realms[i].IsEliminated || Today.ContainsKey(realms[i])) continue;
            int forts = CountEnemyForts(realms[i]);
            if (forts > 0) CaiLog.Debug($"[targets] {CampaignTime.Now} | {realms[i].Name}: in reach 0 of {forts} enemy places, or no lord was ready for a siege");
        }

        Today.Clear();
        Told.Clear();
        Kept.Clear();
    }

    private static void AddToDay(MobileParty lord, in LordOrder picked, float pickedScore)
    {
        if (lord.MapFaction is not { } realm) return;
        if (!Today.TryGetValue(realm, out Dictionary<Settlement, Tally> places)) Today[realm] = places = new Dictionary<Settlement, Tally>();
        for (int i = 0; i < Looks.Count; i++)
        {
            Look look = Looks[i];
            bool isNew = !places.TryGetValue(look.Place, out Tally tally);
            if (isNew) places[look.Place] = tally = new Tally(look);
            tally.Looks++;
            if (look.Parts.Game <= 0f) tally.TooStrong++;
            if (!isNew && (look.Final < tally.Best.Final || (look.Final == tally.Best.Final && look.Strength <= tally.Best.Strength))) continue;
            tally.Best = look;
            tally.Lord = lord;
            tally.Picked = $"{picked.Kind} {picked.Target?.Name} {pickedScore:0.00}";
        }
    }

    private static void Tell(MobileParty lord, Settlement target)
    {
        StringBuilder text = new($"[target] {lord.LeaderHero?.Name} ({lord.MapFaction?.Name}) wants to besiege {target.Name}");
        int others = 0, tooStrong = 0;
        for (int i = 0; i < Looks.Count; i++)
        {
            Look look = Looks[i];
            if (look.Place == target) text.Append($": {Describe(look)}");
            else if (look.Parts.Game <= 0f) tooStrong++;
            else if (others++ < PlacesShown) text.Append($" | passed over {look.Place.Name}: {Describe(look)}");
        }

        text.Append($" | too strong {tooStrong}");
        int shown = 0;
        for (int i = 0; i < Looks.Count && shown < PlacesShown; i++)
        {
            if (Looks[i].Parts.Game > 0f) continue;
            text.Append($"{(shown++ == 0 ? ": " : ", ")}{Looks[i].Place.Name} ({InsideOf(Looks[i].Place):0} inside)");
        }

        (int outOfReach, Settlement? closest) = FindOutOfReach(lord);
        text.Append($" | out of reach {outOfReach}{(closest == null ? "" : $", closest {closest.Name}")}");
        CaiLog.Debug(text.ToString());
    }

    private static string Describe(Look look) => look.Parts.Game <= 0f
        ? $"too strong ({look.Strength:0} against {InsideOf(look.Place):0} inside)"
        : $"{look.Final:0.00} ({look.Strength:0} against {InsideOf(look.Place):0} inside, game {look.Parts.Game:0.00} x politics {look.Parts.Politics:0.00} x war {look.Parts.War:0.00} x motives {look.Parts.Motives:0.00} x garrison {look.Parts.Garrison:0.00} or help {look.Parts.Help:0.00}, whichever is less)";

    // The score of the model times reach, cohesion, size and food, and what else changed until now.
    private static float FinalScoreOf(Settlement place, MBReadOnlyList<(AIBehaviorData, float)> options)
    {
        float score = 0f;
        for (int i = 0; i < options.Count; i++)
        {
            if (options[i].Item2 <= score) continue;
            LordOrder order = LordOrder.Of(options[i].Item1);
            if (order.Kind == GoalKind.Siege && order.Target == place) score = options[i].Item2;
        }

        return score;
    }

    private static float InsideOf(Settlement place)
    {
        float strength = 0f;
        for (int i = 0; i < place.Parties.Count; i++) strength += place.Parties[i].Party.EstimatedStrength;
        return strength;
    }

    private static int CountEnemyForts(IFaction realm)
    {
        int count = 0;
        MBReadOnlyList<IFaction> enemies = realm.FactionsAtWarWith;
        for (int i = 0; i < enemies.Count; i++) count += enemies[i].IsMapFaction ? enemies[i].Fiefs.Count : 0;
        return count;
    }

    // Enemy places the game did not ask about. Besieged ones are left out.
    private static (int Count, Settlement? Closest) FindOutOfReach(MobileParty lord)
    {
        int count = 0;
        Settlement? closest = null;
        MBReadOnlyList<IFaction> enemies = lord.MapFaction.FactionsAtWarWith;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (!enemies[i].IsMapFaction) continue;
            for (int j = 0; j < enemies[i].Fiefs.Count; j++)
            {
                Settlement place = enemies[i].Fiefs[j].Settlement;
                if (place.IsUnderSiege || Looks.Exists(l => l.Place == place)) continue;
                count++;
                if (closest == null || lord.Position.Distance(place.Position) < lord.Position.Distance(closest.Position)) closest = place;
            }
        }

        return (count, closest);
    }

    private sealed class Look(Settlement place, float strength, SiegeScoreParts parts)
    {
        internal Settlement Place { get; } = place;
        internal float Strength { get; } = strength;
        internal SiegeScoreParts Parts { get; } = parts;
        internal float Final { get; set; }
    }

    private sealed class Tally(Look first)
    {
        internal int Looks { get; set; }
        internal int TooStrong { get; set; }
        internal Look Best { get; set; } = first;
        internal MobileParty? Lord { get; set; }
        internal string Picked { get; set; } = "";
    }
}
