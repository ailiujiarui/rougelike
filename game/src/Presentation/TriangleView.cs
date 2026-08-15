using Godot;
using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Game.Presentation;

public sealed partial class TriangleView : Control
{
    private static readonly Color PlayerFill = new("#214D59");
    private static readonly Color EnemyFill = new("#5A303D");
    private static readonly Color PlayerLine = new("#69D2D0");
    private static readonly Color EnemyLine = new("#F07A65");
    private static readonly Color PressureLine = new("#E7B95B");

    private TriangleAngles _angles = new(60, 60, 60);
    private PressureMask _pressure;
    private bool _isEnemy;

    public TriangleAngles Angles
    {
        get => _angles;
        set
        {
            _angles = value;
            QueueRedraw();
        }
    }

    public PressureMask Pressure
    {
        get => _pressure;
        set
        {
            _pressure = value;
            QueueRedraw();
        }
    }

    public bool IsEnemy
    {
        get => _isEnemy;
        set
        {
            _isEnemy = value;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        var points = BuildPoints();
        var fill = _isEnemy ? EnemyFill : PlayerFill;
        var line = _isEnemy ? EnemyLine : PlayerLine;
        DrawColoredPolygon(points, fill);
        DrawPolyline(new[] { points[0], points[1], points[2], points[0] }, line, 4f, true);

        foreach (var angle in AngleIds.All)
        {
            if (!_pressure.Contains(angle))
            {
                continue;
            }

            var vertex = points[(int)angle];
            DrawCircle(vertex, 10f, PressureLine);
            DrawArc(vertex, 15f, 0f, Mathf.Tau, 20, PressureLine, 2f, true);
        }
    }

    private Vector2[] BuildPoints()
    {
        var sum = Math.Max(1d, _angles.Sum);
        var a = Mathf.DegToRad((float)Math.Clamp(_angles.A / sum * 180d, 5d, 170d));
        var b = Mathf.DegToRad((float)Math.Clamp(_angles.B / sum * 180d, 5d, 170d));
        var c = Mathf.DegToRad((float)Math.Clamp(_angles.C / sum * 180d, 5d, 170d));
        var baseLength = Math.Min(Math.Max(Size.X * 0.55f, 120f), 250f);
        var sinC = Math.Max(Math.Sin(c), 0.08d);
        var sideAC = baseLength * Math.Sin(b) / sinC;
        var rawA = new Vector2(-baseLength / 2f, 32f);
        var rawB = new Vector2(baseLength / 2f, 32f);
        var rawC = rawA + new Vector2(
            (float)(sideAC * Math.Cos(a)),
            (float)(-sideAC * Math.Sin(a)));

        var minX = Math.Min(rawA.X, Math.Min(rawB.X, rawC.X));
        var maxX = Math.Max(rawA.X, Math.Max(rawB.X, rawC.X));
        var minY = Math.Min(rawA.Y, Math.Min(rawB.Y, rawC.Y));
        var maxY = Math.Max(rawA.Y, Math.Max(rawB.Y, rawC.Y));
        var width = Math.Max(1f, maxX - minX);
        var height = Math.Max(1f, maxY - minY);
        var scale = Math.Min((Size.X - 42f) / width, (Size.Y - 42f) / height);
        scale = Math.Clamp(scale, 0.45f, 1.35f);
        var center = Size / 2f;

        return new[]
        {
            center + (rawA - new Vector2((minX + maxX) / 2f, (minY + maxY) / 2f)) * scale,
            center + (rawB - new Vector2((minX + maxX) / 2f, (minY + maxY) / 2f)) * scale,
            center + (rawC - new Vector2((minX + maxX) / 2f, (minY + maxY) / 2f)) * scale,
        };
    }
}
