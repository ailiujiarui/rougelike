using Godot;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Realtime;

namespace TriangleBrawl.Game.Shooter;

public enum CombatFaction
{
    Player,
    Enemy,
}

public readonly record struct HitFeedback(
    AngleId Vertex,
    HitPrecision Precision,
    int TargetDelta,
    bool IsOverload,
    Vector2 SourceDirection);

public sealed partial class StructureHitbox : Area2D
{
    private Vector2[] _polygon = Array.Empty<Vector2>();
    private CollisionPolygon2D? _polygonShape;

    public StructureComponent? Structure { get; private set; }

    public AngleId? Vertex { get; private set; }

    public float HitRadius { get; private set; }

    public CombatFaction Faction { get; private set; }

    public Action<HitFeedback>? Feedback { get; private set; }

    public void ConfigureVertex(
        StructureComponent structure,
        AngleId vertex,
        float hitRadius,
        CombatFaction faction,
        Action<HitFeedback>? feedback = null)
    {
        ConfigureCommon(structure, vertex, hitRadius, faction, feedback);
        AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = hitRadius } });
    }

    public void ConfigureBody(
        StructureComponent structure,
        CombatFaction faction,
        Action<HitFeedback>? feedback = null)
    {
        ConfigureCommon(structure, null, 0f, faction, feedback);
        _polygonShape = new CollisionPolygon2D();
        AddChild(_polygonShape);
    }

    public void UpdatePolygon(IReadOnlyList<Vector2> points)
    {
        _polygon = points.ToArray();
        if (_polygonShape is not null)
        {
            _polygonShape.Polygon = _polygon;
        }
    }

    public bool TryIntersectSegment(Vector2 start, Vector2 end, out float distanceRatio, out Vector2 point)
    {
        if (Vertex.HasValue)
        {
            return TryIntersectCircle(start, end, GlobalPosition, HitRadius + 4f, out distanceRatio, out point);
        }

        var localStart = ToLocal(start);
        var localEnd = ToLocal(end);
        if (_polygon.Length < 3)
        {
            distanceRatio = 0f;
            point = default;
            return false;
        }

        if (ContainsPoint(localStart))
        {
            distanceRatio = 0f;
            point = start;
            return true;
        }

        var best = float.PositiveInfinity;
        for (var index = 0; index < _polygon.Length; index++)
        {
            var next = (index + 1) % _polygon.Length;
            if (TryIntersectLines(localStart, localEnd, _polygon[index], _polygon[next], out var ratio))
            {
                best = Math.Min(best, ratio);
            }
        }

        if (!float.IsFinite(best))
        {
            distanceRatio = 0f;
            point = default;
            return false;
        }

        distanceRatio = best;
        point = start.Lerp(end, best);
        return true;
    }

    private void ConfigureCommon(
        StructureComponent structure,
        AngleId? vertex,
        float hitRadius,
        CombatFaction faction,
        Action<HitFeedback>? feedback)
    {
        Structure = structure;
        Vertex = vertex;
        HitRadius = hitRadius;
        Faction = faction;
        Feedback = feedback;
        CollisionLayer = 1 << 5;
        CollisionMask = 0;
        Monitoring = false;
        Monitorable = true;
    }

    private bool ContainsPoint(Vector2 point)
    {
        var inside = false;
        for (var current = 0; current < _polygon.Length; current++)
        {
            var previous = current == 0 ? _polygon.Length - 1 : current - 1;
            var a = _polygon[current];
            var b = _polygon[previous];
            if ((a.Y > point.Y) != (b.Y > point.Y)
                && point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private static bool TryIntersectCircle(
        Vector2 start,
        Vector2 end,
        Vector2 center,
        float radius,
        out float distanceRatio,
        out Vector2 point)
    {
        var movement = end - start;
        var offset = start - center;
        if (offset.LengthSquared() <= radius * radius)
        {
            distanceRatio = 0f;
            point = start;
            return true;
        }

        var a = movement.LengthSquared();
        if (a <= 0.0001f)
        {
            distanceRatio = 0f;
            point = default;
            return false;
        }

        var b = 2f * offset.Dot(movement);
        var c = offset.LengthSquared() - radius * radius;
        var discriminant = b * b - 4f * a * c;
        if (discriminant < 0f)
        {
            distanceRatio = 0f;
            point = default;
            return false;
        }

        var root = MathF.Sqrt(discriminant);
        var first = (-b - root) / (2f * a);
        var second = (-b + root) / (2f * a);
        var ratio = first is >= 0f and <= 1f ? first : second;
        if (ratio is < 0f or > 1f)
        {
            distanceRatio = 0f;
            point = default;
            return false;
        }

        distanceRatio = ratio;
        point = start.Lerp(end, ratio);
        return true;
    }

    private static bool TryIntersectLines(
        Vector2 start,
        Vector2 end,
        Vector2 edgeStart,
        Vector2 edgeEnd,
        out float distanceRatio)
    {
        var movement = end - start;
        var edge = edgeEnd - edgeStart;
        var denominator = movement.Cross(edge);
        if (Math.Abs(denominator) <= 0.0001f)
        {
            distanceRatio = 0f;
            return false;
        }

        var relative = edgeStart - start;
        var alongMovement = relative.Cross(edge) / denominator;
        var alongEdge = relative.Cross(movement) / denominator;
        distanceRatio = alongMovement;
        return alongMovement is >= 0f and <= 1f && alongEdge is >= 0f and <= 1f;
    }
}
