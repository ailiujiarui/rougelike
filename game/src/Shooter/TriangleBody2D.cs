using Godot;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Realtime;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class TriangleBody2D : Node2D
{
    private static readonly Color PlayerFill = new("#163E4B");
    private static readonly Color EnemyFill = new("#572B39");
    private static readonly Color PlayerLine = new("#67E8E0");
    private static readonly Color EnemyLine = new("#FF796B");
    private static readonly Color Warning = new("#F2B84B");

    public StructureComponent? Structure { get; set; }

    public bool IsEnemy { get; set; }

    public float Radius { get; set; } = 88f;

    public Color? LineOverride { get; set; }

    public Color? FillOverride { get; set; }

    public CombatVfxLayer? Vfx { get; set; }
    public TheoremBuild? Build { get; set; }

    public Vector2[] Vertices { get; private set; } = Array.Empty<Vector2>();

    private float _collapseTime;
    private bool _wasCollapsed;
    private float _hitFlashRemaining;
    private HitFeedback _lastHit;
    private bool _collapseVfxPlayed;
    private TheoremBuild? _boundBuild;
    private int _visibleFractalScale;
    private float _newFractalMarkerAge = 1f;

    public override void _Ready()
    {
        Vertices = BuildVertices();
        QueueRedraw();
    }

    public void RefreshGeometry()
    {
        Vertices = BuildVertices();
        QueueRedraw();
    }

    public void BindBuild(TheoremBuild? build)
    {
        if (ReferenceEquals(_boundBuild, build)) return;
        if (_boundBuild is not null) _boundBuild.VisualFeedbackChanged -= OnTheoremVisualFeedback;
        _boundBuild = build;
        Build = build;
        _visibleFractalScale = build?.FractalScale ?? 0;
        if (_boundBuild is not null) _boundBuild.VisualFeedbackChanged += OnTheoremVisualFeedback;
    }

    public void PlayHit(HitFeedback feedback)
    {
        _lastHit = feedback;
        _hitFlashRemaining = feedback.Precision == HitPrecision.Vertex ? 0.10f : 0.14f;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        _hitFlashRemaining = Math.Max(0f, _hitFlashRemaining - (float)delta);
        _newFractalMarkerAge = Math.Min(1f, _newFractalMarkerAge + (float)delta / .16f);
        var collapsed = Structure?.State.IsCollapsed == true;
        if (collapsed)
        {
            _collapseTime = _wasCollapsed ? _collapseTime + (float)delta : 0f;
            if (!_collapseVfxPlayed && Vertices.Length == 3)
            {
                _collapseVfxPlayed = true;
                var color = LineOverride ?? (IsEnemy ? EnemyLine : PlayerLine);
                var vertex = Vertices[(int)_lastHit.Vertex].Rotated(Rotation) + GlobalPosition;
                Vfx?.Collapse(vertex, -_lastHit.SourceDirection, color,
                    Vertices.Select(v => v.Rotated(Rotation)).ToArray());
            }
        }
        else
        {
            _collapseTime = 0f;
            _collapseVfxPlayed = false;
        }

        _wasCollapsed = collapsed;
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vertices = BuildVertices();
        if (Vertices.Length != 3)
        {
            return;
        }

        var fill = FillOverride ?? (IsEnemy ? EnemyFill : PlayerFill);
        var line = LineOverride ?? (IsEnemy ? EnemyLine : PlayerLine);
        if (Structure?.State.IsCollapsed == true && _collapseTime > 0.12f)
        {
            DrawCollapse(line);
            return;
        }

        DrawColoredPolygon(Vertices, fill);
        DrawPolyline(new[] { Vertices[0], Vertices[1], Vertices[2], Vertices[0] }, line, 4f, true);
        var shield = Structure?.State.StructuralShield ?? 0;
        if (shield > 0)
        {
            var scale = 1.07f + Math.Min(.05f, shield / 60000f);
            var outline = Vertices.Select(v => v * scale).ToArray();
            DrawPolyline([outline[0], outline[1], outline[2], outline[0]],
                new Color("#8FD9C7", .72f), shield >= 15000 ? 4f : 2.5f, true);
            for (var i = 0; i < 3; i++)
            {
                var midpoint = (outline[i] + outline[(i + 1) % 3]) * .5f;
                DrawLine(midpoint * .96f, midpoint * 1.04f, new Color("#D7FFF5", .7f), 2f);
            }
        }
        DrawHitFeedback();
        DrawFractalScale(line);
        var overload = Structure?.State.Overload ?? 0;
        if (overload > 0)
        {
            var offset = new Vector2(3f + Math.Min(5f, overload / 5000f), -2f);
            DrawPolyline(new[] { Vertices[0] + offset, Vertices[1] + offset, Vertices[2] + offset, Vertices[0] + offset },
                Warning with { A = 0.7f }, 2f, true);
        }
        if (Structure is not null && Math.Abs(Structure.IncomingEffectScale - 1f) > .01f)
        {
            var phaseColor = Structure.IncomingEffectScale < 1f
                ? new Color("#D6A8FF", .45f) : Colors.White with { A=.6f };
            var phaseScale = Structure.IncomingEffectScale < 1f ? 1.12f : 1.05f;
            var ghost = Vertices.Select(v => v.Rotated(.055f) * phaseScale).ToArray();
            DrawPolyline([ghost[0],ghost[1],ghost[2],ghost[0]],phaseColor,2f,true);
            if (Structure.IncomingEffectScale > 1f)
            {
                DrawLine(Vertices[0].Lerp(Vertices[1],.25f),Vector2.Zero,phaseColor,2f);
                DrawLine(Vertices[1].Lerp(Vertices[2],.6f),Vector2.Zero,phaseColor,2f);
                DrawLine(Vertices[2].Lerp(Vertices[0],.45f),Vector2.Zero,phaseColor,2f);
            }
        }
        for (var index = 0; index < Vertices.Length; index++)
        {
            var angle = (AngleId)index;
            var value = Structure?.State.Angles[angle] ?? 60000;
            var color = value >= 140000 || value <= 20000 ? Warning : line;
            var danger = value >= 140000 || value <= 20000;
            var pulse = danger ? 1f + .16f * Mathf.Sin((float)Time.GetTicksMsec()
                * (value <= 20000 ? .014f : .008f)) : 1f;
            DrawCircle(Vertices[index], (value >= 140000 ? 11f : 7f) * pulse, color);
            if (value >= 140000)
                DrawArc(Vertices[index], 18f + pulse * 3f, -.65f, .65f, 14, color with { A=.55f }, 2f);
            else if (value <= 20000)
            {
                var inward = (-Vertices[index]).Normalized();
                DrawLine(Vertices[index] + inward.Rotated(.25f) * 25f, Vertices[index] + inward * 8f, color, 2f);
                DrawLine(Vertices[index] + inward.Rotated(-.25f) * 25f, Vertices[index] + inward * 8f, color, 2f);
            }
            if (Structure?.State.Locks[angle] > 0)
            {
                DrawArc(Vertices[index], 18f, 0f, Mathf.Tau, 24, Warning, 2f, true);
            }
        }
    }

    private void DrawCollapse(Color line)
    {
        var progress = Mathf.Clamp((_collapseTime - 0.12f) / 0.55f, 0f, 1f);
        var fade = line with { A = 1f - progress };
        for (var index = 0; index < 3; index++)
        {
            var next = (index + 1) % 3;
            var midpoint = (Vertices[index] + Vertices[next]) * 0.5f;
            var direction = midpoint.LengthSquared() > 0.001f ? midpoint.Normalized() : Vector2.Up;
            var offset = direction * progress * 46f;
            DrawLine(Vertices[index] + offset, Vertices[next] + offset, fade, 4f);
            DrawCircle(Vertices[index] + offset, 6f * (1f - progress), fade);
        }
    }

    private void DrawHitFeedback()
    {
        if (_hitFlashRemaining <= 0f || Vertices.Length != 3)
        {
            return;
        }

        var alpha = Mathf.Clamp(_hitFlashRemaining / 0.14f, 0f, 1f);
        var vertex = Vertices[(int)_lastHit.Vertex];
        var color = _lastHit.IsOverload
            ? Warning with { A = alpha }
            : Colors.White with { A = alpha };
        if (_lastHit.Precision == HitPrecision.Vertex)
        {
            DrawCircle(vertex, 15f + (1f - alpha) * 7f, color);
            DrawArc(vertex, 23f, 0f, Mathf.Tau, 24, color, 2f, true);
        }
        else
        {
            var expanded = Vertices.Select(point => point * (1f + (1f - alpha) * 0.045f)).ToArray();
            DrawPolyline(new[] { expanded[0], expanded[1], expanded[2], expanded[0] }, color, 3f, true);
            DrawLine(Vector2.Zero, vertex * 0.72f, color, 2f, true);
        }
    }

    private void DrawFractalScale(Color line)
    {
        if (IsEnemy || _visibleFractalScale <= 0 || Vertices.Length != 3)
        {
            return;
        }

        var edgeCenter = Vertices[1].Lerp(Vertices[2], .5f);
        var outward = edgeCenter.Normalized();
        var tangent = new Vector2(-outward.Y, outward.X);
        for (var index = 0; index < _visibleFractalScale; index++)
        {
            var center = edgeCenter + outward * 17f + tangent * ((index - 1) * 18f);
            var markerScale = index == _visibleFractalScale - 1
                ? Mathf.Lerp(.25f, 1f, Mathf.SmoothStep(0f, 1f, _newFractalMarkerAge)) : 1f;
            var radius = (5f + index * 2f) * markerScale;
            var points = new[]
            {
                center + outward * radius,
                center + outward.Rotated(2.35f) * radius,
                center + outward.Rotated(-2.35f) * radius,
                center + outward * radius,
            };
            var alpha = index == _visibleFractalScale - 1 ? _newFractalMarkerAge : 1f;
            DrawPolyline(points, new Color("#D6A8FF", .9f * alpha), 2f, true);
        }
    }

    private void OnTheoremVisualFeedback(TheoremVisualFeedback feedback)
    {
        if (feedback.FractalScale > _visibleFractalScale) _newFractalMarkerAge = 0f;
        _visibleFractalScale = feedback.FractalScale;
        QueueRedraw();
    }

    private Vector2[] BuildVertices()
    {
        var angles = Structure?.State.Angles ?? new FixedTriangleAngles(60000, 60000, 60000);
        if (Structure?.State.IsCollapsed == true && Vertices.Length == 3)
        {
            return Vertices;
        }

        var geometry = TriangleGeometry.Build(angles);
        return geometry.Points
            .Select(point => new Vector2((float)point.X, (float)point.Y) * Radius)
            .ToArray();
    }
}
