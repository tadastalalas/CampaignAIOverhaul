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
        public const string TakeRevengeHint = "{=CAI_rpdeUpW}A lord who was captured, or whose clan had a village raided, prefers to chase and besiege the clan that did it, for 21 days. This also works against you. A clan that has a blood feud with you does so as long as the feud lasts. Parties of your own clan are not affected. [Default: enabled]";
        public const string RaidsFollowCharacter = "{=CAI_Yx3Rj8C}Raids follow character and anger";
        public const string RaidsFollowCharacterHint = "{=CAI_p6KdU0h}Cruel lords raid more often, merciful lords seldom. Lords prefer rich villages and those of clans they hate or want revenge on, and leave very poor villages alone. This also works against you. Parties of your own clan are not affected. [Default: enabled]";
        public const string ShowReasons = "{=CAI_Tq8Wz2F}Lords show their reasons";
        public const string ShowReasonsHint = "{=CAI_d4NsKx7}The tooltips of lords and armies of your realm and its allies show why they go somewhere, for example to free a captive or to take revenge, or what their next goal is. Parties of your own clan are not affected. [Default: enabled]";
        public const string OtherModsInfluence = "{=CAI_Lm9sYc4}Other mods may influence lords";
        public const string OtherModsInfluenceHint = "{=CAI_a7VrJt3}Other mods can make a place more or less attractive to lords, or keep them from a new siege or raid. The lords still decide for themselves. Only matters when you use a mod that does this. Parties of your own clan are not affected. [Default: enabled]";
        public const string GroupBellumCivile = "{=CAI_eeH5dGu}Bellum Civile";
        public const string FollowWarAims = "{=CAI_Op0XCBA}Lords follow war aims";
        public const string FollowWarAimsHint = "{=CAI_XmnLUXU}Only works with the mod Bellum Civile. Lords prefer the places that the aim of their war names, and armies those their leader's clan has a claim to. They are less eager to raid villages that already brought war score. A ruler also looks at the aim and the war score when he picks his main enemy. Parties of your own clan are not affected. [Default: enabled]";
        public const string FeudsAndRebellions = "{=CAI_OODUCRN}Feuds and rebellions come first";
        public const string FeudsAndRebellionsHint = "{=CAI_P6rvxCJ}Only works with the mod Bellum Civile. In a private feud both sides fight for the disputed place and mostly leave the others alone. In a rebellion the realm fights the rebels first. A foreign realm that besieges it comes before both. Parties of your own clan are not affected. [Default: enabled]";
        public const string WarWill = "{=CAI_5TEOnEq}Lords tire of war";
        public const string WarWillHint = "{=CAI_uZjVqy6}Only works with the mod Bellum Civile. Lords whose clan has a war will under 25 begin fewer sieges and raids. While peace is being negotiated, nobody begins a siege or raid against that enemy. Lords still defend and help. Parties of your own clan are not affected. [Default: enabled]";
        public const string GroupDramalord = "{=CAI_Dr5mWq8}Dramalord";
        public const string LoveAndHatred = "{=CAI_Lv2xHt6}Lords follow love and hatred";
        public const string LoveAndHatredHint = "{=CAI_s9EbKc3}Only works with the mod Dramalord. Lords treat lovers, betrothed and secret spouses like a wife or husband: they free them, and break into a besieged place for them. Friends count, too. A lord who deeply resents someone does not free him, does not help his besieged places and does not march in one army with him. Rulers, family and the own clan are exceptions. A lord who hates you cannot be called to your army, unless you rule. Parties of your own clan are not affected. [Default: enabled]";
        #endregion

        #region Reasons
        public const string ReasonCaptiveThere = "{=CAI_Zb6RgP1}Reason: {LORD} is held captive there.";
        public const string ReasonCaptiveWithThem = "{=CAI_j9VtEa3}Reason: {LORD} is a captive of the chased party.";
        public const string ReasonRevenge = "{=CAI_Mw5Hc0Y}Reason: revenge on the clan {CLAN}.";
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
        public const string ReasonOtherMod = "{=CAI_Kd2hNw8}Reason: {TEXT}";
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