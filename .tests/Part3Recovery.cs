using System;
using System.Linq;
using CampaignAIImprovements.Core;
using CampaignAIImprovements.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

// Part 3, step 7: beaten lords recover first.
internal static partial class Program
{
    private static void RunRecovery()
    {
        Run("recovery: from 40% to 80% of the men, few wounded, food for 6 days", () =>
        {
            foreach ((float men, float wounded, float food, bool beaten, bool fit) in new[]
            {
                (0.39f, 0f, 20f, true, false), (0.4f, 0f, 20f, false, false), (0.79f, 0f, 20f, false, false), (0.8f, 0f, 20f, false, true),
                (1f, 0.2f, 6f, false, true), (1f, 0.21f, 6f, false, false), (1f, 0f, 5.9f, false, false),
            })
            {
                PartyShape shape = new() { MenShare = men, WoundedShare = wounded, FoodDays = food };
                True(RecoveryRules.IsBeaten(shape) == beaten && RecoveryRules.IsFit(shape) == fit, $"{men:0.00} of the men, {wounded:0.00} wounded, food for {food} days");
            }
        });

        Run("recovery: a beaten lord only visits and defends until he is fit, with the goals on and off", () =>
        {
            foreach (bool goals in new[] { true, false })
            {
                Reset();
                ModSettings.KeepGoals = goals;
                Settlement home = Town("Home"), other = Town("Other"), village = Village("Village"), raid = Village("Raid", Them), target = Fort("Target");
                MobileParty lord = Lord(); // room for 120 men
                Think(lord, Patrol(home, 3f), Visit(village, 1f));
                Is(lord, AiBehavior.PatrolAroundPoint, home);
                SetMen(lord, 48);
                Wait(6);
                Think(lord, Patrol(home, 3f), Visit(village, 1f));
                Is(lord, AiBehavior.PatrolAroundPoint, home); // 40% is enough

                SetMen(lord, 47);
                Wait(6);
                Think(lord, Patrol(home, 3f), Raid(raid, 5f), Siege(target, 6f), Chase(4f), Visit(village, 1f));
                Is(lord, AiBehavior.GoToSettlement, village);
                Logged("patrol Home -> visit Village | stopped by events after 12 h | recovers first");
                Logged("[recovery] Lord recovers first | 39% of the men he can pay for, 0% of them wounded, food for 20 days | 1 parties");
                _keeper.DailyTick();
                Logged("recover first: on | lords 1, beaten 1, recovering 1 | so far started 1, fit again 0");

                EnterVillage(lord, village);
                Set(lord, AiBehavior.GoToSettlement, home, false);
                SetMen(lord, 95);
                Wait(6);
                Think(lord, Patrol(home, 3f), Raid(raid, 5f), Visit(home, 1f));
                Is(lord, AiBehavior.GoToSettlement, home); // 79%

                SetMen(lord, 96, wounded: 20);
                Wait(6);
                Think(lord, Patrol(home, 3f), Raid(raid, 5f), Visit(home, 1f), Visit(other, 0.5f));
                Is(lord, AiBehavior.GoToSettlement, home); // enough men, too many wounded

                SetMen(lord, 96, wounded: 19);
                Wait(6);
                Think(lord, Patrol(home, 0.5f), Raid(raid, 5f), Visit(home, 1f));
                Is(lord, AiBehavior.RaidSettlement, raid);
                _keeper.DailyTick();
                Logged("beaten 0, recovering 0 | so far started 1, fit again 1 after 0.8 days on average, gave up 0");
            }
        });

        Run("recovery: setting off, or nowhere to go: as before", () =>
        {
            Settlement home = Town("Home"), village = Village("Village"), raid = Village("Raid", Them);
            ModSettings.RecoverFirst = false;
            MobileParty lord = Lord();
            SetMen(lord, 20);
            Think(lord, Patrol(home, 3f), Visit(village, 1f));
            Is(lord, AiBehavior.PatrolAroundPoint, home);
            _keeper.DailyTick();
            Logged("recover first: off | lords 1, beaten 1, recovering 0 | so far started 0");
            ModSettings.RecoverFirst = true;
            Wait(6);
            Think(lord, Raid(raid, 1f), Patrol(home, 3f), Visit(village, 0f)); // no village would take him in
            Is(lord, AiBehavior.PatrolAroundPoint, home);
            Wait(6);
            Think(lord, Patrol(home, 3f), Visit(village, 1f));
            Is(lord, AiBehavior.GoToSettlement, village);
            ModSettings.RecoverFirst = false;
            Wait(6);
            Think(lord, Patrol(home, 3f), Visit(village, 1f));
            Is(lord, AiBehavior.PatrolAroundPoint, home);
            _keeper.DailyTick();
            Logged("recover first: off | lords 1, beaten 1, recovering 0 | so far started 1");
        });

        Run("recovery: what counts are the men he can pay for", () =>
        {
            Settlement home = Town("Home"), village = Village("Village");
            MobileParty poor = Lord();
            poor.PayableMen = 60;
            SetMen(poor, 24);
            Think(poor, Patrol(home, 3f), Visit(village, 1f));
            Is(poor, AiBehavior.PatrolAroundPoint, home);
            SetMen(poor, 23);
            Wait(6);
            Think(poor, Patrol(home, 3f), Visit(village, 1f));
            Is(poor, AiBehavior.GoToSettlement, village);
        });

        Run("recovery: after 14 days he goes on as he is, and starts again only after he had enough men once", () =>
        {
            Settlement home = Town("Home"), village = Village("Village");
            ModSettings.KeepGoals = false;
            MobileParty lord = Lord();
            void Now(bool recovers, string why)
            {
                Think(lord, Patrol(home, 3f), Visit(village, 1f));
                True(lord.DefaultBehavior == (recovers ? AiBehavior.GoToSettlement : AiBehavior.PatrolAroundPoint), why);
            }

            SetMen(lord, 30);
            Now(true, "beaten");
            Wait(14 * 24 - 6);
            Now(true, "still after 13.75 days");
            Wait(6);
            Now(false, "14 days are over");
            _keeper.DailyTick();
            Logged("fit again 0 after 0.0 days on average, gave up 1");
            Wait(6);
            Now(false, "no new try");
            SetMen(lord, 60);
            Wait(6);
            Now(false, "half of his men");
            SetMen(lord, 30);
            Wait(6);
            Now(true, "beaten again");
        });

        Run("recovery: help comes first", () =>
        {
            foreach ((bool help, bool hungry, bool goes) in new[] { (true, false, true), (false, false, false), (true, true, false) })
            {
                Reset();
                ModSettings.HelpBesieged = help;
                Settlement x = Fort("X", Us), village = Village("Village");
                MobileParty lord = At(10f);
                At(10f);
                At(10f);
                SetMen(lord, 30);
                Think(lord, Visit(village, 1f));
                Besiege(x, Lord(Them)); // 100 men, 230 of ours could come
                Wait(6);
                if (hungry) lord.Food = 10f; // two days
                Think(lord, Visit(village, 9f), Defend(x, 2f));
                Is(lord, goes ? AiBehavior.DefendSettlement : AiBehavior.GoToSettlement, goes ? x : village);
                if (!goes) continue;
                Logged("visit Village -> defend X | left unfinished after 6 h | called for help");
                CaiLog.Lines.Clear();
                Wait(6);
                Think(lord, Visit(village, 9f), Defend(x, 2f));
                Is(lord, AiBehavior.DefendSettlement, x);
                True(!CaiLog.Lines.Any(l => l.StartsWith("[order]")), "he simply goes on");
            }
        });

        Run("recovery: a lord who holds a new castle leaves it by the rules of the castle", () =>
        {
            Settlement x = Fort("X"), far = Fort("Far", Us);
            MobileParty lord = Besiegers(x);
            foreach (MobileParty party in lord.Army.Parties) SetMen(party, 40);
            Capture(x, lord);
            for (int i = 0; i < 3; i++) At(5f);
            far.Distance = 100f; // more than a day away
            Besiege(far, Lord(Them));
            Wait(10);
            True(Reliefs.CallsFor(lord, far, 80f, out _), "he is called");
            Think(lord, Visit(x, 1f), Defend(far, 1.5f));
            True(lord.CurrentSettlement == x, "but he stays");
        });

        Run("recovery: an army counts as a whole, and finishes its siege", () =>
        {
            Settlement home = Town("Home"), target = Fort("Target");
            MobileParty army = ArmyOf(Lord(), Lord(), Lord());
            SetMen(army, 20);
            Think(army, Siege(target, 6f), Visit(home, 1f)); // 220 of 360 men
            Is(army, AiBehavior.BesiegeSettlement, target);
            Besiege(target, army);
            foreach (MobileParty party in army.Army.Parties) SetMen(party, 40);
            Wait(3);
            Think(army, Siege(target, 6f), Visit(home, 1f));
            Is(army, AiBehavior.BesiegeSettlement, target);
            army.BesiegerCamp = null;
            Wait(3);
            Think(army, Siege(target, 6f), Visit(home, 1f)); // 120 of 360 men
            Is(army, AiBehavior.GoToSettlement, home);
            Logged("33% of the men he can pay for, 0% of them wounded, food for 20 days | 3 parties");
        });

        Run("recovery: a party another mod leads is left alone", () =>
        {
            Settlement home = Town("Home"), raid = Village("Raid", Them);
            MobileParty lord = Lord();
            SetMen(lord, 20);
            Set(lord, AiBehavior.RaidSettlement, raid, false);
            ThinkDirected(lord, Raid(raid, 6f), Visit(home, 1f));
            Is(lord, AiBehavior.RaidSettlement, raid);
            True(!CaiLog.Lines.Any(l => l.StartsWith("[recovery]")), "no recovery");
        });
    }

    private static void SetMen(MobileParty party, int men, int wounded = 0)
    {
        party.MemberRoster = new TaleWorlds.CampaignSystem.Roster.TroopRoster();
        party.MemberRoster.AddToCounts(Recruit, men, false, wounded);
    }
}
