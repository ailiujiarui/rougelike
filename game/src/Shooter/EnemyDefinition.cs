using Godot;
using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Game.Shooter;

public enum EnemyArchetype
{
    Guard,
    Unstable,
    Hunter,
    Colossus,
    Splitter,
    Support,
}

public sealed record EnemyDefinition(
    EnemyArchetype Archetype,
    string DisplayName,
    TriangleAngles InitialAngles,
    float Radius,
    float MoveSpeed,
    float MinimumDistance,
    float MaximumDistance,
    float TelegraphSeconds,
    int BurstCount,
    float BurstInterval,
    float RecoverySeconds,
    Color LineColor,
    Color FillColor,
    int InitialShield = 0,
    bool IsElite = false,
    bool IsBoss = false);

public static class EnemyCatalog
{
    public static EnemyDefinition Guard { get; } = new(
        EnemyArchetype.Guard,
        "几何卫兵",
        new TriangleAngles(60, 60, 60),
        88f,
        160f,
        420f,
        560f,
        0.55f,
        3,
        0.16f,
        1.35f,
        new Color("#FF796B"),
        new Color("#572B39"));

    public static EnemyDefinition Unstable { get; } = new(
        EnemyArchetype.Unstable,
        "不稳定三角体",
        new TriangleAngles(72, 72, 36),
        84f,
        205f,
        240f,
        340f,
        0.70f,
        5,
        0.11f,
        1.05f,
        new Color("#F2B84B"),
        new Color("#594225"));

    public static EnemyDefinition Hunter { get; } = new(
        EnemyArchetype.Hunter,
        "锐角猎手",
        new TriangleAngles(18, 72, 90),
        78f,
        235f,
        540f,
        700f,
        0.45f,
        2,
        0.12f,
        1.15f,
        new Color("#F08AC8"),
        new Color("#522C47"));

    public static EnemyDefinition Colossus { get; } = new(
        EnemyArchetype.Colossus, "钝角巨像", new TriangleAngles(140, 20, 20),
        119f, 105f, 280f, 430f, 0.8f, 5, 0.13f, 1.45f,
        new Color("#FF9E57"), new Color("#573829"), 18000, true);

    public static EnemyDefinition Splitter { get; } = new(
        EnemyArchetype.Splitter, "非欧裂变体", new TriangleAngles(90, 45, 45),
        112f, 135f, 390f, 540f, 0.65f, 6, 0.09f, 1.15f,
        new Color("#D6A8FF"), new Color("#422F57"), 0, false, true);

    public static EnemyDefinition Support { get; } = new(
        EnemyArchetype.Support, "护持节点", new TriangleAngles(60, 60, 60),
        56f, 75f, 300f, 500f, 0.85f, 3, 0.18f, 1.5f,
        new Color("#8FD9C7"), new Color("#26453F"));

    public static EnemyDefinition Get(EnemyArchetype archetype) => archetype switch
    {
        EnemyArchetype.Unstable => Unstable,
        EnemyArchetype.Hunter => Hunter,
        EnemyArchetype.Colossus => Colossus,
        EnemyArchetype.Splitter => Splitter,
        EnemyArchetype.Support => Support,
        _ => Guard,
    };
}
