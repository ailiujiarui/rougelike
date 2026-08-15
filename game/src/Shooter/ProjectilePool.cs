using Godot;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Realtime;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class ProjectilePool : Node2D
{
    public const int PrewarmCount = 256;

    private readonly List<Projectile2D> _available = new();
    private readonly List<StructureHitbox> _hitboxes = new();
    private int _peakActive;
    private readonly List<CurvatureField2D> _curvatureFields = new();

    public CombatVfxLayer Vfx { get; set; } = null!;
    public FloatingDeltaLayer FloatingDeltas { get; set; } = null!;
    public RelicRuntime? Relics { get; set; }

    public int ActiveCount => PrewarmCount - _available.Count;
    public ResolvedHitVfx? LastResolvedHit { get; private set; }
    public event Action<ResolvedHitVfx>? ResolvedHit;

    public int PeakActive => _peakActive;

    public void RegisterHitbox(StructureHitbox hitbox)
    {
        if (!_hitboxes.Contains(hitbox))
        {
            _hitboxes.Add(hitbox);
        }
    }

    public void RegisterCurvatureField(CurvatureField2D field)
    {
        _curvatureFields.RemoveAll(existing => !IsInstanceValid(existing));
        while (_curvatureFields.Count >= 2) { _curvatureFields[0].QueueFree(); _curvatureFields.RemoveAt(0); }
        _curvatureFields.Add(field);
    }

    public CurvatureField2D? FindCurvatureField(Vector2 position, ulong ignoredIdA = 0, ulong ignoredIdB = 0) =>
        _curvatureFields.Where(IsInstanceValid).Where(field => field.FieldId != ignoredIdA && field.FieldId != ignoredIdB
            && field.GlobalPosition.DistanceTo(position) <= CurvatureField2D.Radius)
            .OrderBy(field => field.GlobalPosition.DistanceSquaredTo(position)).FirstOrDefault();

    public bool TryFindHit(
        Vector2 start,
        Vector2 end,
        CombatFaction source,
        StructureComponent? ignoredStructure,
        out StructureHitbox hitbox,
        out Vector2 hitPoint)
    {
        hitbox = null!;
        hitPoint = default;
        var bestRatio = float.PositiveInfinity;
        foreach (var candidate in _hitboxes)
        {
            if (!IsInstanceValid(candidate)
                || candidate.Faction == source
                || candidate.Structure is null
                || candidate.Structure.State.IsCollapsed
                || ReferenceEquals(candidate.Structure, ignoredStructure)
                || !candidate.TryIntersectSegment(start, end, out var ratio, out var point))
            {
                continue;
            }

            var sameDistance = Math.Abs(ratio - bestRatio) <= 0.0001f;
            if (ratio < bestRatio || (sameDistance && candidate.Vertex.HasValue && !hitbox.Vertex.HasValue))
            {
                bestRatio = ratio;
                hitbox = candidate;
                hitPoint = point;
            }
        }

        return hitbox is not null;
    }

    public AngleId FindNearestVertex(StructureComponent structure, Vector2 point) =>
        _hitboxes
            .Where(candidate => IsInstanceValid(candidate)
                && ReferenceEquals(candidate.Structure, structure)
                && candidate.Vertex.HasValue)
            .OrderBy(candidate => point.DistanceSquaredTo(candidate.GlobalPosition))
            .ThenBy(candidate => candidate.Vertex)
            .Select(candidate => candidate.Vertex!.Value)
            .First();

    public Vector2[] GetWorldVertices(StructureComponent structure) =>
        _hitboxes
            .Where(candidate => IsInstanceValid(candidate)
                && ReferenceEquals(candidate.Structure, structure)
                && candidate.Vertex.HasValue)
            .OrderBy(candidate => candidate.Vertex)
            .Select(candidate => candidate.GlobalPosition)
            .ToArray();

    public AngleId[] FindNearestVertices(StructureComponent structure, Vector2 point, int count) =>
        _hitboxes
            .Where(candidate => IsInstanceValid(candidate)
                && ReferenceEquals(candidate.Structure, structure)
                && candidate.Vertex.HasValue)
            .OrderBy(candidate => point.DistanceSquaredTo(candidate.GlobalPosition))
            .ThenBy(candidate => candidate.Vertex)
            .Take(count)
            .Select(candidate => candidate.Vertex!.Value)
            .ToArray();

    public override void _Ready()
    {
        for (var index = 0; index < PrewarmCount; index++)
        {
            var projectile = new Projectile2D { PoolIndex = index };
            AddChild(projectile);
            projectile.Configure(this);
            _available.Add(projectile);
        }
    }

    public Projectile2D? Fire(
        Vector2 position,
        Vector2 direction,
        CombatFaction source,
        StructureHitKind kind,
        int targetDelta,
        int otherDelta,
        int lockTicks)
        => Fire(position, direction, new ProjectileSpec(
            source, kind, targetDelta, otherDelta, lockTicks));

    public Projectile2D? Fire(Vector2 position, Vector2 direction, ProjectileSpec spec)
    {
        if (_available.Count == 0)
        {
            return null;
        }

        var projectile = _available[^1];
        _available.RemoveAt(_available.Count - 1);
        projectile.Launch(position, direction, spec);
        Vfx.Muzzle(position, direction.Normalized(), spec);
        _peakActive = Math.Max(_peakActive, PrewarmCount - _available.Count);
        return projectile;
    }

    public void Release(Projectile2D projectile)
    {
        projectile.Deactivate();
        if (!_available.Contains(projectile))
        {
            _available.Add(projectile);
        }
    }

    public void ClearAll()
    {
        foreach (var projectile in GetChildren().OfType<Projectile2D>())
        {
            Release(projectile);
        }
    }

    public void ReportResolvedHit(ResolvedHitVfx hit)
    {
        LastResolvedHit = hit;
        FloatingDeltas.Report(hit);
        Vfx.Hit(hit);
        ResolvedHit?.Invoke(hit);
    }
}
