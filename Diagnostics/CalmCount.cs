using System;
using CampaignAIOverhaul.Core;
using TaleWorlds.CampaignSystem.Settlements;

namespace CampaignAIOverhaul.Diagnostics;

// What all lords do at the end of a day.
internal sealed class CalmCount
{
    private readonly int[] _steps = new int[Enum.GetValues(typeof(CalmStep)).Length];
    private readonly int[] _there = new int[Enum.GetValues(typeof(CalmStep)).Length];
    private readonly int[] _bars = new int[Enum.GetValues(typeof(CalmBar)).Length];

    internal int Lords { get; private set; }

    internal int Calm { get; private set; }

    internal int In(CalmStep step) => _steps[(int)step];

    internal int Arrived(CalmStep step) => _there[(int)step];

    internal int Without(CalmBar bar) => _bars[(int)bar];

    // bar: only counts when he has no calm times.
    internal void Add(CalmPlan? calm, Settlement? here, CalmBar bar)
    {
        Lords++;
        if (calm == null)
        {
            _bars[(int)bar]++;
            return;
        }

        Calm++;
        _steps[(int)calm.Step]++;
        if (here == calm.Place) _there[(int)calm.Step]++;
    }
}
