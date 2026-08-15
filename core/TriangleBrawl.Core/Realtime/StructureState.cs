using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Core.Realtime;

public readonly record struct VertexLockTicks(int A, int B, int C)
{
    public int this[AngleId angle] => angle switch
    {
        AngleId.A => A,
        AngleId.B => B,
        AngleId.C => C,
        _ => throw new ArgumentOutOfRangeException(nameof(angle), angle, null),
    };

    public VertexLockTicks With(AngleId angle, int value) => angle switch
    {
        AngleId.A => this with { A = value },
        AngleId.B => this with { B = value },
        AngleId.C => this with { C = value },
        _ => throw new ArgumentOutOfRangeException(nameof(angle), angle, null),
    };

    public VertexLockTicks Tick() => new(
        Math.Max(0, A - 1),
        Math.Max(0, B - 1),
        Math.Max(0, C - 1));
}

public sealed record StructureState
{
    public required CombatantId Id { get; init; }

    public required FixedTriangleAngles Angles { get; init; }

    public int StableCapacity { get; init; } = 180 * FixedTriangleAngles.UnitsPerDegree;

    public int CollapseThreshold { get; init; } = 180 * FixedTriangleAngles.UnitsPerDegree;

    public int StructuralShield { get; init; }

    public VertexLockTicks Locks { get; init; }

    public AngleId? ActiveVentAngle { get; init; }

    public CollapseReason Collapse { get; init; }

    public bool IsCollapsed => Collapse != CollapseReason.None;

    public int Overload => Math.Max(0, Angles.Sum - StableCapacity);

    public static StructureState Create(CombatantId id, TriangleAngles angles)
    {
        var fixedAngles = FixedTriangleAngles.FromDegrees(angles);
        var state = new StructureState { Id = id, Angles = fixedAngles };
        state.EnsureValid();
        return state;
    }

    public void EnsureValid()
    {
        if (StableCapacity < 3 * FixedTriangleAngles.UnitsPerDegree)
        {
            throw new InvalidOperationException("Stable capacity must allow three positive angles.");
        }

        if (CollapseThreshold <= FixedTriangleAngles.UnitsPerDegree)
        {
            throw new InvalidOperationException("Collapse threshold must exceed one degree.");
        }

        if (StructuralShield < 0 || Locks.A < 0 || Locks.B < 0 || Locks.C < 0)
        {
            throw new InvalidOperationException("Shield and lock timers cannot be negative.");
        }

        foreach (var angle in AngleIds.All)
        {
            if (Angles[angle] <= 0 || Angles[angle] >= CollapseThreshold)
            {
                throw new InvalidOperationException("Initial realtime angles must be inside collapse thresholds.");
            }
        }
    }
}
