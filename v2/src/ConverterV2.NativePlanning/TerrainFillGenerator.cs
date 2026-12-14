using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public static class TerrainFillGenerator
{
    public const int MaximumLevels = 96;
    public const int MaximumGridCells = 262_144;
    public const int MaximumContours = 250_000;

    private const double PitchCalibration = 0.55;
    private const double Phase = 0.5;
    private const int Octaves = 3;
    private const uint Mask32 = 0xFFFFFFFF;
    private static readonly (double X, double Y)[] Gradients =
        Enumerable.Range(0, 16)
            .Select(
                index =>
                {
                    var angle = 2.0 * Math.PI * index / 16.0;
                    return (Math.Cos(angle), Math.Sin(angle));
                })
            .ToArray();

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
                "Native terrain fill requires at least one closed artwork region.");
        }
        var spacing = settings.Fill.SpacingMm;
        if (spacing < HatchFillGenerator.MinimumSpacingMm)
        {
            throw new NativePlanningNotSupportedException(
                $"Native terrain spacing {spacing:F3} mm is below the " +
                $"{HatchFillGenerator.MinimumSpacingMm:F2} mm density limit.");
        }
        var points = closed.SelectMany(polygon => polygon).ToArray();
        var left = points.Min(point => point.X);
        var right = points.Max(point => point.X);
        var top = points.Min(point => point.Y);
        var bottom = points.Max(point => point.Y);
        var feature = settings.Fill.TerrainSizeMm > 1e-9
            ? settings.Fill.TerrainSizeMm
            : spacing * 8.0;
        var pitch = Math.Min(spacing, feature / 4.0);
        var step = Math.Min(pitch * 0.5, feature / 8.0);
        var geometry = ContourGridGeometry(
            left,
            top,
            right,
            bottom,
            step);
        if (geometry is null)
        {
            return Empty(closed.Length);
        }
        var (xs, ys) = geometry.Value;
        var interval = Math.Max(
            pitch * PitchCalibration / feature,
            1.0 / MaximumLevels);
        var first = (int)Math.Ceiling(-Phase);
        var last = (int)Math.Floor((1.0 / interval) - Phase);
        var levels = Enumerable.Range(first, Math.Max(0, last - first + 1))
            .Select(index => (index + Phase) * interval)
            .ToArray();
        if (levels.Length == 0)
        {
            return Empty(closed.Length);
        }

        var values = new double[ys.Length, xs.Length];
        for (var row = 0; row < ys.Length; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var column = 0; column < xs.Length; column++)
            {
                values[row, column] = TerrainHeight(
                    xs[column],
                    ys[row],
                    feature);
            }
        }
        var rawSegments = MarchingSquares(
            values,
            xs,
            ys,
            levels,
            cancellationToken);
        var lines = StitchContourSegments(
            rawSegments,
            cancellationToken);
        var clippedSegments = new List<Point2[]>();
        foreach (var line in lines)
        {
            cancellationToken.ThrowIfCancellationRequested();
            clippedSegments.AddRange(
                RegionClipper.ClipPolyline(
                    line,
                    closed,
                    cancellationToken));
        }
        var contours = RegionClipper.ChainSegments(
            clippedSegments,
            cancellationToken: cancellationToken);
        if (contours.Count > MaximumContours)
        {
            throw new NativePlanningNotSupportedException(
                $"Native terrain fill exceeded the {MaximumContours} contour limit.");
        }
        var length = contours
            .SelectMany(
                contour => Enumerable
                    .Range(1, contour.Length - 1)
                    .Select(
                        index => contour[index - 1].DistanceTo(
                            contour[index])))
            .Sum();
        return new HatchFillResult(
            contours,
            new NativeFillStats(
                "terrain",
                closed.Length,
                levels.Length,
                contours.Count,
                length),
            new PlanMotionDiagnostic(
                "TERRAIN_FILL",
                $"Generated {contours.Count} terrain contours across " +
                $"{levels.Length} levels and {closed.Length} closed regions."));
    }

    private static (double[] Xs, double[] Ys)? ContourGridGeometry(
        double left,
        double top,
        double right,
        double bottom,
        double requestedStep)
    {
        if (right <= left || bottom <= top)
        {
            return null;
        }
        var step = Math.Max(requestedStep, 1e-6);
        var columns = Math.Max(
            1,
            (int)Math.Ceiling((right - left) / step));
        var rows = Math.Max(
            1,
            (int)Math.Ceiling((bottom - top) / step));
        while ((columns + 1L) * (rows + 1L) > MaximumGridCells)
        {
            columns = Math.Max(1, (columns + 1) / 2);
            rows = Math.Max(1, (rows + 1) / 2);
        }
        var stepX = (right - left) / columns;
        var stepY = (bottom - top) / rows;
        var xs = Enumerable.Range(0, columns + 1)
            .Select(index => left + (index * stepX))
            .ToArray();
        var ys = Enumerable.Range(0, rows + 1)
            .Select(index => top + (index * stepY))
            .ToArray();
        return (xs, ys);
    }

    private static IReadOnlyList<Point2[]> MarchingSquares(
        double[,] values,
        double[] xs,
        double[] ys,
        double[] levels,
        CancellationToken cancellationToken)
    {
        var segments = new List<Point2[]>();
        for (var row = 0; row < ys.Length - 1; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var y0 = ys[row];
            var y1 = ys[row + 1];
            for (var column = 0; column < xs.Length - 1; column++)
            {
                var x0 = xs[column];
                var x1 = xs[column + 1];
                var v00 = values[row, column];
                var v10 = values[row, column + 1];
                var v11 = values[row + 1, column + 1];
                var v01 = values[row + 1, column];
                var low = Math.Min(
                    Math.Min(v00, v10),
                    Math.Min(v11, v01));
                var high = Math.Max(
                    Math.Max(v00, v10),
                    Math.Max(v11, v01));
                var start = UpperBound(levels, low);
                for (var levelIndex = start;
                     levelIndex < levels.Length &&
                     levels[levelIndex] <= high;
                     levelIndex++)
                {
                    var level = levels[levelIndex];
                    var topEdge = Crossing(
                        x0, y0, v00, x1, y0, v10, level);
                    var rightEdge = Crossing(
                        x1, y0, v10, x1, y1, v11, level);
                    var bottomEdge = Crossing(
                        x0, y1, v01, x1, y1, v11, level);
                    var leftEdge = Crossing(
                        x0, y0, v00, x0, y1, v01, level);
                    var marchingCase =
                        (v00 > level ? 1 : 0) |
                        (v10 > level ? 2 : 0) |
                        (v11 > level ? 4 : 0) |
                        (v01 > level ? 8 : 0);
                    switch (marchingCase)
                    {
                        case 1:
                        case 14:
                            Add(leftEdge, topEdge);
                            break;
                        case 2:
                        case 13:
                            Add(topEdge, rightEdge);
                            break;
                        case 3:
                        case 12:
                            Add(leftEdge, rightEdge);
                            break;
                        case 4:
                        case 11:
                            Add(rightEdge, bottomEdge);
                            break;
                        case 6:
                        case 9:
                            Add(topEdge, bottomEdge);
                            break;
                        case 7:
                        case 8:
                            Add(leftEdge, bottomEdge);
                            break;
                        case 5:
                            if ((v00 + v10 + v11 + v01) * 0.25 > level)
                            {
                                Add(topEdge, rightEdge);
                                Add(leftEdge, bottomEdge);
                            }
                            else
                            {
                                Add(leftEdge, topEdge);
                                Add(rightEdge, bottomEdge);
                            }
                            break;
                        case 10:
                            if ((v00 + v10 + v11 + v01) * 0.25 > level)
                            {
                                Add(leftEdge, topEdge);
                                Add(rightEdge, bottomEdge);
                            }
                            else
                            {
                                Add(topEdge, rightEdge);
                                Add(leftEdge, bottomEdge);
                            }
                            break;
                    }
                }
            }
        }
        return segments;

        void Add(Point2 first, Point2 second)
        {
            segments.Add([first, second]);
            if (segments.Count > MaximumContours * 8)
            {
                throw new NativePlanningNotSupportedException(
                    "Native terrain fill exceeded its intermediate segment limit.");
            }
        }
    }

    private static IReadOnlyList<Point2[]> StitchContourSegments(
        IReadOnlyList<Point2[]> segments,
        CancellationToken cancellationToken)
    {
        var endpoints =
            new Dictionary<Point2, List<(int Index, int End)>>();
        for (var index = 0; index < segments.Count; index++)
        {
            AddEndpoint(segments[index][0], index, 0);
            AddEndpoint(segments[index][1], index, 1);
        }
        var used = new bool[segments.Count];
        var paths = new List<Point2[]>();
        for (var index = 0; index < segments.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (used[index])
            {
                continue;
            }
            used[index] = true;
            var line = new List<Point2>
            {
                segments[index][0],
                segments[index][1]
            };
            while (Take(line[^1]) is { } next)
            {
                used[next.Index] = true;
                line.Add(
                    segments[next.Index][next.End == 0 ? 1 : 0]);
            }
            while (Take(line[0]) is { } previous)
            {
                used[previous.Index] = true;
                line.Insert(
                    0,
                    segments[previous.Index][previous.End == 0 ? 1 : 0]);
            }
            paths.Add(line.ToArray());
        }
        return paths;

        void AddEndpoint(Point2 point, int index, int end)
        {
            if (!endpoints.TryGetValue(point, out var bucket))
            {
                bucket = [];
                endpoints[point] = bucket;
            }
            bucket.Add((index, end));
        }

        (int Index, int End)? Take(Point2 point)
        {
            if (!endpoints.TryGetValue(point, out var bucket))
            {
                return null;
            }
            while (bucket.Count > 0)
            {
                var item = bucket[^1];
                bucket.RemoveAt(bucket.Count - 1);
                if (!used[item.Index])
                {
                    return item;
                }
            }
            return null;
        }
    }

    private static Point2 Crossing(
        double x0,
        double y0,
        double value0,
        double x1,
        double y1,
        double value1,
        double level)
    {
        var denominator = value1 - value0;
        var fraction = Math.Abs(denominator) < 1e-12
            ? 0.5
            : Math.Clamp((level - value0) / denominator, 0.0, 1.0);
        return new Point2(
            x0 + ((x1 - x0) * fraction),
            y0 + ((y1 - y0) * fraction));
    }

    private static int UpperBound(double[] levels, double value)
    {
        var low = 0;
        var high = levels.Length;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (levels[middle] <= value)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }
        return low;
    }

    private static double TerrainHeight(
        double x,
        double y,
        double featureScale)
    {
        var scale = Math.Max(featureScale, 1e-9);
        var total = 0.0;
        var amplitude = 1.0;
        var normalization = 0.0;
        for (var octave = 0; octave < Octaves; octave++)
        {
            total +=
                TerrainNoise(
                    x / scale,
                    y / scale,
                    1013 * octave) *
                amplitude;
            normalization += amplitude;
            amplitude *= 0.5;
            scale *= 0.5;
        }
        return 0.5 + (0.7 * total / normalization);
    }

    private static double TerrainNoise(
        double x,
        double y,
        int seed)
    {
        var x0 = (int)Math.Floor(x);
        var y0 = (int)Math.Floor(y);
        var x1 = x0 + 1;
        var y1 = y0 + 1;
        var fx = x - x0;
        var fy = y - y0;
        var u = fx * fx * fx * ((fx * ((fx * 6.0) - 15.0)) + 10.0);
        var v = fy * fy * fy * ((fy * ((fy * 6.0) - 15.0)) + 10.0);
        var (gx00, gy00) = Gradient(x0, y0, seed);
        var (gx10, gy10) = Gradient(x1, y0, seed);
        var (gx01, gy01) = Gradient(x0, y1, seed);
        var (gx11, gy11) = Gradient(x1, y1, seed);
        var n00 = (gx00 * fx) + (gy00 * fy);
        var n10 = (gx10 * (fx - 1.0)) + (gy10 * fy);
        var n01 = (gx01 * fx) + (gy01 * (fy - 1.0));
        var n11 =
            (gx11 * (fx - 1.0)) +
            (gy11 * (fy - 1.0));
        var nx0 = n00 + ((n10 - n00) * u);
        var nx1 = n01 + ((n11 - n01) * u);
        return nx0 + ((nx1 - nx0) * v);
    }

    private static (double X, double Y) Gradient(
        int x,
        int y,
        int seed)
    {
        return Gradients[TerrainHash(x, y, seed) & 15];
    }

    private static uint TerrainHash(
        int x,
        int y,
        int seed)
    {
        unchecked
        {
            var value =
                ((uint)x * 0x27D4EB2D) ^
                ((uint)y * 0x165667B1) ^
                ((uint)seed * 0x9E3779B1);
            value ^= value >> 15;
            value *= 0x2C1B3C6D;
            value ^= value >> 12;
            value *= 0x297A2D39;
            value ^= value >> 15;
            return value & Mask32;
        }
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
            new NativeFillStats("terrain", regions, 0, 0, 0.0),
            null);
    }
}
