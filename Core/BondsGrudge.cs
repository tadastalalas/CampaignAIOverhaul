using TaleWorlds.CampaignSystem;

namespace CampaignAIOverhaul.Core;

// One grudge of the mod Bonds of Calradia. Strength 0 to 100. IsForRelative: the target killed somebody of his family.
internal readonly struct BondsGrudge(Hero target, int strength, bool isForRelative)
{
    internal Hero Target { get; } = target;
    internal int Strength { get; } = strength;
    internal bool IsForRelative { get; } = isForRelative;
}
