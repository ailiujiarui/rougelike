using Godot;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Realtime;

namespace TriangleBrawl.Game.Shooter;

public enum VfxKind { Muzzle, Hit, Dodge, Focus, Collapse, Phase, Transfer, CurveTransfer, BisectorTransfer, CurvatureEntry, SimilarityShell, CooldownReturn, RelicTrigger, MobiusBand }
public enum VfxLoadTier { Full, Busy, Dense }

public sealed partial class CombatVfxLayer : Node2D
{
    private const int MaxEffects = 192;
    private readonly List<Effect> _effects = new(MaxEffects);
    private readonly List<Link> _links = new();
    private readonly RandomNumberGenerator _random = new() { Seed = 314159 };
    private Vector2 _shake;
    private float _shakeStrength;
    private VfxLoadTier _pendingTier;
    private int _pendingTierFrames;

    public bool ReducedEffects { get; set; }
    public float EffectDensity { get; set; } = 1f;
    public Vector2 ShakeOffset => _shake;
    public int ActiveEffectCount => _effects.Count;
    public int ActiveBossLinkCount => _links.Count;
    public Func<int>? ActiveProjectileCount { get; set; }
    public VfxLoadTier LoadTier { get; private set; }
    public EffectDensityLevel DensityLevel { get; set; } = EffectDensityLevel.Medium;

    public override void _Process(double delta)
    {
        var seconds = (float)delta;
        UpdateLoadTier();
        AdvanceEffects(seconds);
    }

    public void UpdateLoadTier()
    {
        var requestedTier = (ActiveProjectileCount?.Invoke() ?? 0) switch
        {
            >= 160 => VfxLoadTier.Dense,
            >= 96 => VfxLoadTier.Busy,
            _ => VfxLoadTier.Full,
        };
        if (requestedTier == LoadTier)
        {
            _pendingTier = requestedTier;
            _pendingTierFrames = 0;
        }
        else if (requestedTier != _pendingTier)
        {
            _pendingTier = requestedTier;
            _pendingTierFrames = 1;
        }
        else if (++_pendingTierFrames >= 12)
        {
            LoadTier = requestedTier;
            _pendingTierFrames = 0;
        }
    }

    private void AdvanceEffects(float seconds)
    {
        for (var index = _effects.Count - 1; index >= 0; index--)
        {
            var effect = _effects[index];
            effect.Age += seconds;
            effect.Position += effect.Velocity * seconds;
            effect.Velocity *= Mathf.Pow(.08f, seconds);
            effect.Rotation += effect.Spin * seconds;
            if (effect.Age >= effect.Lifetime) _effects.RemoveAt(index); else _effects[index] = effect;
        }
        for (var index = _links.Count - 1; index >= 0; index--)
        {
            var link = _links[index];
            if (!IsInstanceValid(link.From) || !IsInstanceValid(link.To))
            {
                _links.RemoveAt(index);
                continue;
            }
            if (link.To.Structure.State.IsCollapsed)
            {
                link.RewindAge += seconds;
                if (link.RewindAge >= .18f) _links.RemoveAt(index);
            }
        }
        _shakeStrength = Mathf.MoveToward(_shakeStrength, 0f, seconds * 35f);
        _shake = _shakeStrength <= .01f ? Vector2.Zero
            : new Vector2(_random.RandfRange(-1, 1), _random.RandfRange(-1, 1)) * _shakeStrength;
        QueueRedraw();
    }

    public void Muzzle(Vector2 position, Vector2 direction, ProjectileSpec spec)
    {
        var color = ColorFor(spec);
        Add(new Effect(VfxKind.Muzzle, position, direction, color, .09f, Vector2.Zero, 0, 18f,
            spec.SchoolTag, spec.Visual, HitPrecision.Vertex));
    }

    public void Hit(ResolvedHitVfx hit)
    {
        var position = hit.HitPosition;
        var incoming = hit.IncomingDirection;
        var spec = new ProjectileSpec(CombatFaction.Player, hit.Kind, 0, 0, 0,
            SchoolTag: hit.School, Visual: hit.Visual);
        var precision = hit.Precision;
        var color = ColorFor(spec);
        Add(new Effect(VfxKind.Hit, position, incoming, color,
            spec.Kind == StructureHitKind.Overload ? .28f : .19f, Vector2.Zero, 0,
            precision == HitPrecision.Vertex ? 38f : 29f, spec.SchoolTag, spec.Visual, precision));
        var sparks = precision == HitPrecision.Vertex ? 5 : LoadTier == VfxLoadTier.Dense ? 0 : LoadTier == VfxLoadTier.Busy ? 2 : 3;
        var preferenceScale = DensityLevel switch
        {
            EffectDensityLevel.Low => .55f,
            EffectDensityLevel.High => 1.15f,
            _ => 1f,
        };
        for (var i = 0; i < sparks * EffectDensity * preferenceScale; i++)
        {
            var direction = (-incoming).Rotated(_random.RandfRange(-.72f, .72f));
            Add(new Effect(VfxKind.Hit, position, direction, color, _random.RandfRange(.1f, .2f),
                direction * _random.RandfRange(80f, 190f), 0, _random.RandfRange(7f, 14f),
                spec.SchoolTag, spec.Visual, precision, IsSpark: true));
        }
        if (spec.Kind == StructureHitKind.Overload && precision == HitPrecision.Vertex) Impulse(2f);
        AddTheoremFlows(hit, color);
    }

    private void AddTheoremFlows(ResolvedHitVfx hit, Color color)
    {
        if (hit.Precision != HitPrecision.Vertex || hit.WorldVertices.Length != 3)
        {
            return;
        }

        var target = hit.WorldVertices[(int)hit.Vertex];
        if (hit.School == TheoremSchool.Euclid)
        {
            foreach (var angle in AngleIds.All.Where(angle => angle != hit.Vertex && hit.Delta(angle) != 0))
            {
                Add(new Effect(VfxKind.Transfer, target, hit.WorldVertices[(int)angle] - target, color,
                    .22f, Vector2.Zero, 0, hit.IsPenetration ? 2f : 1f, hit.School, hit.Visual,
                    hit.Precision));
            }
        }
        else if (hit.School == TheoremSchool.NonEuclid)
        {
            foreach (var angle in AngleIds.All.Where(angle => angle != hit.Vertex && hit.Delta(angle) > 0))
            {
                Add(new Effect(VfxKind.CurveTransfer, target, hit.WorldVertices[(int)angle] - target, color,
                    .26f, Vector2.Zero, 0, 1f, hit.School, hit.Visual, hit.Precision,
                    Vertices: QuadraticCurve(target, hit.WorldVertices[(int)angle])));
            }
        }
    }

    public void Dodge(Vector2 position, Vector2 direction, Vector2[] vertices)
    {
        var count = ReducedEffects ? 2 : 3;
        for (var index = 0; index < count; index++)
            Add(new Effect(VfxKind.Dodge, position - direction * index * 20f, direction,
                new Color("#67E8E0"), .24f + index * .035f, Vector2.Zero, 0, 1f,
                TheoremSchool.None, ProjectileVisual.Standard, HitPrecision.Body,
                Vertices: vertices.Select(v => v).ToArray(), Delay: index * .035f));
    }

    public void Graze(Vector2 position) => Add(new Effect(VfxKind.Hit, position, Vector2.Right,
        new Color("#B9FFF8"), .12f, Vector2.Zero, 0, 15f, TheoremSchool.None,
        ProjectileVisual.Standard, HitPrecision.Body));

    public void ShieldAbsorb(Vector2 position, Vector2 incoming, bool depleted)
    {
        var color = new Color("#8FD9C7");
        Add(new Effect(VfxKind.Phase, position, incoming, color, depleted ? .34f : .22f,
            Vector2.Zero, 0, depleted ? 48f : 28f, TheoremSchool.Euclid,
            ProjectileVisual.Standard, HitPrecision.Body));
        var ticks = depleted ? 7 : 4;
        for (var index = 0; index < ticks; index++)
        {
            var direction = (-incoming).Rotated(-.65f + index * 1.3f / Math.Max(1, ticks - 1));
            Add(new Effect(VfxKind.Hit, position, direction, color, .18f,
                direction * (75f + index * 8f), 0, 9f, TheoremSchool.Euclid,
                ProjectileVisual.Standard, HitPrecision.Body, IsSpark: true));
        }
    }

    public void Focus(Vector2 position, Vector2[] vertices) => Add(new Effect(VfxKind.Focus, position,
        Vector2.Zero, new Color("#B9FFF8"), .35f, Vector2.Zero, 0, 1f, TheoremSchool.Euclid,
         ProjectileVisual.Standard, HitPrecision.Vertex, Vertices: vertices.Select(v => v).ToArray()));

    public void BisectorTransfer(Vector2[] vertices, AngleId largest, AngleId smallest, int moved)
    {
        if (vertices.Length != 3) return;
        Add(new Effect(VfxKind.BisectorTransfer, vertices[(int)largest], vertices[(int)smallest] - vertices[(int)largest],
            new Color("#B9FFF8"), .32f, Vector2.Zero, 0f, Math.Clamp(moved / 1000f, 8f, 32f), TheoremSchool.Euclid,
            ProjectileVisual.Standard, HitPrecision.Vertex, Vertices: vertices));
    }

    public void CurvatureEntry(Vector2 position, Vector2 direction)
    {
        Add(new Effect(VfxKind.CurvatureEntry, position, direction, new Color("#F2B84B"), .18f,
            Vector2.Zero, 0f, 20f, TheoremSchool.NonEuclid, ProjectileVisual.Overload, HitPrecision.Body));
    }

    public void SimilarityReady(Vector2 position)
    {
        Add(new Effect(VfxKind.SimilarityShell, position, Vector2.Zero, new Color("#D6A8FF"), .34f,
            Vector2.Zero, 0f, 46f, TheoremSchool.Fractal, ProjectileVisual.Standard, HitPrecision.Body));
    }

    public void CooldownReturn(Vector2 position, Vector2 direction, Color color) =>
        Add(new Effect(VfxKind.CooldownReturn, position, direction, color, .22f, direction * 70f, 0f, 22f,
            TheoremSchool.Euclid, ProjectileVisual.Standard, HitPrecision.Body));

    public void RelicTrigger(Vector2 position, Color color) =>
        Add(new Effect(VfxKind.RelicTrigger, position, Vector2.Zero, color, .22f, Vector2.Zero, 0f, 20f,
            TheoremSchool.None, ProjectileVisual.Standard, HitPrecision.Body));

    public void MobiusBand(Vector2 start, Vector2 end) =>
        Add(new Effect(VfxKind.MobiusBand, start, end - start, new Color("#B9FFF8"), .28f, Vector2.Zero, 0f, 1f,
            TheoremSchool.Euclid, ProjectileVisual.Standard, HitPrecision.Body));

    public void IntersectorTransfer(Vector2 from, Vector2 to, int overflow) =>
        Add(new Effect(VfxKind.BisectorTransfer, from, to - from, new Color("#F2B84B"), .28f, Vector2.Zero, 0f,
            Math.Clamp(overflow / 1000f, 8f, 34f), TheoremSchool.NonEuclid, ProjectileVisual.Overload, HitPrecision.Vertex));

    public void Collapse(Vector2 position, Vector2 direction, Color color, Vector2[] vertices)
    {
        Add(new Effect(VfxKind.Collapse, position, direction, Colors.White, .48f, Vector2.Zero, 0, 74f,
            TheoremSchool.None, ProjectileVisual.Standard, HitPrecision.Vertex));
        var count = ReducedEffects ? 7 : 13;
        for (var index = 0; index < count; index++)
        {
            var velocity = Vector2.Right.Rotated(_random.RandfRange(0, Mathf.Tau)) * _random.RandfRange(55f, 210f);
            Add(new Effect(VfxKind.Collapse, position, direction, color, _random.RandfRange(.32f, .52f),
                velocity, _random.RandfRange(-7f, 7f), _random.RandfRange(5f, 15f),
                TheoremSchool.None, ProjectileVisual.Standard, HitPrecision.Body, IsSpark: true));
        }
        Impulse(ReducedEffects ? 1.2f : 6f);
    }

    public void Phase(Vector2 position, Color color, float size = 120f) =>
        Add(new Effect(VfxKind.Phase, position, Vector2.Zero, color, .42f, Vector2.Zero, 0, size,
            TheoremSchool.NonEuclid, ProjectileVisual.Overload, HitPrecision.Body));

    public void AddBossLink(EnemyController boss, EnemyController support) => _links.Add(new Link(boss, support));

    public override void _Draw()
    {
        foreach (var link in _links)
        {
            var pulse = .18f + (Mathf.Sin((float)Time.GetTicksMsec() * .007f) + 1f) * .08f;
            var from = ToLocal(link.From.GlobalPosition);
            var to = ToLocal(link.To.GlobalPosition);
            if (link.RewindAge > 0f) to = to.Lerp(from, Mathf.Clamp(link.RewindAge / .18f, 0f, 1f));
            DrawDashedLine(from, to,
                new Color("#D6A8FF", pulse), 2f, 10f);
        }
        foreach (var effect in _effects) DrawEffect(effect);
    }

    private void DrawEffect(Effect effect)
    {
        if (effect.Age < effect.Delay) return;
        var elapsed = effect.Age - effect.Delay;
        var duration = Math.Max(.01f, effect.Lifetime - effect.Delay);
        var t = Mathf.Clamp(elapsed / duration, 0, 1);
        var alpha = 1f - t;
        var color = effect.Color with { A = effect.Color.A * alpha };
        var p = ToLocal(effect.Position);
        switch (effect.Kind)
        {
            case VfxKind.Muzzle:
                DrawLine(p - effect.Direction * 4f, p + effect.Direction * (8f + 18f * alpha), color, 3f);
                var normal = new Vector2(-effect.Direction.Y, effect.Direction.X);
                DrawLine(p - normal * 8f * alpha, p + normal * 8f * alpha, color, 2f);
                DrawPolyline(Triangle(p, effect.Direction.Angle(), 9f * alpha), color, 2f);
                break;
            case VfxKind.Hit when effect.IsSpark:
                DrawLine(p, p - effect.Direction * effect.Size * alpha, color, effect.Precision == HitPrecision.Vertex ? 2f : 1f);
                break;
            case VfxKind.Hit:
                DrawHit(effect, p, t, color);
                break;
            case VfxKind.Dodge:
                DrawPolygonOutline(effect, p, color, .85f + t * .18f);
                DrawLine(p + new Vector2(-effect.Direction.Y, effect.Direction.X) * 22f,
                    p - effect.Direction * 48f + new Vector2(-effect.Direction.Y, effect.Direction.X) * 22f, color, 2f);
                break;
            case VfxKind.Focus:
                if (effect.Vertices is not null)
                    foreach (var vertex in effect.Vertices) DrawLine(p + vertex, p, color, 2f);
                DrawArc(p, 12f + t * 38f, 0, Mathf.Tau, 30, color, 2f);
                break;
            case VfxKind.Collapse when effect.IsSpark:
                DrawPolyline(Triangle(p, effect.Rotation, effect.Size * alpha), color, 2f);
                break;
            case VfxKind.Collapse:
                DrawCircle(p, 7f + t * effect.Size, new Color(color, .06f), false, 4f);
                DrawArc(p, 12f + t * effect.Size, 0, Mathf.Tau, 42, color, 3f);
                break;
            case VfxKind.Phase:
                DrawArc(p, 18f + t * effect.Size, t * 2f, Mathf.Tau - t, 48, color, 4f);
                DrawArc(p + new Vector2(9f, -5f), 10f + t * effect.Size * .72f,
                    -t * 3f, Mathf.Tau, 42, color with { A = color.A * .6f }, 2f);
                var quadRadius = effect.Size * (.28f + t * .18f);
                var quad = new[]
                {
                    p + Vector2.Up.Rotated(t*.6f) * quadRadius,
                    p + Vector2.Right.Rotated(t*.6f) * quadRadius,
                    p + Vector2.Down.Rotated(t*.6f) * quadRadius,
                    p + Vector2.Left.Rotated(t*.6f) * quadRadius,
                    p + Vector2.Up.Rotated(t*.6f) * quadRadius,
                };
                DrawPolyline(quad, color with { A=color.A*.72f }, 2f);
                break;
            case VfxKind.Transfer:
                var end = p + effect.Direction;
                DrawLine(p, end, color with { A = color.A * .42f }, 1.5f);
                var marker = p.Lerp(end, Mathf.Clamp(t * 1.25f, 0f, 1f));
                DrawLine(marker - effect.Direction.Normalized() * 5f,
                    marker + effect.Direction.Normalized() * 5f, color, 3f);
                if (effect.Size > 1f)
                {
                    var railOffset = new Vector2(-effect.Direction.Y, effect.Direction.X).Normalized() * 4f;
                    DrawLine(p + railOffset, end + railOffset, color with { A = color.A * .35f }, 1f);
                }
                break;
            case VfxKind.CurveTransfer:
                if (effect.Vertices is null) break;
                var localCurve = effect.Vertices.Select(ToLocal).ToArray();
                var visible = Math.Max(2, (int)MathF.Ceiling(localCurve.Length * Mathf.Clamp(t * 1.35f, 0f, 1f)));
                 DrawPolyline(localCurve.Take(visible).ToArray(), color, 2.5f, true);
                 break;
            case VfxKind.BisectorTransfer:
                if (effect.Vertices is null) break;
                var endPoint = p + effect.Direction;
                var marker2 = p.Lerp(endPoint, Mathf.Clamp(t * 1.25f, 0f, 1f));
                DrawArc(p, 8f + 8f * alpha, -.8f, .8f, 14, color, 2f);
                DrawLine(p, endPoint, color with { A = color.A * .28f }, 1f);
                DrawLine(marker2 - effect.Direction.Normalized() * 5f, marker2 + effect.Direction.Normalized() * 5f, color, 3f);
                DrawArc(endPoint, 7f + 8f * t, 2.3f, 5.2f, 14, color, 2f);
                break;
            case VfxKind.CurvatureEntry:
                DrawArc(p, 8f + t * effect.Size, t * 4f, t * 4f + Mathf.Pi * 1.15f, 24, color, 2.5f);
                DrawLine(p - effect.Direction * 12f, p + effect.Direction * 18f, color with { A = color.A * .55f }, 1.5f);
                break;
            case VfxKind.SimilarityShell:
                DrawPolyline(Triangle(p, t * 1.8f, effect.Size * (1f - t * .3f)), color, 2.5f, true);
                DrawPolyline(Triangle(p, -t * 2.4f, effect.Size * .48f), color with { A = color.A * .55f }, 1.5f, true);
                break;
            case VfxKind.CooldownReturn:
                DrawLine(p, p + effect.Direction * .8f, color with { A = color.A * .38f }, 2f);
                DrawArc(p + effect.Direction * .8f, 8f + t * effect.Size, t * 3f, t * 3f + 4.2f, 22, color, 2f);
                break;
            case VfxKind.RelicTrigger:
                DrawPolyline(Triangle(p, Mathf.Pi / 6f, effect.Size * (1f - t * .45f)), color, 2f, true);
                DrawArc(p, effect.Size * (.35f + t * .65f), 0f, Mathf.Tau, 24, color with { A = color.A * .65f }, 1.5f);
                break;
            case VfxKind.MobiusBand:
                var bandEnd = p + effect.Direction;
                var normalBand = new Vector2(-effect.Direction.Y, effect.Direction.X).Normalized();
                var bend = Mathf.Sin(t * Mathf.Pi) * 12f;
                DrawLine(p, p.Lerp(bandEnd, t) + normalBand * bend, color, 2f);
                DrawLine(p + normalBand * 8f, p.Lerp(bandEnd, t) - normalBand * bend, color with { A = color.A * .55f }, 1.5f);
                break;
        }
    }

    private void DrawHit(Effect e, Vector2 p, float t, Color color)
    {
        var radius = 7f + e.Size * t;
        if (e.School == TheoremSchool.NonEuclid || e.Visual == ProjectileVisual.Overload)
        {
            DrawArc(p + new Vector2(5f, -3f), radius, .2f, 3.6f, 24, color, 3f);
            DrawArc(p - new Vector2(5f, -3f), radius * .78f, 3.2f, 6.1f, 20, color, 2f);
        }
        else if (e.School == TheoremSchool.Fractal)
        {
            DrawPolyline(Triangle(p, t * 2f, radius), color, 3f);
            DrawPolyline(Triangle(p, -t * 3f, radius * .52f), color with { A=color.A*.7f }, 2f);
        }
        else
        {
            DrawArc(p, radius, 0, Mathf.Tau, 30, color, 2f);
            if (e.School == TheoremSchool.Euclid)
            {
                var normal = new Vector2(-e.Direction.Y, e.Direction.X);
                DrawLine(p-normal*radius*.7f,p+normal*radius*.7f,color,2f);
                DrawLine(p-normal*radius*.7f+e.Direction*6f,p+normal*radius*.7f+e.Direction*6f,color with { A=color.A*.6f },1f);
            }
        }
        if (e.Precision == HitPrecision.Vertex) DrawPolyline(Triangle(p, 0, 6f + 5f * (1-t)), Colors.White with { A=color.A }, 2f);
        else DrawCircle(p, 3f + 3f * (1-t), color);
    }

    private void DrawPolygonOutline(Effect effect, Vector2 position, Color color, float scale)
    {
        if (effect.Vertices is null) return;
        var points = effect.Vertices.Select(v => position + v * scale).ToArray();
        DrawPolyline([points[0], points[1], points[2], points[0]], color, 3f);
    }

    private void Add(Effect effect)
    {
        if (_effects.Count >= MaxEffects) _effects.RemoveAt(0);
        _effects.Add(effect); QueueRedraw();
    }

    private void Impulse(float strength) => _shakeStrength = Math.Min(8f, _shakeStrength + strength);
    public static Color ColorFor(ProjectileSpec spec) => spec.SchoolTag switch
    {
        TheoremSchool.Euclid => new Color("#B9FFF8"),
        TheoremSchool.NonEuclid => new Color("#F2B84B"),
        TheoremSchool.Fractal => new Color("#D6A8FF"),
        _ when spec.Visual == ProjectileVisual.Extraction => new Color("#F08AC8"),
        _ when spec.Kind == StructureHitKind.Overload => new Color("#F2B84B"),
        _ => spec.Source == CombatFaction.Player ? new Color("#B9FFF8") : new Color("#FF8A7D"),
    };
    private static Vector2[] Triangle(Vector2 center, float rotation, float radius) =>
    [center + Vector2.Right.Rotated(rotation) * radius,
     center + Vector2.Right.Rotated(rotation + Mathf.Tau / 3f) * radius,
     center + Vector2.Right.Rotated(rotation + Mathf.Tau * 2f / 3f) * radius,
     center + Vector2.Right.Rotated(rotation) * radius];
    private static Vector2[] QuadraticCurve(Vector2 from, Vector2 to)
    {
        var direction = to - from;
        var control = from + direction * .5f + new Vector2(-direction.Y, direction.X).Normalized() * 28f;
        var points = new Vector2[13];
        for (var index = 0; index < points.Length; index++)
        {
            var t = index / (float)(points.Length - 1);
            points[index] = from * ((1f-t)*(1f-t)) + control * (2f*(1f-t)*t) + to * (t*t);
        }
        return points;
    }

    private sealed class Link(EnemyController from, EnemyController to)
    {
        public EnemyController From { get; } = from;
        public EnemyController To { get; } = to;
        public float RewindAge { get; set; }
    }
    private record struct Effect(VfxKind Kind, Vector2 Position, Vector2 Direction, Color Color,
        float Lifetime, Vector2 Velocity, float Spin, float Size, TheoremSchool School,
        ProjectileVisual Visual, HitPrecision Precision, bool IsSpark = false,
        Vector2[]? Vertices = null, float Delay = 0f)
    { public float Age; public float Rotation; }
}
