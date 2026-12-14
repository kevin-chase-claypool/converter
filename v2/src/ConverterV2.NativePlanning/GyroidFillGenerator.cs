using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public static class GyroidFillGenerator
{
    public const int MaximumCells = 2_000_000;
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
                "Native gyroid fill requires at least one closed artwork region.");
        }
        var pitch = settings.Fill.GyroidSizeMm > Epsilon
            ? settings.Fill.GyroidSizeMm
            : settings.Fill.SpacingMm;
        if (pitch < HatchFillGenerator.MinimumSpacingMm)
        {
            throw new NativePlanningNotSupportedException(
                $"Native gyroid pitch {pitch:F3} mm is below the " +
                $"{HatchFillGenerator.MinimumSpacingMm:F2} mm density limit.");
        }
        var angleRadians =
            settings.Fill.AngleDegrees * Math.PI / 180.0;
        var cosine = Math.Cos(angleRadians);
        var sine = Math.Sin(angleRadians);
        var inverseCos = Math.Cos(-angleRadians);
        var inverseSin = Math.Sin(-angleRadians);
        var local = closed
            .SelectMany(polygon => polygon)
            .Select(
                point => new Point2(
                    (point.X * inverseCos) -
                    (point.Y * inverseSin),
                    (point.X * inverseSin) +
                    (point.Y * inverseCos)))
            .ToArray();
        var margin = pitch * 1.5;
        var minimumX = local.Min(point => point.X) - margin;
        var maximumX = local.Max(point => point.X) + margin;
        var minimumY = local.Min(point => point.Y) - margin;
        var maximumY = local.Max(point => point.Y) + margin;
        var cell = Math.Max(pitch / 6.0, 0.1);
        var fieldScale =
            2.0 * Math.PI /
            Math.Max(pitch * 2.0, 1e-6);

        double Field(double x, double y)
        {
            return
                (Math.Sin(x * fieldScale) *
                 Math.Cos(y * fieldScale)) +
                (Math.Sin(y * fieldScale) *
                 Math.Cos(x * fieldScale));
        }

        Point2 World(Point2 localPoint)
        {
            return new Point2(
                (localPoint.X * cosine) -
                (localPoint.Y * sine),
                (localPoint.X * sine) +
                (localPoint.Y * cosine));
        }

        var contours = new List<Point2[]>();
        var length = 0.0;
        long cellCount = 0;
        var y = Math.Floor(minimumY / cell) * cell;
        while (y < maximumY)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var x = Math.Floor(minimumX / cell) * cell;
            while (x < maximumX)
            {
                cancellationToken.ThrowIfCancellationRequested();
                cellCount++;
                if (cellCount > MaximumCells)
                {
                    throw new NativePlanningNotSupportedException(
                        $"Native gyroid fill exceeded the {MaximumCells} cell limit.");
                }
                Point2[] points =
                [
                    new(x, y),
                    new(x + cell, y),
                    new(x + cell, y + cell),
                    new(x, y + cell)
                ];
                var values = points.Select(
                    point => Field(point.X, point.Y)).ToArray();
                var crossings = new List<Point2>(4);
                foreach (var (first, second) in new[]
                         {
                             (0, 1),
                             (1, 2),
                             (2, 3),
                             (3, 0)
                         })
                {
                    var firstValue = values[first];
                    var secondValue = values[second];
                    if ((firstValue <= 0.0 && secondValue > 0.0) ||
                        (secondValue <= 0.0 && firstValue > 0.0))
                    {
                        crossings.Add(
                            InterpolateZeroCrossing(
                                points[first],
                                firstValue,
                                points[second],
                                secondValue));
                    }
                }
                if (crossings.Count == 2)
                {
                    AddSegment(
                        World(crossings[0]),
                        World(crossings[1]));
                }
                else if (crossings.Count == 4)
                {
                    AddSegment(
                        World(crossings[0]),
                        World(crossings[1]));
                    AddSegment(
                        World(crossings[2]),
                        World(crossings[3]));
                }
                x += cell;
            }
            y += cell;
        }

        return new HatchFillResult(
            contours,
            new NativeFillStats(
                "gyroid",
                closed.Length,
                (int)Math.Min(cellCount, int.MaxValue),
                contours.Count,
                length),
            new PlanMotionDiagnostic(
                "GYROID_FILL",
                $"Generated {contours.Count} gyroid zero-crossing segments across {closed.Length} closed regions."));

        void AddSegment(Point2 start, Point2 end)
        {
            var clipped = RegionClipper.ClipSegment(
                start,
                end,
                closed,
                cancellationToken);
            foreach (var segment in clipped)
            {
                contours.Add(segment);
                length += segment[0].DistanceTo(segment[1]);
                if (contours.Count > MaximumContours)
                {
                    throw new NativePlanningNotSupportedException(
                        $"Native gyroid fill exceeded the {MaximumContours} contour limit.");
                }
            }
        }
    }

    private static Point2 InterpolateZeroCrossing(
        Point2 first,
        double firstValue,
        Point2 second,
        double secondValue)
    {
        var denominator = firstValue - secondValue;
        var fraction = Math.Abs(denominator) < 1e-12
            ? 0.5
            : Math.Clamp(firstValue / denominator, 0.0, 1.0);
        return new Point2(
            first.X + ((second.X - first.X) * fraction),
            first.Y + ((second.Y - first.Y) * fraction));
    }

    private static bool IsClosed(IReadOnlyList<Point2> contour)
    {
        return contour.Count > 2 &&
               contour[0].DistanceTo(contour[^1]) <= 1e-7;
    }
}
