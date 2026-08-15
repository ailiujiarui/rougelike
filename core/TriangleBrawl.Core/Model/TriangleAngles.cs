namespace TriangleBrawl.Core.Model;

public readonly record struct TriangleAngles(int A, int B, int C)
{
    public int Sum => checked(A + B + C);

    public int this[AngleId angle] => angle switch
    {
        AngleId.A => A,
        AngleId.B => B,
        AngleId.C => C,
        _ => throw new ArgumentOutOfRangeException(nameof(angle), angle, null),
    };

    public TriangleAngles With(AngleId angle, int value) => angle switch
    {
        AngleId.A => this with { A = value },
        AngleId.B => this with { B = value },
        AngleId.C => this with { C = value },
        _ => throw new ArgumentOutOfRangeException(nameof(angle), angle, null),
    };

    public TriangleAngles Apply(int deltaA, int deltaB, int deltaC) => new(
        checked(A + deltaA),
        checked(B + deltaB),
        checked(C + deltaC));

    public void EnsureValidInitial(RuleLimits limits)
    {
        foreach (var angle in AngleIds.All)
        {
            if (this[angle] <= 0 || this[angle] >= limits.CollapseThreshold)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(TriangleAngles),
                    $"Initial angle {angle} must be between 1 and {limits.CollapseThreshold - 1}.");
            }
        }
    }
}

public static class AngleIds
{
    public static readonly IReadOnlyList<AngleId> All =
        Array.AsReadOnly(new[] { AngleId.A, AngleId.B, AngleId.C });
}

