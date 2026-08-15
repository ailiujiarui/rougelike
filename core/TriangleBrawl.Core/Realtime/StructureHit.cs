using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Core.Realtime;

public enum StructureHitKind
{
    Conserved,
    Overload,
}

public enum HitPrecision
{
    Vertex,
    Body,
}

public readonly record struct StructureHit(
    AngleId Target,
    StructureHitKind Kind,
    HitPrecision Precision,
    int TargetDelta,
    int OtherDelta,
    int LockTicks)
{
    public const int BodyScalePercent = 70;

    public static StructureHit Basic(AngleId target, HitPrecision precision = HitPrecision.Vertex) =>
        new(target, StructureHitKind.Conserved, precision, 4000, -2000, 0);

    public static StructureHit Overload(AngleId target, HitPrecision precision = HitPrecision.Vertex) =>
        new(target, StructureHitKind.Overload, precision, 7000, 0, 90);

    public static StructureHit EnemyBasic(AngleId target, HitPrecision precision = HitPrecision.Vertex) =>
        new(target, StructureHitKind.Conserved, precision, 3000, -1500, 0);

    public static StructureHit EnemyOverload(AngleId target, HitPrecision precision = HitPrecision.Vertex) =>
        new(target, StructureHitKind.Overload, precision, 5000, 0, 48);

    public int Scale(int value)
    {
        if (Precision == HitPrecision.Vertex)
        {
            return value;
        }

        var magnitude = Math.Abs(value);
        var scaledMagnitude = checked(magnitude * BodyScalePercent / 100);
        return Math.Sign(value) * scaledMagnitude;
    }
}
