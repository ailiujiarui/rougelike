using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Core.Realtime;

public sealed class StructureSimulation
{
    public const int PhysicsTicksPerSecond = 60;
    public const int VentPerTick = 500;
    public const int MinimumAngle = FixedTriangleAngles.UnitsPerDegree;

    public StructureResult Advance(StructureState state, int ticks = 1)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (ticks < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ticks));
        }

        var events = new List<StructureEvent>();
        var current = state;
        for (var tick = 0; tick < ticks && !current.IsCollapsed; tick++)
        {
            current = AdvanceOneTick(current, events);
        }

        return new StructureResult(current, events);
    }

    private static StructureState AdvanceOneTick(
        StructureState state,
        ICollection<StructureEvent> events)
    {
        var beforeLocks = state.Locks;
        var locks = beforeLocks.Tick();
        foreach (var angle in AngleIds.All)
        {
            if (beforeLocks[angle] > 0 && locks[angle] == 0)
            {
                events.Add(new StructureLockChanged(state.Id, angle, beforeLocks[angle], 0));
            }
        }

        var current = state with { Locks = locks };
        var overload = current.Overload;
        if (overload <= 0)
        {
            return SetVentTarget(current, null, events);
        }

        var remainingBudget = Math.Min(VentPerTick, overload);
        while (remainingBudget > 0)
        {
            var target = SelectVentTarget(current);
            if (target is null)
            {
                current = SetVentTarget(current, null, events);
                events.Add(new StructureCollapsed(current.Id, CollapseReason.InsufficientVentCapacity));
                return current with { Collapse = CollapseReason.InsufficientVentCapacity };
            }

            current = SetVentTarget(current, target, events);
            var available = current.Angles[target.Value] - MinimumAngle;
            var amount = Math.Min(remainingBudget, available);
            var before = current.Angles;
            var after = before.With(target.Value, before[target.Value] - amount);
            current = current with { Angles = after };
            events.Add(new StructureAnglesChanged(current.Id, before, after, "vent"));
            remainingBudget -= amount;

            if (current.Overload <= 0)
            {
                current = SetVentTarget(current, null, events);
                break;
            }
        }

        return StructureResolver.CollapseIfNeeded(current, events);
    }

    private static AngleId? SelectVentTarget(StructureState state)
    {
        AngleId? selected = null;
        var selectedValue = int.MinValue;
        foreach (var angle in AngleIds.All)
        {
            var value = state.Angles[angle];
            if (state.Locks[angle] > 0 || value <= MinimumAngle || value <= selectedValue)
            {
                continue;
            }

            selected = angle;
            selectedValue = value;
        }

        return selected;
    }

    private static StructureState SetVentTarget(
        StructureState state,
        AngleId? target,
        ICollection<StructureEvent> events)
    {
        if (state.ActiveVentAngle == target)
        {
            return state;
        }

        events.Add(new VentTargetChanged(state.Id, state.ActiveVentAngle, target));
        return state with { ActiveVentAngle = target };
    }
}
