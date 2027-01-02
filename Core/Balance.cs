namespace CampaignAIOverhaul.Core;

// Fixed gameplay numbers (not player settings). Start values: tune them with the daily "[orders]" line of the log.
internal static class Balance
{
    internal static class Goals
    {
        // A lord drops his goal only for something with at least this many times its score (changed by his character).
        internal const float ClearlyBetterFactor = 2f;

        // How long a patrol lasts, on top of the way there.
        internal const float PatrolDays = 3f;

        // No goal is kept longer than this.
        internal const float MaxGoalDays = 21f;

        // Time to arrive: the way at the speed of an average lord * factor + spare hours. After that the game decides freely.
        internal const float TravelTimeFactor = 2f;
        internal const float TravelSpareHours = 12f;

        // Urgent need: a visit to a settlement may interrupt every goal.
        // The wounded share is the game's own limit (AiVisitSettlementBehavior).
        internal const float UrgentFoodDays = 3f;
        internal const float UrgentWoundedShare = 0.2f;

        // The kept option gets the best score * factor, at least the best score + margin, so the game picks it.
        internal const float WinningScoreFactor = 1.01f;
        internal const float WinningScoreMargin = 0.01f;

        // The game's own limit for a new siege (DefaultTargetScoreCalculatingModel): this many times the defenders with walls and reserve.
        internal const float SetOutRatio = 2f;

        // Who has already set out goes on with this many times. Lords ride in and out of a castle all the time, and he would turn back
        // at every visitor. Once a siege has begun, the game does not ask any more.
        internal const float KeepGoingRatio = 1.5f;
    }

    // Securing a new town or castle.
    internal static class Castles
    {
        // Those who took it stay this long. The game itself gives them no orders for the first 10 hours.
        internal const float StayHours = 24f;

        // They leave sooner when a place of their own side is attacked at most this far away (hours of an average lord's march).
        internal const float HelpNearbyHours = 24f;

        // How long a place counts as new. Not more than 7: the game remembers a siege for 7 days, and after loading there is no
        // other record.
        internal const float MemoryDays = 7f;

        // Those who took it enter within this time after the capture.
        internal const float EntryHours = 1f;

        // What a party keeps when it fills a garrison: this share of its size limit, the game's own minimum of 30 men,
        // and the other half of its healthy men.
        internal const float PartyKeepShare = 0.3f;
        internal const int PartyKeepMen = 30;
        internal const float MaxShareOfHealthyMen = 0.5f;

        // The game's own smallest garrisons after a capture (GarrisonTroopsCampaignBehavior).
        internal const int MinGarrisonTown = 125;
        internal const int MinGarrisonCastle = 75;

        // Men a place just taken may keep even when it brings in no food: from the first number (no prosperity) to the second
        // (this prosperity or more). The game's own numbers (GarrisonTroopsCampaignBehavior.CalculateMaxGarrisonSizeTownCanFeed).
        internal const float FoodMinMen = 150f;
        internal const float FoodMinMenRich = 300f;
        internal const float FoodRichProsperity = 8000f;

        // The game's own factor for what an owner pays for a garrison (ClanVariablesCampaignBehavior).
        internal const float GarrisonPayFactor = 1.5f;

        // The game's own reward for men left in a garrison: their strength / 3 as influence (GarrisonTroopsCampaignBehavior).
        internal const float StrengthPerInfluence = 3f;

        // Men a siege costs the attackers, per defender.
        internal const float SiegeLossPerDefender = 0.5f;

        // Siege score of attackers who could leave nobody behind. A solid garrison = full score, even steps in between.
        internal const float HopelessSiegeFactor = 0.25f;
    }

    // Helping a besieged town or castle.
    internal static class Relief
    {
        // A siege lasts at least this long from the arrival to the capture (54 to 100 hours in the second in-game test).
        internal const float SiegeHours = 60f;

        // Later in a siege only those count who need at most this long.
        internal const float LateHours = 12f;

        // Unless the besiegers wait: its walls will still be too strong for them after this time, or Harvest and Production makes them wait.
        // Then it holds this long, or until the next wall falls.
        internal const float WaitingHours = 36f;

        // Lords already on their way still count when they are this much too late: most places hold longer, and armies are up to half a day
        // slower than an average lord. Nobody sets out who would be late.
        internal const float SlackHours = 12f;

        // Nobody knows where you are going. So you count only when you are this close to the besieged place, in hours of march.
        internal const float NearHours = 3f;

        // After a capture the game switches the AI of the leader off for this long (KingdomManager.SiegeCompleted).
        internal const float RestHours = 10f;

        // Lords set out when all together have this many times the besiegers' strength (changed by their character).
        internal const float EnoughRatio = 1.3f;

        // Helpers count on the besiegers losing this share of their men, mostly to the siege engines on the walls (10 to 30% by hour 60 in
        // two in-game tests). Attackers do not count on it.
        internal const float BesiegerLossShare = 0.2f;

        // The game lets those who arrive attack only with this many times the strength (MobilePartyAi).
        internal const float AttackRatio = 1.2f;

        // At a village the game lets them attack from here on (MobilePartyAi). Lords set out only with a little more, changed by their valor.
        internal const float RaiderAttackRatio = 1.05f;
        internal const float RaiderEnoughRatio = 1.15f;

        // Who sets out to a village counts on other lords within this many hours of march.
        internal const float RaidHelpHours = 6f;

        // Who turned back from a village because the others did not come counts for this long only on those who really come. Otherwise he
        // would ride back and forth. As long as the game remembers the attacker.
        internal const float LeftAloneHours = 24f;

        // The men inside come out by themselves only when they and those outside have this many times the besiegers' strength
        // (SallyOutsCampaignBehavior).
        internal const float SallyRatio = 2f;

        // An army at the walls stays when the place it besieges is worth more than this many times the one that needs help
        // (changed by the leader's character).
        internal const float TurnBackWorthRatio = 2f;

        // How eager a defender is to attack and to avoid others on his way, for this long after every decision (game, AiMilitaryBehavior).
        internal const float DefenderAttackInitiative = 0.33f;
        internal const float DefenderAvoidInitiative = 1f;
        internal const float DefenderInitiativeHours = 2f;

        // Attackers compare the help a place would get with what it takes to beat them (EnoughRatio). Up to the first share they do
        // not mind, from the second one on the siege score gets the factor, even steps in between.
        internal const float HarmlessHelpShare = 0.8f;
        internal const float TooMuchHelpShare = 1.25f;
        internal const float TooMuchHelpFactor = 0.25f;
    }

    // Breaking into a besieged town or castle. The game's own numbers are those of its storm check (BesiegerCamp), of the advantage of
    // walls (DefaultCombatSimulationModel) and of the men a break-in costs (DefaultTroopSacrificeModel).
    internal static class BreakIn
    {
        // Single parties per siege.
        internal const int MaxParties = 2;

        // With this many towns and castles left or fewer, a realm (rebels, too) makes its last stand: no limit of parties or men for its AI lords.
        internal const int LastPlaces = 2;

        // He sets out only when he can be there within this time after the start of the siege. Later the storm has often begun.
        internal const float MaxHours = 48f;

        // Within this many hours of the place it is never too late: he is there before anything changes.
        internal const float NearHours = 12f;

        // With fewer healthy men left after the way in he is no help and only takes one of the places. Close family goes anyway.
        internal const int MinMenInside = 20;

        // From this relation to the leader of the owner clan on he is a friend. He goes with this share of the friends' chance, one with the
        // best relation with all of it.
        internal const int FriendRelation = 50;
        internal const int BestRelation = 100;
        internal const float LeastFriendShare = 0.6f;

        // Odds of a place: at 1 the game's besiegers do not storm yet. Up to the first number they are bad, from the second one on good,
        // even steps in between. With the third one it holds without him.
        internal const float BadOdds = 0.5f;
        internal const float GoodOdds = 1f;
        internal const float HoldsOdds = 1.3f;

        // But not with less food than this for everybody: hunger will thin out the garrison.
        internal const float HoldsFoodDays = 5f;

        // The chance that he goes, with bad and with good odds.
        internal const float CloseKinBadChance = 0.95f;
        internal const float CloseKinGoodChance = 0.95f;
        internal const float OwnerBadChance = 0.15f;
        internal const float OwnerGoodChance = 0.85f;

        // In a last stand the owner's clan and the ruler have nothing left to lose.
        internal const float LastStandBadChance = 0.5f;
        internal const float FamilyBadChance = 0.1f;
        internal const float FamilyGoodChance = 0.75f;
        internal const float FriendBadChance = 0.03f;
        internal const float FriendGoodChance = 0.6f;

        // With less food in the place for everybody, friends stay away.
        internal const float FriendFoodDays = 3f;

        // Relation a friend gains with the leader of the owner clan.
        internal const int Thanks = 5;

        // A lord with an order to defend waits outside in a circle around the besiegers. Within this many times its size he is at the walls.
        internal const float WallsDistanceFactor = 1.25f;

        // At sea the game lets him wait up to this many times further away from the port.
        internal const float PortDistanceFactor = 5f;

        // Men a break-in costs (game).
        internal const int BaseLosses = 5;
        internal const float MinLossShare = 0.12f;
        internal const float MaxLossShare = 0.24f;
        internal const float LossPower = 0.25f;

        // The game leaves out parties that do not fight.
        internal const float MinAggressiveness = 0.01f;

        // The advantage of the walls counts with this power, and after the first days a little less every hour (game).
        internal const float WallPower = 0.8f;
        internal const float FullPowerHours = 96f;
        internal const float PowerLossPerHour = 0.02f;
        internal const float MissingEnginePowerFactor = 1.25f;

        // Walls of level 1, more per level, and what is left of it without walls (game).
        internal const float WallBase = 4f;
        internal const float FallenWallsFactor = 0.25f;
        internal const float FallenWallsPoints = 0.00001f;

        // What finished siege engines take from it (game).
        internal const float RamOrTowerShare = 0.25f;
        internal const float RamShare = 0.16f;
        internal const float ImprovedRamShare = 0.24f;
        internal const float TowerShare = 0.16f;
        internal const float TowersShare = 0.24f;
        internal const float EngineShare = 0.08f;
        internal const float FireEngineShare = 0.12f;
    }

    // Patrol parties whose home is besieged, and suppliers of the mod Harvest and Production who circle around their besieged castle or town.
    internal static class NightRun
    {
        // The chance that they find a way in, new every night.
        internal const float Chance = 0.7f;

        // From this night of the siege on they always find one.
        internal const int SureNight = 3;

        // How far away they may be, in hours of march of an average lord. The game lets them circle 6 to 12 hours of their own march around
        // the place (MobilePartyAi.GetLandPatrolBehavior), and they are faster than a lord.
        internal const float MaxHours = 12f;
        internal const float SureMaxHours = 24f;
    }

    // Food for the parties inside a besieged place.
    internal static class Rations
    {
        // The place gives them food when their own lasts less than this.
        internal const float Days = 1f;
    }

    // A realm with several enemies at its borders.
    internal static class Wars
    {
        // The ruler thinks about his wars this often.
        internal const float RethinkHours = 6f;

        // He keeps his main enemy this long, unless another one gets this many times as many points (changed by his character).
        internal const float KeepDays = 21f;
        internal const float SwitchFactor = 2f;

        // Points of an enemy: the base, each of our places he besieges, places of our culture he holds and lords he keeps captive
        // (both limited).
        internal const float BasePoints = 1f;
        internal const float BesiegedPoints = 1f;
        internal const float TownPoints = 1f;
        internal const float CastlePoints = 0.5f;
        internal const float LordPoints = 0.5f;
        internal const float HeirPoints = 1f;
        internal const float RulerPoints = 2f;
        internal const float MaxPointsPerReason = 3f;

        // They are multiplied with our strength / his, within these limits.
        internal const float MinChance = 0.5f;
        internal const float MaxChance = 2f;

        // Siege and raid scores. The game's own numbers for the war strategy of a player who rules (DefaultTargetScoreCalculatingModel).
        internal const float MainEnemyFactor = 1.3f;
        internal const float OtherEnemyFactor = 0.65f;

        // Too many enemies: our strength is under this share of all of theirs. It ends at this many times the share, so that it does
        // not change back and forth.
        internal const float OverrunShare = 0.6f;
        internal const float OverrunEndFactor = 1.2f;
        internal const float OverrunRaidFactor = 0.5f;

        // The game's own smallest army (DefaultArmyManagementCalculationModel.CanLordCreateArmy).
        internal const float MinArmyStrength = 1000f;
    }

    // Beaten lords recover first.
    internal static class Recovery
    {
        // It starts under this share of the men a lord can pay for, and ends when he has the second one, few wounded and food.
        // The wounded share is the game's own limit (AiVisitSettlementBehavior).
        internal const float StartMenShare = 0.4f;
        internal const float EndMenShare = 0.8f;
        internal const float EndWoundedShare = 0.2f;
        internal const float EndFoodDays = 6f;

        // Not longer than this, for example when nobody is left to recruit.
        internal const float MaxDays = 14f;
    }

    // Lords with nothing urgent. The days at home and on patrol are changed by the lord's courage.
    internal static class Calm
    {
        internal const float HomeMinDays = 3f;
        internal const float HomeMaxDays = 5f;
        internal const float PatrolMinDays = 3f;
        internal const float PatrolMaxDays = 5f;
        internal const float LongestPatrolDays = 7f;
        internal const float OutingMinDays = 2f;
        internal const float OutingMaxDays = 4f;

        // With less food he does something for a shorter time, but not shorter than this.
        internal const float ShortestDays = 1f;

        // On a patrol he goes on to another place after this time.
        internal const float LegMinDays = 1f;
        internal const float LegMaxDays = 2f;

        // The kept option gets at least this score. Under 1 the game rolls dice whether it follows it.
        internal const float WinningScore = 1.1f;

        // How far away a friend, a friendly town or a market may be.
        internal const float VisitWayHours = 48f;

        // With this relation or a better one lords visit each other.
        internal const int FriendRelation = 20;

        // Guests on their way or there, per host.
        internal const int GuestsOfLord = 3;
        internal const int GuestsOfPlayer = 2;

        // You must have been in the town or castle this long.
        internal const float PlayerStayHours = 24f;

        // A tournament instead of a visit, when both are possible (changed by courage and generosity).
        internal const float TournamentChance = 0.5f;

        // Lords per tournament. It has to end within this time and be this close, for the last lord about half as close.
        internal const int TournamentLords = 6;
        internal const float TournamentWaitHours = 96f;
        internal const float TournamentWayHours = 36f;
        internal const float CrowdShift = 0.5f;

        // Until this long before its end he rides around the town.
        internal const float TournamentArriveHours = 24f;

        // The security of his clan's land (0 to 100). At LawlessSecurity it counts in full, at NormalSecurity not at all, at SafeSecurity in
        // full the other way round. SecurityShift: longer patrols and shorter rest. SkipChance: no visit after a patrol, or no patrol after his rest.
        internal const float LawlessSecurity = 20f;
        internal const float NormalSecurity = 50f;
        internal const float SafeSecurity = 80f;
        internal const float SecurityShift = 0.35f;
        internal const float SkipChance = 0.5f;

        // How often he picks a place for his patrol, by its security. The same steps as the bandits of Harvest and Production.
        internal const float AnarchyBelow = 5f, AnarchyWeight = 6f;
        internal const float LawlessBelow = 20f, LawlessWeight = 4f;
        internal const float WeakBelow = 40f, WeakWeight = 2f;
        internal const float VulnerableBelow = 60f, VulnerableWeight = 1f;
        internal const float GuardedBelow = 80f, GuardedWeight = 0.5f;
        internal const float WellDefendedWeight = 0.25f;

        // Every lord decides within this time after loading. Who is new to us later has just set out.
        internal const float LoadedHours = 6f;
    }

    // New lord parties: beaten lords who return, new adults, heirs.
    internal static class Returns
    {
        // Men without the lord: the smallest number, more by the tier of his clan, some luck, and never more than the last one.
        internal const int MinMen = 7;
        internal const float MenPerTier = 1.5f;
        internal const int LuckMen = 4;
        internal const int MaxMen = 20;

        // He takes at most this share of the healthy men of his clan's garrison, and this many always stay.
        internal const float GarrisonShare = 0.1f;
        internal const int GarrisonKeepMen = 60;

        // Free men: this share is one step better than the lowest troop. Troops of this tier are never free.
        internal const float BetterShare = 0.25f;
        internal const int EliteTier = 5;

        // Grain: at most this share of what he can carry, but never less than the second number.
        internal const float GrainCapacityShare = 0.8f;
        internal const int MinGrain = 5;

        // The game's own number of volunteers per notable (Hero.VolunteerTypes).
        internal const int VolunteerSlots = 6;
    }

    // Recruiters of mercenaries in service. All numbers but the first are the game's own for minor clans in nobody's service
    // (RecruitmentCampaignBehavior.HourlyTickParty).
    internal static class Recruiters
    {
        internal const double HoursBetween = 24;
        internal const int MinMen = 3;
        internal const int MaxMen = 7;

        // With this gold the lord hires as often as he can: the first number for a party filled less than the first step, and so on.
        internal static readonly float[] FillSteps = [0.2f, 0.3f, 0.4f, 0.55f, 0.7f];
        internal static readonly float[] WantedGold = [1000f, 2000f, 3000f, 4000f, 5000f, 7000f];
    }

    // How fast news of a capture travels, in map units. An average lord rides 80 a day.
    internal static class News
    {
        internal const float DistancePerDay = 120f;
    }

    // Freeing captured lords. All factors are changed by the lord's character.
    internal static class Captives
    {
        // Family, friends and the ruler: chase score of a captor nearby.
        internal const float ChaseFactor = 2.5f;

        // Siege score of the place a lord of their own realm, a relative or a friend is held in. The rules about wars, garrisons and
        // help still apply.
        internal const float SiegeFactor = 1.3f;
        internal const float HeirSiegeFactor = 1.4f;
        internal const float RulerSiegeFactor = 1.5f;

        // With this relation or a better one the captive is a friend.
        internal const int FriendRelation = 20;
    }

    // Love and hatred of the mods Dramalord and Bonds of Calradia.
    internal static class Hearts
    {
        // Resentment in Dramalord goes from 0 to 100. From this on it is hatred. Old anger fades day by day.
        internal const int Resentment = 50;

        // Grudges in Bonds of Calradia go from 0 to 100, too, but they start lower (12 for a death in battle, 30 for an execution) and fade
        // slower. From the first number on a lord takes revenge in a war, from the second on it is hatred.
        internal const int BondsRevenge = 10;
        internal const int BondsHatred = 30;

        // What two lords went through together there, 0 to 100. From this on they are friends.
        internal const float BondsRapport = 40f;

        // A friend of one of the two mods counts like this relation at least when lords think about breaking in.
        internal const int FriendRelation = 75;
    }

    // Revenge of those who were captured or raided.
    internal static class Revenge
    {
        // Chase and siege score against the clan that did it, and for how long.
        internal const float ScoreFactor = 1.3f;
        internal const float Days = 21f;
    }

    // The faith of lords in the mod Faiths of Calradia. Only the practising and the devout care.
    internal static class Faith
    {
        // Siege score of a town that is holy to their faith while its owner has another one. That mod itself doubles the score of a town
        // with a relic of another faith, and has nothing for this one.
        internal const float HolyTownFactor = 1.5f;
        internal const float DevoutHolyTownFactor = 1.75f;

        // Points of an enemy for each such town, by the faith of the ruler. Together with the towns and castles of our culture they are limited.
        internal const float HolyTownPoints = 1f;

        // Chase score of an enemy who carries a relic of their faith. Like revenge.
        internal const float RelicChaseFactor = 1.3f;

        // Wish to raid a village where most people share their faith, or one that is hostile to it.
        internal const float OwnVillageFactor = 0.5f;
        internal const float HostileVillageFactor = 1.3f;

        // From this distance to the home of a lord on a visit is a pilgrimage, in map units (pilgrim_distance in that mod).
        internal const float PilgrimageDistance = 120f;

        // How far away he may be when he sets out, in hours of march. Nearly a day of march per 80 map units.
        internal const float PilgrimageWayHours = 72f;

        // Lords think of a holy day this many days before it. As many as this meet in one town.
        internal const int HolyDayDaysAhead = 4;
        internal const int HolyDayLords = 6;
    }

    // Raided villages.
    internal static class Raids
    {
        // Wish to raid by the raider's mercy, from the lowest level to the highest. Neutral lords: 1.
        internal const float VeryCruelFactor = 1.8f;
        internal const float CruelFactor = 1.5f;
        internal const float MercifulFactor = 0.5f;
        internal const float VeryMercifulFactor = 0.3f;

        // Anger at the owner: in full with a fresh grudge or with this relation.
        internal const float AngerFactor = 1.5f;
        internal const float HatedRelation = -50f;

        // Hearths as a share of the average of all villages. Under the first share nobody raids, the average is 1, straight lines between.
        internal const float PoorShare = 1f / 3f;
        internal const float PoorFactor = 0.4f;
        internal const float RichShare = 2f;
        internal const float RichFactor = 1.3f;

        // An army is close to a raid within this many hours of march, and strong enough with this many times the raider's strength.
        // The second one is the game's own limit for an attack (MobilePartyAi).
        internal const float HelpHours = 3f;
        internal const float HelpRatio = 1.2f;

        // A lord in calm times does not ride to a raid when others with this many times the raider's strength do. Some come too late.
        internal const float EnoughHelpRatio = 2f;

        // Friends of the raider count within this many times the distance at which parties join a battle.
        internal const float FriendRadiusFactor = 2f;
    }

    // Armies that go after enemy armies.
    internal static class Hunt
    {
        // How far away the enemy may be, in hours of march. On his way a lord follows him this many times as far.
        internal const float MaxHours = 12f;
        internal const float LeashFactor = 1.5f;

        // He gives up after this time, and goes after nobody for the next one.
        internal const double MaxChaseHours = 24;
        internal const double RestHours = 24;

        // Strength he wants, as a share of the enemy's, before his courage counts. Below 1 the game itself does not attack (MobilePartyAi).
        internal const float Ratio = 1.2f;
        internal const float LeastRatio = 1.05f;
        internal const float UnderWayFactor = 0.9f;
        internal const float LeastRatioUnderWay = 1f;

        // Below this cohesion the game disbands an army on the march (a fixed number in Army.HourlyTick, not the one of the model).
        internal const float LeastCohesion = 30f;

        // Parties this close to the enemy are in time for the battle, in hours of march.
        internal const float FriendHours = 3f;

        // Nobody else joins when armies with this many times the enemy's strength go after him already.
        internal const float EnoughOthersRatio = 2f;

        // This close, in hours of march, a weaker army runs away (DefaultMobilePartyAIModel: 10 on the map). Before that it goes its own way.
        internal const float FleeHours = 3f;

        // The game always follows an order with this score (AiPartyThinkBehavior).
        internal const float Score = 1f;
    }

    // The question "What are you doing?".
    internal static class Talk
    {
        // With this relation to you or a worse one a lord does not answer at all.
        internal const int DislikeRelation = -10;

        // With this one or a better one he tells everything, like the lords of your own realm.
        internal const int FriendRelation = 20;
    }

    // What the tooltip calls a reason.
    internal static class Reasons
    {
        // Character, anger or wealth must raise the wish to raid by more than this.
        internal const float RaidFactor = 1.1f;
    }

    // Opinions of other mods about the target of a lord.
    internal static class Influence
    {
        // One mod, and all mods multiplied.
        internal const float MinPerMod = 0.5f;
        internal const float MaxPerMod = 2f;
        internal const float MinTogether = 0.25f;
        internal const float MaxTogether = 3f;

        // The tooltip names the reason of a mod that raises the target by at least this much.
        internal const float ReasonFactor = 1.1f;
    }

    // Bellum Civile.
    internal static class Politics
    {
        // What our own rules forbid. Not 0: Bellum Civile asks for the same score before a royal order, and 0 means "too weak" there.
        internal const float ForbiddenFactor = 0.01f;

        // A clan with less war will than this is tired of the war.
        internal const float TiredWarWill = 25f;

        // War will and claims of a clan are asked again after this time.
        internal const float ClanHours = 6f;

        // Siege and raid scores. Only one of these counts.
        internal const float WarAimFactor = 1.5f;
        internal const float DisputedPlaceFactor = 2f;
        internal const float OtherFeudPlaceFactor = 0.5f;
        internal const float ClaimFactor = 1.2f;
        internal const float CountedVillageFactor = 0.5f;

        // This one comes on top: the clan of the army leader is tired of the war.
        internal const float TiredFactor = 0.7f;

        // Help and patrol scores of the disputed place, for the side that holds it.
        internal const float DisputedDefenseFactor = 1.5f;

        // Points of an enemy for the main enemy: the aim names a place next to our land, and when this war is as good as won.
        internal const float AimAtTheBorderPoints = 1f;
        internal const float WonWarScore = 60f;
        internal const float WonWarFactor = 0.7f;
    }

    // Lords and their realm.
    internal static class Realm
    {
        // A lord with this relation to his ruler or a worse one looks after his own land first.
        internal const int UnhappyRelation = -20;
    }

    // Bandits who walk around a town or castle they are afraid of. The game's fear begins 9 units away.
    internal static class Bandits
    {
        // They pass a place at this distance, or with a wide berth when the ground there is closed.
        internal const float KeepAway = 5f;
        internal const float WideBerth = 8f;

        // Nobody goes on patrol closer than this to a place he is afraid of. A bit more than the game's fear.
        internal const float FearZone = 10f;

        // Who was scared away by a place patrols this far from it for this time, on his own side of it (radians to the left or right).
        internal const float PatrolMinDistance = 12f;
        internal const float PatrolMaxDistance = 22f;
        internal const float PatrolAngle = 1.2f;
        internal const float FearHours = 48f;
        internal const int PatrolTries = 6;
        internal const float SearchAgainHours = 1f;

        // One piece of the way, in hours of their march. A bit longer than the game's pause for fleeing bandits (1.1 to 1.3 hours), so nobody stops.
        internal const float StepHours = 1.5f;

        // When the whole piece is not possible, this share of it.
        internal const float ShortStep = 0.6f;

        // The real way to the next point may be this much longer than the straight one.
        internal const float LongestDetour = 1.4f;

        // So long they remember their side, or that there is no way around.
        internal const float MemoryHours = 6f;

        // Points closer than this are the same place.
        internal const float SamePlace = 1f;

        // A party that runs so often on one day gets its own line in the log.
        internal const int ManyFlights = 5;
    }

    // How much a trait shifts a choice, by level (up or down).
    internal static class Traits
    {
        internal const float Level1Shift = 0.15f;
        internal const float Level2Shift = 0.35f;
    }
}

