namespace CampaignAIOverhaul.Core;

// The names other mods see. Written out on purpose, not ToString(): renaming one of our values must never break another mod.
internal static class ApiNames
{
    // Null = nothing other mods could use.
    internal static string? Of(GoalKind kind) => kind switch
    {
        GoalKind.Siege => "Siege",
        GoalKind.Raid => "Raid",
        GoalKind.Defend => "Defend",
        GoalKind.Visit => "Visit",
        GoalKind.Patrol => "Patrol",
        GoalKind.Secure => "Secure",
        GoalKind.Chase => "Chase",
        _ => null,
    };

    internal static string? Of(ReasonKind kind) => kind switch
    {
        ReasonKind.CaptiveThere => "CaptiveThere",
        ReasonKind.CaptiveWithThem => "CaptiveWithThem",
        ReasonKind.Revenge => "Revenge",
        ReasonKind.RevengeForRelative => "RevengeForRelative",
        ReasonKind.HolyTown => "HolyTown",
        ReasonKind.RelicWithThem => "RelicWithThem",
        ReasonKind.RelicThere => "RelicThere",
        ReasonKind.HostileFaith => "HostileFaith",
        ReasonKind.DisputedPlace => "DisputedPlace",
        ReasonKind.WarAim => "WarAim",
        ReasonKind.ClanClaim => "ClanClaim",
        ReasonKind.AgainstRebels => "AgainstRebels",
        ReasonKind.MainEnemy => "MainEnemy",
        ReasonKind.OwnPlaceInDanger => "OwnPlaceInDanger",
        ReasonKind.EnoughHelp => "EnoughHelp",
        ReasonKind.BreaksIn => "BreaksIn",
        ReasonKind.BadRelations => "BadRelations",
        ReasonKind.CruelCharacter => "CruelCharacter",
        ReasonKind.RichVillage => "RichVillage",
        ReasonKind.Recovering => "Recovering",
        ReasonKind.Securing => "Securing",
        ReasonKind.AtHome => "AtHome",
        ReasonKind.OwnVillage => "OwnVillage",
        ReasonKind.Tournament => "Tournament",
        ReasonKind.Visiting => "Visiting",
        ReasonKind.Resting => "Resting",
        ReasonKind.Pilgrimage => "Pilgrimage",
        ReasonKind.HolyDay => "HolyDay",
        ReasonKind.BeatsArmy => "BeatsArmy",
        ReasonKind.OtherMod => "OtherMod",
        ReasonKind.NextGoal => "NextGoal",
        _ => null,
    };
}
