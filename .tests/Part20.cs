using System.Linq;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using CampaignAIOverhaul.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Library;

// Part 20: the same rules for the player and the AI. The two rules of the game itself are patches, tested against the real game code.
internal static partial class Program
{
    private static void RunPart20()
    {
        Run("target log: what he wants, what he passed over, what is too strong or out of reach", () =>
        {
            Settlement best = Fort("Best"), second = Fort("Second"), strong = Fort("Strong"), far = Fort("Far");
            Them.Fiefs = new MBList<Town> { best.Town, second.Town, strong.Town, far.Town };
            MobileParty army = ArmyOf(Lord(), Lord());
            Look(army, best, 10f);
            Look(army, second, 10f);
            Look(army, strong, 0f);
            Think(army, Siege(second, 1f), Siege(best, 3f));
            Is(army, AiBehavior.BesiegeSettlement, best);
            string line = CaiLog.Lines.Single(l => l.StartsWith("[target] "));
            True(line.Contains("(Us) wants to besiege Best: 3.00 (200 against"), "his choice: " + line);
            True(line.Contains("passed over Second: 1.00 ("), "the other one: " + line);
            True(line.Contains("too strong 1: Strong ("), "too strong: " + line);
            True(line.Contains("out of reach 1, closest Far"), "out of reach: " + line);

            Look(army, best, 10f);
            Wait(3);
            Think(army, Siege(best, 3f));
            Equal(1, CaiLog.Lines.Count(l => l.StartsWith("[target] ")), "once a day for the same target");
        });

        Run("target log: why nobody besieges anything", () =>
        {
            Settlement town = Fort("Harbor"), home = Town("Home");
            Them.Fiefs = new MBList<Town> { town.Town };
            for (int i = 0; i < 2; i++)
            {
                MobileParty lord = Lord();
                Look(lord, town, 0f);
                Think(lord, Patrol(home, 1f));
            }

            _keeper.DailyTick();
            string line = CaiLog.Lines.Single(l => l.StartsWith("[targets] ") && l.Contains("| Us:"));
            True(line.Contains("in reach 1 of 1 enemy places | Harbor: looked at 2 times, too strong 2, best too strong (100 against"), line);
            True(line.Contains("who took Patrol Home 1.00"), line);

            CaiLog.Lines.Clear();
            _keeper.DailyTick();
            Logged("Us: in reach 0 of 1 enemy places");
        });

        Run("target log: silent with logging off, and the score is the same", () =>
        {
            Settlement place = Fort("Place");
            MobileParty army = ArmyOf(Lord(), Lord());
            float logged = Look(army, place, 10f);
            ModSettings.LoggingEnabled = false;
            Near(logged, Look(army, place, 10f), "score");
            CaiLog.Lines.Clear();
            Think(army, Siege(place, 3f));
            True(!CaiLog.Lines.Any(l => l.StartsWith("[target")), "no line");
        });

        Run("on his way to a siege he goes on with 1.5 times the strength, to set out he needs 2 times", () =>
        {
            Settlement place = Fort("Place"), other = Fort("Other"), home = Town("Home");
            LimitedScores game = new() { Needed = 100f }; // 200 to set out, 150 to go on
            CaiTargetScoreCalculatingModel model = new();
            model.Initialize(game);
            float Ask(MobileParty lord, Settlement target, float strength) => model.GetTargetScoreForFaction(target, Army.ArmyTypes.Besieger, lord, strength);

            MobileParty army = ArmyOf(Lord(), Lord());
            Near(0f, Ask(army, place, 199f), "not on his way");
            float full = Ask(army, place, 200f);
            True(full > 0f, "enough to set out");
            Think(army, Siege(place, 3f));
            Is(army, AiBehavior.BesiegeSettlement, place);

            float less = Ask(army, place, 199f);
            True(less > 0f && less < full, $"goes on, for a lower score: {less} of {full}");
            Logged("goes on to Place: 199 against");
            True(Ask(army, place, 151f) > 0f, "just enough to go on");
            Near(0f, Ask(army, place, 149f), "too few even for that");
            Near(0f, Ask(army, other, 199f), "another place");
            Equal(1, CaiLog.Lines.Count(l => l.Contains("goes on to Place")), "once a day");

            // The castle fills up: the goal stays. Too full: he drops it.
            Wait(3);
            Think(army, Siege(place, Ask(army, place, 160f)), Patrol(home, 0.1f));
            Is(army, AiBehavior.BesiegeSettlement, place);

            ModSettings.KeepGoals = false;
            Near(0f, Ask(army, place, 199f), "setting off");
            ModSettings.KeepGoals = true;

            place.SiegeEvent = new SiegeEvent();
            Near(0f, Ask(army, place, 199f), "somebody besieges it: the game has another reason");
            place.SiegeEvent = null;

            Wait(3);
            Think(army, Siege(place, Ask(army, place, 149f)), Patrol(home, 0.1f));
            Is(army, AiBehavior.PatrolAroundPoint, home);
            Near(0f, Ask(army, place, 199f), "he has given up: 2 times again");

            // After loading, the game asks before he has a plan.
            MobileParty loaded = ArmyOf(Lord(), Lord());
            loaded.DefaultBehavior = AiBehavior.BesiegeSettlement;
            loaded.TargetSettlement = place;
            Near(0f, Ask(loaded, other, 199f), "loaded: another place");
            float again = Ask(loaded, place, 199f);
            True(again > 0f, "loaded: goes on");
            Think(loaded, Siege(place, again), Patrol(home, 0.1f));
            Is(loaded, AiBehavior.BesiegeSettlement, place);
        });

        Run("target log: an error turns off only the log", () =>
        {
            Settlement place = Fort("Place");
            MobileParty army = ArmyOf(Lord(), Lord());
            float score = Look(army, place, 10f);
            Them.Fiefs = null; // breaks the search for places out of reach
            Think(army, Siege(place, 3f));
            Is(army, AiBehavior.BesiegeSettlement, place);
            True(CaiLog.Errors.Count == 1 && CaiLog.Errors[0].Contains("Everything else goes on"), "one error");
            CaiLog.Errors.Clear();
            Them.Fiefs = new MBList<Town>();
            Near(score, Look(army, place, 10f), "score");
            _keeper.DailyTick();
        });
    }

    // DefaultTargetScoreCalculatingModel ~231-243: 0 under 2 times what is needed.
    private sealed class LimitedScores : FixedScores
    {
        internal float Needed;

        public override float GetTargetScoreForFaction(Settlement targetSettlement, Army.ArmyTypes missionType, MobileParty mobileParty, float ourStrength) =>
            ourStrength < Needed * 2f ? 0f : System.Math.Min(ourStrength / Needed, 2f);
    }

    // The game asks for the score of this place. 0 = too strong for him.
    private static float Look(MobileParty lord, Settlement place, float gameScore)
    {
        CaiTargetScoreCalculatingModel model = new();
        model.Initialize(new FixedScores { Score = gameScore });
        return model.GetTargetScoreForFaction(place, Army.ArmyTypes.Besieger, lord, lord.GetTotalLandStrengthWithFollowers());
    }
}
