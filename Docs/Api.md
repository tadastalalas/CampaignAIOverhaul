# API for other mods

Your mod can ask Campaign AI Overhaul what a lord is up to and why, and it can make a place more or less attractive to him.
The lords still decide for themselves: there are no direct orders.

- Everything is in one public static class: `CampaignAIOverhaul.CampaignAIIntegration`, in the assembly `CampaignAIOverhaul`.
- You do not need our DLL. The calls only use types of the game and of .NET, so you can find them by name. Without our mod your mod just goes on.
- Calls may be added, but none is ever changed or removed. `ApiVersion` is 1.
- No call throws. An answer we do not have is `null`.

## Read

| Call | Answer |
|---|---|
| `string? GetGoalKind(MobileParty party)` | What he is after: `Siege`, `Raid`, `Defend`, `Visit`, `Patrol`, `Secure` (stays in a place he has just taken) or `Chase` |
| `Settlement? GetGoalTarget(MobileParty party)` | Where. `null` for a chase |
| `string? GetReasonKind(MobileParty party)` | Why he does what he does right now, see the list below |
| `string? GetReasonText(MobileParty party)` | The same as a sentence in the player's language, as in our tooltip |
| `IFaction? GetMainEnemy(Kingdom realm)` | The enemy this realm fights first. `null` if it has no choice to make, or if the player turned that setting off |

- **Goal and reason can differ.** A lord on his way to a siege may buy food first. His goal is still the siege, and his reason is `NextGoal`.
  What he does this moment is in the game itself (`DefaultBehavior`, `TargetSettlement`).
- `null` for a goal means: nothing to finish, a party of the player's clan, a lord who has not decided yet since the game was loaded, or a party somebody else leads.
- For members of an army you get the answer of the army's leader.
- The reasons cover every realm. Our own tooltips only show those of the player's realm and its allies. What you tell the player is up to you.

Reasons: `CaptiveThere`, `CaptiveWithThem`, `Revenge`, `DisputedPlace`, `WarAim`, `ClanClaim`, `AgainstRebels`, `MainEnemy`, `OwnPlaceInDanger`, `EnoughHelp`,
`BreaksIn`, `BadRelations`, `CruelCharacter`, `RichVillage`, `Recovering`, `Securing`, `OtherMod` (a mod that uses this API), `NextGoal`.
Since v1.5.7.1, when nothing is urgent: `AtHome`, `OwnVillage` (looks after his village), `Tournament`, `Visiting` (a friend), `Resting` (in a friendly town).
Since v1.5.7.2: `BeatsArmy` (goes after an enemy army close by), `RevengeForRelative` (somebody of that clan killed a relative of his, only with Bonds of Calradia; before, this was not a reason).
Since v1.5.7.3, only with Faiths of Calradia: `HolyTown` (holy to his faith), `RelicWithThem` (that enemy carries a relic of his faith), `RelicThere` (a relic of another faith), `HostileFaith` (the people of that village), `Pilgrimage`, `HolyDay`.
New ones may come, so treat a name you do not know like "some reason".

## Influence

```csharp
bool RegisterInfluence(string modId, Func<MobileParty, Settlement, string, float> factor, Func<MobileParty, Settlement, string, string?>? reason)
bool RemoveInfluence(string modId)
```

Whenever a lord decides, we ask your `factor` about every place he could go to: the lord (or the leader of the army), the place, and the kind
(`Siege`, `Raid`, `Defend`, `Visit` or `Patrol`).

| Your answer | What it does |
|---|---|
| 1 | No opinion |
| more than 1 | He wants to go there more. Counts up to 2 |
| less than 1 | He wants to go there less. Counts down to 0.5 |
| 0 | Forbids a **new** siege or raid. For everything else it counts as 0.5 |

- Several mods are multiplied, together from 0.25 to 3. One "no" is enough.
- A lord does not leave his goal for something a little better, it has to be about twice as good. So your answer matters most when he looks for something new.
- You are only asked about what is possible. What the game or our own rules have ruled out cannot be brought back.
- Not influenced: parties of the player's clan, quest parties, armies that are still gathering, armies with a royal order of Bellum Civile, chases, and a siege, raid or battle he is already in.
- Not made less attractive: saving a besieged place of his own clan or one of a private feud (Bellum Civile), a visit when he is beaten, short of food or has many wounded, and the present target or goal of an army on the march (you can still forbid it, but not while the army is at sea).
- Calls for help and break-ins into besieged places go first, whatever you answer.
- A lord with nothing urgent rests at home, rides around his land and visits friends in turn (the setting "Lords enjoy calm times"). Your answers about visits and patrols do not change that. A siege, raid or defense you make attractive still ends it when it becomes his best option.
- A ban does not count when it would leave him nothing at all to do.
- The player can turn all of this off with the setting "Other mods may influence lords". Reading always works.

**`reason`** (or `null`) is a sentence for our tooltip, for example `a feast in this town.` We put "Reason:" in front of it. Translate it yourself.
It only shows when your factor for his target is 1.1 or more, and when none of our own reasons fits. Text with `{` or `}` in it is not shown.

## Good to know

- Register in `OnGameStart`. In `OnSubModuleLoad` our DLL may not be loaded yet. A second registration with the same `modId` replaces the first, so doing it at every game start is fine.
- **Be fast.** Your functions are asked for many places at every decision of every lord, and by the tooltip. Look up what you have worked out before, do not search the map in them.
- Only read in them. Do not change parties, wars or settlements while you are asked.
- Call everything from the thread the campaign runs on.
- If your function throws, or answers something that is not a number, infinite or negative, we write one line into our log and do not ask your mod again until the next campaign start.
- To see how often you are asked, turn on "Logging for debugging". Once a day there is a line `[influence]` for every mod: asked, raised, lowered, forbidden.

## Code to copy

```csharp
using System;
using System.Linq;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

// The calls of Campaign AI Overhaul, found by name. Each one is null when that mod is not there or does not have it.
// Use it for the first time in OnGameStart or later, then all mods are loaded.
internal static class CampaignAi
{
    private static readonly Type? Api = AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(assembly => assembly.GetName().Name == "CampaignAIOverhaul")?.GetType("CampaignAIOverhaul.CampaignAIIntegration");

    internal static readonly int? Version = Api?.GetField("ApiVersion")?.GetValue(null) as int?;

    internal static readonly Func<MobileParty, string?>? GetGoalKind = Find<Func<MobileParty, string?>>("GetGoalKind");
    internal static readonly Func<MobileParty, Settlement?>? GetGoalTarget = Find<Func<MobileParty, Settlement?>>("GetGoalTarget");
    internal static readonly Func<MobileParty, string?>? GetReasonKind = Find<Func<MobileParty, string?>>("GetReasonKind");
    internal static readonly Func<MobileParty, string?>? GetReasonText = Find<Func<MobileParty, string?>>("GetReasonText");
    internal static readonly Func<Kingdom, IFaction?>? GetMainEnemy = Find<Func<Kingdom, IFaction?>>("GetMainEnemy");

    internal static readonly Func<string, Func<MobileParty, Settlement, string, float>, Func<MobileParty, Settlement, string, string?>?, bool>? RegisterInfluence =
        Find<Func<string, Func<MobileParty, Settlement, string, float>, Func<MobileParty, Settlement, string, string?>?, bool>>("RegisterInfluence");

    internal static readonly Func<string, bool>? RemoveInfluence = Find<Func<string, bool>>("RemoveInfluence");

    private static T? Find<T>(string name) where T : Delegate =>
        Api?.GetMethod(name, BindingFlags.Public | BindingFlags.Static) is { } method ? Delegate.CreateDelegate(typeof(T), method, throwOnBindFailure: false) as T : null;
}
```

An example: lords like to visit the town where your mod holds a feast.

```csharp
protected override void OnGameStart(Game game, IGameStarter starter)
{
    base.OnGameStart(game, starter);
    if (game.GameType is Campaign) CampaignAi.RegisterInfluence?.Invoke("MyFeastMod", FeastFactor, FeastReason);
}

private static float FeastFactor(MobileParty lord, Settlement place, string kind) => kind == "Visit" && place == Feasts.Town ? 1.8f : 1f;

private static string? FeastReason(MobileParty lord, Settlement place, string kind) => kind == "Visit" && place == Feasts.Town ? new TextObject("{=MyId}a feast in this town.").ToString() : null;
```

Missing something? Tell me on [Discord](https://discord.gg/NwS7yQgxvu) or open an issue here.
