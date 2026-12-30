using System;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

// Bandits run away properly. The patch itself needs the real game: see DevChangelog.md, v1.5.7.5.
internal static partial class Program
{
    private static void RunBandits()
    {
        Run("bandits: a real flight only where the game forgets it", () =>
        {
            BanditFlight.Clear();
            MobileParty looters = new() { IsBandit = true, IsLordParty = false, DefaultBehavior = AiBehavior.PatrolAroundPoint }, garrison = new() { IsGarrison = true };
            bool Missing(AiBehavior chosen) => BanditFlight.IsOurs(looters) && BanditFlight.IsMissing(looters, chosen);
            True(Missing(AiBehavior.GoToPoint) && Missing(AiBehavior.Hold), "a new patrol, or standing still");
            True(!Missing(AiBehavior.FleeToPoint) && !Missing(AiBehavior.GoToSettlement) && !Missing(AiBehavior.FleeToParty), "what the game does right");
            True(!BanditFlight.IsOurs(null), "nobody there");
            looters.IsBandit = false;
            True(!Missing(AiBehavior.GoToPoint), "a lord");
            looters.IsBandit = true;
            looters.IsCurrentlyAtSea = true;
            True(!Missing(AiBehavior.GoToPoint), "pirates at sea");
            looters.IsCurrentlyAtSea = false;
            looters.IsCurrentlyUsedByAQuest = true;
            True(!Missing(AiBehavior.GoToPoint), "a quest");
            looters.IsCurrentlyUsedByAQuest = false;
            looters.DefaultBehavior = AiBehavior.RaidSettlement;
            True(!Missing(AiBehavior.GoToPoint), "a raid");
            looters.DefaultBehavior = AiBehavior.PatrolAroundPoint;
            looters.CurrentSettlement = Town("Hideout");
            True(!Missing(AiBehavior.GoToPoint), "in a hideout");
            looters.CurrentSettlement = null;
            ModSettings.BanditsRunAway = false;
            True(!Missing(AiBehavior.GoToPoint), "switched off");
            ModSettings.BanditsRunAway = true;
            BanditFlight.IsBroken = true;
            True(!Missing(AiBehavior.GoToPoint), "after an error");
            BanditFlight.Clear();
            True(Missing(AiBehavior.GoToPoint), "a new game");

            Settlement town = Fort("Sargot");
            garrison.CurrentSettlement = town;
            looters.DefaultBehavior = AiBehavior.PatrolAroundPoint;
            True(BanditFlight.FearedPlaceOf(looters, garrison, AiBehavior.FleeToPoint) == town && BanditFlight.FearedPlaceOf(looters, garrison, AiBehavior.GoToSettlement) == null, "the feared town");
            True(BanditFlight.FearedPlaceOf(looters, new MobileParty(), AiBehavior.FleeToPoint) == null, "a lord on the road");
            looters.DefaultBehavior = AiBehavior.RaidSettlement;
            True(BanditFlight.FearedPlaceOf(looters, garrison, AiBehavior.FleeToPoint) == null, "a raid does not go around");
            looters.DefaultBehavior = AiBehavior.PatrolAroundPoint;

            BanditLog.AddFlight(looters, town, wasStanding: false);
            BanditLog.AddFlight(looters, null, wasStanding: true);
            BanditLog.EndDay();
            Logged("today 2 flights of 1 parties, 1 from a town or castle, 1 would have stood still | ways around 0, steps 0, no way around 0 | patrols moved away 0, not possible 0 | most: 2 by party");
            BanditLog.EndDay();
            Logged("today 0 flights of 0 parties");
        });

        Run("bandits: around a town that is only on the way", () =>
        {
            Vec2 centre = new(0f, 0f), south = new(0f, -30f), north = new(0f, 30f);
            True(!BanditWay.IsFree(south, north, centre) && BanditWay.IsFree(south, new Vec2(30f, -30f), centre) && BanditWay.IsFree(new Vec2(0f, 4f), north, centre), "free way");
            True(BanditWay.IsLeftShorter(south, new Vec2(-20f, 5f), centre) && !BanditWay.IsLeftShorter(south, new Vec2(20f, 5f), centre), "the shorter side");

            (int turnsBefore, float hoursBefore, _) = Walk(south, north, isOn: false);
            (int turns, float hours, float nearest) = Walk(south, north, isOn: true);
            Console.WriteLine($"   past a town: {turnsBefore} turns, {(hoursBefore < 0f ? "never there" : $"{hoursBefore:0} h")} before | {turns} turns, {hours:0} h now, {nearest:0.0} away at the nearest");
            True(turnsBefore > 30 && hoursBefore < 0f, "before: he bounces");
            True(turns == 0 && hours is > 0f and < 25f && nearest > 4.5f, "now: he walks around");

            foreach (float x in new[] { -25f, -9f, -3f, 0.5f, 6f, 14f, 28f })
            {
                (turns, hours, nearest) = Walk(new Vec2(x, -30f), new Vec2(-x * 0.7f, 26f), isOn: true);
                True(turns == 0 && hours > 0f && nearest > 4.5f, $"from {x}: {turns} turns, {hours} h, {nearest}");
            }

            // Mountains on the west side, then everywhere.
            OpenGround.Closed = point => point.x < -2f && Math.Abs(point.y) < 6f;
            (turns, hours, _) = Walk(south, new Vec2(-3f, 30f), isOn: true);
            True(turns <= 2 && hours > 0f, $"one side closed: {turns} turns, {hours} h");
            OpenGround.Closed = _ => true;
            BanditFlight.Clear();
            MobileParty stuck = Bandits(new Vec2(-1f, -8f), north);
            Settlement closedTown = Fort("Sargot");
            True(!BanditWay.TryStep(stuck, closedTown, out _, out _), "both sides closed: he runs away as before");
            OpenGround.Closed = _ => false;
            stuck.ShortTermBehavior = AiBehavior.FleeToPoint;
            True(!BanditWay.TryStep(stuck, closedTown, out _, out _), "he remembers that there is no way");
            CampaignTime.Hour += 7;
            True(BanditWay.TryStep(stuck, closedTown, out _, out _), "and tries again later");
            CampaignTime.Hour -= 7;

            // His patrol is at the town itself: no way around.
            MobileParty looters = Bandits(new Vec2(0f, -8f), centre);
            True(!BanditWay.TryStep(looters, Fort("Sargot"), out _, out _), "the town is his goal");

            // Interrupted by a lord: the same way goes on. Much later: a new one.
            BanditFlight.Clear();
            Settlement town = Fort("Sargot");
            looters = Bandits(new Vec2(-1f, -8f), north);
            True(BanditWay.TryStep(looters, town, out _, out CampaignVec2 first) && first.X < -1f, "to the west");
            looters.ShortTermBehavior = AiBehavior.FleeToPoint;
            looters.AiBehaviorTarget = new CampaignVec2(-60f, -60f);
            looters.Position = new CampaignVec2(1f, -8f);
            True(BanditWay.TryStep(looters, town, out _, out CampaignVec2 second) && second.X < 1f, "he keeps his side");
            CampaignTime.Hour += 10;
            looters.AiBehaviorTarget = looters.TargetPosition;
            True(BanditWay.TryStep(looters, town, out _, out second) && second.X > 1f, "forgotten");
            CampaignTime.Hour -= 10;

            // The same order again keeps the way. A new order counts at once, although the point is still the old one.
            BanditFlight.Clear();
            looters = Bandits(new Vec2(-1f, -8f), north);
            True(BanditWay.TryStep(looters, town, out _, out first), "on his way");
            (looters.ShortTermBehavior, looters.AiBehaviorTarget, looters.Position) = (AiBehavior.GoToPoint, first, new CampaignVec2(1f, -8f));
            True(BanditWay.TryStep(looters, town, out _, out second) && second.X < 1f, "the same order again");
            (looters.ShortTermBehavior, looters.AiBehaviorTarget, looters.TargetPosition) = (AiBehavior.GoToPoint, looters.Position, new CampaignVec2(30f, -20f));
            True(BanditWay.TryStep(looters, town, out _, out second) && second.X > 4f, "a new order, the point is his own position");

            // A hideout close to the town: he goes in.
            BanditFlight.Clear();
            Settlement hideout = Town("Hideout");
            hideout.GatePosition = new CampaignVec2(0f, -7f);
            looters = Bandits(new Vec2(3f, -8f), north);
            (looters.DefaultBehavior, looters.ShortTermBehavior, looters.TargetSettlement) = (AiBehavior.GoToSettlement, AiBehavior.GoToSettlement, hideout);
            True(BanditWay.TryStep(looters, town, out AiBehavior behavior, out second) && behavior == AiBehavior.GoToSettlement && second.Distance(hideout.GatePosition) < 0.1f, "into the hideout");
            BanditFlight.Clear();
        });

        Run("bandits: who lives next to a town moves away from it", () =>
        {
            foreach ((float centre, float radius) in new[] { (0f, 0f), (3f, 0f), (6f, 0f), (8f, 0f), (9.5f, 0f), (0f, 24f), (7f, 24f), (11f, 12f), (14f, 24f), (20f, 24f), (16f, 0f) })
            {
                (float before, float turnsBefore) = Live(centre, radius, isOn: false);
                (float now, float turns) = Live(centre, radius, isOn: true);
                Console.WriteLine($"   patrol centre {centre} from the gate, radius {radius}: {before:0.0} flights and {turnsBefore:0.0} turns at the town a day before, {now:0.0} and {turns:0.0} now");
                True(now <= 1f && turns <= 1f, $"centre {centre}, radius {radius}: {now} flights, {turns} turns a day");
            }

            BanditFlight.Clear();
            Settlement town = Fort("Sargot");
            MobileParty looters = Bandits(new Vec2(0f, -9f), new Vec2(0f, 0f));
            CampaignVec2 gate = town.GatePosition;
            True(!BanditFears.TryMove(looters, gate, out _), "he never was afraid");
            BanditFears.Add(looters, town);
            True(BanditFears.TryMove(looters, gate, out CampaignVec2 better) && better.Distance(gate) is > 11.9f and < 22.1f, "away from the town");
            True(!BanditFears.TryMove(looters, new CampaignVec2(0f, 40f), out _), "far enough");
            OpenGround.Closed = _ => true;
            True(!BanditFears.TryMove(looters, gate, out better) && better.Distance(gate) < 0.1f, "no open ground: as the game wants");
            OpenGround.Closed = _ => false;
            True(!BanditFears.TryMove(looters, gate, out _), "not again at once");
            CampaignTime.Hour += 2;
            True(BanditFears.TryMove(looters, gate, out _), "again later");
            CampaignTime.Hour += 48;
            True(!BanditFears.TryMove(looters, gate, out _), "after two days he may come back");
            CampaignTime.Hour -= 50;
            BanditFlight.Clear();
        });
    }

    // Twenty days of patrol with the game's rules (MobilePartyAi.GetLandPatrolBehavior), its centre so far from the gate at (0, 0). Radius 0: he has no settlement to patrol
    // around and goes to the exact centre. Flights and turns less than 10 units from the gate, a day.
    private static (float Flights, float Turns) Live(float centre, float radius, bool isOn)
    {
        const float Tick = 0.05f, Days = 20f;
        BanditFlight.Clear();
        TaleWorlds.Core.MBRandom.Fixed = null;
        Random dice = new(7);
        Vec2 gate = new(0f, 0f), home = new(centre, 0f);
        MobileParty bandits = Bandits(new Vec2(centre, 15f), home);
        Settlement town = Fort("Sargot");
        double start = CampaignTime.Hour;
        float next = 0f;
        int flights = 0, turns = 0;
        Vec2 last = new(0f, 0f);
        for (float hour = 0f; hour < Days * 24f; hour += Tick)
        {
            CampaignTime.Hour = start + hour;
            Vec2 here = bandits.Position.ToVec2();
            if (hour >= next)
            {
                bool isAfraid = here.Distance(gate) < 9f;
                CampaignVec2 step;
                if (isAfraid)
                {
                    if (!(isOn && BanditWay.TryStep(bandits, town, out _, out step)))
                    {
                        if (isOn) BanditFears.Add(bandits, town);
                        flights++;
                        step = new CampaignVec2(here + (here - gate).Normalized() * (bandits.Speed * 3f), true);
                    }
                }
                else
                {
                    step = bandits.AiBehaviorTarget;
                    if (bandits.ShortTermBehavior == AiBehavior.FleeToPoint || step.ToVec2().Distance(here) < 1f)
                    {
                        double angle = dice.NextDouble() * Math.PI * 2.0;
                        float far = radius * (0.5f + 0.5f * (float)dice.NextDouble());
                        step = new CampaignVec2(home + new Vec2((float)Math.Cos(angle), (float)Math.Sin(angle)) * far, true);
                    }

                    if (isOn && BanditFears.TryMove(bandits, step, out CampaignVec2 better)) step = better;
                }

                (bandits.ShortTermBehavior, bandits.AiBehaviorTarget) = (isAfraid ? AiBehavior.FleeToPoint : AiBehavior.GoToPoint, step);
                next = hour + (isAfraid ? 1.2f : 0.17f);
            }

            Vec2 way = bandits.AiBehaviorTarget.ToVec2() - here;
            float length = Math.Min(way.Length, bandits.Speed * Tick);
            if (length < 0.001f) continue;
            way = way.Normalized();
            if (way.DotProduct(last) < -0.5f && here.Distance(gate) < 10f) turns++;
            last = way;
            bandits.Position = new CampaignVec2(here + way * length, true);
        }

        CampaignTime.Hour = start;
        return (flights / Days, turns / Days);
    }

    private static MobileParty Bandits(Vec2 from, Vec2 to) => new()
    {
        IsBandit = true, IsLordParty = false, Speed = 4f, DefaultBehavior = AiBehavior.PatrolAroundPoint, ShortTermBehavior = AiBehavior.GoToPoint,
        Position = new CampaignVec2(from, true), AiBehaviorTarget = new CampaignVec2(to, true), TargetPosition = new CampaignVec2(to, true),
    };

    // Three days with the game's own rules: afraid of the garrison within 9 units, straight away for 3 hours of march, a pause of 1.2 hours on the run and of 0.17 hours else.
    // How often he turns back, the hours until he is there (-1: never), how close he came to the town at (0, 0).
    private static (int Turns, float Hours, float Nearest) Walk(Vec2 from, Vec2 to, bool isOn)
    {
        const float Tick = 0.05f;
        BanditFlight.Clear();
        MobileParty bandits = Bandits(from, to);
        Settlement town = Fort("Sargot");
        Vec2 centre = new(0f, 0f), last = new(0f, 0f);
        double start = CampaignTime.Hour;
        float next = 0f, nearest = float.MaxValue, there = -1f;
        int turns = 0;
        for (float hour = 0f; hour < 72f; hour += Tick)
        {
            CampaignTime.Hour = start + hour;
            Vec2 here = bandits.Position.ToVec2();
            nearest = Math.Min(nearest, here.Distance(centre));
            if (here.Distance(to) < 1f)
            {
                there = hour;
                break;
            }

            if (hour >= next)
            {
                bool isAfraid = here.Distance(centre) < 9f;
                CampaignVec2 step = new(to, true);
                if (isAfraid && !(isOn && BanditWay.TryStep(bandits, town, out _, out step))) step = new CampaignVec2(here + (here - centre).Normalized() * (bandits.Speed * 3f), true);
                (bandits.ShortTermBehavior, bandits.AiBehaviorTarget) = (isAfraid ? AiBehavior.FleeToPoint : AiBehavior.GoToPoint, step);
                next = hour + (isAfraid ? 1.2f : 0.17f);
            }

            Vec2 way = bandits.AiBehaviorTarget.ToVec2() - here;
            float length = Math.Min(way.Length, bandits.Speed * Tick);
            if (length < 0.001f) continue;
            way = way.Normalized();
            if (way.DotProduct(last) < -0.5f) turns++;
            last = way;
            bandits.Position = new CampaignVec2(here + way * length, true);
        }

        CampaignTime.Hour = start;
        return (turns, there, nearest);
    }
}
