using System.Collections.Immutable;
using TriangleBrawl.Core.Events;
using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Core.Resolution;

public enum ResolutionMode
{
    Commit = 0,
    Preview,
}

public sealed record ResolutionResult
{
    public required bool IsValid { get; init; }

    public required BattleState ResultState { get; init; }

    public ImmutableArray<DomainEvent> Events { get; init; } = ImmutableArray<DomainEvent>.Empty;

    public ImmutableArray<string> ValidationErrors { get; init; } = ImmutableArray<string>.Empty;

    public DecisionRequest? DecisionRequest => ResultState.PendingDecision;
}

