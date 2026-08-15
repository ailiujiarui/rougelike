namespace TriangleBrawl.Core.Model;

[Flags]
public enum PressureMask
{
    None = 0,
    A = 1 << 0,
    B = 1 << 1,
    C = 1 << 2,
}

public static class PressureMaskExtensions
{
    public static bool Contains(this PressureMask mask, AngleId angle) =>
        (mask & From(angle)) != 0;

    public static PressureMask Add(this PressureMask mask, AngleId angle) =>
        mask | From(angle);

    public static PressureMask Remove(this PressureMask mask, AngleId angle) =>
        mask & ~From(angle);

    public static PressureMask From(AngleId angle) => angle switch
    {
        AngleId.A => PressureMask.A,
        AngleId.B => PressureMask.B,
        AngleId.C => PressureMask.C,
        _ => throw new ArgumentOutOfRangeException(nameof(angle), angle, null),
    };
}

