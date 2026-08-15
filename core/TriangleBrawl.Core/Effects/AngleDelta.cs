using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Core.Effects;

public readonly record struct AngleDelta(AngleId Angle, int Amount);

public enum AngleEffectMode
{
    Conserved = 0,
    Overload,
}

