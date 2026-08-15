using NUnit.Framework;
using TriangleBrawl.Core.Commands;
using TriangleBrawl.Core.Effects;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Resolution;

namespace TriangleBrawl.Core.Tests;

[TestFixture]
public sealed class DischargeTests
{
    private readonly BattleResolver _resolver = new();

    [Test]
    public void PressureLockedAngle_CannotReceiveDischarge()
    {
        var state = CreateEnemyDischargeState();
        var request = (DischargeRequest)state.PendingDecision!;

        var invalid = _resolver.Resolve(state, new SubmitDischargeCommand(
            state.Enemy.Id,
            new DischargeAllocation(request.RequiredAmount, 0, 0)));

        Assert.Multiple(() =>
        {
            Assert.That(invalid.IsValid, Is.False);
            Assert.That(invalid.ResultState, Is.EqualTo(state));
            Assert.That(invalid.Events, Is.Empty);
        });
    }

    [Test]
    public void ValidDischarge_ReturnsSumToCapacityAndClearsPressure()
    {
        var state = CreateEnemyDischargeState();

        var result = _resolver.Resolve(state, new SubmitDischargeCommand(
            state.Enemy.Id,
            new DischargeAllocation(0, 6, 6)));

        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.ResultState.Enemy.Angles, Is.EqualTo(new TriangleAngles(72, 54, 54)));
            Assert.That(result.ResultState.Enemy.Angles.Sum, Is.EqualTo(180));
            Assert.That(result.ResultState.Enemy.Pressure, Is.EqualTo(PressureMask.None));
            Assert.That(result.ResultState.Phase, Is.EqualTo(TurnPhase.PlayerAction));
            Assert.That(result.ResultState.PendingDecision, Is.Null);
        });
    }

    [Test]
    public void InsufficientLegalCapacity_CausesCollapse()
    {
        var state = BattleTestFactory.Create(
            enemyAngles: new TriangleAngles(70, 70, 70),
            phase: TurnPhase.EnemyAction);
        state = state with
        {
            Enemy = state.Enemy with
            {
                Pressure = PressureMask.A | PressureMask.B | PressureMask.C,
            },
        };

        var result = _resolver.Resolve(state, new EndOwnedTurnCommand(state.Enemy.Id));

        Assert.Multiple(() =>
        {
            Assert.That(result.ResultState.Enemy.Collapse, Is.EqualTo(CollapseReason.InsufficientDischargeCapacity));
            Assert.That(result.ResultState.Result, Is.EqualTo(BattleResult.PlayerWon));
        });
    }

    [Test]
    public void EqualizerPassive_ReleasesOnePressureAngleThenAllowsDischarge()
    {
        var state = BattleTestFactory.Create(
            playerAngles: new TriangleAngles(70, 70, 70));
        state = state with
        {
            Player = state.Player with
            {
                Pressure = PressureMask.A | PressureMask.B | PressureMask.C,
                PressureReleaseAvailable = true,
            },
        };

        var endTurn = _resolver.Resolve(state, new EndOwnedTurnCommand(state.Player.Id));
        var released = _resolver.Resolve(endTurn.ResultState, new ReleasePressureCommand(
            state.Player.Id,
            AngleId.A));

        Assert.Multiple(() =>
        {
            Assert.That(endTurn.ResultState.PendingDecision, Is.TypeOf<ReleasePressureRequest>());
            Assert.That(released.IsValid, Is.True);
            Assert.That(released.ResultState.Player.PressureReleaseUsed, Is.True);
            Assert.That(released.ResultState.PendingDecision, Is.TypeOf<DischargeRequest>());
        });

        var discharged = _resolver.Resolve(released.ResultState, new SubmitDischargeCommand(
            state.Player.Id,
            new DischargeAllocation(30, 0, 0)));

        Assert.Multiple(() =>
        {
            Assert.That(discharged.ResultState.Player.Angles, Is.EqualTo(new TriangleAngles(40, 70, 70)));
            Assert.That(discharged.ResultState.Player.Angles.Sum, Is.EqualTo(180));
            Assert.That(discharged.ResultState.Phase, Is.EqualTo(TurnPhase.EnemyAction));
        });
    }

    [Test]
    public void EndingTurnWithoutOverload_ClearsPressureAndAdvancesPhase()
    {
        var state = BattleTestFactory.Create();
        state = state with { Player = state.Player with { Pressure = PressureMask.B } };

        var result = _resolver.Resolve(state, new EndOwnedTurnCommand(state.Player.Id));

        Assert.Multiple(() =>
        {
            Assert.That(result.ResultState.Player.Pressure, Is.EqualTo(PressureMask.None));
            Assert.That(result.ResultState.Phase, Is.EqualTo(TurnPhase.EnemyAction));
        });
    }

    private BattleState CreateEnemyDischargeState()
    {
        var state = BattleTestFactory.Create();
        var overloaded = _resolver.Resolve(state, new ResolveEffectCommand(
            state.Player.Id,
            state.Enemy.Id,
            AngleEffect.Overload(
                "overload",
                true,
                new AngleDelta(AngleId.A, 12))));
        var playerEnded = _resolver.Resolve(
            overloaded.ResultState,
            new EndOwnedTurnCommand(state.Player.Id));
        var enemyEnded = _resolver.Resolve(
            playerEnded.ResultState,
            new EndOwnedTurnCommand(state.Enemy.Id));

        Assert.That(enemyEnded.IsValid, Is.True);
        Assert.That(enemyEnded.ResultState.PendingDecision, Is.TypeOf<DischargeRequest>());
        return enemyEnded.ResultState;
    }
}

