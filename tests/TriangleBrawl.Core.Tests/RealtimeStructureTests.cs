using NUnit.Framework;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Realtime;

namespace TriangleBrawl.Core.Tests;

[TestFixture]
public sealed class RealtimeStructureTests
{
    private readonly StructureResolver _resolver = new();
    private readonly StructureSimulation _simulation = new();

    [Test]
    public void VertexBasicHit_UsesFourTwoTwoConservation()
    {
        var state = StructureState.Create(CombatantId.Enemy, new TriangleAngles(60, 60, 60));

        var result = _resolver.ApplyHit(state, StructureHit.Basic(AngleId.A));

        Assert.Multiple(() =>
        {
            Assert.That(result.State.Angles, Is.EqualTo(new FixedTriangleAngles(64000, 58000, 58000)));
            Assert.That(result.State.Angles.Sum, Is.EqualTo(180000));
            Assert.That(result.State.IsCollapsed, Is.False);
        });
    }

    [Test]
    public void BodyBasicHit_ScalesEachDeltaBySeventyPercentTowardZero()
    {
        var state = StructureState.Create(CombatantId.Enemy, new TriangleAngles(60, 60, 60));

        var result = _resolver.ApplyHit(state, StructureHit.Basic(AngleId.B, HitPrecision.Body));

        Assert.That(result.State.Angles, Is.EqualTo(new FixedTriangleAngles(58600, 62800, 58600)));
    }

    [Test]
    public void OverloadHit_ConsumesShieldBeforeLockingAppliedPressure()
    {
        var state = StructureState.Create(CombatantId.Enemy, new TriangleAngles(60, 60, 60)) with
        {
            StructuralShield = 2000,
        };

        var result = _resolver.ApplyHit(state, StructureHit.Overload(AngleId.C));

        Assert.Multiple(() =>
        {
            Assert.That(result.State.Angles, Is.EqualTo(new FixedTriangleAngles(60000, 60000, 65000)));
            Assert.That(result.State.StructuralShield, Is.Zero);
            Assert.That(result.State.Locks.C, Is.EqualTo(90));
            Assert.That(result.State.Overload, Is.EqualTo(5000));
        });
    }

    [Test]
    public void Venting_ChoosesLargestUnlockedAngleAndCannotDropBelowOneDegree()
    {
        var state = StructureState.Create(CombatantId.Enemy, new TriangleAngles(100, 70, 20)) with
        {
            Angles = new FixedTriangleAngles(100000, 70000, 20000),
            Locks = new VertexLockTicks(0, 90, 0),
        };

        var result = _simulation.Advance(state, 1);

        Assert.Multiple(() =>
        {
            Assert.That(result.State.Angles, Is.EqualTo(new FixedTriangleAngles(99500, 70000, 20000)));
            Assert.That(result.State.ActiveVentAngle, Is.EqualTo(AngleId.A));
            Assert.That(result.State.IsCollapsed, Is.False);
        });
    }

    [Test]
    public void Venting_WithNoLegalCapacityCollapsesImmediately()
    {
        var state = StructureState.Create(CombatantId.Enemy, new TriangleAngles(110, 70, 20)) with
        {
            Angles = new FixedTriangleAngles(110000, 70000, 20000),
            Locks = new VertexLockTicks(2, 2, 2),
        };

        var result = _simulation.Advance(state, 1);

        Assert.That(result.State.Collapse, Is.EqualTo(CollapseReason.InsufficientVentCapacity));
    }

    [Test]
    public void FixedTicks_ProduceSameStateAsRepeatedSingleTicks()
    {
        var state = StructureState.Create(CombatantId.Enemy, new TriangleAngles(100, 70, 20)) with
        {
            Angles = new FixedTriangleAngles(100000, 70000, 20000),
            Locks = new VertexLockTicks(0, 90, 0),
        };

        var grouped = _simulation.Advance(state, 12).State;
        var repeated = state;
        for (var i = 0; i < 12; i++)
        {
            repeated = _simulation.Advance(repeated).State;
        }

        Assert.That(grouped, Is.EqualTo(repeated));
    }

    [Test]
    public void Collapse_IsImmediateWhenAngleReachesThreshold()
    {
        var state = StructureState.Create(CombatantId.Enemy, new TriangleAngles(179, 1, 1));

        var result = _resolver.ApplyHit(state, StructureHit.Basic(AngleId.A));

        Assert.That(result.State.Collapse, Is.EqualTo(CollapseReason.MaximumAngle));
    }

    [Test]
    public void Focus_MovesAtMostEightDegreesAndClearsLongestLock()
    {
        var state = StructureState.Create(CombatantId.Player, new TriangleAngles(80, 50, 50)) with
        {
            Locks = new VertexLockTicks(20, 90, 30),
        };

        var result = _resolver.ApplyFocus(state, 8);

        Assert.Multiple(() =>
        {
            Assert.That(result.State.Angles, Is.EqualTo(new FixedTriangleAngles(72000, 58000, 50000)));
            Assert.That(result.State.Angles.Sum, Is.EqualTo(state.Angles.Sum));
            Assert.That(result.State.Locks.B, Is.Zero);
            Assert.That(result.State.Locks.A, Is.EqualTo(20));
        });
    }

    [Test]
    public void AtomicAngleTransfer_PreservesTotalWithoutCreatingOverloadLocks()
    {
        var state = StructureState.Create(CombatantId.Enemy, new TriangleAngles(100, 50, 30));

        var result = _resolver.ApplyAngleDeltas(state, -10000, 0, 10000, "angle_bisector", false);

        Assert.Multiple(() =>
        {
            Assert.That(result.State.Angles, Is.EqualTo(new FixedTriangleAngles(90000, 50000, 40000)));
            Assert.That(result.State.Angles.Sum, Is.EqualTo(180000));
            Assert.That(result.State.Overload, Is.Zero);
            Assert.That(result.State.Locks, Is.EqualTo(default(VertexLockTicks)));
            Assert.That(result.State.IsCollapsed, Is.False);
        });
    }

    [Test]
    public void AtomicAngleDeltas_AbsorbOnlyPositivePressureWithShield()
    {
        var state = StructureState.Create(CombatantId.Enemy, new TriangleAngles(60, 60, 60)) with
        {
            StructuralShield = 3000,
        };

        var result = _resolver.ApplyAngleDeltas(state, 2000, 2000, -4000, "midline_body");

        Assert.Multiple(() =>
        {
            Assert.That(result.State.Angles, Is.EqualTo(new FixedTriangleAngles(60000, 61000, 56000)));
            Assert.That(result.State.StructuralShield, Is.Zero);
            Assert.That(result.State.IsCollapsed, Is.False);
        });
    }

    [TestCase(60, 60, 60)]
    [TestCase(90, 45, 45)]
    [TestCase(120, 30, 30)]
    public void TriangleGeometry_ReconstructsRequestedInteriorAngles(int a, int b, int c)
    {
        var geometry = TriangleGeometry.Build(FixedTriangleAngles.FromDegrees(new TriangleAngles(a, b, c)));
        var measured = MeasureAngles(geometry.Points);

        Assert.Multiple(() =>
        {
            Assert.That(measured[0], Is.EqualTo(a).Within(0.2));
            Assert.That(measured[1], Is.EqualTo(b).Within(0.2));
            Assert.That(measured[2], Is.EqualTo(c).Within(0.2));
            Assert.That(geometry.Points.SelectMany(point => new[] { point.X, point.Y }), Has.All.Not.NaN);
        });
    }

    [Test]
    public void TriangleGeometry_ProjectsOverloadWithoutChangingActualState()
    {
        var actual = new FixedTriangleAngles(80000, 70000, 50000);
        var geometry = TriangleGeometry.Build(actual);

        Assert.Multiple(() =>
        {
            Assert.That(geometry.IsProjected, Is.True);
            Assert.That(geometry.ProjectedAngles.Sum, Is.EqualTo(180));
            Assert.That(actual.Sum, Is.EqualTo(200000));
        });
    }

    private static double[] MeasureAngles(IReadOnlyList<GeometryPoint> points)
    {
        var result = new double[3];
        for (var index = 0; index < 3; index++)
        {
            var center = points[index];
            var left = points[(index + 1) % 3] - center;
            var right = points[(index + 2) % 3] - center;
            var cosine = (left.X * right.X + left.Y * right.Y) / (left.Length * right.Length);
            result[index] = Math.Acos(Math.Clamp(cosine, -1d, 1d)) * 180d / Math.PI;
        }

        return result;
    }
}
