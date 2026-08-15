using System.Collections.Immutable;
using TriangleBrawl.Core.Commands;
using TriangleBrawl.Core.Effects;
using TriangleBrawl.Core.Events;
using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Core.Resolution;

public sealed class BattleResolver
{
    public ResolutionResult Resolve(
        BattleState state,
        BattleCommand command,
        ResolutionMode mode = ResolutionMode.Commit)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(command);

        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
        }

        var session = new ResolutionSession(state);
        try
        {
            ValidateState(state);
            EnsureBattleOngoing(session.State);
            session.Emit(sequence => new CommandAcceptedEvent(
                sequence,
                "command_accepted",
                command.GetType().Name));

            switch (command)
            {
                case ResolveEffectCommand resolveEffect:
                    ResolveEffect(session, resolveEffect);
                    break;
                case EndOwnedTurnCommand endTurn:
                    EndOwnedTurn(session, endTurn);
                    break;
                case SubmitDischargeCommand submitDischarge:
                    SubmitDischarge(session, submitDischarge);
                    break;
                case ReleasePressureCommand releasePressure:
                    ReleasePressure(session, releasePressure);
                    break;
                default:
                    throw new DomainValidationException($"Unsupported command type {command.GetType().Name}.");
            }

            return new ResolutionResult
            {
                IsValid = true,
                ResultState = session.State,
                Events = session.Events,
            };
        }
        catch (DomainValidationException exception)
        {
            return new ResolutionResult
            {
                IsValid = false,
                ResultState = state,
                ValidationErrors = ImmutableArray.Create(exception.Message),
            };
        }
        catch (OverflowException)
        {
            return new ResolutionResult
            {
                IsValid = false,
                ResultState = state,
                ValidationErrors = ImmutableArray.Create("Command caused an arithmetic overflow."),
            };
        }
    }

    private static void ResolveEffect(ResolutionSession session, ResolveEffectCommand command)
    {
        EnsureNoPendingDecision(session.State);
        EnsureKnownCombatant(session.State, command.Source);
        EnsureKnownCombatant(session.State, command.Target);
        EnsureActorOwnsPhase(session.State, command.Source);
        if (command.Effect is null)
        {
            throw new DomainValidationException("Effect is required.");
        }
        if (string.IsNullOrWhiteSpace(command.Effect.ReasonId))
        {
            throw new DomainValidationException("Effect reason ID is required.");
        }

        switch (command.Effect)
        {
            case AngleEffect angleEffect:
                ResolveAngleEffect(session, command.Source, command.Target, angleEffect);
                break;
            case GrantShieldEffect shieldEffect:
                GrantShield(session, command.Target, shieldEffect);
                break;
            case GrantMirrorEffect mirrorEffect:
                GrantMirror(session, command.Target, mirrorEffect);
                break;
            default:
                throw new DomainValidationException($"Unsupported effect type {command.Effect.GetType().Name}.");
        }
    }

    private static void ResolveAngleEffect(
        ResolutionSession session,
        CombatantId sourceId,
        CombatantId targetId,
        AngleEffect effect)
    {
        ValidateAngleEffect(effect);

        var target = session.State.GetCombatant(targetId);
        var canMirror = effect.IsExternal
            && sourceId != targetId
            && target.MirrorCharges > 0
            && effect.Deltas.Any(delta => delta.Amount > 0);

        var targetDeltas = ImmutableArray.CreateBuilder<AngleDelta>();
        var reflectedDeltas = ImmutableArray.CreateBuilder<AngleDelta>();

        foreach (var delta in effect.Deltas)
        {
            if (canMirror && delta.Amount > 0)
            {
                reflectedDeltas.Add(delta);
            }
            else
            {
                targetDeltas.Add(delta);
            }
        }

        if (canMirror)
        {
            var beforeCharges = target.MirrorCharges;
            target = target with { MirrorCharges = beforeCharges - 1 };
            session.State = session.State.WithCombatant(target);
            session.Emit(sequence => new MirrorChargesChangedEvent(
                sequence,
                effect.ReasonId,
                targetId,
                beforeCharges,
                target.MirrorCharges));
            session.Emit(sequence => new MirrorTriggeredEvent(
                sequence,
                effect.ReasonId,
                targetId,
                sourceId));
        }

        ApplyAngleBatch(
            session,
            targetId,
            targetDeltas.ToImmutable(),
            effect.IsExternal && sourceId != targetId,
            effect.Mode,
            effect.ReasonId);

        ApplyAngleBatch(
            session,
            sourceId,
            reflectedDeltas.ToImmutable(),
            canMirror,
            effect.Mode,
            effect.ReasonId);

        EvaluateCollapses(session, sourceId, effect.ReasonId);
    }

    private static void ApplyAngleBatch(
        ResolutionSession session,
        CombatantId recipientId,
        ImmutableArray<AngleDelta> deltas,
        bool isExternal,
        AngleEffectMode mode,
        string reasonId)
    {
        if (deltas.IsEmpty)
        {
            return;
        }

        var aggregate = new int[3];
        foreach (var delta in deltas)
        {
            EnsureKnownAngle(delta.Angle);
            aggregate[(int)delta.Angle] = checked(aggregate[(int)delta.Angle] + delta.Amount);
        }

        var combatant = session.State.GetCombatant(recipientId);
        var shieldBefore = combatant.StructuralShield;
        var shieldAfter = shieldBefore;

        if (isExternal && shieldAfter > 0)
        {
            foreach (var angle in AngleIds.All)
            {
                var index = (int)angle;
                if (aggregate[index] <= 0)
                {
                    continue;
                }

                var absorbed = Math.Min(shieldAfter, aggregate[index]);
                shieldAfter -= absorbed;
                aggregate[index] -= absorbed;
            }
        }

        if (shieldAfter != shieldBefore)
        {
            combatant = combatant with { StructuralShield = shieldAfter };
            session.Emit(sequence => new ShieldChangedEvent(
                sequence,
                reasonId,
                recipientId,
                shieldBefore,
                shieldAfter));
        }

        var beforeAngles = combatant.Angles;
        var afterAngles = beforeAngles.Apply(aggregate[0], aggregate[1], aggregate[2]);
        var pressureBefore = combatant.Pressure;
        var pressureAfter = pressureBefore;

        if (isExternal && mode == AngleEffectMode.Overload)
        {
            foreach (var angle in AngleIds.All)
            {
                if (aggregate[(int)angle] > 0)
                {
                    pressureAfter = pressureAfter.Add(angle);
                }
            }
        }

        combatant = combatant with
        {
            Angles = afterAngles,
            Pressure = pressureAfter,
        };
        session.State = session.State.WithCombatant(combatant);

        if (afterAngles != beforeAngles)
        {
            session.Emit(sequence => new AnglesChangedEvent(
                sequence,
                reasonId,
                recipientId,
                beforeAngles,
                afterAngles));
        }

        if (pressureAfter != pressureBefore)
        {
            session.Emit(sequence => new PressureChangedEvent(
                sequence,
                reasonId,
                recipientId,
                pressureBefore,
                pressureAfter));
        }
    }

    private static void GrantShield(
        ResolutionSession session,
        CombatantId targetId,
        GrantShieldEffect effect)
    {
        if (effect.Amount <= 0)
        {
            throw new DomainValidationException("Shield amount must be positive.");
        }

        var target = session.State.GetCombatant(targetId);
        var before = target.StructuralShield;
        target = target with { StructuralShield = checked(before + effect.Amount) };
        session.State = session.State.WithCombatant(target);
        session.Emit(sequence => new ShieldChangedEvent(
            sequence,
            effect.ReasonId,
            targetId,
            before,
            target.StructuralShield));
    }

    private static void GrantMirror(
        ResolutionSession session,
        CombatantId targetId,
        GrantMirrorEffect effect)
    {
        if (effect.Charges <= 0)
        {
            throw new DomainValidationException("Mirror charges must be positive.");
        }

        var target = session.State.GetCombatant(targetId);
        var before = target.MirrorCharges;
        target = target with { MirrorCharges = checked(before + effect.Charges) };
        session.State = session.State.WithCombatant(target);
        session.Emit(sequence => new MirrorChargesChangedEvent(
            sequence,
            effect.ReasonId,
            targetId,
            before,
            target.MirrorCharges));
    }

    private static void EndOwnedTurn(ResolutionSession session, EndOwnedTurnCommand command)
    {
        EnsureNoPendingDecision(session.State);
        EnsureKnownCombatant(session.State, command.Owner);
        EnsureActorOwnsPhase(session.State, command.Owner);
        BeginDischarge(session, command.Owner);
    }

    private static void BeginDischarge(ResolutionSession session, CombatantId ownerId)
    {
        var owner = session.State.GetCombatant(ownerId);
        var overload = owner.Overload;

        if (overload == 0)
        {
            ClearPressure(session, ownerId, "discharge_not_required");
            CompleteOwnedTurn(session, ownerId);
            return;
        }

        var available = GetAvailableDischarge(owner);
        if (available.Sum < overload)
        {
            if (owner.PressureReleaseAvailable
                && !owner.PressureReleaseUsed
                && owner.Pressure != PressureMask.None)
            {
                SetDischargePhase(session, ownerId);
                session.State = session.State with
                {
                    PendingDecision = new ReleasePressureRequest(ownerId, owner.Pressure),
                };
                session.Emit(sequence => new DischargeRequestedEvent(
                    sequence,
                    "release_pressure_required",
                    ownerId,
                    overload));
                return;
            }

            CollapseForInsufficientDischarge(session, ownerId);
            return;
        }

        SetDischargePhase(session, ownerId);
        session.State = session.State with
        {
            PendingDecision = new DischargeRequest(ownerId, overload, available),
        };
        session.Emit(sequence => new DischargeRequestedEvent(
            sequence,
            "discharge_required",
            ownerId,
            overload));
    }

    private static void SubmitDischarge(
        ResolutionSession session,
        SubmitDischargeCommand command)
    {
        if (session.State.PendingDecision is not DischargeRequest request)
        {
            throw new DomainValidationException("No discharge allocation is currently requested.");
        }

        if (request.Owner != command.Owner)
        {
            throw new DomainValidationException("The discharge command owner does not match the pending request.");
        }

        ValidateDischargeAllocation(session.State.GetCombatant(command.Owner), request, command.Allocation);

        var owner = session.State.GetCombatant(command.Owner);
        var beforeAngles = owner.Angles;
        var afterAngles = beforeAngles.Apply(
            -command.Allocation.A,
            -command.Allocation.B,
            -command.Allocation.C);
        var pressureBefore = owner.Pressure;
        owner = owner with
        {
            Angles = afterAngles,
            Pressure = PressureMask.None,
        };
        session.State = session.State.WithCombatant(owner) with { PendingDecision = null };

        session.Emit(sequence => new AnglesChangedEvent(
            sequence,
            "discharge",
            command.Owner,
            beforeAngles,
            afterAngles));
        session.Emit(sequence => new DischargeAppliedEvent(
            sequence,
            "discharge",
            command.Owner,
            command.Allocation));

        if (pressureBefore != PressureMask.None)
        {
            session.Emit(sequence => new PressureChangedEvent(
                sequence,
                "discharge",
                command.Owner,
                pressureBefore,
                PressureMask.None));
        }

        CompleteOwnedTurn(session, command.Owner);
    }

    private static void ReleasePressure(
        ResolutionSession session,
        ReleasePressureCommand command)
    {
        if (session.State.PendingDecision is not ReleasePressureRequest request)
        {
            throw new DomainValidationException("No pressure release is currently requested.");
        }

        if (request.Owner != command.Owner)
        {
            throw new DomainValidationException("The pressure release owner does not match the pending request.");
        }

        EnsureKnownAngle(command.Angle);
        if (!request.ReleasableAngles.Contains(command.Angle))
        {
            throw new DomainValidationException("The selected angle is not pressure-locked.");
        }

        var owner = session.State.GetCombatant(command.Owner);
        var before = owner.Pressure;
        owner = owner with
        {
            Pressure = owner.Pressure.Remove(command.Angle),
            PressureReleaseUsed = true,
        };
        session.State = session.State.WithCombatant(owner) with { PendingDecision = null };
        session.Emit(sequence => new PressureChangedEvent(
            sequence,
            "release_pressure",
            command.Owner,
            before,
            owner.Pressure));
        BeginDischarge(session, command.Owner);
    }

    private static void ValidateDischargeAllocation(
        CombatantState owner,
        DischargeRequest request,
        DischargeAllocation allocation)
    {
        if (allocation.A < 0 || allocation.B < 0 || allocation.C < 0)
        {
            throw new DomainValidationException("Discharge allocation cannot be negative.");
        }

        if (allocation.Sum != request.RequiredAmount)
        {
            throw new DomainValidationException("Discharge allocation must equal the required amount.");
        }

        foreach (var angle in AngleIds.All)
        {
            if (owner.Pressure.Contains(angle) && allocation[angle] != 0)
            {
                throw new DomainValidationException("A pressure-locked angle cannot absorb discharge.");
            }

            if (allocation[angle] > request.AvailableByAngle[angle]
                || owner.Angles[angle] - allocation[angle] < 1)
            {
                throw new DomainValidationException("Discharge allocation exceeds the angle's safe capacity.");
            }
        }
    }

    private static TriangleAngles GetAvailableDischarge(CombatantState owner) => new(
        owner.Pressure.Contains(AngleId.A) ? 0 : Math.Max(0, owner.Angles.A - 1),
        owner.Pressure.Contains(AngleId.B) ? 0 : Math.Max(0, owner.Angles.B - 1),
        owner.Pressure.Contains(AngleId.C) ? 0 : Math.Max(0, owner.Angles.C - 1));

    private static void ClearPressure(
        ResolutionSession session,
        CombatantId ownerId,
        string reasonId)
    {
        var owner = session.State.GetCombatant(ownerId);
        if (owner.Pressure == PressureMask.None)
        {
            return;
        }

        var before = owner.Pressure;
        owner = owner with { Pressure = PressureMask.None };
        session.State = session.State.WithCombatant(owner);
        session.Emit(sequence => new PressureChangedEvent(
            sequence,
            reasonId,
            ownerId,
            before,
            PressureMask.None));
    }

    private static void CollapseForInsufficientDischarge(
        ResolutionSession session,
        CombatantId ownerId)
    {
        var owner = session.State.GetCombatant(ownerId) with
        {
            Collapse = CollapseReason.InsufficientDischargeCapacity,
        };
        session.State = session.State.WithCombatant(owner) with { PendingDecision = null };
        session.Emit(sequence => new CombatantCollapsedEvent(
            sequence,
            "insufficient_discharge_capacity",
            ownerId,
            CollapseReason.InsufficientDischargeCapacity));
        EndBattleForCollapsedCombatants(session, ownerId, "insufficient_discharge_capacity");
    }

    private static void EvaluateCollapses(
        ResolutionSession session,
        CombatantId activeSource,
        string reasonId)
    {
        foreach (var combatant in new[] { session.State.Player, session.State.Enemy })
        {
            if (combatant.IsCollapsed)
            {
                continue;
            }

            var collapse = GetCollapseReason(combatant);
            if (collapse == CollapseReason.None)
            {
                continue;
            }

            var collapsed = combatant with { Collapse = collapse };
            session.State = session.State.WithCombatant(collapsed);
            session.Emit(sequence => new CombatantCollapsedEvent(
                sequence,
                reasonId,
                combatant.Id,
                collapse));
        }

        if (session.State.Player.IsCollapsed || session.State.Enemy.IsCollapsed)
        {
            EndBattleForCollapsedCombatants(session, activeSource, reasonId);
        }
    }

    private static CollapseReason GetCollapseReason(CombatantState combatant)
    {
        if (AngleIds.All.Any(angle => combatant.Angles[angle] <= 0))
        {
            return CollapseReason.ZeroAngle;
        }

        return AngleIds.All.Any(angle => combatant.Angles[angle] >= combatant.Limits.CollapseThreshold)
            ? CollapseReason.MaximumAngle
            : CollapseReason.None;
    }

    private static void EndBattleForCollapsedCombatants(
        ResolutionSession session,
        CombatantId activeSource,
        string reasonId)
    {
        var playerCollapsed = session.State.Player.IsCollapsed;
        var enemyCollapsed = session.State.Enemy.IsCollapsed;
        BattleResult result;

        if (playerCollapsed && enemyCollapsed)
        {
            result = activeSource == session.State.Player.Id
                ? BattleResult.EnemyWon
                : BattleResult.PlayerWon;
        }
        else
        {
            result = playerCollapsed ? BattleResult.EnemyWon : BattleResult.PlayerWon;
        }

        var nextPhase = result == BattleResult.PlayerWon
            ? TurnPhase.BattleWon
            : TurnPhase.BattleLost;
        var previousPhase = session.State.Phase;
        session.State = session.State with
        {
            Result = result,
            Phase = nextPhase,
            PendingDecision = null,
        };

        if (previousPhase != nextPhase)
        {
            session.Emit(sequence => new PhaseChangedEvent(
                sequence,
                reasonId,
                previousPhase,
                nextPhase));
        }

        session.Emit(sequence => new BattleEndedEvent(sequence, reasonId, result));
    }

    private static void SetDischargePhase(ResolutionSession session, CombatantId ownerId)
    {
        var next = ownerId == session.State.Player.Id
            ? TurnPhase.PlayerDischarge
            : TurnPhase.EnemyDischarge;
        SetPhase(session, next, "discharge_phase");
    }

    private static void CompleteOwnedTurn(ResolutionSession session, CombatantId ownerId)
    {
        session.State = session.State with { PendingDecision = null };
        var next = ownerId == session.State.Player.Id
            ? TurnPhase.EnemyAction
            : TurnPhase.PlayerAction;
        SetPhase(session, next, "turn_completed");
    }

    private static void SetPhase(ResolutionSession session, TurnPhase next, string reasonId)
    {
        var before = session.State.Phase;
        if (before == next)
        {
            return;
        }

        session.State = session.State with { Phase = next };
        session.Emit(sequence => new PhaseChangedEvent(sequence, reasonId, before, next));
    }

    private static void ValidateAngleEffect(AngleEffect effect)
    {
        if (effect.Deltas.IsDefaultOrEmpty)
        {
            throw new DomainValidationException("Angle effect must contain at least one delta.");
        }

        foreach (var delta in effect.Deltas)
        {
            EnsureKnownAngle(delta.Angle);
        }

        if (effect.Mode == AngleEffectMode.Conserved && effect.Deltas.Sum(delta => delta.Amount) != 0)
        {
            throw new DomainValidationException("Conserved angle effect deltas must sum to zero.");
        }

        if (effect.Mode == AngleEffectMode.Overload && effect.Deltas.Any(delta => delta.Amount <= 0))
        {
            throw new DomainValidationException("Overload angle effect deltas must be positive.");
        }
    }

    private static void EnsureBattleOngoing(BattleState state)
    {
        if (state.Result != BattleResult.Ongoing
            || state.Phase is TurnPhase.BattleWon or TurnPhase.BattleLost)
        {
            throw new DomainValidationException("Battle has already ended.");
        }
    }

    private static void ValidateState(BattleState state)
    {
        if (!Enum.IsDefined(state.Phase) || !Enum.IsDefined(state.Result))
        {
            throw new DomainValidationException("Battle phase or result is unknown.");
        }

        if (state.Player.Id == state.Enemy.Id)
        {
            throw new DomainValidationException("Player and enemy IDs must be distinct.");
        }

        if (state.NextEventSequence < 1)
        {
            throw new DomainValidationException("Next event sequence must be positive.");
        }

        ValidateCombatantState(state.Player);
        ValidateCombatantState(state.Enemy);

        if (state.PendingDecision is not null
            && state.PendingDecision.Owner != state.Player.Id
            && state.PendingDecision.Owner != state.Enemy.Id)
        {
            throw new DomainValidationException("Pending decision has an unknown owner.");
        }

        var expectedDecisionPhase = state.PendingDecision?.Owner == state.Player.Id
            ? TurnPhase.PlayerDischarge
            : TurnPhase.EnemyDischarge;
        if (state.PendingDecision is not null && state.Phase != expectedDecisionPhase)
        {
            throw new DomainValidationException("Pending decision owner does not match the discharge phase.");
        }

        switch (state.PendingDecision)
        {
            case DischargeRequest discharge when discharge.RequiredAmount <= 0:
                throw new DomainValidationException("Discharge request amount must be positive.");
            case DischargeRequest discharge when
                discharge.AvailableByAngle.A < 0
                || discharge.AvailableByAngle.B < 0
                || discharge.AvailableByAngle.C < 0:
                throw new DomainValidationException("Discharge request capacity cannot be negative.");
            case ReleasePressureRequest release when release.ReleasableAngles == PressureMask.None:
                throw new DomainValidationException("Pressure release request must contain at least one angle.");
        }

        if (state.PendingDecision is null
            && state.Phase is TurnPhase.PlayerDischarge or TurnPhase.EnemyDischarge)
        {
            throw new DomainValidationException("A discharge phase requires a pending decision.");
        }

        var expectedResult = state.Phase switch
        {
            TurnPhase.BattleWon => BattleResult.PlayerWon,
            TurnPhase.BattleLost => BattleResult.EnemyWon,
            _ => BattleResult.Ongoing,
        };
        if (state.Result != expectedResult)
        {
            throw new DomainValidationException("Battle result does not match the current phase.");
        }
    }

    private static void ValidateCombatantState(CombatantState combatant)
    {
        if (combatant.Id.Value <= 0)
        {
            throw new DomainValidationException("Combatant ID must be positive.");
        }

        if (combatant.StructuralShield < 0 || combatant.MirrorCharges < 0)
        {
            throw new DomainValidationException("Shield and mirror charges cannot be negative.");
        }

        const PressureMask knownPressure = PressureMask.A | PressureMask.B | PressureMask.C;
        if ((combatant.Pressure & ~knownPressure) != PressureMask.None
            || !Enum.IsDefined(combatant.Collapse))
        {
            throw new DomainValidationException("Combatant pressure or collapse state is unknown.");
        }

        if (combatant.Limits.StableCapacity < 3 || combatant.Limits.CollapseThreshold <= 1)
        {
            throw new DomainValidationException("Combatant rule limits are invalid.");
        }

        if (!combatant.IsCollapsed && GetCollapseReason(combatant) != CollapseReason.None)
        {
            throw new DomainValidationException("A combatant with collapsed angles must be marked as collapsed.");
        }
    }

    private static void EnsureNoPendingDecision(BattleState state)
    {
        if (state.PendingDecision is not null)
        {
            throw new DomainValidationException("A pending decision must be resolved first.");
        }
    }

    private static void EnsureActorOwnsPhase(BattleState state, CombatantId actor)
    {
        var valid = (state.Phase == TurnPhase.PlayerAction && actor == state.Player.Id)
            || (state.Phase == TurnPhase.EnemyAction && actor == state.Enemy.Id);
        if (!valid)
        {
            throw new DomainValidationException("The combatant cannot act in the current phase.");
        }
    }

    private static void EnsureKnownCombatant(BattleState state, CombatantId id)
    {
        if (id != state.Player.Id && id != state.Enemy.Id)
        {
            throw new DomainValidationException($"Unknown combatant {id}.");
        }
    }

    private static void EnsureKnownAngle(AngleId angle)
    {
        if (!Enum.IsDefined(angle))
        {
            throw new DomainValidationException($"Unknown angle {angle}.");
        }
    }

    private sealed class ResolutionSession
    {
        private readonly ImmutableArray<DomainEvent>.Builder _events =
            ImmutableArray.CreateBuilder<DomainEvent>();

        public ResolutionSession(BattleState state)
        {
            State = state;
        }

        public BattleState State { get; set; }

        public ImmutableArray<DomainEvent> Events => _events.ToImmutable();

        public void Emit(Func<long, DomainEvent> eventFactory)
        {
            var sequence = State.NextEventSequence;
            _events.Add(eventFactory(sequence));
            State = State with { NextEventSequence = checked(sequence + 1) };
        }
    }

    private sealed class DomainValidationException : Exception
    {
        public DomainValidationException(string message)
            : base(message)
        {
        }
    }
}
