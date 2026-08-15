namespace TriangleBrawl.Core.Model;

public readonly record struct CombatantId(int Value)
{
    public static CombatantId Player { get; } = new(1);

    public static CombatantId Enemy { get; } = new(2);

    public override string ToString() => Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

