using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CampaignAIOverhaul;
using CampaignAIOverhaul.Behaviors;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

// Part 10: the API for other mods. As another mod would do it: the calls are found by name.
internal static partial class Program
{
    private const string TestMod = "TestMod";

    private static readonly Type Api = typeof(CampaignAIIntegration);
    private static readonly Func<MobileParty, string> GoalKindOf = Call<Func<MobileParty, string>>("GetGoalKind");
    private static readonly Func<MobileParty, Settlement> GoalTargetOf = Call<Func<MobileParty, Settlement>>("GetGoalTarget");
    private static readonly Func<MobileParty, string> ReasonKindOf = Call<Func<MobileParty, string>>("GetReasonKind");
    private static readonly Func<MobileParty, string> ReasonTextOf = Call<Func<MobileParty, string>>("GetReasonText");
    private static readonly Func<Kingdom, IFaction> MainEnemyOf = Call<Func<Kingdom, IFaction>>("GetMainEnemy");
    private static readonly Func<string, Func<MobileParty, Settlement, string, float>, Func<MobileParty, Settlement, string, string>, bool> Register =
        Call<Func<string, Func<MobileParty, Settlement, string, float>, Func<MobileParty, Settlement, string, string>, bool>>("RegisterInfluence");
    private static readonly Func<string, bool> Unregister = Call<Func<string, bool>>("RemoveInfluence");

    private static void RunPart10()
    {
        Run("API: names and signatures stay as they are", () =>
        {
            True(Api.GetField("ApiVersion") is { IsLiteral: false, IsInitOnly: true } version && version.GetValue(null) is 1, "version 1, not a const");
            Equal(7, Api.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly).Length, "public calls");
            True(string.Join(",", Enum.GetValues<GoalKind>().Select(ApiNames.Of)) == ",Visit,Patrol,Raid,Siege,Defend,Chase,,Secure", "goals");
            True(string.Join(",", Enum.GetValues<ReasonKind>().Select(ApiNames.Of)) ==
                 ",CaptiveThere,CaptiveWithThem,Revenge,DisputedPlace,WarAim,ClanClaim,AgainstRebels,MainEnemy,OwnPlaceInDanger,EnoughHelp,BreaksIn,BadRelations,CruelCharacter,RichVillage,Recovering,Securing,AtHome,OwnVillage,Tournament,Visiting,Resting,OtherMod,NextGoal", "reasons");
        });

        Run("influence: one mod, several mods, limits", () =>
        {
            Settlement a = Town("A"), b = Town("B");
            foreach ((float says, float counts) in new[] { (1f, 1f), (1.5f, 1.5f), (0.8f, 0.8f), (2f, 2f), (50f, 2f), (0.1f, 0.5f) })
            {
                Says(a, says);
                float[] scores = Scores(Lord(), Visit(a, 1f), Visit(b, 1f), Chase(1f));
                Near(counts, scores[0], $"says {says}");
                True(scores[1] == 1f && scores[2] == 1f, "the others stay");
            }

            foreach ((float first, float second, float counts) in new[] { (2f, 2f, 3f), (2f, 0.5f, 1f), (0.5f, 0.5f, 0.25f), (2f, 1.2f, 2.4f) })
            {
                Says(a, first);
                Says(a, second, "Second");
                Near(counts, Scores(Lord(), Visit(a, 1f))[0], $"{first} and {second}");
            }

            Says(a, 0.5f, "Third");
            Says(a, 0.5f);
            Says(a, 0.5f, "Second");
            Near(0.25f, Scores(Lord(), Patrol(a, 1f))[0], "three against it");
        });

        Run("influence: forbidding", () =>
        {
            Settlement castle = Town("Castle", Them), village = Village("Village", Them), a = Town("A");
            foreach (Settlement place in new[] { castle, village, a }) Says(place, 0f, place.Name);
            Register("Fan", (_, _, _) => 2f, null);
            float[] scores = Scores(Lord(), Siege(castle, 5f), Raid(village, 5f), Visit(a, 1f), Patrol(a, 1f), Defend(a, 1f));
            True(scores[0] == 0f && scores[1] == 0f, "a new siege and raid, whatever the others say");
            for (int i = 2; i < 5; i++) Near(1f, scores[i], "only made less attractive");

            castle.IsUnderSiege = village.IsUnderRaid = true;
            scores = Scores(Lord(), Siege(castle, 5f), Raid(village, 5f));
            Near(5f, scores[0], "a siege that has begun");
            Near(5f, scores[1], "a raid that has begun");
        });

        Run("influence: a ban on everything he could do does not count", () =>
        {
            Settlement a = Town("A", Them), b = Town("B", Them), home = Town("Home");
            Register(TestMod, (_, target, _) => target == home ? 1f : 0f, null);
            float[] scores = Scores(Lord(), Siege(a, 5f), Siege(b, 4f), Visit(home, 0f));
            True(scores[0] == 5f && scores[1] == 4f && scores[2] == 0f, "nothing else is left");
            scores = Scores(Lord(), Siege(a, 5f), Siege(b, 4f), Visit(home, 0.1f));
            True(scores[0] == 0f && scores[1] == 0f, "a visit is left");
            True(Scores(Lord(), Siege(a, 5f), Chase(0.1f))[0] == 0f, "a chase is left");
        });

        Run("influence: our own rules come first", () =>
        {
            Settlement castle = Town("Castle", Them), shop = Town("Shop");
            List<string> asked = new();
            Register(TestMod, (_, target, kind) => { asked.Add(kind + " " + target.Name); return 2f; }, null);
            MobileParty lord = Lord();
            SetMen(lord, 30);
            float[] scores = Scores(lord, Siege(castle, 5f), Visit(shop, 1f), Chase(1f), Shore(1f));
            True(scores[0] == 0f, "a beaten lord begins no siege");
            True(asked.Count == 1 && asked[0] == "Visit Shop", "only asked about what is possible: " + string.Join(", ", asked));
        });

        Run("influence: who is left alone", () =>
        {
            Settlement a = Town("A"), castle = Town("Castle", Them);
            Register(TestMod, (_, _, _) => 2f, null);
            void Alone(string what, Action<MobileParty> change)
            {
                MobileParty lord = Lord();
                change(lord);
                Near(1f, Scores(lord, Patrol(a, 1f))[0], what);
            }

            Alone("your clan", lord => lord.ActualClan = lord.LeaderHero.Clan = Clan.PlayerClan);
            Alone("a member of an army", lord => lord.Army = new Army { LeaderParty = Lord(), Waiting = false });
            Alone("a gathering army", lord => lord.Army = new Army { LeaderParty = lord });
            Alone("at the walls", lord => lord.BesiegedSettlement = castle);
            Alone("in a battle", lord => lord.MapEvent = new MapEvent());
            UseBellum();
            Alone("a royal order", lord =>
            {
                lord.Army = new Army { LeaderParty = lord, Waiting = false };
                Bellum.Orders.Add(lord.Army);
            });

            Near(2f, Scores(Lord(), Patrol(a, 1f))[0], "everybody else");
            ModSettings.OtherModsInfluence = false;
            Near(1f, Scores(Lord(), Patrol(a, 1f))[0], "switch off");
        });

        Run("influence: his own duties cannot be made less attractive", () =>
        {
            Settlement mine = Fort("Mine", Us), other = Fort("Other", Us), shop = Town("Shop");
            float factor = 0.5f;
            Register(TestMod, (_, _, _) => factor, null);
            MobileParty lord = Lord();
            mine.OwnerClan = lord.LeaderHero.Clan;
            other.OwnerClan = new Clan();
            Near(0.5f, Scores(lord, Defend(mine, 1f))[0], "no siege");
            mine.IsUnderSiege = other.IsUnderSiege = true;
            float[] scores = Scores(lord, Defend(mine, 1f), Defend(other, 1f), Visit(shop, 1f));
            True(scores[0] == 1f && scores[1] == 0.5f && scores[2] == 0.5f, "his besieged castle");

            lord.Food = 5f;
            Near(1f, Scores(lord, Visit(shop, 1f))[0], "short of food");
            lord.Food = 100f;
            SetMen(lord, 30);
            Near(1f, Scores(lord, Visit(shop, 1f))[0], "beaten");
            factor = 2f;
            scores = Scores(lord, Visit(shop, 1f), Defend(mine, 1f));
            True(scores[0] == 2f && scores[1] == 2f, "more attractive is fine");
        });

        Run("influence: the target of an army on the march", () =>
        {
            Settlement target = Town("Target", Them), next = Town("Next", Them), a = Town("A");
            float factor = 0.5f;
            Register(TestMod, (_, _, _) => factor, null);
            MobileParty army = Lord();
            army.Army = new Army { LeaderParty = army, Waiting = false };
            Set(army, AiBehavior.BesiegeSettlement, target, false);
            float[] scores = Scores(army, Siege(target, 1f), Siege(next, 1f), Patrol(a, 1f));
            True(scores[0] == 1f && scores[1] == 0.5f && scores[2] == 0.5f, "not lowered");
            factor = 0f;
            True(Scores(army, Siege(target, 1f), Patrol(a, 1f))[0] == 0f, "but it can be forbidden");
            army.IsCurrentlyAtSea = true;
            scores = Scores(army, Siege(target, 1f), Siege(next, 1f), Patrol(a, 1f));
            True(scores[0] == 1f && scores[1] == 0f, "not at sea");

            MobileParty lone = Lord();
            Set(lone, AiBehavior.BesiegeSettlement, target, false);
            factor = 0.5f;
            Near(0.5f, Scores(lone, Siege(target, 1f))[0], "a lord without an army");
        });

        Run("influence: a goal is only left for something clearly better", () =>
        {
            Settlement a = Town("A"), b = Town("B");
            MobileParty lord = Lord();
            Think(lord, Patrol(a, 1.6f), Patrol(b, 1.5f));
            Says(b, 1.5f);
            Wait(6);
            Think(lord, Patrol(a, 1.6f), Patrol(b, 1.5f));
            Is(lord, AiBehavior.PatrolAroundPoint, a);
            MobileParty fresh = Lord();
            Think(fresh, Patrol(a, 1.6f), Patrol(b, 1.5f));
            Is(fresh, AiBehavior.PatrolAroundPoint, b);
        });

        Run("influence: a goal that gets forbidden is given up", () =>
        {
            Settlement castle = Town("Castle", Them), a = Town("A");
            MobileParty lord = Lord();
            Think(lord, Siege(castle, 5f), Patrol(a, 1.6f));
            Says(castle, 0f);
            Wait(6);
            Think(lord, Siege(castle, 5f), Patrol(a, 1.6f));
            Is(lord, AiBehavior.PatrolAroundPoint, a);
        });

        Run("influence: a mod that fails is ignored until the next campaign start", () =>
        {
            Settlement a = Town("A");
            foreach (Func<float> broken in new Func<float>[] { () => throw new InvalidOperationException("oops"), () => float.NaN, () => float.PositiveInfinity, () => float.NegativeInfinity, () => -1f })
            {
                bool isBroken = true;
                int calls = 0;
                Register("Broken", (_, _, _) => { calls++; return isBroken ? broken() : 1.5f; }, null);
                Says(a, 2f);
                Near(2f, Scores(Lord(), Patrol(a, 1f))[0], "the other mod counts");
                Scores(Lord(), Patrol(a, 1f));
                Equal(1, calls, "asked once");
                Equal(1, CaiLog.Errors.Count(e => e.Contains("\"Broken\"")), "one line in the log");
                CaiLog.Errors.Clear();
                isBroken = false;
                Influences.ForgetErrors();
                Near(3f, Scores(Lord(), Patrol(a, 1f))[0], "a new chance");
            }
        });

        Run("influence: registering", () =>
        {
            Settlement a = Town("A");
            True(!Register(null, (_, _, _) => 2f, null) && !Register(" ", (_, _, _) => 2f, null) && !Register(TestMod, null, null), "nonsense");
            True(!Unregister(null) && !Unregister(TestMod), "not there");
            True(Register(TestMod, (_, _, _) => 2f, null) && Register(TestMod, (_, _, _) => 1.5f, null), "twice");
            Near(1.5f, Scores(Lord(), Patrol(a, 1f))[0], "the second one counts");
            True(Unregister(TestMod), "removed");
            Near(1f, Scores(Lord(), Patrol(a, 1f))[0], "gone");

            int late = 0;
            Register("First", (_, _, _) => { Unregister("First"); Unregister("Second"); Register("Third", (_, _, _) => { late++; return 1f; }, null); return 1.5f; }, null);
            Register("Second", (_, _, _) => 2f, null);
            Near(1.5f, Scores(Lord(), Patrol(a, 1f))[0], "removed while they are asked");
            Equal(0, late, "the new one comes with the next question");
            Near(1f, Scores(Lord(), Patrol(a, 1f))[0], "both are gone");
            Equal(1, late, "asked");
        });

        Run("influence: a mod that asks back does not start a loop", () =>
        {
            Settlement a = Town("A"), b = Town("B");
            MobileParty lord = Lord();
            Think(lord, Patrol(a, 1.6f));
            int calls = 0;
            string reason = "";
            Register(TestMod, (who, _, _) => { calls++; reason = ReasonKindOf(who); GoalKindOf(who); return 1.5f; }, (who, _, _) => ReasonTextOf(who) ?? "asked back");
            Scores(lord, Patrol(a, 1f), Patrol(b, 1f));
            Equal(2, calls, "once for each option");
            True(reason == null, "no reason while it is asked");
            True(ReasonTextOf(lord) == "OtherMod asked back", "tooltip: " + ReasonTextOf(lord));
        });

        Run("influence: the reason in the tooltip", () =>
        {
            Settlement a = Town("A"), shop = Town("Shop");
            MobileParty lord = Lord();
            Think(lord, Patrol(a, 1.6f));
            Why(lord, ReasonKind.None, "nobody");
            Register("Weak", (_, _, _) => 1.05f, (_, _, _) => "weak");
            Why(lord, ReasonKind.None, "too weak");
            Register("Some", (_, _, _) => 1.2f, (_, _, _) => "some");
            Register("Strong", (_, _, _) => 1.8f, (_, _, _) => "strong");
            Register("Silent", (_, _, _) => 2f, null);
            Register("Empty", (_, _, _) => 2f, (_, _, _) => " ");
            Register("Braces", (_, _, _) => 2f, (_, _, _) => "for {LORD}");
            Why(lord, ReasonKind.OtherMod, "the strongest one with a text");
            True(Reason(lord).Text == "strong", "text: " + Reason(lord).Text);
            True(ReasonKindOf(lord) == "OtherMod", "API");

            Hero.MainHero.MapFaction = Them;
            Why(lord, ReasonKind.None, "not told to you");
            True(ReasonKindOf(lord) == "OtherMod", "but to other mods");
            Hero.MainHero.MapFaction = Us;
            ModSettings.OtherModsInfluence = false;
            Why(lord, ReasonKind.None, "switch off");
            ModSettings.OtherModsInfluence = true;

            SetMen(lord, 30);
            Wait(6);
            Think(lord, Visit(shop, 5f));
            Why(lord, ReasonKind.Recovering, "our own reason comes first");

            Register("Strong", (_, _, _) => 1.8f, (_, _, _) => throw new InvalidOperationException("oops"));
            MobileParty other = Lord();
            Think(other, Patrol(a, 1.6f));
            True(Reason(other).Text == "some" && CaiLog.Errors.Count == 1, "a reason that fails");
            CaiLog.Errors.Clear();
        });

        Run("influence: the next goal comes after the reason of another mod", () =>
        {
            Settlement castle = Town("Castle", Them), shop = Town("Shop");
            MobileParty lord = Lord();
            Think(lord, Siege(castle, 5f));
            lord.Food = 10f;
            Wait(6);
            Think(lord, Siege(castle, 5f), Visit(shop, 20f));
            Is(lord, AiBehavior.GoToSettlement, shop);
            Why(lord, ReasonKind.NextGoal, "buys food");
            Says(shop, 2f, reason: "a feast");
            Why(lord, ReasonKind.OtherMod, "the feast");
        });

        Run("influence: the daily line in the log", () =>
        {
            Settlement a = Town("A"), castle = Town("Castle", Them);
            Register(TestMod, (_, target, kind) => target == castle ? 0f : kind == "Visit" ? 0.5f : kind == "Patrol" ? 2f : 1f, null);
            Scores(Lord(), Siege(castle, 1f), Visit(a, 1f), Patrol(a, 1f), Defend(a, 1f));
            _keeper.DailyTick();
            Logged("| TestMod | other mods: on | today asked 4, raised 1, lowered 1, forbidden 1");
            _keeper.DailyTick();
            Logged("today asked 0, raised 0");
        });

        Run("API: the goal of a lord", () =>
        {
            Settlement castle = Town("Castle", Them), shop = Town("Shop");
            MobileParty lord = Lord();
            GoalIs(lord, null, null, "has not decided yet");
            Think(lord, Siege(castle, 5f));
            GoalIs(lord, "Siege", castle, "siege");
            lord.Food = 10f;
            Wait(6);
            Think(lord, Siege(castle, 5f), Visit(shop, 20f));
            Is(lord, AiBehavior.GoToSettlement, shop);
            GoalIs(lord, "Siege", castle, "on an errand");
            castle.MapFaction = Us;
            GoalIs(lord, "Visit", shop, "somebody else took the castle");

            MobileParty hunter = Lord();
            Think(hunter, Chase(5f));
            GoalIs(hunter, "Chase", null, "chase");
            MobileParty sailor = Lord();
            Think(sailor, Shore(5f));
            GoalIs(sailor, null, null, "nothing but the shore");

            ModSettings.KeepGoals = false;
            MobileParty free = Lord();
            Think(free, Patrol(shop, 5f));
            GoalIs(free, "Patrol", shop, "goals off: his order");
            free.LeaderHero.Clan = Clan.PlayerClan;
            GoalIs(free, null, null, "your clan");
        });

        Run("API: members of an army, and parties others lead", () =>
        {
            Settlement castle = Dungeon("Dungeon");
            MobileParty army = Marching(5f), member = army.Army.Parties[1], late = Lord();
            late.Army = army.Army;
            army.Army.Waiting = false;
            Think(army, Siege(castle, 10f));
            Hero captive = Captured(castle.Party);
            Wait(48);
            foreach (MobileParty party in new[] { army, member, late })
            {
                GoalIs(party, "Siege", castle, "army");
                True(ReasonKindOf(party) == "CaptiveThere" && ReasonTextOf(party) == "CaptiveThere", "reason");
            }

            ThinkDirected(army, Siege(castle, 10f));
            GoalIs(member, null, null, "another mod leads");
            True(ReasonKindOf(member) == null && ReasonTextOf(member) == null, "no reason");
        });

        Run("API: the main enemy, without making the ruler think", () =>
        {
            TwoEnemies(2000f);
            WarPlans.Clear();
            True(MainEnemyOf(Us) == null, "no plan yet");
            WarPlans.PlanOf(Us);
            True(MainEnemyOf(Us) == Them, "main enemy");
            double next = WarPlans.PlanOf(Us).NextHour;
            Wait(500);
            True(MainEnemyOf(Us) == Them && WarPlans.PlanOf(Us).NextHour > next, "only looks at the old plan");
            ModSettings.OneWarAtATime = false;
            True(MainEnemyOf(Us) == null, "setting off");
            ModSettings.OneWarAtATime = true;
            Us.Enemies.Remove(Them);
            True(MainEnemyOf(Us) == null, "peace since then");
            Us.Enemies.Add(Them);
        });

        Run("API: nothing throws", () =>
        {
            True(GoalKindOf(null) == null && GoalTargetOf(null) == null && ReasonKindOf(null) == null && ReasonTextOf(null) == null && MainEnemyOf(null) == null, "null");
            MobileParty lord = Lord();
            Think(lord, Patrol(Town("A"), 1.6f));
            Campaign campaign = Campaign.Current;
            Campaign.Current = null;
            True(GoalKindOf(lord) == null && MainEnemyOf(Us) == null, "no campaign");
            Campaign.Current = campaign;

            lord.MapFaction = null;
            Set(lord, AiBehavior.BesiegeSettlement, Town("B", Them), false);
            True(ReasonKindOf(lord) == null && ReasonTextOf(lord) == null, "broken party");
            Equal(1, CaiLog.Errors.Count, "one line in the log");
            CaiLog.Errors.Clear();
        });
    }

    private static T Call<T>(string name) where T : Delegate
    {
        MethodInfo method = Api.GetMethod(name, typeof(T).GetMethod("Invoke")!.GetParameters().Select(p => p.ParameterType).ToArray());
        return (T)Delegate.CreateDelegate(typeof(T), method!);
    }

    private static void Says(Settlement place, float factor, string mod = TestMod, string reason = null) =>
        Register(mod, (_, target, _) => target == place ? factor : 1f, (_, _, _) => reason);

    // The scores the game would choose from, without our goals and calls for help.
    private static float[] Scores(MobileParty party, params (AIBehaviorData, float)[] options)
    {
        ModSettings.KeepGoals = ModSettings.HelpBesieged = ModSettings.BreakIn = false;
        PartyThinkParams think = new() { DoNotChangeBehavior = party.Army != null && party.Army.LeaderParty == party && party.Army.Waiting };
        foreach ((AIBehaviorData, float) option in options) think.AddBehaviorScore(option);
        _keeper.AiHourlyTick(party, think);
        return think.AIBehaviorScores.Select(option => option.Item2).ToArray();
    }

    private static void GoalIs(MobileParty party, string kind, Settlement target, string what) =>
        True(GoalKindOf(party) == kind && GoalTargetOf(party) == target, $"{what}: expected {kind} {target}, got {GoalKindOf(party)} {GoalTargetOf(party)}");

    private static void ResetPart10()
    {
        ModSettings.OtherModsInfluence = true;
        foreach (Influencer mod in Influences.Mods.ToList()) Influences.Remove(mod.ModId);
        typeof(CampaignAIIntegration).GetField("_hasFailed", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, false);
    }
}
