namespace TriangleBrawl.Core.Model;

public abstract record DecisionRequest(CombatantId Owner);

public sealed record DischargeRequest(
    CombatantId Owner,
    int RequiredAmount,
    TriangleAngles AvailableByAngle) : DecisionRequest(Owner);

public sealed record ReleasePressureRequest(
    CombatantId Owner,
    PressureMask ReleasableAngles) : DecisionRequest(Owner);

public readonly record struct DischargeAllocation(int A, int B, int C)
{
    public int Sum => checked(A + B + C);

    public int this[AngleId angle] => angle switch
    {
        AngleId.A => A,
        AngleId.B => B,
        AngleId.C => C,
        _ => throw new ArgumentOutOfRangeException(nameof(angle), angle, null),
    };
}

