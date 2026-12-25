using TaleWorlds.CampaignSystem;

namespace CampaignAIImprovements.Core;

// Who is related to whom, without the lists the game would build for it.
internal static class Kin
{
    // Spouse, parent or child.
    internal static bool AreClose(Hero one, Hero other) => one.Spouse == other || IsParent(one, other) || IsParent(other, one);

    internal static bool AreSiblings(Hero one, Hero other) =>
        one != other && ((one.Father != null && one.Father == other.Father) || (one.Mother != null && one.Mother == other.Mother));

    private static bool IsParent(Hero parent, Hero child) => child.Father == parent || child.Mother == parent;
}
