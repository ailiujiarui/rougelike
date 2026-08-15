using System.Collections.Immutable;

namespace TriangleBrawl.Core.Effects;

public abstract record BattleEffect(string ReasonId);

public sealed record AngleEffect : BattleEffect
{
    private AngleEffect(
        string reasonId,
        AngleEffectMode mode,
        bool isExternal,
        ImmutableArray<AngleDelta> deltas)
        : base(reasonId)
    {
        Mode = mode;
        IsExternal = isExternal;
        Deltas = deltas;
    }

    public AngleEffectMode Mode { get; }

    public bool IsExternal { get; }

    public ImmutableArray<AngleDelta> Deltas { get; }

    public static AngleEffect Conserved(
        string reasonId,
        bool isExternal,
        params AngleDelta[] deltas)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reasonId);
        ArgumentNullException.ThrowIfNull(deltas);

        var immutable = deltas.Where(delta => delta.Amount != 0).ToImmutableArray();
        EnsureKnownAngles(immutable, nameof(deltas));
        if (immutable.IsEmpty || immutable.Sum(delta => delta.Amount) != 0)
        {
            throw new ArgumentException("A conserved effect must contain non-zero deltas summing to zero.", nameof(deltas));
        }

        EnsureUniqueAngles(immutable, nameof(deltas));

        return new AngleEffect(reasonId, AngleEffectMode.Conserved, isExternal, immutable);
    }

    public static AngleEffect Overload(
        string reasonId,
        bool isExternal,
        params AngleDelta[] deltas)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reasonId);
        ArgumentNullException.ThrowIfNull(deltas);

        var immutable = deltas.Where(delta => delta.Amount != 0).ToImmutableArray();
        EnsureKnownAngles(immutable, nameof(deltas));
        if (immutable.IsEmpty || immutable.Any(delta => delta.Amount < 0))
        {
            throw new ArgumentException("An overload effect must contain only positive deltas.", nameof(deltas));
        }

        EnsureUniqueAngles(immutable, nameof(deltas));

        return new AngleEffect(reasonId, AngleEffectMode.Overload, isExternal, immutable);
    }

    private static void EnsureUniqueAngles(ImmutableArray<AngleDelta> deltas, string parameterName)
    {
        if (deltas.Select(delta => delta.Angle).Distinct().Count() != deltas.Length)
        {
            throw new ArgumentException("An atomic effect can contain at most one delta per angle.", parameterName);
        }
    }

    private static void EnsureKnownAngles(ImmutableArray<AngleDelta> deltas, string parameterName)
    {
        if (deltas.Any(delta => !Enum.IsDefined(delta.Angle)))
        {
            throw new ArgumentException("Angle effect contains an unknown angle.", parameterName);
        }
    }
}

public sealed record GrantShieldEffect(string ReasonId, int Amount) : BattleEffect(ReasonId);

public sealed record GrantMirrorEffect(string ReasonId, int Charges) : BattleEffect(ReasonId);
