using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace CampaignAIOverhaul.Core;

internal static class Texts
{
    #region Settings
    public static readonly TextObject ModName = new(Ids.ModName);
    #endregion

    #region Reasons
    // Always a new one: the names in it are different every time.
    public static TextObject? ForReason(in LordReason reason) => reason.Kind switch
    {
        ReasonKind.CaptiveThere => new TextObject(Ids.ReasonCaptiveThere).SetTextVariable(LordToken, reason.Hero?.Name),
        ReasonKind.CaptiveWithThem => new TextObject(Ids.ReasonCaptiveWithThem).SetTextVariable(LordToken, reason.Hero?.Name),
        ReasonKind.Revenge => new TextObject(Ids.ReasonRevenge).SetTextVariable(ClanToken, reason.Clan?.Name),
        ReasonKind.RevengeForRelative => new TextObject(Ids.ReasonRevengeForRelative).SetTextVariable(ClanToken, reason.Clan?.Name),
        ReasonKind.HolyTown => new TextObject(Ids.ReasonHolyTown).SetTextVariable(PlaceToken, reason.Place?.Name),
        ReasonKind.RelicWithThem => new TextObject(Ids.ReasonRelicWithThem).SetTextVariable(LordToken, reason.Hero?.Name),
        ReasonKind.RelicThere => new TextObject(Ids.ReasonRelicThere).SetTextVariable(PlaceToken, reason.Place?.Name),
        ReasonKind.HostileFaith => new TextObject(Ids.ReasonHostileFaith),
        ReasonKind.DisputedPlace => new TextObject(Ids.ReasonDisputedPlace),
        ReasonKind.WarAim => new TextObject(Ids.ReasonWarAim),
        ReasonKind.ClanClaim => new TextObject(Ids.ReasonClanClaim),
        ReasonKind.AgainstRebels => new TextObject(Ids.ReasonAgainstRebels),
        ReasonKind.MainEnemy => new TextObject(Ids.ReasonMainEnemy).SetTextVariable(RealmToken, reason.Realm?.Name),
        ReasonKind.OwnPlaceInDanger => new TextObject(Ids.ReasonOwnPlaceInDanger),
        ReasonKind.EnoughHelp => new TextObject(Ids.ReasonEnoughHelp),
        ReasonKind.BreaksIn => new TextObject(Ids.ReasonBreaksIn),
        ReasonKind.BadRelations => new TextObject(Ids.ReasonBadRelations).SetTextVariable(LordToken, reason.Hero?.Name),
        ReasonKind.CruelCharacter => new TextObject(Ids.ReasonCruelCharacter),
        ReasonKind.RichVillage => new TextObject(Ids.ReasonRichVillage),
        ReasonKind.Recovering => new TextObject(Ids.ReasonRecovering),
        ReasonKind.Securing => new TextObject(Ids.ReasonSecuring),
        ReasonKind.AtHome => new TextObject(Ids.ReasonAtHome),
        ReasonKind.OwnVillage => new TextObject(Ids.ReasonOwnVillage),
        ReasonKind.Tournament => new TextObject(Ids.ReasonTournament).SetTextVariable(PlaceToken, reason.Place?.Name),
        ReasonKind.Visiting => new TextObject(Ids.ReasonVisiting).SetTextVariable(LordToken, reason.Hero?.Name),
        ReasonKind.Resting => new TextObject(Ids.ReasonResting),
        ReasonKind.Pilgrimage => new TextObject(Ids.ReasonPilgrimage).SetTextVariable(PlaceToken, reason.Place?.Name),
        ReasonKind.HolyDay => new TextObject(Ids.ReasonHolyDay).SetTextVariable(PlaceToken, reason.Place?.Name),
        ReasonKind.BeatsArmy => new TextObject(Ids.ReasonBeatsArmy),
        ReasonKind.OtherMod => new TextObject(Ids.ReasonOtherMod).SetTextVariable(TextToken, reason.Text),
        ReasonKind.NextGoal => new TextObject(Ids.NextGoal).SetTextVariable(PlaceToken, reason.Place?.Name),
        _ => null,
    };

    private const string LordToken = "LORD";
    private const string ClanToken = "CLAN";
    private const string RealmToken = "REALM";
    private const string PlaceToken = "PLACE";
    private const string TextToken = "TEXT";
    #endregion

    #region Break-ins
    public static TextObject BrokeIn(Hero lord, Settlement place, int losses) =>
        new TextObject(Ids.BrokeIn).SetTextVariable(LordToken, lord.Name).SetTextVariable(PlaceToken, place.Name).SetTextVariable(MenToken, losses);

    public static TextObject TooManyMen(int limit) => new TextObject(Ids.TooManyMen).SetTextVariable(MenToken, limit);

    private const string MenToken = "MEN";
    #endregion

    #region Question to a lord
    // What he does, how long, and what comes next. Up to three sentences.
    public static string ForAnswer(in LordAnswer answer, bool isOpen)
    {
        if (!isOpen) return ForStranger(answer.Topic).ToString();
        string text = ForFriend(answer).ToString();
        if (ForDays(answer) is { } days) text += " " + days;
        if (ForNext(answer) is { } next) text += " " + next;
        return text;
    }

    private static TextObject ForFriend(in LordAnswer answer) => answer.Topic switch
    {
        TalkTopic.Siege => new TextObject(Ids.AnswerSiege).SetTextVariable(PlaceToken, answer.Place?.Name),
        TalkTopic.AtTheWalls => new TextObject(Ids.AnswerAtTheWalls).SetTextVariable(PlaceToken, answer.Place?.Name),
        TalkTopic.Raid => new TextObject(Ids.AnswerRaid).SetTextVariable(PlaceToken, answer.Place?.Name),
        TalkTopic.Defend => new TextObject(Ids.AnswerDefend).SetTextVariable(PlaceToken, answer.Place?.Name),
        TalkTopic.Secure => new TextObject(Ids.AnswerSecure).SetTextVariable(PlaceToken, answer.Place?.Name),
        TalkTopic.Recover => new TextObject(Ids.AnswerRecover),
        TalkTopic.Chase => new TextObject(Ids.AnswerChase).SetTextVariable(EnemyToken, answer.Enemy?.Name),
        TalkTopic.GathersArmy => new TextObject(Ids.AnswerGathersArmy),
        TalkTopic.JoinsArmy => new TextObject(Ids.AnswerJoinsArmy).SetTextVariable(LordToken, answer.Hero?.Name),
        TalkTopic.JoinsYou => new TextObject(Ids.AnswerJoinsYou),
        TalkTopic.WithArmy => new TextObject(Ids.AnswerWithArmy).SetTextVariable(LordToken, answer.Hero?.Name),
        TalkTopic.WithYou => new TextObject(Ids.AnswerWithYou),
        TalkTopic.AtHome => new TextObject(Ids.AnswerAtHome).SetTextVariable(PlaceToken, answer.Place?.Name),
        TalkTopic.Homeward => new TextObject(Ids.AnswerHomeward).SetTextVariable(PlaceToken, answer.Place?.Name),
        TalkTopic.OwnVillage => new TextObject(Ids.AnswerOwnVillage).SetTextVariable(PlaceToken, answer.Place?.Name),
        TalkTopic.Patrol => new TextObject(Ids.AnswerPatrol).SetTextVariable(PlaceToken, answer.Place?.Name),
        TalkTopic.Tournament => new TextObject(Ids.AnswerTournament).SetTextVariable(PlaceToken, answer.Place?.Name),
        TalkTopic.Pilgrimage => new TextObject(Ids.AnswerPilgrimage).SetTextVariable(PlaceToken, answer.Place?.Name),
        TalkTopic.HolyDay => new TextObject(Ids.AnswerHolyDay).SetTextVariable(PlaceToken, answer.Place?.Name),
        TalkTopic.VisitsYou => new TextObject(Ids.AnswerVisitsYou).SetTextVariable(PlaceToken, answer.Place?.Name),
        TalkTopic.VisitsLord => new TextObject(Ids.AnswerVisitsLord).SetTextVariable(LordToken, answer.Hero?.Name).SetTextVariable(PlaceToken, answer.Place?.Name),
        TalkTopic.Rest => new TextObject(Ids.AnswerRest).SetTextVariable(PlaceToken, answer.Place?.Name),
        TalkTopic.Supplies => new TextObject(Ids.AnswerSupplies).SetTextVariable(PlaceToken, answer.Place?.Name),
        TalkTopic.Travel => new TextObject(Ids.AnswerTravel).SetTextVariable(PlaceToken, answer.Place?.Name),
        _ => new TextObject(Ids.AnswerNothing),
    };

    // No names, no places, no days.
    private static TextObject ForStranger(TalkTopic topic) => topic switch
    {
        TalkTopic.Siege or TalkTopic.AtTheWalls or TalkTopic.Raid or TalkTopic.Defend or TalkTopic.Secure or TalkTopic.GathersArmy or TalkTopic.JoinsArmy or TalkTopic.WithArmy => new TextObject(Ids.StrangerWar),
        TalkTopic.Homeward or TalkTopic.Tournament or TalkTopic.Pilgrimage or TalkTopic.HolyDay or TalkTopic.Supplies or TalkTopic.Travel => new TextObject(Ids.StrangerTravel),
        TalkTopic.Recover or TalkTopic.AtHome or TalkTopic.VisitsYou or TalkTopic.VisitsLord or TalkTopic.Rest => new TextObject(Ids.StrangerRest),
        TalkTopic.OwnVillage or TalkTopic.Patrol or TalkTopic.Chase => new TextObject(Ids.StrangerPatrol),
        _ => new TextObject(Ids.StrangerNothing),
    };

    private static TextObject? ForDays(in LordAnswer answer)
    {
        if (answer.Days <= 0) return null;
        bool isRide = answer.Topic is TalkTopic.Patrol or TalkTopic.OwnVillage;
        if (answer.Days == 1) return new TextObject(isRide ? Ids.OneMoreDay : Ids.UntilTomorrow);
        return new TextObject(isRide ? Ids.MoreDaysRiding : Ids.MoreDaysHere).SetTextVariable(DaysToken, answer.Days);
    }

    private static TextObject? ForNext(in LordAnswer answer) => answer.Next switch
    {
        TalkNext.Home => new TextObject(Ids.NextHome).SetTextVariable(PlaceToken, answer.NextPlace?.Name),
        TalkNext.Patrol => new TextObject(Ids.NextPatrol),
        TalkNext.Outing => new TextObject(Ids.NextOuting),
        TalkNext.Goal => new TextObject(Ids.NextPlace).SetTextVariable(PlaceToken, answer.NextPlace?.Name),
        _ => null,
    };

    private const string EnemyToken = "ENEMY";
    private const string DaysToken = "DAYS";
    #endregion

    #region Army screen
    public static TextObject HatesYou(Hero lord) => new TextObject(Ids.HatesYou).SetTextVariable(LordToken, lord.Name);
    #endregion

    internal static class Ids
    {
        #region Settings
        public const string ModName = "{=CAI_q7RkT2z}Campaign AI Overhaul";
        public const string GroupTechnical = "{=CAI_Vd4mX9e}Technical settings";
        public const string LoggingEnabled = "{=CAI_bW8nJ5s}Logging for debugging";
        public const string LoggingEnabledHint = "{=CAI_hY3cL6p}Logging for debugging (English only). [Default: disabled]";
        public const string GroupGoals = "{=CAI_7b8UPq9}Goals";
        public const string KeepGoals = "{=CAI_8EckDoS}Lords finish what they start";
        public const string KeepGoalsHint = "{=CAI_CvZ1Kji}Lords keep their target until it is reached, impossible or something clearly more important happens. Parties of your own clan are not affected. [Default: enabled]";
        public const string SecureCastles = "{=CAI_Rk3vZ8q}Lords secure what they capture";
        public const string SecureCastlesHint = "{=CAI_n5TwY1d}After a siege the army fills up the garrison and stays for a day, unless help is needed nearby. Armies too weak to hold a place are less eager to besiege it. Parties of your own clan are not affected. [Default: enabled]";
        public const string HelpBesieged = "{=CAI_Hq4xW7m}Lords help besieged places";
        public const string HelpBesiegedHint = "{=CAI_t9LbV2e}When a town or castle of their realm is besieged, lords count everybody who can be there in time. If that is enough to win, they all go. An army that besieges an enemy place turns back to save one of its own, and attackers avoid places that would get too much help. This also works against your sieges. Parties of your own clan are not affected. [Default: enabled]";
        public const string BreakIn = "{=CAI_Bk3nQz7}Lords break into besieged places";
        public const string BreakInHint = "{=CAI_u8RfWm2}When nobody can save a besieged town or castle from outside, lords of its realm may fight their way in, two parties at most: the owner's clan, close family and good friends. When their realm has only one or two towns and castles left, more than two may come, and its ruler defends them like his own. It depends on their bond, their courage and whether the place can still hold. They lose men on the way in and stay until the siege is over. The stock of a besieged place then feeds the parties inside, yours too. Only works with 'Lords help besieged places'. The patrol party of a besieged place may slip back in at night, yours too. Lords and companions of your clan never break in by themselves. [Default: enabled]";
        public const string BreakInMaxMen = "{=CAI_Nx5TjL4}Most men for a break-in";
        public const string BreakInMaxMenHint = "{=CAI_y2HsVc9}Lords with more men do not break into a besieged place. The ruler and the owner's clan may, and so may everybody when the realm has only one or two towns and castles left. The same goes for you, with all men of your army together, even when lords do not break in. [Default: 200]";
        public const string FightArmies = "{=CAI_Jh7wQe3}Armies fight enemy armies";
        public const string FightArmiesHint = "{=CAI_v4GnXs6}An army goes for an enemy army up to half a day away when it can win and catch it, instead of marching past it to a siege. Then it returns to its target. Brave leaders accept worse odds. It gives up after a day and does not leave a siege that has begun. This also works against your army. Parties of your own clan are not affected. [Default: enabled]";
        public const string OneWarAtATime = "{=CAI_IEIP9om}Realms fight one war at a time";
        public const string OneWarAtATimeHint = "{=CAI_E8H23br}A ruler with several enemies at his borders picks one main enemy and attacks him first. Against too many enemies his realm only defends itself and retakes places of its own culture. Lords whose home is threatened and unhappy lords do not join the armies of others. If you rule, your war strategy in the kingdom screen decides whom to attack. Parties of your own clan are not affected. [Default: enabled]";
        public const string RecoverFirst = "{=CAI_HyyQ0D7}Beaten lords recover first";
        public const string RecoverFirstHint = "{=CAI_WKnnetk}A lord with less than 40% of the men he can pay for stops raids, sieges, chases and patrols. He recruits, heals and buys food until he has 80% again, for 14 days at most. He still defends places of his realm. Parties of your own clan are not affected. [Default: enabled]";
        public const string ReturnWithFewMen = "{=CAI_Rw7nF2k}Lords return with few men";
        public const string ReturnWithFewMenHint = "{=CAI_g5MzT8v}A new lord party starts with 7 to 20 men in the closest place of its clan or realm, for example when a beaten lord returns. The men come from the garrison of his clan and from volunteers he pays for. Mercenaries bring their own troops. The parties at the start of a campaign stay the same. Parties of your own clan are not affected. [Default: enabled]";
        public const string HireOwnTroops = "{=CAI_Hj4pC9s}Mercenaries hire their own troops";
        public const string HireOwnTroopsHint = "{=CAI_x3QbL6d}Mercenaries in the service of a realm can hire a few troops of their own kind when they enter a town, once a day at most and for the normal price. Parties of your own clan are not affected. [Default: enabled]";
        public const string FreeCaptives = "{=CAI_LkFZg6R}Lords free captives";
        public const string FreeCaptivesHint = "{=CAI_mikVVAP}A lord who hears that his ruler, a relative or a friend was captured is twice as eager to chase the captor when he is close by. Armies prefer to besiege the town or castle where a lord of their realm is held, most of all their ruler. News takes time to travel. You count like every other captive. Parties of your own clan are not affected. [Default: enabled]";
        public const string TakeRevenge = "{=CAI_9lw0Tgg}Lords take revenge";
        public const string TakeRevengeHint = "{=CAI_rpdeUpW}A lord who was captured, or whose clan had a village raided, prefers to chase and besiege the clan that did it, for 21 days. This also works against you. A clan that has a blood feud with you does so as long as the feud lasts. With the mod Bonds of Calradia and 'Lords follow love and hatred', a lord also wants revenge on the clan of somebody he holds a grudge against, for example for a killed relative. That never works against you. Parties of your own clan are not affected. [Default: enabled]";
        public const string RaidsFollowCharacter = "{=CAI_Yx3Rj8C}Raids follow character and anger";
        public const string RaidsFollowCharacterHint = "{=CAI_p6KdU0h}Cruel lords raid more often, merciful lords seldom. Lords prefer rich villages and those of clans they hate or want revenge on, and leave very poor villages alone. This also works against you. Parties of your own clan are not affected. [Default: enabled]";
        public const string CalmTimes = "{=CAI_Cw6tLm3}Lords enjoy calm times";
        public const string CalmTimesHint = "{=CAI_h2VqRz8}In peace, and in a war far away from their own land, lords take their time once their party is strong enough. They stay at home for some days, always in the same place, then ride around their land, then go to a tournament or visit a friend. It ends at once when a place needs help, an army calls or their food runs out. With the mod Dramalord or Bonds of Calradia, a friend or lover may also visit you when you stay in a town or castle of their realm. Parties of your own clan are not affected. [Default: enabled]";
        public const string AskLords = "{=CAI_Wy5dKp1}Ask lords what they are doing";
        public const string AskLordsHint = "{=CAI_m8XsBn4}Adds the question 'What are you doing at the moment?' to conversations with lords who lead a party. Friends and lords of your realm tell you everything, strangers only a little. Enemies and lords who dislike you cannot be asked. [Default: enabled]";
        public const string ShowReasons = "{=CAI_Tq8Wz2F}Lords show their reasons";
        public const string ShowReasonsHint = "{=CAI_d4NsKx7}The tooltips of lords and armies of your realm and its allies show why they go somewhere, for example to free a captive or to take revenge, or what their next goal is. Parties of your own clan are not affected. [Default: enabled]";
        public const string OtherModsInfluence = "{=CAI_Lm9sYc4}Other mods may influence lords";
        public const string OtherModsInfluenceHint = "{=CAI_a7VrJt3}Other mods can make a place more or less attractive to lords, or keep them from a new siege or raid. The lords still decide for themselves. Only matters when you use a mod that does this. Parties of your own clan are not affected. [Default: enabled]";
        public const string BanditsRunAway = "{=CAI_pZ3kVw8}Bandits run away properly";
        public const string BanditsRunAwayHint = "{=CAI_H6yTc1M}In the unmodded game, bandits who live near a town run back and forth in front of it when they are afraid of its garrison, or simply stand still. With this setting they run straight away for a while, as they do everywhere else. When a town they fear is only on their way, they walk around it. [Default: enabled]";
        public const string GroupBellumCivile = "{=CAI_eeH5dGu}Bellum Civile";
        public const string FollowWarAims = "{=CAI_Op0XCBA}Lords follow war aims";
        public const string FollowWarAimsHint = "{=CAI_XmnLUXU}Only works with the mod Bellum Civile. Lords prefer the places that the aim of their war names, and armies those their leader's clan has a claim to. They are less eager to raid villages that already brought war score. A ruler also looks at the aim and the war score when he picks his main enemy. Parties of your own clan are not affected. [Default: enabled]";
        public const string FeudsAndRebellions = "{=CAI_OODUCRN}Feuds and rebellions come first";
        public const string FeudsAndRebellionsHint = "{=CAI_P6rvxCJ}Only works with the mod Bellum Civile. In a private feud both sides fight for the disputed place and mostly leave the others alone. In a rebellion the realm fights the rebels first. A foreign realm that besieges it comes before both. Parties of your own clan are not affected. [Default: enabled]";
        public const string WarWill = "{=CAI_5TEOnEq}Lords tire of war";
        public const string WarWillHint = "{=CAI_uZjVqy6}Only works with the mod Bellum Civile. Lords whose clan has a war will under 25 begin fewer sieges and raids. While peace is being negotiated, nobody begins a siege or raid against that enemy. Lords still defend and help. Parties of your own clan are not affected. [Default: enabled]";
        public const string GroupLoveAndHatred = "{=CAI_Dr5mWq8}Love and hatred (Dramalord, Bonds of Calradia)";
        public const string LoveAndHatred = "{=CAI_Lv2xHt6}Lords follow love and hatred";
        public const string LoveAndHatredHint = "{=CAI_s9EbKc3}Only works with the mod Dramalord or Bonds of Calradia. Lords treat lovers, betrothed and secret spouses like a wife or husband: they free them, and break into a besieged place for them. Friends count, too. A lord who deeply resents someone does not free him, does not help his besieged places and does not march in one army with him. Rulers, family and the own clan are exceptions. A lord who hates you cannot be called to your army, unless you rule. Parties of your own clan are not affected. [Default: enabled]";
        public const string GroupFaith = "{=CAI_Fv8tRq3}Faith (Faiths of Calradia)";
        public const string FollowFaith = "{=CAI_h6WzLk9}Lords follow their faith";
        public const string FollowFaithHint = "{=CAI_Ps2nXd7}Only works with the mod Faiths of Calradia. Practising and devout lords want lost holy towns of their faith back, and their ruler thinks of these towns when he picks his main enemy. They chase enemies who carry a relic of their faith, you too. They raid villages of their own faith less and those of a hostile faith more, and help a besieged holy town even when they dislike their ruler. In calm times they go on a pilgrimage once a season and spend holy days in a holy town. Parties of your own clan are not affected. [Default: enabled]";
        #endregion

        #region Reasons
        public const string ReasonCaptiveThere = "{=CAI_Zb6RgP1}Reason: {LORD} is held captive there.";
        public const string ReasonCaptiveWithThem = "{=CAI_j9VtEa3}Reason: {LORD} is a captive of the chased party.";
        public const string ReasonRevenge = "{=CAI_Mw5Hc0Y}Reason: revenge on the clan {CLAN}.";
        public const string ReasonRevengeForRelative = "{=CAI_Vq3nRb7}Reason: revenge on the clan {CLAN} for a killed relative.";
        public const string ReasonHolyTown = "{=CAI_Yb4JmG1}Reason: {PLACE} is holy to their faith.";
        public const string ReasonRelicWithThem = "{=CAI_q9KcTv5}Reason: {LORD} carries a relic of their faith.";
        public const string ReasonRelicThere = "{=CAI_Hx3RfW8}Reason: the relic in {PLACE}.";
        public const string ReasonHostileFaith = "{=CAI_z7NpEa2}Reason: the people of this village follow a hostile faith.";
        public const string ReasonMainEnemy = "{=CAI_x2LfQo8}Reason: {REALM} is the main enemy of the realm.";
        public const string ReasonOwnPlaceInDanger = "{=CAI_B7yUdS4}Reason: a place of their own clan is in danger.";
        public const string ReasonEnoughHelp = "{=CAI_r1KnJi6}Reason: enough lords can be there in time to save this place.";
        public const string ReasonBadRelations = "{=CAI_Gv3TmX9}Reason: bad relations with {LORD}.";
        public const string ReasonCruelCharacter = "{=CAI_c8PzWe5}Reason: a cruel character.";
        public const string ReasonRichVillage = "{=CAI_Ya0DhB2}Reason: a rich village.";
        public const string ReasonRecovering = "{=CAI_k6QsNu4}Reason: the party is weak and recovers first.";
        public const string ReasonSecuring = "{=CAI_F9oLxV7}Reason: this place was just taken and needs protection.";
        public const string NextGoal = "{=CAI_e3CgRt1}Next goal: {PLACE}";
        public const string ReasonDisputedPlace = "{=CAI_BwVM6PS}Reason: this place is disputed in a private feud.";
        public const string ReasonWarAim = "{=CAI_3A62rCf}Reason: this place is an aim of the war.";
        public const string ReasonClanClaim = "{=CAI_P7Bl5DB}Reason: their clan has a claim to this place.";
        public const string ReasonAgainstRebels = "{=CAI_udwagox}Reason: the rebels are fought first.";
        public const string ReasonBreaksIn = "{=CAI_Wd6PaE1}Reason: nobody can save this place from outside, so they want to break in.";
        public const string ReasonBeatsArmy = "{=CAI_Eq8zUk2}Reason: they can beat this enemy army.";
        public const string ReasonOtherMod = "{=CAI_Kd2hNw8}Reason: {TEXT}";
        public const string ReasonAtHome = "{=CAI_Ut3gFx9}Reason: calm times, so they rest at home.";
        public const string ReasonOwnVillage = "{=CAI_e7JrMc2}Reason: they look after their own village.";
        public const string ReasonTournament = "{=CAI_Ns4hQv6}Reason: the tournament in {PLACE}.";
        public const string ReasonVisiting = "{=CAI_z1PkYw5}Reason: a visit to {LORD}.";
        public const string ReasonPilgrimage = "{=CAI_Cu5VsM6}Reason: a pilgrimage to {PLACE}.";
        public const string ReasonHolyDay = "{=CAI_k1DyQj4}Reason: the holy day in {PLACE}.";
        public const string ReasonResting = "{=CAI_Ob9cTd7}Reason: calm times, so they rest in a friendly town.";
        #endregion

        #region Question to a lord
        public const string AskPlans = "{=CAI_Rt5vHj2}What are you doing at the moment?";
        public const string AnswerSiege = "{=CAI_a4LpXc8}We are marching on {PLACE}, and we mean to take it.";
        public const string AnswerAtTheWalls = "{=CAI_Gk9wSz3}We are laying siege to {PLACE}.";
        public const string AnswerRaid = "{=CAI_n6QyDb1}I am going to raid {PLACE}.";
        public const string AnswerDefend = "{=CAI_Vf2mTe7}{PLACE} is under attack. I am riding to its aid.";
        public const string AnswerSecure = "{=CAI_u3BxRk5}We have only just taken {PLACE}. I am staying to make sure we keep it.";
        public const string AnswerRecover = "{=CAI_Jd8nWq4}My party has seen better days. I am looking for men, food and some rest.";
        public const string AnswerChase = "{=CAI_i5ZgPv9}I am after this party: {ENEMY}.";
        public const string AnswerGathersArmy = "{=CAI_Ex1cYu6}I am gathering an army. We set out when everybody is here.";
        public const string AnswerJoinsArmy = "{=CAI_Nf5kTq8}I am on my way to join the army of {LORD}.";
        public const string AnswerJoinsYou = "{=CAI_x7RwJb3}I am on my way to join your army.";
        public const string AnswerWithArmy = "{=CAI_o7KsNh2}I am riding with the army of {LORD}.";
        public const string AnswerWithYou = "{=CAI_Mb4tFl8}I am riding with you, as you well know.";
        public const string AnswerAtHome = "{=CAI_y9RdVw3}I am at home here in {PLACE}, looking after my affairs.";
        public const string AnswerHomeward = "{=CAI_Pc6hJx1}I am on my way home to {PLACE}.";
        public const string AnswerOwnVillage = "{=CAI_q2TzGm5}I am looking after {PLACE}. The people there should see their lord now and then.";
        public const string AnswerPatrol = "{=CAI_Lh8bEs7}I am riding around {PLACE} to keep the roads safe.";
        public const string AnswerTournament = "{=CAI_w3NkCy4}There is a tournament in {PLACE}, and I do not want to miss it.";
        public const string AnswerPilgrimage = "{=CAI_Rn8HbZ7}I am on a pilgrimage. {PLACE} is holy to my faith.";
        public const string AnswerHolyDay = "{=CAI_e4LgUw9}I want to spend the holy day in {PLACE}.";
        public const string AnswerVisitsYou = "{=CAI_Dz5pUr9}I have come to see you in {PLACE}.";
        public const string AnswerVisitsLord = "{=CAI_f1XvQa6}I am visiting {LORD} in {PLACE}.";
        public const string AnswerRest = "{=CAI_Sj7gMt2}I am taking a few quiet days in {PLACE}.";
        public const string AnswerSupplies = "{=CAI_b8WcHn4}We need food, so I am going to buy some in {PLACE}.";
        public const string AnswerTravel = "{=CAI_Yk2rLd8}I am on my way to {PLACE}.";
        public const string AnswerNothing = "{=CAI_t6FqZe3}Nothing in particular at the moment.";
        public const string UntilTomorrow = "{=CAI_Aw9sBp1}I will stay until tomorrow.";
        public const string MoreDaysHere = "{=CAI_h4JmVx7}I will stay for about {DAYS} more days.";
        public const string OneMoreDay = "{=CAI_Kn3yTg5}One more day of that is enough.";
        public const string MoreDaysRiding = "{=CAI_r8DcPw2}That will take me about {DAYS} more days.";
        public const string NextHome = "{=CAI_Fu1kXs9}After that I am going home to {PLACE}.";
        public const string NextPatrol = "{=CAI_v5HzRb6}After that I will ride around my land.";
        public const string NextOuting = "{=CAI_Qm7eGj4}After that I will look for a tournament or visit a friend.";
        public const string NextPlace = "{=CAI_c2NtLy8}After that I am going to {PLACE}.";
        public const string StrangerWar = "{=CAI_Zx6wKf3}There is a war. More than that you will not hear from me.";
        public const string StrangerTravel = "{=CAI_j9PbUd1}I am traveling. Where to is my own business.";
        public const string StrangerRest = "{=CAI_Hs4vCq7}I am resting, nothing more.";
        public const string StrangerPatrol = "{=CAI_l3TgMr5}I am keeping the roads safe.";
        public const string StrangerNothing = "{=CAI_Bt8xWn2}Nothing that would interest you.";
        #endregion

        #region Break-ins
        public const string BrokeIn = "{=CAI_g7ZtKo5}{LORD} has broken into {PLACE} and lost {MEN} men on the way in.";
        public const string TooManyMen = "{=CAI_Qe4LbX8}You have too many men to break in. At most {MEN} can get through.";
        #endregion

        #region Army screen
        public const string HatesYou = "{=CAI_Zn7uYf4}{LORD} hates you and will not join your army.";
        #endregion
    }
}