using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public static class WaveFillGenerator
{
    public const int SamplesPerWavelength = 24;
    public const int MaximumRows = 100_000;
    public const int MaximumSamples = 2_000_000;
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
                "Native Wave fill requires at least one closed artwork region.");
        }
        var pitch = settings.Fill.WaveSizeMm > Epsilon
            ? settings.Fill.WaveSizeMm
            : settings.Fill.SpacingMm;
        if (pitch < HatchFillGenerator.MinimumSpacingMm)
        {
            throw new NativePlanningNotSupportedException(
                $"Native Wave pitch {pitch:F3} mm is below the " +
                $"{HatchFillGenerator.MinimumSpacingMm:F2} mm density limit.");
        }

        var angleRadians =
            settings.Fill.AngleDegrees * Math.PI / 180.0;
        var cosine = Math.Cos(angleRadians);
        var sine = Math.Sin(angleRadians);
        var localPolygons = closed
            .Select(
                polygon => polygon
                    .Select(
                        point => Rotate(
                            point,
                            -angleRadians))
                    .ToArray())
            .ToArray();
        var minimumX = localPolygons.Min(
            polygon => polygon.Min(point => point.X));
        var maximumX = localPolygons.Max(
            polygon => polygon.Max(point => point.X));
        var minimumY = localPolygons.Min(
            polygon => polygon.Min(point => point.Y));
        var maximumY = localPolygons.Max(
            polygon => polygon.Max(point => point.Y));
        if (maximumX <= minimumX || maximumY <= minimumY)
        {
            return Empty(closed.Length);
        }

        var wavelength = pitch * 2.0;
        var amplitude = pitch * 0.42;
        var width = maximumX - minimumX + (4.0 * pitch);
        var sampleCount = Math.Max(
            4,
            (int)Math.Ceiling(
                width / wavelength * SamplesPerWavelength));
        var step = width / sampleCount;
        var startX = minimumX - (2.0 * pitch);
        var firstRow = Math.Floor(
            (minimumY - pitch) / pitch);
        var lastRow = Math.Ceiling(
            (maximumY + pitch) / pitch);
        var rowCount = lastRow - firstRow + 1.0;
        if (rowCount > MaximumRows)
        {
            throw new NativePlanningNotSupportedException(
                $"Native Wave fill would require {rowCount:F0} rows, above the {MaximumRows} limit.");
        }
        if (rowCount * (sampleCount + 1.0) > MaximumSamples)
        {
            throw new NativePlanningNotSupportedException(
                "Native Wave fill would exceed the sample limit.");
        }

        var contours = new List<Point2[]>();
        var length = 0.0;
        for (var rowIndex = firstRow;
             rowIndex <= lastRow;
             rowIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var y = rowIndex * pitch;
            var phase =
                ((long)rowIndex & 1L) == 1L
                    ? Math.PI
                    : 0.0;
            var points = new Point2[sampleCount + 1];
            for (var sample = 0; sample <= sampleCount; sample++)
            {
                var localX = startX + (sample * step);
                var localY =
                    y +
                    (amplitude *
                     Math.Sin(
                         (2.0 * Math.PI * sample /
                          sampleCount * width / wavelength) +
                         phase));
                points[sample] = new Point2(
                    (localX * cosine) - (localY * sine),
                    (localX * sine) + (localY * cosine));
            }
            ClipPolyline(
                points,
                closed,
                contours,
                ref length,
                cancellationToken);
            if (contours.Count > MaximumContours)
            {
                throw new NativePlanningNotSupportedException(
                    $"Native Wave fill exceeded the {MaximumContours} contour limit.");
            }
        }

        return new HatchFillResult(
            contours,
            new NativeFillStats(
                "waves",
                closed.Length,
                (int)rowCount,
                contours.Count,
                length),
            new PlanMotionDiagnostic(
                "WAVE_FILL",
                $"Generated {contours.Count} clipped Wave contours across " +
                $"{rowCount:F0} rows and {closed.Length} closed regions."));
    }

    private static void ClipPolyline(
        IReadOnlyList<Point2> points,
        IReadOnlyList<Point2[]> polygons,
        ICollection<Point2[]> contours,
        ref double length,
        CancellationToken cancellationToken)
    {
        var current = new List<Point2>();
        for (var segmentIndex = 1;
             segmentIndex < points.Count;
             segmentIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var start = points[segmentIndex - 1];
            var end = points[segmentIndex];
            var splits = new List<double> { 0.0, 1.0 };
            foreach (var polygon in polygons)
            {
                for (var edgeIndex = 1;
                     edgeIndex < polygon.Length;
                     edgeIndex++)
                {
                    if (TrySegmentIntersection(
                            start,
                            end,
                            polygon[edgeIndex - 1],
                            polygon[edgeIndex],
                            out var fraction))
                    {
                        splits.Add(fraction);
                    }
                }
            }
            splits.Sort();
            var unique = DeduplicateFractions(splits);
            for (var splitIndex = 1;
                 splitIndex < unique.Count;
                 splitIndex++)
            {
                var firstFraction = unique[splitIndex - 1];
                var secondFraction = unique[splitIndex];
                if (secondFraction - firstFraction <= Epsilon)
                {
                    continue;
                }
                var intervalStart = Interpolate(
                    start,
                    end,
                    firstFraction);
                var intervalEnd = Interpolate(
                    start,
                    end,
                    secondFraction);
                var midpoint = Interpolate(
                    start,
                    end,
                    (firstFraction + secondFraction) / 2.0);
                if (!PointInside(midpoint, polygons))
                {
                    Flush(current, contours, ref length);
                    continue;
                }
                if (current.Count == 0 ||
                    current[^1].DistanceTo(intervalStart) > 1e-7)
                {
                    Flush(current, contours, ref length);
                    current.Add(intervalStart);
                }
                current.Add(intervalEnd);
            }
        }
        Flush(current, contours, ref length);
    }

    private static IReadOnlyList<double> DeduplicateFractions(
        IReadOnlyList<double> values)
    {
        var unique = new List<double>(values.Count);
        foreach (var value in values)
        {
            var clamped = Math.Clamp(value, 0.0, 1.0);
            if (unique.Count == 0 ||
                Math.Abs(unique[^1] - clamped) > 1e-9)
            {
                unique.Add(clamped);
            }
        }
        return unique;
    }

    private static void Flush(
        List<Point2> current,
        ICollection<Point2[]> contours,
        ref double length)
    {
        if (current.Count < 2)
        {
            current.Clear();
            return;
        }
        var simplified = new List<Point2>(current.Count)
        {
            current[0]
        };
        foreach (var point in current.Skip(1))
        {
            if (simplified[^1].DistanceTo(point) > 1e-8)
            {
                simplified.Add(point);
            }
        }
        if (simplified.Count >= 2)
        {
            for (var index = 1; index < simplified.Count; index++)
            {
                length += simplified[index - 1].DistanceTo(
                    simplified[index]);
            }
            contours.Add(simplified.ToArray());
        }
        current.Clear();
    }

    private static bool PointInside(
        Point2 point,
        IReadOnlyList<Point2[]> polygons)
    {
        var inside = false;
        foreach (var polygon in polygons)
        {
            for (int first = 0, second = polygon.Length - 1;
                 first < polygon.Length;
                 second = first++)
            {
                var a = polygon[first];
                var b = polygon[second];
                if ((a.Y > point.Y) == (b.Y > point.Y))
                {
                    continue;
                }
                var crossingX =
                    ((b.X - a.X) *
                     (point.Y - a.Y) /
                     (b.Y - a.Y)) +
                    a.X;
                if (point.X < crossingX)
                {
                    inside = !inside;
                }
            }
        }
        return inside;
    }

    private static bool TrySegmentIntersection(
        Point2 firstStart,
        Point2 firstEnd,
        Point2 secondStart,
        Point2 secondEnd,
        out double firstFraction)
    {
        firstFraction = 0.0;
        var firstX = firstEnd.X - firstStart.X;
        var firstY = firstEnd.Y - firstStart.Y;
        var secondX = secondEnd.X - secondStart.X;
        var secondY = secondEnd.Y - secondStart.Y;
        var denominator =
            (firstX * secondY) -
            (firstY * secondX);
        if (Math.Abs(denominator) <= 1e-12)
        {
            return false;
        }
        var deltaX = secondStart.X - firstStart.X;
        var deltaY = secondStart.Y - firstStart.Y;
        firstFraction =
            ((deltaX * secondY) -
             (deltaY * secondX)) /
            denominator;
        var secondFraction =
            ((deltaX * firstY) -
             (deltaY * firstX)) /
            denominator;
        return firstFraction is >= -1e-9 and <= 1.0 + 1e-9 &&
               secondFraction is >= -1e-9 and <= 1.0 + 1e-9;
    }

    private static Point2 Interpolate(
        Point2 start,
        Point2 end,
        double fraction)
    {
        return new Point2(
            start.X + ((end.X - start.X) * fraction),
            start.Y + ((end.Y - start.Y) * fraction));
    }

    private static Point2 Rotate(Point2 point, double radians)
    {
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        return new Point2(
            (point.X * cosine) - (point.Y * sine),
            (point.X * sine) + (point.Y * cosine));
    }

    private static bool IsClosed(IReadOnlyList<Point2> contour)
    {
        return contour.Count > 2 &&
               contour[0].DistanceTo(contour[^1]) <= 1e-7;
    }

    private static HatchFillResult Empty(int regions)
    {
        return new HatchFillResult(
            [],
            new NativeFillStats("waves", regions, 0, 0, 0.0),
            null);
    }
}
