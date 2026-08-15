using Godot;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Realtime;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class Projectile2D : Area2D
{
    private ProjectilePool _pool = null!;
    private Vector2 _velocity;
    private float _remaining;
    private ProjectileSpec _spec;
    private bool _active;
    private float _ignoreStructureRemaining;
    private readonly Vector2[] _trail = new Vector2[8];
    private int _trailCount;
    private float _trailTimer;
    private float _visualAge;
    private ulong _curvatureFieldIdA;
    private ulong _curvatureFieldIdB;
    private bool _similaritySpawned;

    public int PoolIndex { get; set; }

    public int CandidateCount => 0;

    public bool IsActive => _active;

    public void Configure(ProjectilePool pool)
    {
        _pool = pool;
        CollisionLayer = 1 << 4;
        CollisionMask = 1 << 5;
        Monitoring = true;
        Monitorable = false;
        var shape = new CollisionShape2D { Shape = new CircleShape2D { Radius = 4f } };
        AddChild(shape);
        Hide();
        SetPhysicsProcess(false);
    }

    public void Launch(
        Vector2 position,
        Vector2 direction,
        ProjectileSpec spec)
    {
        GlobalPosition = position;
        GlobalRotation = direction.Angle();
        _spec = spec;
        var baseSpeed = spec.Source == CombatFaction.Enemy ? 520f : 980f;
        _velocity = direction.Normalized() * baseSpeed * spec.SpeedScale;
        _remaining = 2.4f;
        _ignoreStructureRemaining = spec.IgnoreStructure is null ? 0f : 0.12f;
        _active = true;
        _trailCount = 0;
        _trailTimer = 0f;
        _visualAge = 0f;
        _curvatureFieldIdA = 0;
        _curvatureFieldIdB = 0;
        _similaritySpawned = false;
        QueueRedraw();
        Show();
        SetPhysicsProcess(true);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_active)
        {
            return;
        }

        var seconds = (float)delta;
        _visualAge += seconds;
        ApplyCurvature(seconds);
        if (_spec.SimilarityEchoCount > 0 && !_similaritySpawned && _visualAge >= .16f)
        {
            _similaritySpawned = true;
            var echoSpec=_spec with { TargetDelta=ScaleDelta(_spec.TargetDelta,_spec.SimilarityEchoScale),OtherDelta=ScaleDelta(_spec.OtherDelta,_spec.SimilarityEchoScale),
                LockTicks=ScaleDelta(_spec.LockTicks,_spec.SimilarityEchoScale),SimilarityEchoCount=0,SplitOnHit=false,SplitDepth=1,VisualDelay=.04f };
            for(var echo=0;echo<_spec.SimilarityEchoCount;echo++)
            {
                var offset=_spec.SimilarityEchoCount==1?0f:(echo==0?-4f:4f);
                var echoDirection=_velocity.Normalized().Rotated(Mathf.DegToRad(offset));
                _pool.Fire(GlobalPosition-echoDirection*12f,echoDirection,echoSpec with { VisualDelay=.04f+echo*.035f });
            }
        }
        _trailTimer -= seconds;
        if (_trailTimer <= 0f)
        {
            for (var index = Math.Min(_trailCount, _trail.Length - 1); index > 0; index--) _trail[index] = _trail[index - 1];
            _trail[0] = GlobalPosition; _trailCount = Math.Min(_trail.Length, _trailCount + 1); _trailTimer = .018f;
        }
        QueueRedraw();
        _ignoreStructureRemaining = Math.Max(0f, _ignoreStructureRemaining - seconds);
        var start = GlobalPosition;
        var end = start + _velocity * seconds;
        var ignoredStructure = _ignoreStructureRemaining > 0f ? _spec.IgnoreStructure : null;
        if (_pool.TryFindHit(start, end, _spec.Source, ignoredStructure, out var hitbox, out var hitPoint))
        {
            if (hitbox.Structure is not null)
            {
                if (hitbox.Structure.IgnoreExternalHits)
                {
                    _pool.Vfx.Graze(hitPoint);
                    _spec = _spec with { IgnoreStructure = hitbox.Structure };
                    _ignoreStructureRemaining = 0.25f;
                    GlobalPosition = end;
                    AdvanceLifetime(seconds);
                    return;
                }

                GlobalPosition = hitPoint;
                var vertex = hitbox.Vertex ?? _pool.FindNearestVertex(hitbox.Structure, hitPoint);
                var precision = hitbox.Vertex.HasValue ? HitPrecision.Vertex : HitPrecision.Body;
                var targetDelta = _spec.TargetDelta
                    + (precision == HitPrecision.Vertex ? _spec.VertexTargetBonus : 0);
                var otherDelta = precision == HitPrecision.Vertex && _spec.VertexTargetBonus > 0
                    ? 0
                    : _spec.OtherDelta;
                if (precision == HitPrecision.Body && _spec.MidlineBody && _spec.SplitDepth > 0)
                {
                    ApplyMidlineBody(hitbox.Structure, hitPoint, targetDelta, otherDelta);
                    _spec.HitReporter?.Invoke(new ProjectileHitReport(precision, vertex, true, hitbox.Structure, _spec.ShotGroupId));
                    _pool.Release(this);
                    return;
                }
                var transferDelta = 0;
                if (_spec.Kind == StructureHitKind.Overload && _spec.PressureTransferRatio > 0f)
                {
                    transferDelta = ScaleDelta(targetDelta, _spec.PressureTransferRatio);
                    targetDelta -= transferDelta;
                }

                var before = hitbox.Structure.State;
                if (precision == HitPrecision.Vertex && _pool.Relics?.TryInterceptFatalHit(hitbox.Structure, vertex, targetDelta, otherDelta) == true)
                {
                    _pool.Release(this);
                    return;
                }
                hitbox.Structure.ApplyHit(new StructureHit(
                    vertex,
                    _spec.Kind,
                    precision,
                    targetDelta,
                    otherDelta,
                    _spec.LockTicks));
                var shieldAfterPrimary = hitbox.Structure.State.StructuralShield;
                if (shieldAfterPrimary < before.StructuralShield)
                    _pool.Vfx.ShieldAbsorb(hitPoint, _velocity.Normalized(), shieldAfterPrimary == 0);
                if (transferDelta > 0 && !hitbox.Structure.State.IsCollapsed)
                {
                    var adjacent = (AngleId)(((int)vertex + 1) % 3);
                    hitbox.Structure.ApplyHit(new StructureHit(
                        adjacent,
                        StructureHitKind.Overload,
                        HitPrecision.Vertex,
                        transferDelta,
                        0,
                        _spec.LockTicks / 2));
                }

                var after = hitbox.Structure.State;
                var actualTargetDelta = after.Angles[vertex] - before.Angles[vertex];
                hitbox.Feedback?.Invoke(new HitFeedback(
                    vertex,
                    precision,
                    actualTargetDelta,
                    _spec.Kind == StructureHitKind.Overload,
                    -_velocity.Normalized()));
                var worldVertices = _pool.GetWorldVertices(hitbox.Structure);
                if (worldVertices.Length == 3)
                {
                    var resolved = new ResolvedHitVfx(
                        hitbox.Structure,
                        vertex,
                        precision,
                        after.Angles[AngleId.A] - before.Angles[AngleId.A],
                        after.Angles[AngleId.B] - before.Angles[AngleId.B],
                        after.Angles[AngleId.C] - before.Angles[AngleId.C],
                        Math.Max(0, before.StructuralShield - after.StructuralShield),
                        _spec.SchoolTag,
                        _spec.Visual,
                        _spec.Kind,
                        _velocity.Normalized(),
                        hitPoint,
                        worldVertices,
                        _spec.RemainingPenetrations > 0,
                        _spec.SplitDepth > 0 || _spec.SplitOnHit);
                    _pool.ReportResolvedHit(resolved);
                }
                _spec.HitReporter?.Invoke(new ProjectileHitReport(precision, vertex, _spec.SplitDepth > 0, hitbox.Structure, _spec.ShotGroupId));
                SpawnSplitProjectiles(hitbox.Structure);
                if (_spec.RemainingPenetrations > 0)
                {
                    _spec = _spec with
                    {
                        RemainingPenetrations = _spec.RemainingPenetrations - 1,
                        VertexTargetBonus = 0,
                        IgnoreStructure = hitbox.Structure,
                        Kind = _spec.HyperbolicParallel ? StructureHitKind.Overload : _spec.Kind,
                        TargetDelta = _spec.HyperbolicParallel ? 4000 : _spec.TargetDelta,
                        OtherDelta = _spec.HyperbolicParallel ? 0 : _spec.OtherDelta,
                        LockTicks = _spec.HyperbolicParallel ? 36 : _spec.LockTicks,
                        SchoolTag = _spec.HyperbolicParallel ? TheoremSchool.NonEuclid : _spec.SchoolTag,
                    };
                    _ignoreStructureRemaining = 0.12f;
                    GlobalPosition += _velocity.Normalized() * 18f;
                    return;
                }
            }

            _pool.Release(this);
            return;
        }

        GlobalPosition = end;
        AdvanceLifetime(seconds);
    }

    private void AdvanceLifetime(float seconds)
    {
        _remaining -= seconds;
        if (_remaining <= 0f || !GetViewportRect().Grow(40f).HasPoint(GlobalPosition))
        {
            _pool.Release(this);
        }
    }

    public override void _Draw()
    {
        if (_visualAge < _spec.VisualDelay)
        {
            return;
        }
        var color = CombatVfxLayer.ColorFor(_spec);
        var trailLimit = _spec.Source == CombatFaction.Enemy ? _pool.Vfx.LoadTier switch
        {
            VfxLoadTier.Dense => 3,
            VfxLoadTier.Busy => 5,
            _ => _trail.Length,
        } : _trail.Length;
        if (_spec.SplitDepth > 0) trailLimit = Math.Min(trailLimit, 6);
        for (var index = Math.Min(_trailCount, trailLimit) - 1; index >= 0; index--)
        {
            var local = ToLocal(_trail[index]);
            var alpha = (1f - index / (float)_trail.Length); alpha *= alpha * .42f;
            var width = 1f + (1f - index / (float)_trail.Length) * 2.4f;
            if (_spec.Kind == StructureHitKind.Overload)
            {
                var offset = Vector2.Up * Mathf.Sin(index * 1.7f) * 3f;
                DrawLine(local - Vector2.Right * 8f + offset, local + offset, color with { A=alpha }, width);
                DrawLine(local - Vector2.Right * 8f - offset, local - offset, color with { A=alpha*.55f }, 1f);
            }
            else if (_spec.Visual == ProjectileVisual.Extraction)
            {
                DrawPolyline([local+new Vector2(0,-3),local+new Vector2(4,0),local+new Vector2(0,3),local+new Vector2(-4,0),local+new Vector2(0,-3)],color with { A=alpha },1f);
            }
            else DrawLine(local - Vector2.Right * 9f, local, color with { A=alpha }, width);
        }

        var length = _spec.Kind == StructureHitKind.Overload ? 18f : 12f;
        DrawLine(new Vector2(-length, 0), new Vector2(3f, 0), color with { A = 0.45f }, 3f);
        DrawCircle(Vector2.Zero, _spec.Kind == StructureHitKind.Overload ? 7f : 4f, color);
        if (_spec.Kind == StructureHitKind.Overload)
        {
            DrawArc(Vector2.Zero, 10f, 0f, Mathf.Tau, 18, new Color("#F2B84B"), 2f);
        }
        if (_spec.SchoolTag == TheoremSchool.Fractal)
        {
            DrawPolyline([new Vector2(4,0),new Vector2(-3,-4),new Vector2(-3,4),new Vector2(4,0)],color,1.5f);
        }
        else if (_spec.Visual == ProjectileVisual.Extraction)
        {
            var diamond = new[]
            {
                new Vector2(0f, -7f), new Vector2(9f, 0f), new Vector2(0f, 7f),
                new Vector2(-9f, 0f), new Vector2(0f, -7f),
            };
            DrawPolyline(diamond, color, 2f, true);
            DrawLine(new Vector2(3f, 0f), new Vector2(16f, 0f), color with { A = 0.5f }, 2f);
        }
    }

    public void Deactivate()
    {
        _active = false;
        _velocity = Vector2.Zero;
        _ignoreStructureRemaining = 0f;
        _trailCount = 0;
        Hide();
        SetPhysicsProcess(false);
    }

    private void SpawnSplitProjectiles(StructureComponent ignoredStructure)
    {
        if (!_spec.SplitOnHit || _spec.SplitDepth >= 1)
        {
            return;
        }

        var direction = _velocity.Normalized();
        var scale = _spec.Kind == StructureHitKind.Overload ? 0.5f : _pool.Relics?.SplitEffectScale ?? 0.45f;
        var childSpec = _spec with
        {
            TargetDelta = ScaleDelta(_spec.TargetDelta, scale),
            OtherDelta = ScaleDelta(_spec.OtherDelta, scale),
            LockTicks = ScaleDelta(_spec.LockTicks, scale),
            SpeedScale = _spec.SpeedScale * (_pool.Relics?.SplitSpeedScale ?? .9f),
            SplitOnHit = false,
            SplitDepth = 1,
            SchoolTag = TheoremSchool.Fractal,
            RemainingPenetrations = 0,
            VertexTargetBonus = 0,
            IgnoreStructure = ignoredStructure,
        };
        var offsets = _spec.SplitCount >= 3 ? new[] { -22f, 0f, 22f } : new[] { -18f, 18f };
        for (var index = 0; index < offsets.Length; index++)
        {
            var offset = offsets[index];
            var childDirection = direction.Rotated(Mathf.DegToRad(offset));
            if (_spec.RecursiveCurvature && _spec.Kind == StructureHitKind.Overload)
            {
                var vertices = _pool.GetWorldVertices(ignoredStructure);
                if (vertices.Length == 3)
                {
                    var destination = vertices[(index + 1) % 3];
                    childDirection = (destination - GlobalPosition).Normalized().Lerp(childDirection,.35f).Normalized();
                }
            }
            _pool.Fire(GlobalPosition + childDirection * 18f, childDirection,
                childSpec with { VisualDelay = index * .04f,
                    PressureTransferRatio = _spec.RecursiveCurvature ? 0f : childSpec.PressureTransferRatio });
        }
    }

    private static int ScaleDelta(int value, float scale) =>
        Math.Sign(value) * (int)MathF.Round(Math.Abs(value) * scale);

    private void ApplyCurvature(float seconds)
    {
        if (_spec.Source != CombatFaction.Player) return;
        var field=_pool.FindCurvatureField(GlobalPosition,_curvatureFieldIdA,_curvatureFieldIdB);
        if (field is null) return;
        if(_curvatureFieldIdA==0) _curvatureFieldIdA=field.FieldId;
        else _curvatureFieldIdB=field.FieldId;
        _pool.Vfx.CurvatureEntry(GlobalPosition, _velocity.Normalized());
        var desired=(field.GlobalPosition-GlobalPosition).Normalized();
        var maxTurn=Mathf.DegToRad(18f)*Math.Min(1f,seconds/.12f);
        var current=_velocity.Normalized();
        var turn=Mathf.Clamp(current.AngleTo(desired),-maxTurn,maxTurn);
        _velocity=_velocity.Rotated(turn);
        GlobalRotation=_velocity.Angle();
        _spec=_spec with { Kind=StructureHitKind.Overload,TargetDelta=_spec.TargetDelta+2000,
            LockTicks=Math.Max(_spec.LockTicks,24),SchoolTag=TheoremSchool.NonEuclid };
    }

    private void ApplyMidlineBody(StructureComponent structure, Vector2 hitPoint, int targetDelta, int otherDelta)
    {
        var nearestVertices=_pool.FindNearestVertices(structure,hitPoint,2);
        if(nearestVertices.Length<2) return;
        var nearest=nearestVertices[0];
        var second=nearestVertices[1];
        var third=AngleIds.All.Single(angle=>angle!=nearest && angle!=second);
        var half=ScaleDelta(targetDelta,.5f);
        var deltas=new int[3];
        deltas[(int)nearest]=half;
        deltas[(int)second]=targetDelta-half;
        deltas[(int)third]=otherDelta*2;
        structure.ApplyAngleDeltas(deltas[0],deltas[1],deltas[2],"midline_body");
    }

}
