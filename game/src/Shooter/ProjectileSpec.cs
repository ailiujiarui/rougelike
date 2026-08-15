using Godot;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Realtime;

namespace TriangleBrawl.Game.Shooter;

public enum ProjectileVisual
{
    Standard,
    Overload,
    Extraction,
}

public readonly record struct ProjectileSpec(
    CombatFaction Source,
    StructureHitKind Kind,
    int TargetDelta,
    int OtherDelta,
    int LockTicks,
    float SpeedScale = 1f,
    bool SplitOnHit = false,
    int SplitCount = 2,
    int SplitDepth = 0,
    TheoremSchool SchoolTag = TheoremSchool.None,
    Action<ProjectileHitReport>? HitReporter = null,
    int VertexTargetBonus = 0,
    int RemainingPenetrations = 0,
    float PressureTransferRatio = 0f,
    StructureComponent? IgnoreStructure = null,
    ProjectileVisual Visual = ProjectileVisual.Standard,
    float VisualDelay = 0f,
    int SimilarityEchoCount = 0,
    float SimilarityEchoScale = .55f,
    int ShotGroupId = 0,
    bool HyperbolicParallel = false,
    bool MidlineBody = false,
    bool RecursiveCurvature = false);

public readonly record struct ProjectileHitReport(
    HitPrecision Precision,
    TriangleBrawl.Core.Model.AngleId Vertex,
    bool IsSplit,
    StructureComponent? Structure = null,
    int ShotGroupId = 0);

/// <summary>Display-only snapshot derived after all structure resolution has completed.</summary>
public readonly record struct ResolvedHitVfx(
    StructureComponent Structure,
    AngleId Vertex,
    HitPrecision Precision,
    int DeltaA,
    int DeltaB,
    int DeltaC,
    int ShieldAbsorbed,
    TheoremSchool School,
    ProjectileVisual Visual,
    StructureHitKind Kind,
    Vector2 IncomingDirection,
    Vector2 HitPosition,
    Vector2[] WorldVertices,
    bool IsPenetration,
    bool IsSplit)
{
    public int Delta(AngleId angle) => angle switch
    {
        AngleId.A => DeltaA,
        AngleId.B => DeltaB,
        _ => DeltaC,
    };
}
