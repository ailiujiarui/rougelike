namespace TriangleBrawl.Core.Model;

public readonly record struct RuleLimits(int StableCapacity, int CollapseThreshold)
{
    public static RuleLimits Standard { get; } = new(180, 180);

    public void EnsureValid()
    {
        if (StableCapacity < 3)
        {
            throw new ArgumentOutOfRangeException(nameof(StableCapacity));
        }

        if (CollapseThreshold <= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(CollapseThreshold));
        }
    }
}

