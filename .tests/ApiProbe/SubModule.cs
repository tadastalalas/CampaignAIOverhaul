using System;
using System.IO;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CaiApiProbe;

public class SubModule : MBSubModuleBase
{
    private const string ModId = "CaiApiProbe";

    private static readonly string Root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(SubModule).Assembly.Location)!, "..", ".."));

    private static string? _visit, _peaceful;
    private static bool _fails;
    private static int _siegesAsked, _siegesRefused; // since the last daily line

    protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
    {
        base.OnGameStart(game, gameStarterObject);
        if (game.GameType is not Campaign) return;
        ReadSettings();
        Write($"=== start | version {CampaignAi.Version?.ToString() ?? "not found"} | missing calls: {string.Join(", ", Missing())} | visit {_visit ?? "-"}, peaceful {_peaceful ?? "-"}, fail {_fails}");
        bool? isRegistered = _visit != null || _peaceful != null || _fails ? CampaignAi.RegisterInfluence?.Invoke(ModId, FactorFor, ReasonFor) : CampaignAi.RemoveInfluence?.Invoke(ModId);
        Write($"{(_visit != null || _peaceful != null || _fails ? "registered" : "removed")}: {isRegistered}");
        Campaign.Current.AddCampaignEventReceiver(new Daily());
    }

    private static string[] Missing() => new (string Name, object? Call)[]
    {
        ("GetGoalKind", CampaignAi.GetGoalKind), ("GetGoalTarget", CampaignAi.GetGoalTarget), ("GetReasonKind", CampaignAi.GetReasonKind), ("GetReasonText", CampaignAi.GetReasonText),
        ("GetMainEnemy", CampaignAi.GetMainEnemy), ("RegisterInfluence", CampaignAi.RegisterInfluence), ("RemoveInfluence", CampaignAi.RemoveInfluence),
    }.Where(one => one.Call == null).Select(one => one.Name).DefaultIfEmpty("none").ToArray();

    private static float FactorFor(MobileParty lord, Settlement target, string kind)
    {
        if (_fails) throw new InvalidOperationException("The test mod fails on purpose.");
        if (kind == "Siege")
        {
            _siegesAsked++;
            if (IsPeaceful(lord.MapFaction))
            {
                _siegesRefused++;
                return 0f;
            }
        }

        return IsFeast(target, kind) ? 2f : 1f;
    }

    // Both names count: "Kingdom of Vlandia" and "Vlandia". "all" = every realm.
    private static bool IsPeaceful(IFaction? realm) => _peaceful != null && realm != null && (_peaceful == "all" || realm.Name.ToString() == _peaceful || realm.InformalName.ToString() == _peaceful);

    private static string? ReasonFor(MobileParty lord, Settlement target, string kind) => IsFeast(target, kind) ? "a feast of the API test." : null;

    private static bool IsFeast(Settlement target, string kind) => kind == "Visit" && _visit != null && target.Name.ToString() == _visit;

    private static void ReadSettings()
    {
        _visit = _peaceful = null;
        _fails = false;
        string path = Path.Combine(Root, "Probe.txt");
        if (!File.Exists(path)) return;
        foreach (string line in File.ReadAllLines(path))
        {
            string[] parts = line.Split(new[] { '=' }, 2);
            if (line.StartsWith("#") || parts.Length < 2) continue;
            string value = parts[1].Trim();
            switch (parts[0].Trim())
            {
                case "visit": _visit = value; break;
                case "peaceful": _peaceful = value; break;
                case "fail": _fails = value == "yes"; break;
            }
        }
    }

    private static void Write(string text)
    {
        string folder = Path.Combine(Root, "logs");
        Directory.CreateDirectory(folder);
        File.AppendAllText(Path.Combine(folder, "CaiApiProbe.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {text}{Environment.NewLine}");
    }

    // Once a day: how many lords have which goal, what some of them want and why, and the main enemies.
    private sealed class Daily : CampaignEventReceiver
    {
        private const int Shown = 12;

        public override void DailyTick()
        {
            MobileParty[] lords = MobileParty.AllLordParties.Where(party => party.LeaderHero != null && party.IsActive).ToArray();
            Write($"{CampaignTime.Now} | goals: " + string.Join(", ", lords.GroupBy(lord => CampaignAi.GetGoalKind?.Invoke(lord) ?? "none").Select(group => $"{group.Key} {group.Count()}")));
            if (_visit != null && Settlement.All.All(place => place.Name.ToString() != _visit)) Write($"  WRONG NAME: there is no place called {_visit}");
            if (_peaceful != null && !Kingdom.All.Any(realm => !realm.IsEliminated && IsPeaceful(realm))) Write($"  WRONG NAME: there is no realm called {_peaceful}");
            if (_visit != null) Write($"  on their way to {_visit}: {lords.Count(lord => CampaignAi.GetGoalKind?.Invoke(lord) == "Visit" && CampaignAi.GetGoalTarget?.Invoke(lord)?.Name.ToString() == _visit)}, inside: {lords.Count(lord => lord.CurrentSettlement?.Name.ToString() == _visit)}");
            foreach (MobileParty lord in lords.Where(lord => _visit != null && lord.TargetSettlement?.Name.ToString() == _visit)) Write($"  to {_visit}: {lord.LeaderHero.Name} ({lord.MapFaction?.Name}) | {lord.DefaultBehavior} | {CampaignAi.GetReasonKind?.Invoke(lord) ?? "no reason"} | {CampaignAi.GetReasonText?.Invoke(lord)}");
            Write($"  asked about sieges: {_siegesAsked}, refused: {_siegesRefused}");
            _siegesAsked = _siegesRefused = 0;
            if (_peaceful != null) Write($"  sieges by {_peaceful}: {lords.Count(lord => IsPeaceful(lord.MapFaction) && lord.BesiegedSettlement != null)}, goals: {lords.Count(lord => IsPeaceful(lord.MapFaction) && CampaignAi.GetGoalKind?.Invoke(lord) == "Siege")}");
            foreach (Kingdom realm in Kingdom.All.Where(realm => !realm.IsEliminated && CampaignAi.GetMainEnemy?.Invoke(realm) != null)) Write($"  {realm.Name} fights {CampaignAi.GetMainEnemy!(realm)!.Name} first");
            foreach (MobileParty lord in lords.Where(lord => CampaignAi.GetReasonKind?.Invoke(lord) != null).OrderByDescending(lord => lord.Army != null).Take(Shown))
            {
                Write($"  {lord.LeaderHero.Name} ({lord.MapFaction?.Name}{(lord.Army == null ? "" : lord.Army.LeaderParty == lord ? ", leads an army" : ", in an army")}): {CampaignAi.GetGoalKind?.Invoke(lord)} {CampaignAi.GetGoalTarget?.Invoke(lord)?.Name} | {CampaignAi.GetReasonKind?.Invoke(lord)} | {CampaignAi.GetReasonText?.Invoke(lord)}");
            }
        }
    }
}
