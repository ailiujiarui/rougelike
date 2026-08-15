using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Core.Realtime;

public sealed class StructureResolver
{
    public StructureResult ApplyAngleDeltas(
        StructureState state,
        int deltaA,
        int deltaB,
        int deltaC,
        string reason,
        bool absorbPositiveWithShield = true)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.IsCollapsed)
        {
            return new StructureResult(state, Array.Empty<StructureEvent>());
        }

        var events = new List<StructureEvent>(3);
        var deltas = new[] { deltaA, deltaB, deltaC };
        var shieldBefore = state.StructuralShield;
        var shield = shieldBefore;
        if (absorbPositiveWithShield)
        {
            foreach (var angle in AngleIds.All)
            {
                var index = (int)angle;
                if (deltas[index] <= 0 || shield <= 0) continue;
                var absorbed = Math.Min(deltas[index], shield);
                deltas[index] -= absorbed;
                shield -= absorbed;
            }
        }

        if (shield != shieldBefore)
        {
            events.Add(new StructureShieldChanged(state.Id, shieldBefore, shield));
        }

        var before = state.Angles;
        var after = before.Apply(deltas[0], deltas[1], deltas[2]);
        if (after != before)
        {
            events.Add(new StructureAnglesChanged(state.Id, before, after, reason));
        }

        var next = state with { Angles = after, StructuralShield = shield };
        next = CollapseIfNeeded(next, events);
        return new StructureResult(next, events);
    }

    public StructureResult ApplyFocus(StructureState state, int maxDegrees)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (maxDegrees < 0 || state.IsCollapsed)
        {
            return new StructureResult(state, Array.Empty<StructureEvent>());
        }

        var budget = checked(maxDegrees * FixedTriangleAngles.UnitsPerDegree);
        var values = new[] { state.Angles.A, state.Angles.B, state.Angles.C };
        while (budget > 0)
        {
            var donor = FindExtreme(values, 60 * FixedTriangleAngles.UnitsPerDegree, greater: true);
            var receiver = FindExtreme(values, 60 * FixedTriangleAngles.UnitsPerDegree, greater: false);
            if (donor < 0 || receiver < 0)
            {
                break;
            }

            var transfer = Math.Min(budget, Math.Min(
                values[donor] - 60 * FixedTriangleAngles.UnitsPerDegree,
                60 * FixedTriangleAngles.UnitsPerDegree - values[receiver]));
            if (transfer <= 0)
            {
                break;
            }

            values[donor] -= transfer;
            values[receiver] += transfer;
            budget -= transfer;
        }

        var after = new FixedTriangleAngles(values[0], values[1], values[2]);
        var events = new List<StructureEvent>();
        if (after != state.Angles)
        {
            events.Add(new StructureAnglesChanged(state.Id, state.Angles, after, "focus"));
        }

        var locks = state.Locks;
        var lockAngle = AngleIds.All
            .Where(angle => locks[angle] > 0)
            .OrderByDescending(angle => locks[angle])
            .ThenBy(angle => angle)
            .FirstOrDefault();
        if (AngleIds.All.Any(angle => locks[angle] > 0))
        {
            var beforeLock = locks[lockAngle];
            locks = locks.With(lockAngle, 0);
            events.Add(new StructureLockChanged(state.Id, lockAngle, beforeLock, 0));
        }

        return new StructureResult(state with { Angles = after, Locks = locks }, events);
    }

    public StructureResult ApplyHit(StructureState state, StructureHit hit)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.IsCollapsed)
        {
            return new StructureResult(state, Array.Empty<StructureEvent>());
        }

        var events = new List<StructureEvent>(4);
        var deltas = BuildDeltas(hit);
        var shieldBefore = state.StructuralShield;
        var shield = shieldBefore;

        foreach (var angle in OrderedWithTargetFirst(hit.Target))
        {
            var delta = deltas[(int)angle];
            if (delta <= 0 || shield <= 0)
            {
                continue;
            }

            var absorbed = Math.Min(delta, shield);
            deltas[(int)angle] -= absorbed;
            shield -= absorbed;
        }

        if (shield != shieldBefore)
        {
            events.Add(new StructureShieldChanged(state.Id, shieldBefore, shield));
        }

        var before = state.Angles;
        var after = before.Apply(deltas[0], deltas[1], deltas[2]);
        if (after != before)
        {
            events.Add(new StructureAnglesChanged(state.Id, before, after, "hit"));
        }

        var locks = state.Locks;
        var appliedTargetDelta = deltas[(int)hit.Target];
        if (hit.Kind == StructureHitKind.Overload && appliedTargetDelta > 0 && hit.LockTicks > 0)
        {
            var lockBefore = locks[hit.Target];
            var lockAfter = Math.Max(lockBefore, hit.LockTicks);
            locks = locks.With(hit.Target, lockAfter);
            if (lockAfter != lockBefore)
            {
                events.Add(new StructureLockChanged(state.Id, hit.Target, lockBefore, lockAfter));
            }
        }

        var next = state with
        {
            Angles = after,
            StructuralShield = shield,
            Locks = locks,
        };
        next = CollapseIfNeeded(next, events);
        return new StructureResult(next, events);
    }

    private static int[] BuildDeltas(StructureHit hit)
    {
        var deltas = new int[3];
        foreach (var angle in AngleIds.All)
        {
            deltas[(int)angle] = hit.Scale(angle == hit.Target ? hit.TargetDelta : hit.OtherDelta);
        }

        return deltas;
    }

    private static int FindExtreme(IReadOnlyList<int> values, int center, bool greater)
    {
        var selected = -1;
        var selectedDistance = 0;
        for (var index = 0; index < values.Count; index++)
        {
            var distance = values[index] - center;
            if ((greater && distance <= 0) || (!greater && distance >= 0))
            {
                continue;
            }

            var magnitude = Math.Abs(distance);
            if (magnitude > selectedDistance)
            {
                selected = index;
                selectedDistance = magnitude;
            }
        }

        return selected;
    }

    private static IEnumerable<AngleId> OrderedWithTargetFirst(AngleId target)
    {
        yield return target;
        foreach (var angle in AngleIds.All)
        {
            if (angle != target)
            {
                yield return angle;
            }
        }
    }

    internal static StructureState CollapseIfNeeded(
        StructureState state,
        ICollection<StructureEvent> events)
    {
        var reason = CollapseReason.None;
        foreach (var angle in AngleIds.All)
        {
            if (state.Angles[angle] <= 0)
            {
                reason = CollapseReason.ZeroAngle;
                break;
            }

            if (state.Angles[angle] >= state.CollapseThreshold)
            {
                reason = CollapseReason.MaximumAngle;
                break;
            }
        }

        if (reason == CollapseReason.None)
        {
            return state;
        }

        events.Add(new StructureCollapsed(state.Id, reason));
        return state with { Collapse = reason, ActiveVentAngle = null };
    }
}
