using NUnit.Framework;
using TriangleBrawl.Core.Commands;
using TriangleBrawl.Core.Effects;
using TriangleBrawl.Core.Events;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Random;
using TriangleBrawl.Core.Resolution;

namespace TriangleBrawl.Core.Tests;

[TestFixture]
public sealed class ResolutionContractTests
{
    private readonly BattleResolver _resolver = new();

    [Test]
    public void Preview_DoesNotChangeOriginalAndMatchesCommit()
    {
        var state = BattleTestFactory.Create();
        var command = new ResolveEffectCommand(
            state.Player.Id,
            state.Enemy.Id,
            AngleEffect.Overload(
                "preview",
                true,
                new AngleDelta(AngleId.C, 9)));

        var preview = _resolver.Resolve(state, command, ResolutionMode.Preview);
        var commit = _resolver.Resolve(state, command, ResolutionMode.Commit);

        Assert.Multiple(() =>
        {
            Assert.That(state.Enemy.Angles, Is.EqualTo(new TriangleAngles(60, 60, 60)));
            Assert.That(preview.ResultState, Is.EqualTo(commit.ResultState));
            Assert.That(preview.Events, Is.EqualTo(commit.Events));
        });
    }

    [Test]
    public void WrongActorCommand_IsRejectedWithoutChangingState()
    {
        var state = BattleTestFactory.Create();
        var command = new ResolveEffectCommand(
            state.Enemy.Id,
            state.Player.Id,
            AngleEffect.Overload(
                "out_of_turn",
                true,
                new AngleDelta(AngleId.A, 1)));

        var result = _resolver.Resolve(state, command);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.ResultState, Is.EqualTo(state));
            Assert.That(result.Events, Is.Empty);
        });
    }

    [Test]
    public void EventSequences_AreStrictlyIncreasing()
    {
        var state = BattleTestFactory.Create();
        state = state with { Enemy = state.Enemy with { StructuralShield = 2 } };
        var command = new ResolveEffectCommand(
            state.Player.Id,
            state.Enemy.Id,
            AngleEffect.Overload(
                "sequenced",
                true,
                new AngleDelta(AngleId.A, 5)));

        var result = _resolver.Resolve(state, command);
        var sequences = result.Events.Select(domainEvent => domainEvent.Sequence).ToArray();

        Assert.That(sequences, Is.Ordered.And.Unique);
        Assert.That(sequences[0], Is.EqualTo(state.NextEventSequence));
        Assert.That(result.Events[0], Is.TypeOf<CommandAcceptedEvent>());
    }

    [Test]
    public void DeterministicRandom_SameSeedProducesSameSequence()
    {
        var first = GenerateSequence(RandomState.FromSeed(42), 16);
        var second = GenerateSequence(RandomState.FromSeed(42), 16);
        var different = GenerateSequence(RandomState.FromSeed(43), 16);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(second));
            Assert.That(first, Is.Not.EqualTo(different));
            Assert.That(first, Has.All.InRange(3, 10));
        });
    }

    [Test]
    public void CommandsAfterBattleEnd_AreRejected()
    {
        var state = BattleTestFactory.Create(enemyAngles: new TriangleAngles(179, 1, 1));
        var collapsed = _resolver.Resolve(state, new ResolveEffectCommand(
            state.Player.Id,
            state.Enemy.Id,
            AngleEffect.Overload(
                "finish",
                true,
                new AngleDelta(AngleId.A, 1))));

        var result = _resolver.Resolve(collapsed.ResultState, new EndOwnedTurnCommand(state.Player.Id));

        Assert.That(result.IsValid, Is.False);
    }

    [Test]
    public void InvalidSnapshot_IsRejectedWithoutThrowingOrChangingState()
    {
        var state = BattleTestFactory.Create();
        state = state with { Player = state.Player with { StructuralShield = -1 } };

        var result = _resolver.Resolve(state, new EndOwnedTurnCommand(state.Player.Id));

        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.ResultState, Is.EqualTo(state));
            Assert.That(result.ValidationErrors.Single(), Does.Contain("cannot be negative"));
        });
    }

    [Test]
    public void EmptyEffectReason_IsRejectedWithoutThrowing()
    {
        var state = BattleTestFactory.Create();
        var result = _resolver.Resolve(state, new ResolveEffectCommand(
            state.Player.Id,
            state.Player.Id,
            new GrantShieldEffect(string.Empty, 5)));

        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.ResultState, Is.EqualTo(state));
        });
    }

    [Test]
    public void AtomicEffect_RejectsDuplicateAngles()
    {
        Assert.That(
            () => AngleEffect.Conserved(
                "ambiguous",
                true,
                new AngleDelta(AngleId.A, 6),
                new AngleDelta(AngleId.A, -6)),
            Throws.ArgumentException);
    }

    [Test]
    public void InvalidCommand_EmitsNoCommandAcceptedEvent()
    {
        var state = BattleTestFactory.Create();
        var result = _resolver.Resolve(state, new EndOwnedTurnCommand(state.Enemy.Id));

        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Events, Is.Empty);
            Assert.That(result.ResultState.NextEventSequence, Is.EqualTo(state.NextEventSequence));
        });
    }

    [Test]
    public void ArithmeticOverflow_IsRejectedWithoutChangingState()
    {
        var state = BattleTestFactory.Create();
        state = state with { Player = state.Player with { StructuralShield = 1 } };
        var result = _resolver.Resolve(state, new ResolveEffectCommand(
            state.Player.Id,
            state.Player.Id,
            new GrantShieldEffect("overflow", int.MaxValue)));

        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.ResultState, Is.EqualTo(state));
            Assert.That(result.Events, Is.Empty);
            Assert.That(result.ValidationErrors.Single(), Does.Contain("overflow"));
        });
    }

    private static int[] GenerateSequence(RandomState state, int count)
    {
        var values = new int[count];
        var current = state;
        for (var index = 0; index < count; index++)
        {
            var next = DeterministicRandom.NextInt(current, 3, 11);
            current = next.State;
            values[index] = next.Value;
        }

        return values;
    }
}
