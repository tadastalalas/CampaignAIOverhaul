// Stand-ins for the game types the mod uses: same names and members, no game logic.
// Exception: food, pay and rosters follow the formulas of game 1.5.7 (without perks, policies and issues), the tests depend on them.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace TaleWorlds.Library
{
    public class MBReadOnlyList<T> : List<T> { }

    public class MBList<T> : MBReadOnlyList<T> { }

    public struct Vec2
    {
        public float x, y;
        public Vec2(float a, float b) => (x, y) = (a, b);
        public float LengthSquared => x * x + y * y;
        public float Length => MathF.Sqrt(LengthSquared);
        public float Distance(Vec2 v) => (this - v).Length;
        public float DotProduct(Vec2 v) => x * v.x + y * v.y;
        public Vec2 RightVec() => new(y, -x);
        public Vec2 LeftVec() => new(-y, x);
        public float Normalize()
        {
            float length = Length;
            (x, y) = length > 1E-05f ? (x / length, y / length) : (0f, 1f);
            return length;
        }

        public Vec2 Normalized()
        {
            Vec2 copy = this;
            copy.Normalize();
            return copy;
        }

        public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.x + b.x, a.y + b.y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.x - b.x, a.y - b.y);
        public static Vec2 operator *(Vec2 a, float f) => new(a.x * f, a.y * f);
    }

    public static class MBMath
    {
        public static float Map(float input, float inputMinimum, float inputMaximum, float outputMinimum, float outputMaximum) =>
            (Math.Clamp(input, inputMinimum, inputMaximum) - inputMinimum) * (outputMaximum - outputMinimum) / (inputMaximum - inputMinimum) + outputMinimum;
    }
}

namespace TaleWorlds.Core
{
    public enum BattleSideEnum { None = -1, Defender, Attacker }
    public enum BattleEnvironment { Land, Naval, Any }

    public static class MBRandom
    {
        // Only for the test: the same dice in every run, or one fixed number.
        public static Random Dice = new(1);
        public static float? Fixed;
        public static float RandomFloat => Fixed ?? (float)Dice.NextDouble();
        public static int RandomInt(int maxValue) => Dice.Next(maxValue);
        public static int RandomInt(int minValue, int maxValue) => Dice.Next(minValue, maxValue);
    }

    public class ItemObject { public bool IsFood; public float Weight = 10f; }
    public static class DefaultItems { public static readonly ItemObject Grain = new() { IsFood = true }; }
    public readonly struct EquipmentElement(ItemObject item) { public ItemObject Item { get; } = item; }
    public struct ItemRosterElement { public EquipmentElement EquipmentElement; public int Amount; }

    public class SiegeEngineType { }

    public static class DefaultSiegeEngineTypes
    {
        public static readonly SiegeEngineType Ram = new(), ImprovedRam = new(), SiegeTower = new(), Trebuchet = new(), Onager = new(), Ballista = new(), FireOnager = new(), FireBallista = new();
    }

    public abstract class MBGameModel<T> where T : MBGameModel<T>
    {
        protected T BaseModel { get; private set; }
        public void Initialize(T baseModel) => BaseModel = baseModel;
    }
}

namespace TaleWorlds.CampaignSystem.CharacterDevelopment
{
    public class TraitObject { }

    public static class DefaultTraits
    {
        public static TraitObject Calculating { get; } = new();
        public static TraitObject Valor { get; } = new();
        public static TraitObject Honor { get; } = new();
        public static TraitObject Mercy { get; } = new();
        public static TraitObject Generosity { get; } = new();
    }

    public class SkillEffect { }
    public class PerkObject { }
    public static class DefaultSkillEffects { public static readonly SkillEffect TacticsTroopSacrificeReduction = new(); }
    public static class DefaultPerks { public static class Tactics { public static readonly PerkObject Improviser = new(); } }
}

namespace TaleWorlds.Localization
{
    public class TextObject
    {
        private readonly string _value;
        public TextObject(string value = "") => _value = value;
        public override string ToString() => _value;
    }

    public static class MBTextManager
    {
        public static readonly Dictionary<string, string> Variables = new();
        public static void SetTextVariable(string variableName, string text, bool sendClients = false) => Variables[variableName] = text;
    }
}

namespace TaleWorlds.CampaignSystem.TournamentGames
{
    public class TournamentGame
    {
        public Settlements.Town Town;
        public CampaignTime CreationTime = CampaignTime.Now;
        public int RemoveTournamentAfterDays = 15;
    }

    public class TournamentManager
    {
        public readonly List<TournamentGame> Games = new();
        public TournamentGame GetTournamentGame(Settlements.Town town) => Games.Find(game => game.Town == town);
    }
}

namespace TaleWorlds.CampaignSystem.Map
{
    public interface IMapPoint { }
}

namespace TaleWorlds.CampaignSystem.MapEvents
{
    public class MapEvent
    {
        public enum PowerCalculationContext { PlainBattle, SeaBattle, Siege }
        public enum BattleTypes { None, FieldBattle, Siege }
        public Settlements.Settlement MapEventSettlement;
        public bool IsSiegeAssault, IsSiegeOutside, IsSallyOut, IsBlockade, IsBlockadeSallyOut, IsFinalized, IsRaid;
        public Core.BattleSideEnum WinningSide = Core.BattleSideEnum.None;
        public MapEventSide AttackerSide, DefenderSide = new();
        public bool IsPlayerMapEvent;
    }

    public class MapEventSide { public Party.PartyBase LeaderParty; internal bool IsSurrendered; }
}

namespace TaleWorlds.CampaignSystem.Siege
{
    public class BesiegerCamp
    {
        public SiegeEvent SiegeEvent;
        public Party.MobileParty LeaderParty;
        public IFaction MapFaction => LeaderParty?.MapFaction;
        public readonly List<Party.MobileParty> Parties = new();

        public Party.PartyBase GetNextInvolvedPartyForEventType(ref int partyIndex, MapEvents.MapEvent.BattleTypes mapEventType = MapEvents.MapEvent.BattleTypes.Siege) =>
            ++partyIndex < Parties.Count ? Parties[partyIndex].Party : null;
    }

    public class SiegeStrategy { public string StringId; }

    public static class DefaultSiegeStrategies
    {
        public static readonly SiegeStrategy Custom = new() { StringId = "custom" }, PreserveStrength = new() { StringId = "preserve" },
            PrepareAgainstAssault = new() { StringId = "assault" }, CounterBombardment = new() { StringId = "bombardment" };
        public static IEnumerable<SiegeStrategy> AllDefenderStrategies => [PrepareAgainstAssault, CounterBombardment, PreserveStrength, Custom];
    }

    public class SiegeEvent
    {
        public BesiegerCamp BesiegerCamp = new();
        public Settlements.Settlement BesiegedSettlement;
        public CampaignTime SiegeStartTime = CampaignTime.Now;
        public bool IsBlockadeActive;

        // Only for the test: the game's event at the end of a siege.
        public static Action<SiegeEvent> Ended;

        public class SiegeEngineConstructionProgress { public Core.SiegeEngineType SiegeEngine; public bool IsConstructed; }

        public class SiegeEnginesContainer
        {
            public readonly List<SiegeEngineConstructionProgress> Engines = new();
            public IEnumerable<SiegeEngineConstructionProgress> AllSiegeEngines() => Engines;
        }

        public class SiegeEventSide { public readonly SiegeEnginesContainer SiegeEngines = new(); }

        private readonly SiegeEventSide _attackers = new();
        public SiegeEventSide GetSiegeEventSide(Core.BattleSideEnum side) => _attackers;
    }
}

namespace TaleWorlds.CampaignSystem.Roster
{
    public class TroopRoster
    {
        private readonly List<(CharacterObject Troop, int Number, int Wounded)> _troops = new();
        public static TroopRoster CreateDummyTroopRoster() => new();
        public int Count => _troops.Count;
        public int TotalManCount => _troops.Sum(t => t.Number);
        public int TotalWounded => _troops.Sum(t => t.Wounded);
        public int TotalRegulars => _troops.Where(t => !t.Troop.IsHero).Sum(t => t.Number);
        public int TotalWoundedRegulars => _troops.Where(t => !t.Troop.IsHero).Sum(t => t.Wounded);
        public CharacterObject GetCharacterAtIndex(int index) => _troops[index].Troop;
        public int GetElementNumber(int index) => _troops[index].Number;
        public int GetElementWoundedNumber(int index) => _troops[index].Wounded;
        public int NumberOf(CharacterObject troop) => _troops.Where(t => t.Troop == troop).Sum(t => t.Number);

        public int AddToCounts(CharacterObject troop, int count, bool insertAtFront = false, int woundedCount = 0)
        {
            int index = _troops.FindIndex(t => t.Troop == troop);
            int number = count + (index < 0 ? 0 : _troops[index].Number);
            int wounded = woundedCount + (index < 0 ? 0 : _troops[index].Wounded);
            if (number < 0 || wounded < 0 || wounded > number) throw new InvalidOperationException($"{troop.Name}: {number} men, {wounded} wounded");
            if (index < 0) _troops.Add((troop, number, wounded));
            else if (number == 0) _troops.RemoveAt(index);
            else _troops[index] = (troop, number, wounded);
            return index;
        }

        // The game takes healthy and wounded ones, one by one. Here the healthy ones of the first troops.
        public void RemoveNumberOfNonHeroTroopsRandomly(int numberOfMen)
        {
            for (int i = _troops.Count - 1; i >= 0 && numberOfMen > 0; i--)
            {
                (CharacterObject troop, int number, int wounded) = _troops[i];
                int gone = troop.IsHero ? 0 : Math.Min(numberOfMen, number - wounded);
                numberOfMen -= gone;
                if (gone > 0) AddToCounts(troop, -gone);
            }
        }
    }

    // As in the game: the last element takes the place of one that is used up.
    public class ItemRoster
    {
        private readonly List<Core.ItemRosterElement> _items = new();
        public int Count => _items.Count;
        public int TotalFood => _items.Where(i => i.EquipmentElement.Item.IsFood).Sum(i => i.Amount);
        public int GetItemNumber(Core.ItemObject item) => _items.Where(i => i.EquipmentElement.Item == item).Sum(i => i.Amount);
        public Core.ItemRosterElement GetElementCopyAtIndex(int index) => _items[index];
        public int AddToCounts(Core.ItemObject item, int number) => AddToCounts(new Core.EquipmentElement(item), number);

        public int AddToCounts(Core.EquipmentElement element, int number)
        {
            int index = _items.FindIndex(i => i.EquipmentElement.Item == element.Item);
            if (index < 0)
            {
                _items.Add(new Core.ItemRosterElement { EquipmentElement = element, Amount = number });
                return _items.Count - 1;
            }

            _items[index] = new Core.ItemRosterElement { EquipmentElement = element, Amount = _items[index].Amount + number };
            if (_items[index].Amount > 0) return index;
            _items[index] = _items[^1];
            _items.RemoveAt(_items.Count - 1);
            return -1;
        }
    }
}

namespace TaleWorlds.CampaignSystem.Settlements
{
    using TaleWorlds.CampaignSystem.Party;
    using TaleWorlds.Library;

    public class Village
    {
        public static MBReadOnlyList<Village> All = new MBList<Village>();
        public enum VillageStates { Normal, BeingRaided, ForcedForVolunteers, ForcedForSupplies, Looted }
        public VillageStates VillageState;
        public Settlement Settlement, Bound;
        public float Hearth = 300f;
        public int GetHearthLevel() => Hearth < 200f ? 0 : Hearth < 600f ? 1 : 2;
    }

    public class Town
    {
        public Settlement Settlement;
        public float Prosperity = 1000f, Security = 50f, FoodStocks = 100f, FoodChange, SoldFood;
        public float FoodChangeWithoutMarketStocks => FoodChange - SoldFood;
        public int WallLevel = 1;
        public int GetWallLevel() => WallLevel;
        public MobileParty GarrisonParty;
        public readonly List<Village> Villages = new();
        public bool IsTown => Settlement.IsTown;
        public Clan OwnerClan => Settlement.OwnerClan;
        public CultureObject Culture => Settlement.Culture;

        // Only for the test: the towns and castles next to it.
        public readonly MBList<Settlement> Neighbors = new();
        public MBReadOnlyList<Settlement> GetNeighborFortifications(MobileParty.NavigationType navigationType) => Neighbors;
    }

    public class Settlement : Map.IMapPoint
    {
        public Settlement() => Party = new PartyBase { Settlement = this };
        public static MBReadOnlyList<Settlement> All = new MBList<Settlement>();
        public MBReadOnlyList<Hero> Notables = new MBList<Hero>();
        public bool IsRaided => IsVillage && Village.VillageState == Village.VillageStates.Looted;
        public readonly PartyBase Party;
        public readonly Roster.ItemRoster ItemRoster = new();
        public CampaignVec2 GatePosition, PortPosition, Position;
        public bool HasPort;
        public string Name;
        public string StringId => Name;
        public float SettlementTotalWallHitPoints = 1000f;
        public MBReadOnlyList<Hero> HeroesWithoutParty = new MBList<Hero>();
        public bool IsVillage, IsFortification, IsCastle, IsUnderRaid;
        public Village Village = new();
        public Town Town;
        public Clan OwnerClan;
        public CultureObject Culture;
        public IFaction MapFaction;
        public MobileParty LastAttackerParty;
        public Siege.SiegeStrategy SiegeStrategy;
        public void SetSiegeStrategy(Siege.SiegeStrategy strategy) => SiegeStrategy = strategy;
        public Siege.SiegeEvent SiegeEvent;
        public MBReadOnlyList<MobileParty> Parties = new MBList<MobileParty>();
        public float Distance = 40f, Worth = 100f;
        public float GetSettlementValueForFaction(IFaction faction) => Worth;
        public bool IsTown => Town != null && !IsCastle;
        public bool IsStarving => Town != null && Town.FoodStocks <= 0f;
        public bool IsUnderSiege { get => SiegeEvent != null; set => SiegeEvent = value ? new Siege.SiegeEvent { BesiegedSettlement = this } : null; }
        public override string ToString() => Name;
    }
}

namespace TaleWorlds.CampaignSystem.Party
{
    using TaleWorlds.CampaignSystem.MapEvents;
    using TaleWorlds.CampaignSystem.Roster;
    using TaleWorlds.CampaignSystem.Settlements;
    using TaleWorlds.Library;

    public enum AiBehavior
    {
        Hold, None, GoToSettlement, AssaultSettlement, RaidSettlement, BesiegeSettlement, EngageParty, JoinParty, GoAroundParty,
        GoToPoint, FleeToPoint, FleeToGate, FleeToParty, PatrolAroundPoint, EscortParty, DefendSettlement, DoOperation,
        MoveToNearestLandOrPort, NumAiBehaviors
    }

    public class PartyBase
    {
        public MobileParty MobileParty;
        public Settlement Settlement;
        public Hero LeaderHero => MobileParty?.LeaderHero;
        public MapEvent MapEvent => MobileParty != null ? MobileParty.MapEvent : PlaceEvent;
        public MapEvent PlaceEvent; // only for the test: the battle at a settlement
        public IFaction MapFaction => MobileParty?.MapFaction ?? Settlement?.MapFaction;
        public int PartySizeLimit = 120;
        public int NumberOfAllMembers => MobileParty.MemberRoster.TotalManCount;
        public float EstimatedStrength => NumberOfHealthyMembers;
        public float CalculateCurrentStrength() => EstimatedStrength;
        public bool IsStarving;
        public float GetCustomStrength(Core.BattleSideEnum side, MapEvent.PowerCalculationContext context) => EstimatedStrength;
        public int NumberOfHealthyMembers => MobileParty.MemberRoster.TotalManCount - MobileParty.MemberRoster.TotalWounded;
    }

    public struct PartyTemplateStack { public CharacterObject Character; public int MinValue, MaxValue; }
    public class PartyTemplateObject { public MBList<PartyTemplateStack> Stacks = new(); }

    public class MobilePartyAi
    {
        public bool IsDisabled, DoNotMakeNewDecisions, RethinkAtNextHourlyTick;
        public float AttackInitiative = 1f;
        public void SetInitiative(float attackInitiative, float avoidInitiative, float hoursUntilReset) => AttackInitiative = attackInitiative;
    }

    public class MobileParty : Map.IMapPoint
    {
        [Flags] public enum NavigationType { None = 0, Default = 1, Naval = 2, All = 3 }

        public MobileParty()
        {
            Party = new PartyBase { MobileParty = this };
            MemberRoster.AddToCounts(CharacterObject.Recruit, 100);
        }

        public readonly PartyBase Party;
        public readonly MobilePartyAi Ai = new();

        // Only for the test: his way to every place is this much longer. His lord pays for this many men.
        public float ExtraWay;
        public static MobileParty MainParty;
        public bool IsMainParty => this == MainParty;
        public bool IsVillager, IsCaravan;
        public TaleWorlds.Core.BattleEnvironment CurrentBattleEnvironment => TaleWorlds.Core.BattleEnvironment.Land;
        public readonly ItemRoster ItemRoster = new();
        public int PayableMen = int.MaxValue;
        public bool IsLordParty = true, IsGarrison, IsMilitia, IsDisbanding, IsCurrentlyUsedByAQuest, IsCurrentlyAtSea, IsTargetingPort, ShouldBeIgnored, IsActive = true;
        public float Aggressiveness = 1f;
        public Hero LeaderHero, Owner;
        public int PaymentLimit = 10000, InventoryCapacity = 170;
        public int PartyTradeGold => LeaderHero.Gold;
        public void SetWagePaymentLimit(int newLimit) => PaymentLimit = newLimit;
        public bool IsWageLimitExceeded() => PaymentLimit != 10000 && PaymentLimit < TotalWage;
        public int GetAvailableWageBudget() => PaymentLimit - TotalWage - 5;
        public Clan ActualClan;
        public Army Army;
        public IFaction MapFaction;
        public string Name = "party", StringId = "party";
        public PartyComponents.PartyComponent PartyComponent;
        public PartyComponents.PatrolPartyComponent PatrolPartyComponent => PartyComponent as PartyComponents.PatrolPartyComponent;
        public bool IsPatrolParty => PatrolPartyComponent != null;
        public bool IsTransitionInProgress;
        public Settlement HomeSettlement;
        public bool IsBandit;
        public AiBehavior DefaultBehavior = AiBehavior.Hold, ShortTermBehavior = AiBehavior.Hold;
        public MobileParty ShortTermTargetParty;
        public static bool IsFleeBehavior(AiBehavior behavior) => behavior is AiBehavior.FleeToPoint or AiBehavior.FleeToGate or AiBehavior.FleeToParty;
        public Settlement TargetSettlement, CurrentSettlement;
        public MobileParty TargetParty;
        public CampaignVec2 Position, AiBehaviorTarget, TargetPosition;
        private Settlement _besieged;
        private Siege.BesiegerCamp _camp;

        // Settable without a camp, for the tests that only need to know where he stands.
        public Settlement BesiegedSettlement { get => _camp?.SiegeEvent.BesiegedSettlement ?? _besieged; set => _besieged = value; }
        public Siege.SiegeEvent SiegeEvent => _camp?.SiegeEvent;

        // Whoever leaves the camp loses his order (BesiegerCamp.OnPartyLeftSiege), and the parties of his army leave with him.
        public Siege.BesiegerCamp BesiegerCamp
        {
            get => _camp;
            set
            {
                if (_camp == value) return;
                if (_camp != null)
                {
                    _camp.Parties.Remove(this);
                    DefaultBehavior = AiBehavior.Hold;
                    TargetSettlement = null;
                    if (_camp.Parties.Count == 0)
                    {
                        Siege.SiegeEvent.Ended(_camp.SiegeEvent);
                        _camp.SiegeEvent.BesiegedSettlement.SiegeEvent = null;
                    }
                }

                _camp = value;
                _camp?.Parties.Add(this);
                foreach (MobileParty party in AttachedParties) party.BesiegerCamp = value;
            }
        }

        public MapEvent MapEvent;
        public NavigationType DesiredAiNavigationType, NavigationCapability = NavigationType.Default;
        private float _food = 100f;
        public float Food { get => _food + ItemRoster.TotalFood; set => _food = value; }
        public float FoodChange = -5f;
        public float Speed = 3f;
        public float LastCalculatedBaseSpeed => Speed;
        public TroopRoster MemberRoster = new();
        public MBReadOnlyList<MobileParty> AttachedParties = new MBList<MobileParty>();
        public MobileParty AttachedTo => Army != null && Army.LeaderParty != this && Army.LeaderParty.AttachedParties.Contains(this) ? Army.LeaderParty : null;

        public Settlement ShortTermTargetSettlement;
        public void RecalculateShortTermBehavior() => ShortTermTargetSettlement = DefaultBehavior is AiBehavior.DefendSettlement or AiBehavior.GoToSettlement ? TargetSettlement : null;

        public void SetMoveGoToSettlement(Settlement settlement, NavigationType navigationType, bool isTargetingThePort) =>
            (DefaultBehavior, TargetSettlement, DesiredAiNavigationType, IsTargetingPort) = (AiBehavior.GoToSettlement, settlement, navigationType, isTargetingThePort);

        public void SetMoveModeHold()
        {
            DefaultBehavior = AiBehavior.Hold;
            TargetSettlement = null;
        }

        public int TotalWage
        {
            get
            {
                int wage = 0;
                for (int i = 0; i < MemberRoster.Count; i++) wage += MemberRoster.GetElementNumber(i) * MemberRoster.GetCharacterAtIndex(i).TroopWage;
                return wage;
            }
        }

        public float ExtraLandStrength; // the game rates him differently here than in EstimatedStrength
        public float GetTotalLandStrengthWithFollowers() => ExtraLandStrength + Party.EstimatedStrength + AttachedParties.Sum(p => p.Party.EstimatedStrength);
    }
}

namespace TaleWorlds.CampaignSystem.Party.PartyComponents
{
    public abstract class PartyComponent { }
    public class PatrolPartyComponent : PartyComponent { public bool IsNaval; }
    public class WarPartyComponent { public MobileParty MobileParty; }
}

namespace TaleWorlds.CampaignSystem.ComponentInterfaces
{
    using TaleWorlds.CampaignSystem.MapEvents;
    using TaleWorlds.CampaignSystem.Party;
    using TaleWorlds.CampaignSystem.Settlements;
    using TaleWorlds.Core;

    public class PartyWageModel
    {
        public int Price = 20;
        public ExplainedNumber GetTroopRecruitmentCost(CharacterObject troop, Hero buyerHero, bool withoutItemCost = false) => new(Price);
        public int GetCharacterWage(CharacterObject character) => character.TroopWage;
    }

    public class VolunteerModel
    {
        public int SlotsOpen = 6;
        public int MaximumIndexHeroCanRecruitFromHero(Hero buyerHero, Hero sellerHero, int useValueAsRelation = -101) => SlotsOpen;
    }

    public abstract class SettlementFoodModel : MBGameModel<SettlementFoodModel>
    {
        public abstract int NumberOfProsperityToEatOneFood { get; }
        public abstract int NumberOfMenOnGarrisonToEatOneFood { get; }
        public abstract ExplainedNumber CalculateTownFoodStocksChange(Town town, bool includeMarketStocks = true, bool includeDescriptions = false);
        protected float Eaten(Town town) => town.Prosperity / NumberOfProsperityToEatOneFood + (town.GarrisonParty?.MemberRoster.TotalManCount ?? 0) / (float)NumberOfMenOnGarrisonToEatOneFood;
    }

    // The unmodded game: land and villages bring food every day, but not during a siege.
    public class DefaultSettlementFoodModel : SettlementFoodModel
    {
        public override int NumberOfProsperityToEatOneFood => 40;
        public override int NumberOfMenOnGarrisonToEatOneFood => 20;

        public override ExplainedNumber CalculateTownFoodStocksChange(Town town, bool includeMarketStocks = true, bool includeDescriptions = false)
        {
            float income = 0f;
            if (!town.Settlement.IsUnderSiege)
            {
                income = town.Settlement.IsTown ? 15f : 10f;
                foreach (Village village in town.Villages) income += village.VillageState == Village.VillageStates.Normal ? (village.GetHearthLevel() + 1) * 6f : 0f;
            }

            return new ExplainedNumber(income - Eaten(town));
        }
    }

    // The mod Harvest and Production with its default options: food comes in deliveries that raise the stock and are not in this number.
    // PolicyFood: the policy Hunting Rights. EatingFactor: its setting "SettlementFoodConsumptionMultiplier".
    public class DeliveredFoodModel : SettlementFoodModel
    {
        public float PolicyFood, EatingFactor = 1f, SpoilingShare = 0.03f;
        public override int NumberOfProsperityToEatOneFood => 80;
        public override int NumberOfMenOnGarrisonToEatOneFood => 40;

        public override ExplainedNumber CalculateTownFoodStocksChange(Town town, bool includeMarketStocks = true, bool includeDescriptions = false) =>
            new(PolicyFood - Eaten(town) * EatingFactor - town.FoodStocks * SpoilingShare);
    }

    public class PartySizeLimitModel
    {
        public int GarrisonRoom = 290;
        public ExplainedNumber CalculateGarrisonPartySizeLimit(Settlement settlement, bool includeDescriptions = false) => new(GarrisonRoom);
    }

    public class MobilePartyAIModel
    {
        public bool IsAttackAllowed = true;
        public float SettlementDefendingWaitingPositionRadius => 2.4f;
        public bool ShouldConsiderAttacking(MobileParty party, MobileParty targetParty) => IsAttackAllowed;
    }

    public class SiegeEventModel
    {
        // DefaultSiegeEventModel 334: preserving strength and custom never win, the others by chance.
        public float GetSiegeStrategyScore(Siege.SiegeEvent siege, Core.BattleSideEnum side, Siege.SiegeStrategy strategy) =>
            strategy == Siege.DefaultSiegeStrategies.PreserveStrength ? -9000f : strategy == Siege.DefaultSiegeStrategies.Custom ? -100f : Core.MBRandom.RandomFloat;
    }

    public class EncounterModel
    {
        public float GetEncounterJoiningRadius => 3f;

        // Only for the test: who leads the defense.
        public Hero DefenseLeader;
        public Hero GetLeaderOfSiegeEvent(Siege.SiegeEvent siegeEvent, Core.BattleSideEnum side) => DefenseLeader;
        public float NeededMaximumLandDistanceForEncounteringMobileParty = 0.5f, NeededMaximumNavalDistanceForEncounteringMobileParty = 0f;
    }

    // DefaultCombatSimulationModel 168-236, walls that stand.
    public class CombatSimulationModel
    {
        public float GetSettlementAdvantage(Settlement settlement) => 4f + settlement.Town?.WallLevel ?? 1;
    }

    public class MilitaryPowerModel
    {
        public float GetTroopPower(CharacterObject troop, BattleSideEnum side, MapEvent.PowerCalculationContext context, float leaderModifier) => troop.TroopWage / 5f;
    }

    public abstract class ArmyManagementCalculationModel : MBGameModel<ArmyManagementCalculationModel>
    {
        public abstract float AIMobilePartySizeRatioToCallToArmy { get; }
        public abstract float PlayerMobilePartySizeRatioToCallToArmy { get; }
        public abstract float MinimumNeededFoodInDaysToCallToArmy { get; }
        public abstract float MaximumDistanceToCallToArmy { get; }
        public abstract int InfluenceValuePerGold { get; }
        public abstract int AverageCallToArmyCost { get; }
        public abstract int CohesionThresholdForDispersion { get; }
        public abstract float MaximumWaitTime { get; }
        public abstract bool CanPlayerCreateArmy(out Localization.TextObject disabledReason);
        public abstract int CalculatePartyInfluenceCost(MobileParty armyLeaderParty, MobileParty party);
        public abstract float DailyBeingAtArmyInfluenceAward(MobileParty armyMemberParty);
        public abstract bool CanLordCreateArmy(MobileParty leaderParty, out Library.MBList<MobileParty> possibleArmyMembers);
        public abstract int CalculateTotalInfluenceCost(Army army, float percentage);
        public abstract float GetPartySizeScore(MobileParty party);
        public abstract bool CheckPartyEligibility(MobileParty party, out Localization.TextObject explanation);
        public abstract int GetPartyRelation(Hero hero);
        public abstract ExplainedNumber CalculateDailyCohesionChange(Army army, bool includeDescriptions = false);
        public abstract int CalculateNewCohesion(Army army, PartyBase newParty, int calculatedCohesion, int sign);
        public abstract int GetCohesionBoostInfluenceCost(Army army, int percentageToBoost = 100);
    }

    public abstract class TargetScoreCalculatingModel : MBGameModel<TargetScoreCalculatingModel>
    {
        public abstract float TravelingToAssignmentFactor { get; }
        public abstract float BesiegingFactor { get; }
        public abstract float AssaultingTownFactor { get; }
        public abstract float RaidingFactor { get; }
        public abstract float DefendingFactor { get; }
        public abstract float GetDefensivePatrollingFactor(bool isNavalPatrolling);
        public abstract float GetOffensivePatrollingFactor(bool isNavalPatrolling);
        public abstract float CalculateDefensivePatrollingScoreForSettlement(Settlement settlement, bool isTargetingPort, MobileParty mobileParty);
        public abstract float CalculateOffensivePatrollingScoreForSettlement(Settlement settlement, bool isTargetingPort, MobileParty mobileParty);
        public abstract float CurrentObjectiveValue(MobileParty mobileParty);
        public abstract float GetTargetScoreForFaction(Settlement targetSettlement, Army.ArmyTypes missionType, MobileParty mobileParty, float ourStrength);
    }
}

namespace TaleWorlds.CampaignSystem.LogEntries
{
    using TaleWorlds.CampaignSystem.Settlements;
    using TaleWorlds.Library;

    public abstract class LogEntry { public CampaignTime GameTime; }
    public class SiegeAftermathLogEntry : LogEntry { public Settlement CapturedSettlement; }
    public class TakePrisonerLogEntry : LogEntry { public Hero Prisoner, CapturerHero; public Settlement CapturerSettlement; }
    public class EndCaptivityLogEntry : LogEntry { public Hero Prisoner; }
    public class VillageStateChangedLogEntry : LogEntry { public Village Village; public Village.VillageStates OldState, NewState; public Hero RaidLeader; }
    public class LogEntryHistory { public MBReadOnlyList<LogEntry> GameActionLogs = new MBList<LogEntry>(); }
}

namespace TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors
{
    // The game makes these offers for all attacked places of the faction.
    public class AiMilitaryBehavior
    {
        public static (AIBehaviorData, float)[] Offers = Array.Empty<(AIBehaviorData, float)>();
        public static int Asked;

        public void FindBestTargetAndItsValueForFaction(Army.ArmyTypes missionType, PartyThinkParams p, float ourStrength)
        {
            if (missionType != Army.ArmyTypes.Defender) throw new InvalidOperationException("only defense");
            Asked++;
            foreach ((AIBehaviorData, float) offer in Offers) p.AddBehaviorScore(offer);
        }
    }
}

namespace TaleWorlds.CampaignSystem.Actions
{
    public enum EndCaptivityDetail { Ransom, ReleasedAfterPeace, ReleasedAfterBattle, ReleasedAfterEscape, ReleasedByChoice, Death, ReleasedByCompensation }

    public static class ChangeOwnerOfSettlementAction
    {
        public enum ChangeOwnerOfSettlementDetail { Default, BySiege, ByBarter, ByLeaveFaction, ByKingDecision, ByGift, ByRebellion, ByClanDestruction }
    }

    public static class GainKingdomInfluenceAction
    {
        public static readonly Dictionary<Hero, float> Given = new();
        public static void ApplyForLeavingTroopToGarrison(Hero hero, float value) => Given[hero] = value + (Given.TryGetValue(hero, out float before) ? before : 0f);
    }

    public static class ChangeRelationAction
    {
        public static void ApplyRelationChangeBetweenHeroes(Hero hero, Hero gainedRelationWith, int relationChange, bool showQuickNotification = true) =>
            hero.Relations[gainedRelationWith] = gainedRelationWith.Relations[hero] = Campaign.Current.Models.DiplomacyModel.GetEffectiveRelation(hero, gainedRelationWith) + relationChange;
    }

    public static class GiveGoldAction
    {
        // As in the game: it takes only what he has.
        public static void ApplyBetweenCharacters(Hero giverHero, Hero recipientHero, int amount, bool disableNotification = false) => giverHero.Gold -= Math.Min(giverHero.Gold, amount);
    }

    public static class LeaveSettlementAction
    {
        public static void ApplyForParty(Party.MobileParty mobileParty)
        {
            mobileParty.CurrentSettlement.Parties.Remove(mobileParty);
            mobileParty.CurrentSettlement = null;
        }
    }

    public static class EnterSettlementAction
    {
        public static Action<Party.MobileParty, Settlements.Settlement> Entered;

        public static void ApplyForParty(Party.MobileParty mobileParty, Settlements.Settlement settlement)
        {
            mobileParty.CurrentSettlement = settlement;
            mobileParty.Position = settlement.GatePosition;
            settlement.Parties.Add(mobileParty);
            Entered(mobileParty, settlement);
        }
    }
}

namespace Helpers
{
    using TaleWorlds.CampaignSystem;
    using TaleWorlds.CampaignSystem.Party;
    using TaleWorlds.CampaignSystem.Settlements;

    public static class PartyBaseHelper
    {
        public static float FindPartySizeNormalLimit(MobileParty party) => Math.Max(0.1f, Math.Min(party.PayableMen, party.Party.PartySizeLimit) / (float)party.Party.PartySizeLimit);
    }

    // Without skills and perks.
    public static class SkillHelper
    {
        public static void AddSkillBonusForCharacter(TaleWorlds.CampaignSystem.CharacterDevelopment.SkillEffect effect, CharacterObject character, ref ExplainedNumber stat) { }
    }

    public static class PerkHelper
    {
        public static void AddPerkBonusForParty(TaleWorlds.CampaignSystem.CharacterDevelopment.PerkObject perk, MobileParty party, bool isPrimaryBonus, ref ExplainedNumber stat, TaleWorlds.Core.BattleEnvironment battleEnvironment = TaleWorlds.Core.BattleEnvironment.Any) { }
    }

    public static class DistanceHelper
    {
        // Only for the toy war: a real map.
        public static Func<MobileParty, Settlement, float> Way;

        // The straight line, longer by the extra way of the one who goes.
        public static float FindClosestDistanceFromMobilePartyToPoint(MobileParty fromMobileParty, CampaignVec2 point, MobileParty.NavigationType navCapabilities) => fromMobileParty.Position.Distance(point) + fromMobileParty.ExtraWay;

        public static float FindClosestDistanceFromMobilePartyToSettlement(MobileParty party, Settlement to, MobileParty.NavigationType capabilities) => Way?.Invoke(party, to) ?? to.Distance + party.ExtraWay;
    }

    public static class FactionHelper
    {
        public static float FindIdealGarrisonStrengthPerWalledCenter(Kingdom kingdom, Clan clan = null) => kingdom?.IdealGarrison ?? 0f;

        public static float OwnerClanEconomyEffectOnGarrisonSizeConstant(Clan clan)
        {
            float gold = clan?.Leader?.Gold ?? 60000f;
            if (gold > 160000f) return 1.5f + 0.5f * Math.Min(1f, (gold - 160000f) / 160000f);
            if (gold > 80000f) return 1f + 0.5f * Math.Min(1f, (gold - 80000f) / 80000f);
            return gold < 40000f ? 1f - 0.75f * (1f - gold / 40000f) : 1f;
        }

        public static float SettlementProsperityEffectOnGarrisonSizeConstant(Town town) => 2.2f * (0.1f + 0.9f * MathF.Sqrt(Math.Min(town.Prosperity, 5000f) / 5000f));

        public static float SettlementFoodPotentialEffectOnGarrisonSizeConstant(Settlement settlement) =>
            0.5f + 0.5f * Math.Min(50, settlement.Town.Villages.Sum(v => 5 * (v.Hearth < 200f ? 1 : v.Hearth < 600f ? 2 : 3))) / 50f;
    }
}

namespace TaleWorlds.CampaignSystem
{
    using TaleWorlds.CampaignSystem.Actions;
    using TaleWorlds.CampaignSystem.CharacterDevelopment;
    using TaleWorlds.CampaignSystem.ComponentInterfaces;
    using TaleWorlds.CampaignSystem.LogEntries;
    using TaleWorlds.CampaignSystem.Map;
    using TaleWorlds.CampaignSystem.Party;
    using TaleWorlds.CampaignSystem.Roster;
    using TaleWorlds.CampaignSystem.Settlements;
    using TaleWorlds.CampaignSystem.Siege;
    using TaleWorlds.Library;

    public readonly struct ExplainedNumber
    {
        public ExplainedNumber(float result) => ResultNumber = result;
        public float ResultNumber { get; }
        public int RoundedResultNumber => (int)Math.Round(ResultNumber);
    }

    public class CharacterObject
    {
        public static readonly CharacterObject Recruit = new() { Name = "recruit", TroopWage = 2, Tier = 1 };
        public string Name;
        public int TroopWage, Tier;
        public bool IsHero, IsRanged;
    }

    public class CultureObject { }

    public readonly struct CampaignVec2
    {
        private readonly float _x, _y;
        public CampaignVec2(float x, float y) => (_x, _y) = (x, y);
        public CampaignVec2(TaleWorlds.Library.Vec2 position, bool isOnLand) => (_x, _y) = (position.x, position.y);
        public float X => _x;
        public float Y => _y;
        public TaleWorlds.Library.Vec2 ToVec2() => new(_x, _y);
        public float Distance(CampaignVec2 other) => MathF.Sqrt((_x - other._x) * (_x - other._x) + (_y - other._y) * (_y - other._y));
    }

    public interface IFaction
    {
        string Name { get; }
        Hero Leader { get; }
        CultureObject Culture { get; }
        float CurrentTotalStrength { get; }
        bool IsMapFaction { get; }
        bool IsKingdomFaction { get; }
        MBReadOnlyList<IFaction> FactionsAtWarWith { get; }
        MBReadOnlyList<Town> Fiefs { get; }
        MBReadOnlyList<Settlement> Settlements { get; }
        MBReadOnlyList<Party.PartyComponents.WarPartyComponent> WarPartyComponents { get; }
        bool IsAtWarWith(IFaction other);
    }

    public class Kingdom : IFaction
    {
        public string Name { get; set; }
        public Hero Leader { get; set; }
        public MBReadOnlyList<Town> Fiefs { get; set; } = new MBList<Town>();
        public MBReadOnlyList<Party.PartyComponents.WarPartyComponent> WarPartyComponents { get; set; } = new MBList<Party.PartyComponents.WarPartyComponent>();
        public MBReadOnlyList<Settlement> Settlements { get; set; } = new MBList<Settlement>();
        public MBReadOnlyList<Clan> Clans = new MBList<Clan>();
        public MBReadOnlyList<Hero> AliveLords = new MBList<Hero>();
        public MBReadOnlyList<Army> Armies = new MBList<Army>();
        public float IdealGarrison = 120f;
        public CultureObject Culture { get; } = new();
        public float CurrentTotalStrength { get; set; } = 1000f;
        public bool IsMapFaction => true;
        public bool IsKingdomFaction { get; set; } = true;
        public bool IsEliminated;
        public readonly HashSet<IFaction> Enemies = new();
        public bool IsAtWarWith(IFaction other) => Enemies.Contains(other);
        public readonly HashSet<Kingdom> Friends = new();
        public bool IsAllyWith(Kingdom other) => Friends.Contains(other);

        public MBReadOnlyList<IFaction> FactionsAtWarWith
        {
            get
            {
                MBList<IFaction> enemies = new();
                enemies.AddRange(Enemies);
                return enemies;
            }
        }

        public static readonly MBList<Kingdom> All = new();
    }

    public class Clan
    {
        public static Clan PlayerClan = new();
        public MBReadOnlyList<Settlements.Town> Fiefs = new MBList<Settlements.Town>();
        public string Name = "clan", StringId = "clan";
        public int Tier;
        public bool IsMinorFaction, IsRebelClan, IsUnderMercenaryService;
        public Settlement HomeSettlement;
        public Kingdom Kingdom;
        public CharacterObject BasicTroop;
        public PartyTemplateObject DefaultPartyTemplate;
        public bool IsBanditFaction, IsEliminated, HasBloodFeudWithPlayer;
        public static MBReadOnlyList<Clan> All = new MBList<Clan>();
        public Hero Leader;
        public MBReadOnlyList<Hero> AliveLords = new MBList<Hero>();
    }

    public class Hero
    {
        private static int _count;
        public string StringId = "lord_" + ++_count;
        public CharacterObject CharacterObject;
        public static Hero MainHero = new() { Name = "You" };
        public MobileParty PartyBelongedTo;
        public CharacterObject[] VolunteerTypes = new CharacterObject[6];
        public PartyBase PartyBelongedToAsPrisoner;
        public bool IsPrisoner => PartyBelongedToAsPrisoner != null;
        public static MBReadOnlyList<Hero> AllAliveHeroes = new MBList<Hero>();
        public bool IsLord = true, IsAlive = true, IsChild;
        public static Hero OneToOneConversationHero;
        public Settlement HomeSettlement, StayingInSettlement;
        public float PassedTimeAtHomeSettlement;
        public Settlement CurrentSettlement => PartyBelongedTo != null ? PartyBelongedTo.CurrentSettlement : StayingInSettlement;
        public Hero Father, Mother, Spouse;
        public CampaignTime CaptivityStartTime;
        public CampaignVec2 GetCampaignPosition() => PartyBelongedToAsPrisoner.Settlement?.GatePosition ?? PartyBelongedToAsPrisoner.MobileParty.Position;
        public string Name;
        public Clan Clan;
        public IFaction MapFaction;
        public int Calculating, Valor, Honor, Mercy, Generosity, Gold = 60000;
        public bool CanDonateTroopsToGarrison = true;
        public readonly Dictionary<Hero, int> Relations = new();
        public int GetTraitLevel(TraitObject trait) => trait == DefaultTraits.Calculating ? Calculating : trait == DefaultTraits.Valor ? Valor : trait == DefaultTraits.Mercy ? Mercy : trait == DefaultTraits.Generosity ? Generosity : Honor;
        // The bare number of these two, in the game mostly 0. The mod has to ask the DiplomacyModel, so whoever asks here gets nonsense.
        public int GetRelation(Hero other) => 7777;
    }

    public class Army
    {
        public enum ArmyTypes { Besieger, Raider, Defender }
        public ArmyTypes ArmyType;
        public enum ArmyDispersionReason { Unknown }
        public MobileParty LeaderParty;
        public MBReadOnlyList<MobileParty> Parties = new MBList<MobileParty>();
        public bool Waiting = true;
        public float Cohesion = 100f, DailyCohesionChange = -5f;
        public int TotalManCount => LeaderParty.MemberRoster.TotalManCount + LeaderParty.AttachedParties.Sum(p => p.MemberRoster.TotalManCount);
        public float EstimatedStrength => LeaderParty.Party.EstimatedStrength + LeaderParty.AttachedParties.Sum(p => p.Party.EstimatedStrength);
        public bool IsWaitingForArmyMembers() => Waiting;
    }

    public readonly struct CampaignTime
    {
        public static double Hour;
        public static int HoursInDay = 24, SunRise = 2, DaysInSeason = 21;
        public CampaignTime(double hours) => ToHours = hours;
        public static CampaignTime Now => new(Hour);
        public double ToHours { get; }
        public float ElapsedHoursUntilNow => (float)(Hour - ToHours);
        public override string ToString() => $"day {(int)(ToHours / 24)}";
    }

    public class DiplomacyModel
    {
        public int GetEffectiveRelation(Hero hero, Hero hero1) => hero.Relations.TryGetValue(hero1, out int relation) ? relation : 0;
    }

    public class GameModels
    {
        public DiplomacyModel DiplomacyModel = new();
        public SettlementFoodModel SettlementFoodModel = new DefaultSettlementFoodModel();
        public PartySizeLimitModel PartySizeLimitModel = new();
        public PartyWageModel PartyWageModel = new();
        public VolunteerModel VolunteerModel = new();
        public MilitaryPowerModel MilitaryPowerModel = new();
        public EncounterModel EncounterModel = new();
        public MobilePartyAIModel MobilePartyAIModel = new();
        public SiegeEventModel SiegeEventModel = new();
        public CombatSimulationModel CombatSimulationModel = new();
    }

    public class Campaign
    {
        public static Campaign Current = new();
        public bool GameStarted = true, IsNight;
        public float EstimatedAverageLordPartySpeed = 3.36f, AverageWage = 5f;
        public GameModels Models = new();
        public LogEntryHistory LogEntryHistory = new();
        public CampaignObjectManager CampaignObjectManager = new();
        public TournamentGames.TournamentManager TournamentManager = new();
        public T GetCampaignBehavior<T>() where T : new() => new();
        public float GetAverageDistanceBetweenClosestTwoTownsWithNavigationType(MobileParty.NavigationType type) => 50f;
    }

    public class CampaignObjectManager
    {
        public readonly List<Hero> Heroes = new();
        public T Find<T>(string id) where T : class => Heroes.Find(h => h.StringId == id) as T;
    }

    public class CampaignGameStarter
    {
        public readonly Dictionary<string, (string From, string To, string Text, Func<bool> Condition)> Lines = new();
        public void AddPlayerLine(string id, string inputToken, string outputToken, string text, Func<bool> condition, Action consequence) => Lines[id] = (inputToken, outputToken, text, condition);
        public void AddDialogLine(string id, string inputToken, string outputToken, string text, Func<bool> condition, Action consequence) => Lines[id] = (inputToken, outputToken, text, condition);
    }

    public class CampaignEventDispatcher
    {
        public static readonly CampaignEventDispatcher Instance = new();
        public int MenGiven, MenRecruited;
        // The game gives experience to the new men, so they have to be in the party already.
        public void OnTroopRecruited(Hero recruiterHero, Settlement recruitmentSettlement, Hero recruitmentSource, CharacterObject troop, int amount)
        {
            if (recruiterHero.PartyBelongedTo.MemberRoster.NumberOf(troop) >= amount) MenRecruited += amount;
        }

        public void OnTroopGivenToSettlement(Hero giver, Settlement settlement, TroopRoster roster) => MenGiven += roster.TotalManCount;
    }

    public struct AIBehaviorData
    {
        public IMapPoint Party;
        public AiBehavior AiBehavior;
        public bool WillGatherArmy, IsFromPort, IsTargetingPort;
        public MobileParty.NavigationType NavigationType;

        public AIBehaviorData(IMapPoint party, AiBehavior aiBehavior, MobileParty.NavigationType navigationType, bool willGatherArmy, bool isFromPort, bool isTargetingPort) =>
            (Party, AiBehavior, NavigationType, WillGatherArmy, IsFromPort, IsTargetingPort) = (party, aiBehavior, navigationType, willGatherArmy, isFromPort, isTargetingPort);

        public bool Same(AIBehaviorData o) => Party == o.Party && AiBehavior == o.AiBehavior && WillGatherArmy == o.WillGatherArmy
            && IsFromPort == o.IsFromPort && IsTargetingPort == o.IsTargetingPort && NavigationType == o.NavigationType;
    }

    public class PartyThinkParams
    {
        private readonly MBList<(AIBehaviorData, float)> _scores = new();
        public bool DoNotChangeBehavior;
        public MBReadOnlyList<(AIBehaviorData, float)> AIBehaviorScores => _scores;
        public float CurrentObjectiveValue;

        // The game notes the score of the last chase it offers.
        public void AddBehaviorScore(in (AIBehaviorData, float) value)
        {
            _scores.Add(value);
            if (value.Item1.AiBehavior == AiBehavior.GoAroundParty) CurrentObjectiveValue = value.Item2;
        }

        public void SetBehaviorScore(in AIBehaviorData data, float score)
        {
            for (int i = 0; i < _scores.Count; i++)
            {
                if (!_scores[i].Item1.Same(data)) continue;
                _scores[i] = (_scores[i].Item1, score);
                return;
            }

            throw new InvalidOperationException("score not found");
        }
    }

    public abstract class CampaignEventReceiver
    {
        public virtual void OnHeroPrisonerTaken(PartyBase capturer, Hero prisoner) { }
        public virtual void OnHeroPrisonerReleased(Hero prisoner, PartyBase party, IFaction capturerFaction, EndCaptivityDetail detail, bool showNotification = true) { }
        public virtual void OnVillageStateChanged(Village village, Village.VillageStates oldState, Village.VillageStates newState, MobileParty raiderParty) { }
        public virtual void OnSessionStart(CampaignGameStarter campaignGameStarter) { }
        public virtual void AiHourlyTick(MobileParty party, PartyThinkParams partyThinkParams) { }
        public virtual void TickPartialHourlyAi(MobileParty party) { }
        public virtual void Tick(float dt) { }
        public virtual void OnArmyCreated(Army army) { }
        public virtual void OnArmyDispersed(Army army, Army.ArmyDispersionReason reason, bool isPlayersArmy) { }
        public virtual void OnSettlementOwnerChanged(Settlement settlement, bool openToClaim, Hero newOwner, Hero oldOwner, Hero capturerHero, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail) { }
        public virtual void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero) { }
        public virtual void OnSettlementLeft(MobileParty party, Settlement settlement) { }
        public virtual void OnSiegeEventStarted(SiegeEvent siegeEvent) { }
        public virtual void OnSiegeEventEnded(SiegeEvent siegeEvent) { }
        public virtual void OnMapEventStarted(MapEvents.MapEvent mapEvent, PartyBase attackerParty, PartyBase defenderParty) { }
        public virtual void OnMapEventEnded(MapEvents.MapEvent mapEvent) { }
        public virtual void OnPartyAddedToMapEvent(PartyBase party) { }
        public virtual void HourlyTickSettlement(Settlement settlement) { }
        public virtual void HourlyTickParty(MobileParty mobileParty) { }
        public virtual void OnPartyRemoved(PartyBase party) { }
        public virtual void OnMobilePartyCreated(MobileParty party) { }
        public virtual void OnClanLeaderChanged(Hero oldLeader, Hero newLeader) { }
        public virtual void OnPlayerCharacterChanged(Hero oldPlayer, Hero newPlayer, MobileParty newMainParty, bool isMainPartyChanged) { }
        public virtual void HourlyTick() { }
        public virtual void DailyTick() { }
    }
}

// The mod's own services, replaced for the test.
namespace CampaignAIOverhaul.Core
{
    using TaleWorlds.CampaignSystem;
    using TaleWorlds.CampaignSystem.Settlements;

    internal static class ModSettings
    {
        internal static bool KeepGoals = true;
        internal static bool SecureCastles = true;
        internal static bool HelpBesieged = true;
        internal static bool BreakIn = true;
        internal static int BreakInMaxMen = 200;
        internal static bool FightArmies = true;
        internal static bool OneWarAtATime = true;
        internal static bool RecoverFirst = true;
        internal static bool ReturnWithFewMen = true;
        internal static bool HireOwnTroops = true;
        internal static bool FreeCaptives = true;
        internal static bool TakeRevenge = true;
        internal static bool RaidsFollowCharacter = true;
        internal static bool CalmTimes = true;
        internal static bool AskLords = true;
        internal static bool ShowReasons = true;
        internal static bool OtherModsInfluence = true;
        internal static bool BanditsRunAway = true;
        internal static bool FollowWarAims = true;
        internal static bool FeudsAndRebellions = true;
        internal static bool WarWill = true;
        internal static bool LoveAndHatred = true;
        internal static bool FollowFaith = true;
        internal static bool LoggingEnabled = true;
    }

    // The name of the reason instead of its sentence.
    internal static class Texts
    {
        internal static TaleWorlds.Localization.TextObject HatesYou(Hero lord) => new($"{lord.Name} hates you");

        internal static string ForAnswer(in LordAnswer answer, bool isOpen) => $"{(isOpen ? "open" : "vague")} {answer.Topic}";

        internal static class Ids { internal const string AskPlans = "What are you doing?"; }

        internal static TaleWorlds.Localization.TextObject ForReason(in LordReason reason) =>
            reason.Kind == ReasonKind.None ? null : new TaleWorlds.Localization.TextObject(reason.Text == null ? $"{reason.Kind}" : $"{reason.Kind} {reason.Text}");
    }

    internal static class Notices
    {
        internal static readonly List<string> Shown = new();
        internal static void BrokeIn(Hero lord, Settlement place, int losses) => Shown.Add($"{lord.Name} broke into {place.Name}, {losses} men lost");
    }
}

namespace CampaignAIOverhaul.Compat
{
    internal static class FaithsPatches
    {
        internal static bool IsThere;
        internal static bool PullToRelics() => IsThere;
    }
}

namespace CampaignAIOverhaul.Diagnostics
{
    internal static class CaiLog
    {
        internal static readonly List<string> Lines = new();
        internal static readonly List<string> Errors = new();
        internal static void Debug(string message) => Lines.Add(message);
        internal static void Warn(string message) => Lines.Add(message);
        internal static void Error(string message, Exception ex = null) => Errors.Add(message + " " + ex);
    }
}
