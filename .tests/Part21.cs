using System;
using System.Collections.Generic;
using System.Linq;
using CampaignAIOverhaul.Behaviors;
using CampaignAIOverhaul.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;

// Two player reports of 2027-01-01: no siege engines after a ruler breaks in, and lords lured out and caught one by one.
internal static partial class Program
{
    private static void RunPart21()
    {
        Run("siege engines: a ruler takes over the defense from you", () =>
        {
            Settlement place = Fort("X", Us);
            Besiege(place, Army400());
            SiegeEngineKeeper keeper = new();
            EncounterModel who = Campaign.Current.Models.EncounterModel;

            who.DefenseLeader = Hero.MainHero;
            place.SetSiegeStrategy(DefaultSiegeStrategies.Custom);
            keeper.HourlyTickSettlement(place);
            keeper.OnSettlementEntered(Lord(), place, null);
            True(place.SiegeStrategy == DefaultSiegeStrategies.Custom, "you still lead, nobody else gives orders");

            MobileParty king = Lord();
            who.DefenseLeader = king.LeaderHero;
            keeper.OnSettlementEntered(king, place, king.LeaderHero);
            True(place.SiegeStrategy == DefaultSiegeStrategies.PrepareAgainstAssault || place.SiegeStrategy == DefaultSiegeStrategies.CounterBombardment, "he builds: " + place.SiegeStrategy.StringId);
            Logged("leads the defense now and orders the siege engines");

            SiegeStrategy picked = place.SiegeStrategy;
            for (int i = 0; i < 20; i++) keeper.HourlyTickSettlement(place);
            True(place.SiegeStrategy == picked, "he does not change his mind every hour");

            // You lead again and give an order: the game makes it yours.
            who.DefenseLeader = Hero.MainHero;
            place.SetSiegeStrategy(DefaultSiegeStrategies.Custom);
            keeper.HourlyTickSettlement(place);
            True(place.SiegeStrategy == DefaultSiegeStrategies.Custom, "yours again");

            who.DefenseLeader = null; // only the garrison is left
            keeper.HourlyTickSettlement(place);
            True(place.SiegeStrategy != DefaultSiegeStrategies.Custom, "the garrison builds, too");
        });

        Run("siege engines: no siege, nothing to do", () =>
        {
            Settlement place = Fort("X", Us);
            place.SetSiegeStrategy(DefaultSiegeStrategies.Custom);
            SiegeEngineKeeper keeper = new();
            keeper.HourlyTickSettlement(place);
            keeper.OnSettlementEntered(null, place, null);
            keeper.OnSettlementEntered(null, Village("V"), null);
            True(place.SiegeStrategy == DefaultSiegeStrategies.Custom, "unchanged");
        });

        Run("raided village: a weak lord stays away, a strong one goes", () =>
        {
            foreach ((int men, int valor, bool goes) in new[] { (100, 0, false), (229, 0, false), (231, 0, true), (215, 1, true), (215, -1, false), (211, 2, true), (209, 2, false) })
            {
                Reset();
                (Settlement v, _) = Raided(200);
                MobileParty lord = Near(men);
                lord.LeaderHero.Valor = valor;
                Settlement home = Town("Home");
                Think(lord, Defend(v, 9f), Patrol(home, 1f));
                Is(lord, goes ? AiBehavior.DefendSettlement : AiBehavior.PatrolAroundPoint, goes ? v : home);
            }
        });

        Run("raided village: the same when you raid", () =>
        {
            (Settlement v, MobileParty raider) = Raided(200);
            MobileParty.MainParty = raider;
            Settlement home = Town("Home");
            MobileParty weak = Near(100);
            Think(weak, Defend(v, 9f), Patrol(home, 1f));
            Is(weak, AiBehavior.PatrolAroundPoint, home);
            MobileParty strong = Near(300);
            Think(strong, Patrol(home, 1f), Defend(v, 9f));
            Is(strong, AiBehavior.DefendSettlement, v);
            MobileParty.MainParty = null;
        });

        Run("raided village: two who are only strong enough together both go, one who is left alone turns back", () =>
        {
            (Settlement v, _) = Raided(150);
            Settlement home = Town("Home");
            MobileParty a = Near(100), b = Near(100), far = At(20f);
            Think(far, Defend(v, 9f), Patrol(home, 1f));
            Is(far, AiBehavior.DefendSettlement, v); // he counts on the two close by
            far.IsActive = false;
            Think(a, Defend(v, 9f), Patrol(home, 1f));
            Is(a, AiBehavior.DefendSettlement, v);
            Think(b, Defend(v, 9f), Patrol(home, 1f));
            Is(b, AiBehavior.DefendSettlement, v);
            Wait(3);
            Think(a, Defend(v, 9f), Patrol(home, 1f));
            Is(a, AiBehavior.DefendSettlement, v);

            b.IsActive = false; // caught
            Wait(3);
            Think(a, Defend(v, 9f), Patrol(home, 1f));
            Is(a, AiBehavior.PatrolAroundPoint, home);
            Logged("gives up V: 100 against 150");
        });

        Run("raided village: who is let down by a friend turns back and does not ride back and forth", () =>
        {
            (Settlement v, _) = Raided(150);
            Settlement home = Town("Home");
            MobileParty a = Near(100), friend = Near(100);
            Think(a, Defend(v, 9f), Patrol(home, 1f));
            Is(a, AiBehavior.DefendSettlement, v);
            for (int i = 0; i < 6; i++)
            {
                Wait(3); // the friend could come, but never does
                Think(a, Defend(v, 9f), Patrol(home, 1f));
                Is(a, AiBehavior.PatrolAroundPoint, home);
            }

            Settlement w = Village("W"); // another village is raided, too
            w.IsUnderRaid = true;
            w.LastAttackerParty = v.LastAttackerParty;
            Wait(3);
            Think(a, Defend(v, 9f), Defend(w, 9f), Patrol(home, 1f));
            Is(a, AiBehavior.PatrolAroundPoint, home);

            Hurry(friend, v); // now he does
            Wait(3);
            Think(a, Defend(v, 9f), Patrol(home, 1f));
            Is(a, AiBehavior.DefendSettlement, v);

            Reset(); // the next day he trusts the others again
            (v, _) = Raided(150);
            home = Town("Home");
            a = Near(100);
            Near(100);
            Think(a, Defend(v, 9f), Patrol(home, 1f));
            Wait(3);
            Think(a, Defend(v, 9f), Patrol(home, 1f));
            Is(a, AiBehavior.PatrolAroundPoint, home);
            Wait(25);
            Think(a, Defend(v, 9f), Patrol(home, 1f));
            Is(a, AiBehavior.DefendSettlement, v);
        });

        Run("raided village: who counts as help", () =>
        {
            Settlement home = Town("Home");
            bool Goes(Action<MobileParty, Settlement, MobileParty> change)
            {
                Reset();
                (Settlement v, MobileParty raider) = Raided(150);
                MobileParty lord = Near(100), friend = Near(100);
                change(friend, v, raider);
                Think(lord, Defend(v, 9f), Patrol(home, 1f));
                MobileParty.MainParty = null;
                return lord.DefaultBehavior == AiBehavior.DefendSettlement;
            }

            True(Goes((_, _, _) => { }), "a free lord close by");
            True(!Goes((friend, _, _) => friend.ExtraWay = 20f * HourOfMarch), "not from far away");
            True(!Goes((friend, _, _) => friend.Ai.IsDisabled = true), "not one who rests after a capture");
            True(!Goes((friend, _, _) => friend.Food = 1f), "not a hungry one");
            True(!Goes((friend, _, _) => friend.BesiegedSettlement = Fort("Other")), "not one at other walls");
            True(!Goes((friend, _, _) => friend.MapEvent = new MapEvent()), "not one in another battle");
            True(Goes((friend, _, raider) => friend.MapEvent = raider.MapEvent), "one who fights the raider");
            True(Goes((friend, v, _) => { friend.ExtraWay = 20f * HourOfMarch; Hurry(friend, v); }), "one on his way");
            True(Goes((friend, _, _) => MobileParty.MainParty = friend), "you, close by");
            True(!Goes((friend, _, _) => { MobileParty.MainParty = friend; friend.ExtraWay = 20f * HourOfMarch; }), "not you from afar");
            True(!Goes((_, _, raider) => { MobileParty other = Lord(Them); other.Position = raider.Position; }), "friends of the raider count, too");
        });

        Run("raided village: with the setting off as in the game", () =>
        {
            ModSettings.HelpBesieged = false;
            (Settlement v, _) = Raided(200);
            MobileParty lord = Near(50);
            Think(lord, Defend(v, 9f), Patrol(Town("Home"), 1f));
            Is(lord, AiBehavior.DefendSettlement, v);
        });

        Run("after a siege: a weak helper does not stay close to the enemy", () =>
        {
            Settlement place = Fort("X", Us), home = Town("Home");
            MobileParty enemy = Lord(Them);
            enemy.MemberRoster.AddToCounts(Recruit, 200); // 300
            Besiege(place, enemy);
            MobileParty lord = Near(100);
            Hurry(lord, place);
            True(!Attackers.IsTooStrongFor(lord, place, true, out _, out _), "during the siege the rules for sieges count");
            True(Attackers.IsAtWork(enemy, place), "he besieges");

            place.SiegeEvent = null;
            enemy.BesiegerCamp = null;
            True(!Attackers.IsAtWork(enemy, place), "he has left");
            Think(lord, Defend(place, 9f), Patrol(home, 1f));
            Is(lord, AiBehavior.PatrolAroundPoint, home);
        });

        Run("lured out: whom a defender does not run from", () =>
        {
            foreach (bool isYou in new[] { false, true })
            {
                Reset();
                (Settlement v, MobileParty raider) = Raided(600);
                if (isYou) MobileParty.MainParty = raider;
                MobileParty lord = Near(100);
                Hurry(lord, v);
                True(Attackers.StoodUpToBy(lord) == raider, "the raider, while he raids");
                raider.MapEvent = null;
                True(Attackers.StoodUpToBy(lord) == lord, "nobody, once he has stopped");
                raider.MapEvent = new MapEvent { MapEventSettlement = Village("Other") };
                True(Attackers.StoodUpToBy(lord) == lord, "nobody, when he raids another village");
                ModSettings.HelpBesieged = false;
                True(Attackers.StoodUpToBy(lord) == raider, "with the setting off as in the game");
                v.LastAttackerParty = null;
                True(Attackers.StoodUpToBy(lord) == null, "nobody has attacked");
                ModSettings.HelpBesieged = true;
                True(Attackers.StoodUpToBy(lord) == null, "nobody has attacked, with the setting");

                Settlement place = Fort("X", Us);
                Besiege(place, raider);
                Hurry(lord, place);
                True(Attackers.StoodUpToBy(lord) == raider, "the besieger, during the siege");
                place.SiegeEvent = null;
                raider.BesiegerCamp = null;
                True(Attackers.StoodUpToBy(lord) == lord, "nobody, once he has left the camp");
                MobileParty.MainParty = null;
            }
        });

        // The report: you raid, they come, you stop and catch them one after the other.
        Run("lured out: a strong party raids, lords come, then it turns on them", () =>
        {
            foreach (bool isYou in new[] { false, true })
            {
                (int rode, int caught) = Lure(isOn: false, isYou, raiderMen: 600);
                True(rode == 6 && caught == 6, $"without our rule all six ride there and are caught: {rode}, {caught}");
                (rode, caught) = Lure(isOn: true, isYou, raiderMen: 600);
                True(rode == 0 && caught == 0, $"600 men: nobody goes to him: {rode}, {caught}");
                (rode, caught) = Lure(isOn: true, isYou, raiderMen: 400);
                True(rode == 6 && caught == 0, $"400 men: together they can beat him, all go and nobody is caught alone: {rode}, {caught}");
            }
        });

        Run("lured out: 400 random raids", () =>
        {
            int canWin = 0, stopped = 0, trips = 0, riders = 0, alone = 0, worst = 0;
            for (int seed = 1; seed <= 400; seed++)
            {
                Reset();
                Random dice = new(seed);
                int men = dice.Next(60, 700);
                (Settlement v, _) = Raided(men);
                Settlement home = Town("Home");
                int count = dice.Next(1, 12);
                MobileParty[] lords = new MobileParty[count];
                bool[] hasOtherPlans = new bool[count];
                int[] sets = new int[count];
                for (int i = 0; i < count; i++)
                {
                    lords[i] = At(dice.Next(1, 10));
                    lords[i].MemberRoster.AddToCounts(Recruit, dice.Next(-60, 120));
                    lords[i].LeaderHero.Valor = dice.Next(-2, 3);
                    hasOtherPlans[i] = dice.Next(4) == 0; // the others count on him, but he never comes
                }

                float willing = lords.Where((l, i) => !hasOtherPlans[i] && Reliefs.MarchHoursTo(l, v) <= Balance.Relief.RaidHelpHours).Sum(LordParties.StrengthOf);
                bool isStopped = false;
                for (int hour = 0; hour < 24; hour++)
                {
                    Wait(1);
                    for (int i = 0; i < count; i++)
                    {
                        if ((hour + i) % 6 != 0) continue;
                        bool wasGoing = Reliefs.IsHeadingTo(lords[i], v);
                        Think(lords[i], Defend(v, 3f), Patrol(home, hasOtherPlans[i] ? 30f : 1f));
                        bool isGoing = Reliefs.IsHeadingTo(lords[i], v);
                        if (isGoing && !wasGoing) sets[i]++;
                        float real = lords.Where(l => l == lords[i] || Reliefs.IsHeadingTo(l, v)).Sum(LordParties.StrengthOf);
                        if (wasGoing && isGoing && real < men) alone++;
                    }

                    isStopped |= lords.Where(l => Reliefs.IsHeadingTo(l, v)).Sum(LordParties.StrengthOf) >= men * Balance.Relief.RaiderAttackRatio;
                }

                trips += sets.Sum();
                riders += sets.Count(s => s > 0);
                worst = Math.Max(worst, sets.Max());
                if (willing < men * 1.6f) continue; // enough for the most careful lord, without those who never come
                canWin++;
                if (isStopped) stopped++;
            }

            Console.WriteLine($"random raids: {canWin} that lords nearby could clearly stop, {stopped} times enough came | {riders} lords set out {trips} times, at most {worst} times each within a day | {alone} went on without enough help");
            True(alone == 0, "nobody rides on when those who really come are too few");
            True(worst <= 2, "nobody rides back and forth");
            True(canWin > 50 && stopped == canWin, "where enough lords are willing, enough come");
        });
    }

    // Six lords with 80 men each close by, twelve hours of raid, then the raider goes for whoever is there. Caught = he does not run from
    // somebody far stronger, by the game's own condition (MobilePartyAi.GetBehaviors).
    private static (int Rode, int Caught) Lure(bool isOn, bool isYou, int raiderMen)
    {
        Reset();
        ModSettings.HelpBesieged = isOn;
        (Settlement v, MobileParty raider) = Raided(raiderMen);
        if (isYou) MobileParty.MainParty = raider;
        Settlement home = Town("Home");
        MobileParty[] lords = Enumerable.Range(0, 6).Select(_ => Near(80)).ToArray();
        for (int hour = 0; hour < 12; hour++)
        {
            Wait(1);
            for (int i = 0; i < lords.Length; i++) if ((hour + i) % 6 == 0) Think(lords[i], Defend(v, 2f), Patrol(home, 1f));
        }

        raider.MapEvent = null;
        v.IsUnderRaid = false;
        MobileParty[] there = lords.Where(l => Reliefs.IsHeadingTo(l, v)).ToArray();
        int caught = there.Count(l => raider == Attackers.StoodUpToBy(l));
        MobileParty.MainParty = null;
        return (there.Length, caught);
    }

    // Raided by one party with this many men, far away from everybody on the map.
    private static (Settlement Village, MobileParty Raider) Raided(int men)
    {
        Settlement v = Village("V");
        MobileParty raider = Lord(Them);
        raider.MemberRoster.AddToCounts(Recruit, men - 100);
        raider.Position = new CampaignVec2(500f, 0f);
        raider.MapEvent = new MapEvent { IsRaid = true, MapEventSettlement = v };
        v.IsUnderRaid = true;
        v.LastAttackerParty = raider;
        return (v, raider);
    }

    // Two hours of march away from every place.
    private static MobileParty Near(int men)
    {
        MobileParty lord = At(2f);
        lord.MemberRoster.AddToCounts(Recruit, men - 100);
        return lord;
    }
}
