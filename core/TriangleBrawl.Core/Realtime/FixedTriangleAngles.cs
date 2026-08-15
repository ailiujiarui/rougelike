using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Core.Realtime;

public readonly record struct FixedTriangleAngles(int A, int B, int C)
{
    public const int UnitsPerDegree = 1000;

    public int Sum => checked(A + B + C);

    public int this[AngleId angle] => angle switch
    {
        AngleId.A => A,
        AngleId.B => B,
        AngleId.C => C,
        _ => throw new ArgumentOutOfRangeException(nameof(angle), angle, null),
    };

    public FixedTriangleAngles With(AngleId angle, int value) => angle switch
    {
        AngleId.A => this with { A = value },
        AngleId.B => this with { B = value },
        AngleId.C => this with { C = value },
        _ => throw new ArgumentOutOfRangeException(nameof(angle), angle, null),
    };

    public FixedTriangleAngles Apply(int deltaA, int deltaB, int deltaC) => new(
        checked(A + deltaA),
        checked(B + deltaB),
        checked(C + deltaC));

    public TriangleAngles ToDisplayDegrees() => new(
        A / UnitsPerDegree,
        B / UnitsPerDegree,
        C / UnitsPerDegree);

    public static FixedTriangleAngles FromDegrees(TriangleAngles angles) => new(
        checked(angles.A * UnitsPerDegree),
        checked(angles.B * UnitsPerDegree),
        checked(angles.C * UnitsPerDegree));
}
