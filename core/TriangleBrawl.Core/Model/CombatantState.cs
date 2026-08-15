namespace TriangleBrawl.Core.Model;

public sealed record CombatantState
{
    public required CombatantId Id { get; init; }

    public required TriangleAngles Angles { get; init; }

    public RuleLimits Limits { get; init; } = RuleLimits.Standard;

    public int StructuralShield { get; init; }

    public PressureMask Pressure { get; init; }

    public CollapseReason Collapse { get; init; }

    public int MirrorCharges { get; init; }

    public bool PressureReleaseAvailable { get; init; }

    public bool PressureReleaseUsed { get; init; }

    public bool IsCollapsed => Collapse != CollapseReason.None;

    public int Overload => Math.Max(0, Angles.Sum - Limits.StableCapacity);

    public static CombatantState Create(
        CombatantId id,
        TriangleAngles angles,
        RuleLimits? limits = null,
        bool pressureReleaseAvailable = false)
    {
        var resolvedLimits = limits ?? RuleLimits.Standard;
        resolvedLimits.EnsureValid();
        angles.EnsureValidInitial(resolvedLimits);
        if (id.Value <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(id), "Combatant ID must be positive.");
        }

        return new CombatantState
        {
            Id = id,
            Angles = angles,
            Limits = resolvedLimits,
            PressureReleaseAvailable = pressureReleaseAvailable,
        };
    }
}
