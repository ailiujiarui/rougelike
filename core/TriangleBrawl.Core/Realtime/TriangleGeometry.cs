using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Core.Realtime;

public readonly record struct GeometryPoint(double X, double Y)
{
    public static GeometryPoint operator +(GeometryPoint left, GeometryPoint right) =>
        new(left.X + right.X, left.Y + right.Y);

    public static GeometryPoint operator -(GeometryPoint left, GeometryPoint right) =>
        new(left.X - right.X, left.Y - right.Y);

    public static GeometryPoint operator *(GeometryPoint point, double scale) =>
        new(point.X * scale, point.Y * scale);

    public double Length => Math.Sqrt(X * X + Y * Y);
}

public sealed record TriangleGeometryResult(
    IReadOnlyList<GeometryPoint> Points,
    TriangleAngles ProjectedAngles,
    bool IsProjected);

public static class TriangleGeometry
{
    public static TriangleGeometryResult Build(FixedTriangleAngles actual)
    {
        var projected = ProjectToEuclidean(actual);
        var angleA = DegreesToRadians(projected.A);
        var angleB = DegreesToRadians(projected.B);
        var angleC = DegreesToRadians(projected.C);
        var sideAb = 1d;
        var sideAc = sideAb * Math.Sin(angleB) / Math.Max(0.000001d, Math.Sin(angleC));
        var a = new GeometryPoint(-0.5d, 0d);
        var b = new GeometryPoint(0.5d, 0d);
        var c = new GeometryPoint(
            a.X + sideAc * Math.Cos(angleA),
            a.Y - sideAc * Math.Sin(angleA));
        var centroid = new GeometryPoint((a.X + b.X + c.X) / 3d, (a.Y + b.Y + c.Y) / 3d);
        var centered = new[] { a - centroid, b - centroid, c - centroid };
        var radius = Math.Max(0.000001d, centered.Max(point => point.Length));
        var points = centered.Select(point => point * (1d / radius)).ToArray();
        if (points.Any(point => !double.IsFinite(point.X) || !double.IsFinite(point.Y)))
        {
            throw new InvalidOperationException("Triangle geometry produced non-finite coordinates.");
        }

        return new TriangleGeometryResult(
            points,
            projected,
            actual.Sum != 180 * FixedTriangleAngles.UnitsPerDegree);
    }

    public static TriangleAngles ProjectToEuclidean(FixedTriangleAngles actual)
    {
        var values = new[] { Math.Max(1, actual.A), Math.Max(1, actual.B), Math.Max(1, actual.C) };
        var sum = (double)values.Sum();
        var raw = values.Select(value => value * 180d / sum).ToArray();
        var degrees = raw.Select(value => Math.Max(1, (int)Math.Floor(value))).ToArray();
        var remainder = 180 - degrees.Sum();
        foreach (var index in Enumerable.Range(0, 3)
                     .OrderByDescending(index => raw[index] - Math.Floor(raw[index]))
                     .ThenBy(index => index))
        {
            if (remainder-- <= 0)
            {
                break;
            }

            degrees[index]++;
        }

        return new TriangleAngles(degrees[0], degrees[1], degrees[2]);
    }

    private static double DegreesToRadians(double value) => value * Math.PI / 180d;
}
