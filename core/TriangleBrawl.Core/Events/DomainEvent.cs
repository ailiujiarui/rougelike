using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Core.Events;

public abstract record DomainEvent(long Sequence, string ReasonId);

public sealed record CommandAcceptedEvent(
    long Sequence,
    string ReasonId,
    string CommandType) : DomainEvent(Sequence, ReasonId);

public sealed record AnglesChangedEvent(
    long Sequence,
    string ReasonId,
    CombatantId Combatant,
    TriangleAngles Before,
    TriangleAngles After) : DomainEvent(Sequence, ReasonId);

public sealed record ShieldChangedEvent(
    long Sequence,
    string ReasonId,
    CombatantId Combatant,
    int Before,
    int After) : DomainEvent(Sequence, ReasonId);

public sealed record PressureChangedEvent(
    long Sequence,
    string ReasonId,
    CombatantId Combatant,
    PressureMask Before,
    PressureMask After) : DomainEvent(Sequence, ReasonId);

public sealed record MirrorTriggeredEvent(
    long Sequence,
    string ReasonId,
    CombatantId Defender,
    CombatantId ReflectedTo) : DomainEvent(Sequence, ReasonId);

public sealed record MirrorChargesChangedEvent(
    long Sequence,
    string ReasonId,
    CombatantId Combatant,
    int Before,
    int After) : DomainEvent(Sequence, ReasonId);

public sealed record DischargeRequestedEvent(
    long Sequence,
    string ReasonId,
    CombatantId Combatant,
    int RequiredAmount) : DomainEvent(Sequence, ReasonId);

public sealed record DischargeAppliedEvent(
    long Sequence,
    string ReasonId,
    CombatantId Combatant,
    DischargeAllocation Allocation) : DomainEvent(Sequence, ReasonId);

public sealed record CombatantCollapsedEvent(
    long Sequence,
    string ReasonId,
    CombatantId Combatant,
    CollapseReason CollapseReason) : DomainEvent(Sequence, ReasonId);

public sealed record PhaseChangedEvent(
    long Sequence,
    string ReasonId,
    TurnPhase Before,
    TurnPhase After) : DomainEvent(Sequence, ReasonId);

public sealed record BattleEndedEvent(
    long Sequence,
    string ReasonId,
    BattleResult Result) : DomainEvent(Sequence, ReasonId);
