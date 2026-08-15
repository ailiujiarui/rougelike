using NUnit.Framework;
using TriangleBrawl.Core.Commands;
using TriangleBrawl.Core.Effects;
using TriangleBrawl.Core.Events;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Resolution;

namespace TriangleBrawl.Core.Tests;

[TestFixture]
public sealed class AngleResolutionTests
{
    private readonly BattleResolver _resolver = new();

    [Test]
    public void ConservedEffect_ChangesAnglesAtomicallyAndPreservesSum()
    {
        var state = BattleTestFactory.Create();
        var effect = AngleEffect.Conserved(
            "acute_injection",
            true,
            new AngleDelta(AngleId.A, 6),
            new AngleDelta(AngleId.B, -3),
            new AngleDelta(AngleId.C, -3));

        var result = _resolver.Resolve(state, new ResolveEffectCommand(
            state.Player.Id,
            state.Enemy.Id,
            effect));

        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.ResultState.Enemy.Angles, Is.EqualTo(new TriangleAngles(66, 57, 57)));
            Assert.That(result.ResultState.Enemy.Angles.Sum, Is.EqualTo(180));
            Assert.That(result.Events.OfType<AnglesChangedEvent>().Count(), Is.EqualTo(1));
        });
    }

    [Test]
    public void OverloadEffect_ReachingThresholdCausesMaximumAngleCollapse()
    {
        var state = BattleTestFactory.Create(enemyAngles: new TriangleAngles(175, 3, 2));
        var effect = AngleEffect.Overload(
            "overload",
            true,
            new AngleDelta(AngleId.A, 5));

        var result = _resolver.Resolve(state, new ResolveEffectCommand(
            state.Player.Id,
            state.Enemy.Id,
            effect));

        Assert.Multiple(() =>
        {
            Assert.That(result.ResultState.Enemy.Collapse, Is.EqualTo(CollapseReason.MaximumAngle));
            Assert.That(result.ResultState.Result, Is.EqualTo(BattleResult.PlayerWon));
            Assert.That(result.ResultState.Phase, Is.EqualTo(TurnPhase.BattleWon));
        });
    }

    [Test]
    public void ConservedEffect_ReducingAngleBelowZeroCausesZeroAngleCollapse()
    {
        var state = BattleTestFactory.Create(enemyAngles: new TriangleAngles(60, 1, 119));
        var effect = AngleEffect.Conserved(
            "extract",
            true,
            new AngleDelta(AngleId.A, 2),
            new AngleDelta(AngleId.B, -2));

        var result = _resolver.Resolve(state, new ResolveEffectCommand(
            state.Player.Id,
            state.Enemy.Id,
            effect));

        Assert.That(result.ResultState.Enemy.Collapse, Is.EqualTo(CollapseReason.ZeroAngle));
    }

    [Test]
    public void Shield_OnlyAbsorbsExternalPositiveDelta()
    {
        var state = BattleTestFactory.Create();
        state = state with { Enemy = state.Enemy with { StructuralShield = 4 } };
        var effect = AngleEffect.Conserved(
            "shielded_conservation",
            true,
            new AngleDelta(AngleId.A, 6),
            new AngleDelta(AngleId.B, -3),
            new AngleDelta(AngleId.C, -3));

        var result = _resolver.Resolve(state, new ResolveEffectCommand(
            state.Player.Id,
            state.Enemy.Id,
            effect));

        Assert.Multiple(() =>
        {
            Assert.That(result.ResultState.Enemy.Angles, Is.EqualTo(new TriangleAngles(62, 57, 57)));
            Assert.That(result.ResultState.Enemy.StructuralShield, Is.Zero);
            Assert.That(result.ResultState.Enemy.Pressure, Is.EqualTo(PressureMask.None));
        });
    }

    [Test]
    public void FullyAbsorbedOverload_DoesNotSetPressure()
    {
        var state = BattleTestFactory.Create();
        state = state with { Enemy = state.Enemy with { StructuralShield = 12 } };
        var effect = AngleEffect.Overload(
            "absorbed_overload",
            true,
            new AngleDelta(AngleId.A, 12));

        var result = _resolver.Resolve(state, new ResolveEffectCommand(
            state.Player.Id,
            state.Enemy.Id,
            effect));

        Assert.Multiple(() =>
        {
            Assert.That(result.ResultState.Enemy.Angles, Is.EqualTo(state.Enemy.Angles));
            Assert.That(result.ResultState.Enemy.StructuralShield, Is.Zero);
            Assert.That(result.ResultState.Enemy.Pressure, Is.EqualTo(PressureMask.None));
            Assert.That(result.Events.OfType<PressureChangedEvent>(), Is.Empty);
        });
    }

    [Test]
    public void PartiallyAbsorbedOverload_SetsPressureAndAppliesRemainder()
    {
        var state = BattleTestFactory.Create();
        state = state with { Enemy = state.Enemy with { StructuralShield = 5 } };
        var effect = AngleEffect.Overload(
            "partial_overload",
            true,
            new AngleDelta(AngleId.B, 12));

        var result = _resolver.Resolve(state, new ResolveEffectCommand(
            state.Player.Id,
            state.Enemy.Id,
            effect));

        Assert.Multiple(() =>
        {
            Assert.That(result.ResultState.Enemy.Angles.B, Is.EqualTo(67));
            Assert.That(result.ResultState.Enemy.Pressure.Contains(AngleId.B), Is.True);
        });
    }

    [Test]
    public void SelfOverload_DoesNotSetPressure()
    {
        var state = BattleTestFactory.Create();
        var effect = AngleEffect.Overload(
            "self_overload",
            false,
            new AngleDelta(AngleId.A, 5));

        var result = _resolver.Resolve(state, new ResolveEffectCommand(
            state.Player.Id,
            state.Player.Id,
            effect));

        Assert.That(result.ResultState.Player.Pressure, Is.EqualTo(PressureMask.None));
    }

    [Test]
    public void Mirror_RedirectsPositiveDeltaOnceWithoutRecursiveReflection()
    {
        var state = BattleTestFactory.Create();
        state = state with
        {
            Player = state.Player with { MirrorCharges = 1 },
            Enemy = state.Enemy with { MirrorCharges = 1 },
        };
        var effect = AngleEffect.Overload(
            "mirrored_overload",
            true,
            new AngleDelta(AngleId.A, 5));

        var result = _resolver.Resolve(state, new ResolveEffectCommand(
            state.Player.Id,
            state.Enemy.Id,
            effect));

        Assert.Multiple(() =>
        {
            Assert.That(result.ResultState.Player.Angles.A, Is.EqualTo(65));
            Assert.That(result.ResultState.Player.MirrorCharges, Is.EqualTo(1));
            Assert.That(result.ResultState.Player.Pressure.Contains(AngleId.A), Is.True);
            Assert.That(result.ResultState.Enemy.Angles, Is.EqualTo(state.Enemy.Angles));
            Assert.That(result.ResultState.Enemy.MirrorCharges, Is.Zero);
            Assert.That(result.Events.OfType<MirrorTriggeredEvent>().Count(), Is.EqualTo(1));
        });
    }

    [Test]
    public void SimultaneousCollapse_MakesActiveSourceLose()
    {
        var state = BattleTestFactory.Create(
            playerAngles: new TriangleAngles(175, 3, 2),
            enemyAngles: new TriangleAngles(60, 1, 119));
        state = state with { Enemy = state.Enemy with { MirrorCharges = 1 } };
        var effect = AngleEffect.Conserved(
            "mutual_collapse",
            true,
            new AngleDelta(AngleId.A, 5),
            new AngleDelta(AngleId.B, -5));

        var result = _resolver.Resolve(state, new ResolveEffectCommand(
            state.Player.Id,
            state.Enemy.Id,
            effect));

        Assert.Multiple(() =>
        {
            Assert.That(result.ResultState.Player.IsCollapsed, Is.True);
            Assert.That(result.ResultState.Enemy.IsCollapsed, Is.True);
            Assert.That(result.ResultState.Result, Is.EqualTo(BattleResult.EnemyWon));
        });
    }
}

