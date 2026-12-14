using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public static class ConcentricFillGenerator
{
    public const int MaximumRingsPerRegion = 500;
    public const int MaximumContours = 250_000;

    private const double Epsilon = 1e-9;

    public static HatchFillResult Generate(
        IReadOnlyList<Point2[]> polygons,
        PlannerSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(polygons);
        ArgumentNullException.ThrowIfNull(settings);
        var closed = polygons
            .Where(IsClosed)
            .ToArray();
        if (closed.Length == 0)
        {
            throw new NativePlanningNotSupportedException(
                "Native concentric fill requires at least one closed artwork region.");
        }
        var spacing = settings.Fill.ConcentricSpacingMm > Epsilon
            ? settings.Fill.ConcentricSpacingMm
            : settings.Fill.SpacingMm;
        if (spacing < HatchFillGenerator.MinimumSpacingMm)
        {
            throw new NativePlanningNotSupportedException(
                $"Native concentric spacing {spacing:F3} mm is below the " +
                $"{HatchFillGenerator.MinimumSpacingMm:F2} mm density limit.");
        }

        var contours = new List<Point2[]>();
        var length = 0.0;
        var ringCount = 0;
        foreach (var polygon in closed)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!ContourInsideRegion(polygon, closed))
            {
                continue;
            }
            var outer = WithoutClosingPoint(polygon);
            if (outer.Length < 3)
            {
                continue;
            }
            var outerArea2 = SignedArea2(outer);
            var outerSign = outerArea2 >= 0.0 ? 1.0 : -1.0;
            var previousArea = Math.Abs(outerArea2);
            var current = polygon.ToArray();
            for (var ring = 0; ring < MaximumRingsPerRegion; ring++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var inset = InsetPolygonSimple(current, spacing);
                if (inset.Length < 3)
                {
                    break;
                }
                var inner = WithoutClosingPoint(inset);
                if (inner.Length < 3)
                {
                    break;
                }
                var area2 = SignedArea2(inner);
                var area = Math.Abs(area2);
                var sign = area2 >= 0.0 ? 1.0 : -1.0;
                if (sign != outerSign ||
                    area >= previousArea ||
                    area < spacing * spacing * 0.25 ||
                    !ContourInsideRegion(inset, closed))
                {
                    break;
                }
                previousArea = area;
                contours.Add(inset);
                ringCount++;
                length += PolylineLength(inset);
                if (contours.Count > MaximumContours)
                {
                    throw new NativePlanningNotSupportedException(
                        $"Native concentric fill exceeded the {MaximumContours} contour limit.");
                }
                current = inset;
            }
        }

        return new HatchFillResult(
            contours,
            new NativeFillStats(
                "concentric",
                closed.Length,
                ringCount,
                contours.Count,
                length),
            new PlanMotionDiagnostic(
                "CONCENTRIC_FILL",
                $"Generated {contours.Count} concentric inset rings across {closed.Length} closed regions."));
    }

    private static Point2[] InsetPolygonSimple(
        IReadOnlyList<Point2> polygon,
        double offset)
    {
        var points = WithoutClosingPoint(polygon);
        if (points.Length < 3)
        {
            return [];
        }
        var area2 = SignedArea2(points);
        var winding = area2 > 0.0 ? 1.0 : -1.0;
        var result = new Point2[points.Length];
        for (var index = 0; index < points.Length; index++)
        {
            var a = points[(index - 1 + points.Length) % points.Length];
            var b = points[index];
            var c = points[(index + 1) % points.Length];
            var d1x = b.X - a.X;
            var d1y = b.Y - a.Y;
            var d2x = c.X - b.X;
            var d2y = c.Y - b.Y;
            var length1 = Math.Sqrt((d1x * d1x) + (d1y * d1y));
            var length2 = Math.Sqrt((d2x * d2x) + (d2y * d2y));
            if (length1 < Epsilon || length2 < Epsilon)
            {
                result[index] = b;
                continue;
            }
            var n1x = -winding * d1y / length1;
            var n1y = winding * d1x / length1;
            var n2x = -winding * d2y / length2;
            var n2y = winding * d2x / length2;
            var bx = n1x + n2x;
            var by = n1y + n2y;
            var bisectorLength = Math.Sqrt((bx * bx) + (by * by));
            if (bisectorLength < Epsilon)
            {
                result[index] = new Point2(
                    b.X + (n1x * offset),
                    b.Y + (n1y * offset));
                continue;
            }
            var unitX = bx / bisectorLength;
            var unitY = by / bisectorLength;
            var dot = (n1x * unitX) + (n1y * unitY);
            if (Math.Abs(dot) < Epsilon)
            {
                result[index] = new Point2(
                    b.X + (n1x * offset),
                    b.Y + (n1y * offset));
            }
            else
            {
                var distance = offset / dot;
                result[index] = new Point2(
                    b.X + (unitX * distance),
                    b.Y + (unitY * distance));
            }
        }
        return [.. result, result[0]];
    }

    private static bool ContourInsideRegion(
        IReadOnlyList<Point2> contour,
        IReadOnlyList<Point2[]> polygons)
    {
        if (contour.Count < 2)
        {
            return false;
        }
        foreach (var point in contour)
        {
            if (!RegionClipper.PointInRegion(point, polygons))
            {
                return false;
            }
        }
        for (var index = 1; index < contour.Count; index++)
        {
            var midpoint = new Point2(
                (contour[index - 1].X + contour[index].X) / 2.0,
                (contour[index - 1].Y + contour[index].Y) / 2.0);
            if (!RegionClipper.PointInRegion(midpoint, polygons))
            {
                return false;
            }
        }
        return true;
    }

    private static Point2[] WithoutClosingPoint(
        IReadOnlyList<Point2> polygon)
    {
        var count =
            polygon.Count > 1 &&
            polygon[0].DistanceTo(polygon[^1]) <= 1e-7
                ? polygon.Count - 1
                : polygon.Count;
        return polygon.Take(count).ToArray();
    }

    private static double SignedArea2(
        IReadOnlyList<Point2> points)
    {
        var sum = 0.0;
        for (var index = 0; index < points.Count; index++)
        {
            var next = (index + 1) % points.Count;
            sum +=
                (points[index].X * points[next].Y) -
                (points[next].X * points[index].Y);
        }
        return sum;
    }

    private static double PolylineLength(
        IReadOnlyList<Point2> contour)
    {
        var length = 0.0;
        for (var index = 1; index < contour.Count; index++)
        {
            length += contour[index - 1].DistanceTo(contour[index]);
        }
        return length;
    }

    private static bool IsClosed(IReadOnlyList<Point2> contour)
    {
        return contour.Count > 2 &&
               contour[0].DistanceTo(contour[^1]) <= 1e-7;
    }
}
