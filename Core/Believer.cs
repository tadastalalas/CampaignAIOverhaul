namespace CampaignAIOverhaul.Core;

// What a lord believes, and how much it means to him. default = nothing.
internal readonly struct Believer
{
    internal Believer(string faith, bool isPractising, bool isDevout)
    {
        Faith = faith;
        IsPractising = isPractising;
        IsDevout = isDevout;
    }

    // The id in Faiths of Calradia. Null or empty = none.
    internal string? Faith { get; }

    // Also true for the devout. The faith of the others decides nothing.
    internal bool IsPractising { get; }
    internal bool IsDevout { get; }
}
