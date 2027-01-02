using System;
using CampaignAIOverhaul.Behaviors;
using CampaignAIOverhaul.Core;
using CampaignAIOverhaul.Diagnostics;
using CampaignAIOverhaul.Models;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CampaignAIOverhaul;

public class SubModule : MBSubModuleBase
{
    private static bool _isPatched;

    protected override void OnSubModuleLoad()
    {
        base.OnSubModuleLoad();
        McmBridge.Load();
    }

    protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
    {
        base.OnGameStart(game, gameStarterObject);
        if (Campaign.Current is not { GameMode: CampaignGameMode.Campaign } || gameStarterObject is not CampaignGameStarter starter) return;
        ModSettings.Reload();
        NewCastles.Clear();
        Reliefs.Clear();
        BreakIns.Clear();
        WarPlans.Clear();
        Captives.Clear();
        Grudges.Clear();
        BondsGrudges.Clear();
        Raids.Clear();
        Politics.Clear();
        CalmTimes.Clear();
        Devotions.Clear();
        Returns.Clear();
        BanditFlight.Clear();
        Influences.ForgetErrors();
        BellumApi.Connect();
        HarvestApi.Connect();
        HeartsLog.Clear();
        TargetLog.Clear();
        DramalordApi.Connect();
        BondsApi.Connect();
        FaithLog.Clear();
        FaithsApi.Connect();
        SiegeLog sieges = new();
        starter.AddModel(new CaiTargetScoreCalculatingModel());
        starter.AddModel(new CaiArmyManagementCalculationModel());
        Campaign.Current.AddCampaignEventReceiver(new GoalKeeper(sieges));
        Campaign.Current.AddCampaignEventReceiver(new CastleKeeper());
        Campaign.Current.AddCampaignEventReceiver(new SiegeWatcher(sieges));
        Campaign.Current.AddCampaignEventReceiver(new SiegeFoodKeeper());
        Campaign.Current.AddCampaignEventReceiver(new SiegeEngineKeeper());
        Campaign.Current.AddCampaignEventReceiver(new NightRunner());
        Campaign.Current.AddCampaignEventReceiver(new PoliticsWatcher());
        Campaign.Current.AddCampaignEventReceiver(new CaptiveKeeper());
        Campaign.Current.AddCampaignEventReceiver(new RaidWatcher());
        Campaign.Current.AddCampaignEventReceiver(new FaithWatcher());
        Campaign.Current.AddCampaignEventReceiver(new ReturnKeeper());
        Campaign.Current.AddCampaignEventReceiver(new LordDialog());
        ApplyPatches();
    }

    // Not in OnSubModuleLoad: patching runs the field initializers of CampaignUIHelper, and one of them reads a game text (GameTexts).
    // Those are only loaded when a game starts. Too early, and the class would stay broken for the whole session.
    // Once per session: a second PatchAll would run every patch twice. Without a campaign the patches do nothing.
    private static void ApplyPatches()
    {
        if (_isPatched) return;
        _isPatched = true;
        try
        {
            new Harmony(ModInfo.HarmonyId).PatchAll(typeof(SubModule).Assembly);
        }
        catch (Exception ex)
        {
            CaiLog.Error("The Harmony patches could not be applied. Lords do not show their reasons, beaten lords return as in the game and nothing limits your own break-ins, bandits near towns run back and forth, lords who defend a place never run from its attacker, and besiegers and lords in the open field follow the special rules of the game for the player. Everything else works.", ex);
        }
    }
}
