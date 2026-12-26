using TaleWorlds.CampaignSystem;

namespace CampaignAIOverhaul.Core;

// Who is related to whom, without the lists the game would build for it.
internal static class Kin
{
    // Not the spouse: that is a matter of Hearts.
    internal static bool AreFamily(Hero one, Hero other) => AreParentAndChild(one, other) || AreSiblings(one, other);

    internal static bool AreParentAndChild(Hero one, Hero other) => IsParent(one, other) || IsParent(other, one);

    internal static bool AreSiblings(Hero one, Hero other) =>
        one != other && ((one.Father != null && one.Father == other.Father) || (one.Mother != null && one.Mother == other.Mother));

    private static bool IsParent(Hero parent, Hero child) => child.Father == parent || child.Mother == parent;
}
