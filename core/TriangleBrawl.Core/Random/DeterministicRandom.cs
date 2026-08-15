namespace TriangleBrawl.Core.Random;

public readonly record struct RandomState(ulong Value)
{
    public static RandomState FromSeed(ulong seed) =>
        new(seed == 0 ? 0x9E3779B97F4A7C15UL : seed);
}

public readonly record struct RandomResult<T>(RandomState State, T Value);

public static class DeterministicRandom
{
    public static RandomResult<ulong> NextUInt64(RandomState state)
    {
        var value = state.Value;
        value ^= value >> 12;
        value ^= value << 25;
        value ^= value >> 27;
        var output = unchecked(value * 2685821657736338717UL);
        return new RandomResult<ulong>(new RandomState(value), output);
    }

    public static RandomResult<int> NextInt(RandomState state, int minInclusive, int maxExclusive)
    {
        if (minInclusive >= maxExclusive)
        {
            throw new ArgumentOutOfRangeException(nameof(maxExclusive), "Maximum must be greater than minimum.");
        }

        var range = (ulong)((long)maxExclusive - minInclusive);
        var threshold = unchecked(0UL - range) % range;
        var current = state;

        while (true)
        {
            var next = NextUInt64(current);
            current = next.State;
            if (next.Value < threshold)
            {
                continue;
            }

            var value = (long)(next.Value % range) + minInclusive;
            return new RandomResult<int>(current, checked((int)value));
        }
    }
}

