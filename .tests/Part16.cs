using System;
using System.Linq;
using CampaignAIOverhaul;
using CampaignAIOverhaul.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

// Part 16: armies go after enemy armies. 12 hours of march are 40 on the map, friends count within 10.
internal static partial class Program
{
    private static void RunPart16()
    {
        Run("hunt: an army leaves its way for an enemy army close by, then goes on to its goal", () =>
        {
            Settlement castle = Fort("Castle");
            MobileParty army = Hunters(), foes = Foes(20f);
            foes.Speed = 3f;
            Think(army, Siege(castle, 5f));
            Is(army, AiBehavior.BesiegeSettlement, castle);
            foes.Speed = 2f;
            Wait(3);
            Think(army, Siege(castle, 5f));
            Hunting(army, foes, "slower than we are");
            Why(army, ReasonKind.BeatsArmy, "tooltip");
            Logged("goes for the army of");
            True(PlanOf(army).Goal?.Order.Target == castle, "he keeps his goal");
            Wait(3);
            Think(army, Siege(castle, 5f));
            Hunting(army, foes, "still");
            Equal(1, CampaignAIOverhaul.Diagnostics.CaiLog.Lines.Count(l => l.Contains("goes for the army of")), "begun");

            foes.IsActive = false;
            Wait(3);
            Think(army, Siege(castle, 5f));
            Is(army, AiBehavior.BesiegeSettlement, castle);
            Logged("| Gone | after 6 h");
            ClearFoes();
            MobileParty next = Foes(20f);
            Wait(3);
            Think(army, Siege(castle, 5f));
            Hunting(army, next, "no rest after a victory");
        });

        Run("hunt: which armies he goes for", () =>
        {
            Settlement ours = Fort("Ours", Us), theirs = Fort("Theirs");
            Goes(true, _ => { }, "slower");
            Goes(false, foes => foes.Speed = 3f, "as fast as we are");
            Goes(true, foes => (foes.Speed, foes.BesiegedSettlement) = (3f, theirs), "at some walls");
            Goes(true, foes => (foes.Speed, foes.MapEvent) = (3f, new MapEvent { IsRaid = true }), "raids");
            Goes(false, foes => (foes.Speed, foes.Army.Waiting) = (3f, true), "gathers, but can run away");
            Goes(false, foes => (foes.Speed, foes.DefaultBehavior, foes.TargetSettlement) = (3f, AiBehavior.BesiegeSettlement, ours), "on his way to our castle, but can run away");
            Goes(false, foes => foes.Speed = 2.8f, "slower, but he would need more than a day");
            Goes(true, foes => (foes.Speed, foes.Position) = (2.8f, new CampaignVec2(4f, 0f)), "a bit slower and very close");
            Goes(false, foes => (foes.Speed, foes.DefaultBehavior, foes.TargetSettlement) = (3f, AiBehavior.BesiegeSettlement, theirs), "on his way to another castle");
            Goes(false, foes => foes.MapEvent = new MapEvent(), "in a battle");
            Goes(false, foes => foes.CurrentSettlement = theirs, "in a castle");
            Goes(false, foes => foes.IsCurrentlyAtSea = true, "at sea");
            Goes(false, foes => foes.ShouldBeIgnored = true, "just beaten");
            Goes(false, foes => foes.Army = null, "no army");
            Goes(false, foes => foes.Position = new CampaignVec2(45f, 0f), "too far away");
            Goes(false, foes => Join(foes, 40f), "too strong with a friend close by");
            Goes(true, foes => Join(foes, 60f), "a friend of his far away");
            Goes(false, foes => ((MBList<MobileParty>)foes.Army.Parties).Add(Join(foes, 100f, foes.Army)), "too strong with one who is still on his way to him");
            Goes(false, foes => foes.BesiegedSettlement = ours, "besieges our castle: those who help decide");
            ModSettings.HelpBesieged = false;
            Goes(true, foes => foes.BesiegedSettlement = ours, "besieges our castle, nobody helps");
        });

        Run("hunt: when he does not go", () =>
        {
            Settlement place = Fort("Place", Us), castle = Fort("Castle");
            foreach (bool goals in new[] { true, false })
            {
                ModSettings.KeepGoals = goals;
                GoesAs(true, _ => { }, "free");
                GoesAs(false, army => army.ExtraWay = 30f, "a long way around");
                GoesAs(false, army => army.Army.Waiting = true, "gathers");
                GoesAs(false, army => army.BesiegedSettlement = castle, "at the walls");
                GoesAs(false, army => army.Food = -1000f, "hungry");
                GoesAs(false, army => army.IsCurrentlyAtSea = true, "at sea");
                GoesAs(false, army => (army.CurrentSettlement, place.IsUnderSiege) = (place, true), "besieged himself");
                place.IsUnderSiege = false;
                GoesAs(false, army => (army.DefaultBehavior, army.TargetSettlement, place.IsUnderRaid) = (AiBehavior.DefendSettlement, place, true), "saves a village");
                place.IsUnderRaid = false;
                GoesAs(false, army => army.Army = null, "no army");
                GoesAs(false, army => army.Army.Cohesion = 34f, "his army would fall apart on the way");
                GoesAs(true, army => army.Army.Cohesion = 36f, "his army just holds together");
                GoesAs(false, army => army.ActualClan = army.LeaderHero.Clan = Clan.PlayerClan, "your clan");
            }

            ModSettings.FightArmies = false;
            GoesAs(false, _ => { }, "switched off");
        });

        Run("hunt: courage and friends decide about the odds", () =>
        {
            Near(1.2f, HuntRules.NeededRatio(0, false), "ordinary");
            Near(1.05f, HuntRules.NeededRatio(2, false), "brave: never below what the game wants for an attack");
            Near(1.62f, HuntRules.NeededRatio(-2, false), "coward");
            Near(1.08f, HuntRules.NeededRatio(0, true), "under way");
            Near(1f, HuntRules.NeededRatio(2, true), "brave, under way");

            GoesAs(false, army => army.LeaderHero.Valor = -1, "4 to 3 is too little for a coward");
            GoesAs(false, army => SetMen(army, 50), "350 against 300");
            GoesAs(true, army => (army.LeaderHero.Valor, army.MemberRoster) = (1, Men(50)), "350 against 300, brave");
            GoesAs(false, army => { SetMen(army, 50); At(new CampaignVec2(5f, 0f)); }, "a friend near him comes too late");
            GoesAs(true, army => { SetMen(army, 50); At(new CampaignVec2(25f, 0f)); }, "with a friend near the enemy");
            GoesAs(false, army => { SetMen(army, 50); At(new CampaignVec2(25f, 0f)).BesiegedSettlement = Fort("Castle"); }, "the friend is busy");
            GoesAs(true, army => { SetMen(army, 50); MobileParty.MainParty = At(new CampaignVec2(25f, 0f)); }, "the friend is you: you count like everybody");
            GoesAs(true, army =>
            {
                SetMen(army, 50);
                MobileParty.MainParty = ArmyOf(At(new CampaignVec2(25f, 0f)), At(new CampaignVec2(25f, 0f)));
            }, "the friend is in your army");
        });

        Run("hunt: the closest one first, and he does not change it", () =>
        {
            MobileParty army = Hunters(), far = Foes(30f), close = Foes(-20f);
            Think(army, Patrol(Town("Town"), 1f));
            Hunting(army, close, "the closest");
            far.Position = new CampaignVec2(12f, 0f);
            Wait(3);
            Think(army, Patrol(Town("Town"), 1f));
            Hunting(army, close, "still the same");
        });

        Run("hunt: he gives up, and then he rests", () =>
        {
            void Ends(Action<MobileParty> change, HuntBar why, bool rests, double hours = 3)
            {
                ClearHunt();
                ModSettings.FightArmies = true;
                Settlement castle = Fort("Castle");
                MobileParty army = Hunters(), foes = Foes(20f);
                Think(army, Siege(castle, 5f));
                Hunting(army, foes, $"{why}: before");
                change(foes);
                Wait(hours);
                Think(army, Siege(castle, 5f));
                Is(army, AiBehavior.BesiegeSettlement, castle);
                Logged($"| {why} | after");
                ModSettings.FightArmies = true;
                foes.Army = null;
                ClearFoes();
                MobileParty next = Foes(20f);
                Wait(3);
                Think(army, Siege(castle, 5f));
                True((army.TargetParty == next) != rests, $"{why}: {(rests ? "goes after the next one at once" : "rests")}");
                if (!rests) return;
                Wait(24);
                Think(army, Siege(castle, 5f));
                Hunting(army, next, $"{why}: a day later");
            }

            Ends(foes => foes.CurrentSettlement = Fort("Theirs"), HuntBar.Hidden, rests: true);
            Ends(foes => SetMen(foes, 200), HuntBar.TooStrong, rests: true);
            Ends(foes => foes.Position = new CampaignVec2(65f, 0f), HuntBar.TooFar, rests: true);
            Ends(foes => foes.Speed = 3.2f, HuntBar.TooFast, rests: true);
            Ends(_ => { }, HuntBar.TookTooLong, rests: true, hours: 24);
            Ends(foes => foes.Army = null, HuntBar.Gone, rests: false);
            Ends(_ => ModSettings.FightArmies = false, HuntBar.SwitchedOff, rests: false);
        });

        Run("hunt: a long battle that he wins is no chase in vain", () =>
        {
            Settlement castle = Fort("Castle");
            MobileParty army = Hunters(), foes = Foes(20f);
            Think(army, Siege(castle, 5f));
            Hunting(army, foes, "before");
            Wait(33);
            foes.Army = null;
            ClearFoes();
            MobileParty next = Foes(20f);
            Think(army, Siege(castle, 5f));
            Logged("| Gone | after 33 h");
            Hunting(army, next, "no rest after a victory");
        });

        Run("hunt: the log says why he leaves an army close by alone, once a day", () =>
        {
            MobileParty army = Hunters(), foes = Foes(20f);
            foes.Speed = 3f;
            int Lines() => CampaignAIOverhaul.Diagnostics.CaiLog.Lines.Count(l => l.Contains("alone | TooFast"));
            Think(army, Patrol(Town("Town"), 1f));
            Wait(3);
            Think(army, Patrol(Town("Town"), 1f));
            Equal(1, Lines(), "the same day");
            foes.Speed = 2f;
            army.BesiegedSettlement = Fort("Castle");
            Wait(3);
            Think(army, Patrol(Town("Town"), 1f));
            Logged("alone | NeededElsewhere");
            army.BesiegedSettlement = null;
            army.Army.Cohesion = 31f;
            Wait(3);
            Think(army, Patrol(Town("Town"), 1f));
            Logged("alone | FallingApart");
            _keeper.DailyTick();
            Logged("close by but left alone: TooFast 1, FallingApart 1, NeededElsewhere 1");
        });

        Run("hunt: he stops before his army falls apart", () =>
        {
            MobileParty army = Hunters(), foes = Foes(20f);
            army.Army.Cohesion = 36f;
            Think(army, Patrol(Town("Town"), 1f));
            Hunting(army, foes, "before");
            Wait(12);
            army.Army.Cohesion = 33.5f;
            Think(army, Patrol(Town("Town"), 1f));
            Hunting(army, foes, "enough for the other half of the day");
            army.Army.Cohesion = 32f;
            Think(army, Patrol(Town("Town"), 1f));
            True(army.DefaultBehavior == AiBehavior.PatrolAroundPoint, "stops");
            Logged("| FallingApart |");
        });

        Run("hunt: small changes do not turn him around", () =>
        {
            MobileParty army = Hunters(), foes = Foes(20f);
            Think(army, Patrol(Town("Town"), 1f));
            SetMen(foes, 160); // 400 against 360
            (foes.Speed, foes.Position) = (3f, new CampaignVec2(50f, 0f));
            Wait(3);
            Think(army, Patrol(Town("Town"), 1f));
            Hunting(army, foes, "a bit stronger, faster and farther away");
        });

        Run("hunt: a besieged place comes first", () =>
        {
            MobileParty army = Hunters(), foes = Foes(20f);
            Think(army, Patrol(Town("Town"), 1f));
            Hunting(army, foes, "before");
            Settlement place = Fort("Place", Us);
            Besiege(place, Lord(Them));
            Wait(3);
            Think(army, Patrol(Town("Town"), 1f), Defend(place, 1.5f));
            Is(army, AiBehavior.DefendSettlement, place);
            True(PlanOf(army).Hunt == null, "the hunt is over");
            Logged("| NeededElsewhere |");
        });

        Run("hunt: not everybody goes after the same army", () =>
        {
            MobileParty foes = Foes(20f), first = Hunters(), second = Hunters(), third = Hunters();
            foreach (MobileParty army in new[] { first, second, third }) Think(army, Patrol(Town("Town"), 1f));
            Hunting(first, foes, "first");
            Hunting(second, foes, "second");
            True(third.TargetParty == null, "third: 800 against 300 are enough");
        });

        Run("hunt: when peace is close only for our own land", () =>
        {
            UseBellum();
            Bellum.Parleys.Add((Us, Them));
            Goes(false, _ => { }, "marches by");
            Settlement ours = Fort("Ours", Us);
            Goes(true, foes => (foes.DefaultBehavior, foes.TargetSettlement) = (AiBehavior.BesiegeSettlement, ours), "comes to our castle");
        });

        Run("hunt: the king's order comes first", () =>
        {
            UseBellum();
            MobileParty army = Hunters();
            Foes(20f);
            Think(army, Patrol(Town("Town"), 1f));
            Bellum.Orders.Add(army.Army);
            Wait(3);
            Think(army, Patrol(Town("Town"), 1f));
            True(PlanOf(army).Hunt == null && army.DefaultBehavior == AiBehavior.PatrolAroundPoint, "the order of the other mod");
        });

        Run("hunt: the score is always enough for the game to follow it", () =>
        {
            MobileParty army = Hunters(), foes = Foes(20f);
            PartyThinkParams think = new();
            _keeper.AiHourlyTick(army, think);
            True(think.AIBehaviorScores.Count == 1 && think.AIBehaviorScores[0].Item2 >= 1f, "nothing else to do: he would disband his army");

            think = new PartyThinkParams();
            think.AddBehaviorScore(Chase(foes, 0.01f));
            think.AddBehaviorScore(Siege(Fort("Castle"), 0.5f));
            _keeper.AiHourlyTick(army, think);
            True(think.AIBehaviorScores.Count == 2 && think.AIBehaviorScores[0].Item2 >= 1f, "the game's own offer is used");
        });

        Run("hunt: battles of two armies in the log", () =>
        {
            MobileParty army = Hunters(), foes = Foes(20f), other = Foes(90f);
            Think(army, Patrol(Town("Town"), 1f));
            _keeper.OnMapEventStarted(new MapEvent(), army.Party, foes.Party);
            _keeper.OnMapEventStarted(new MapEvent(), other.Party, army.Party);
            _keeper.OnMapEventStarted(new MapEvent(), Lord().Party, foes.Party);
            _keeper.OnMapEventStarted(new MapEvent { MapEventSettlement = Village("Village") }, army.Party, foes.Party);
            _keeper.DailyTick();
            Logged("fight armies: on | so far battles of two armies 2, 1 after a hunt | hunts begun 1, now 1, ended: none");
        });
    }

    private static void Hunting(MobileParty army, MobileParty foes, string what) =>
        True(army.DefaultBehavior == AiBehavior.GoAroundParty && army.TargetParty == foes, $"{what}: got {army.DefaultBehavior} {army.TargetSettlement?.Name}");

    private static void Goes(bool expected, Action<MobileParty> change, string what) => GoesAs(expected, _ => { }, what, change);

    // 400 men against 300, 20 away from each other.
    private static void GoesAs(bool expected, Action<MobileParty> change, string what, Action<MobileParty> changeFoes = null)
    {
        ClearHunt();
        MobileParty army = Hunters(), foes = Foes(20f);
        change(army);
        changeFoes?.Invoke(foes);
        Think(army, Patrol(Town("Town"), 1f));
        True((army.TargetParty == foes) == expected, $"{what}: {(expected ? "stays away" : "goes")}");
    }

    private static MobileParty Hunters() => ArmyOf(Lord(), Lord(), Lord(), Lord());

    private static MobileParty Foes(float x)
    {
        MobileParty[] parties = { Lord(Them), Lord(Them), Lord(Them) };
        foreach (MobileParty party in parties) (party.Position, party.Speed) = (new CampaignVec2(x, 0f), 2f);
        MobileParty leader = ArmyOf(parties);
        ((MBList<Army>)Them.Armies).Add(leader.Army);
        return leader;
    }

    private static MobileParty Join(MobileParty friend, float x, Army army = null)
    {
        MobileParty party = Lord((Kingdom)friend.MapFaction);
        (party.Position, party.Army) = (new CampaignVec2(x - 15f, 0f), army);
        return party;
    }

    private static MobileParty At(CampaignVec2 position)
    {
        MobileParty party = Lord();
        party.Position = position;
        return party;
    }

    private static TaleWorlds.CampaignSystem.Roster.TroopRoster Men(int men)
    {
        TaleWorlds.CampaignSystem.Roster.TroopRoster roster = new();
        roster.AddToCounts(Recruit, men);
        return roster;
    }

    private static void ClearHunt()
    {
        ((MBList<WarPartyComponent>)Us.WarPartyComponents).Clear();
        ClearFoes();
    }

    private static void ClearFoes()
    {
        ((MBList<WarPartyComponent>)Them.WarPartyComponents).Clear();
        ((MBList<Army>)Them.Armies).Clear();
    }

    private static void ResetPart16()
    {
        ModSettings.FightArmies = true;
        MobileParty.MainParty = null;
        ClearHunt();
    }
}
