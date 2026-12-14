using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

public enum CmykStippleStyle
{
    Stipple,
    Tsp
}

public sealed record CmykStippleOptions
{
    public CmykStippleStyle Style { get; init; } =
        CmykStippleStyle.Stipple;

    public double SpacingMm { get; init; } = 3.0;

    public double DotScale { get; init; } = 1.0;

    public long Seed { get; init; }

    public double PenDiameterMm { get; init; } = 0.3;

    public double InkFloor { get; init; } = 0.04;

    public int MaximumMarks { get; init; } = 5000;

    public int Overdraw { get; init; } = 1;
}

public sealed record CmykStippleStats(
    string Style,
    int Attempts,
    int StipplePoints,
    double RadiusMm,
    int Passes,
    int Marks,
    int Points,
    double DrawLengthMm);

public sealed record CmykStippleResult(
    CmykChannel Channel,
    IReadOnlyList<Point2[]> Marks,
    CmykStippleStats Stats);

public static class CmykStippleScreen
{
    public const int DotSteps = 8;
    public const int MaximumPoints = 60_000;
    public const int MaximumAttempts = 1_000_000;
    public const int AttemptsPerPoint = 30;
    public const double MinimumDotScale = 0.1;
    public const double DotRadiusFraction = 0.12;
    public const double MinimumSpacingMm = 0.2;
    public const double DefaultInkFloor = 0.04;

    public static CmykStippleResult Generate(
        CmykPreparedImage prepared,
        CmykChannel channel,
        CmykStippleOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        options ??= new CmykStippleOptions();
        if (!double.IsFinite(options.SpacingMm) ||
            options.SpacingMm <= 0.0 ||
            !double.IsFinite(options.DotScale) ||
            options.DotScale < 0.0 ||
            !double.IsFinite(options.PenDiameterMm) ||
            options.PenDiameterMm < 0.0 ||
            !double.IsFinite(options.InkFloor) ||
            options.InkFloor < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Stipple screen controls must be finite and non-negative.");
        }
        if (options.MaximumMarks < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Maximum stipple marks must be positive.");
        }
        if (options.Overdraw is < 1 or > 3)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Stipple overdraw must be between one and three passes.");
        }

        var geometry = prepared.Geometry;
        var left = geometry.OffsetXmm;
        var top = geometry.OffsetYmm;
        var right = left + geometry.WidthMm;
        var bottom = top + geometry.HeightMm;
        var spacing =
            Math.Max(
                MinimumSpacingMm,
                options.SpacingMm);
        var cap = Math.Max(16, options.MaximumMarks);
        var pointCap = Math.Max(
            1,
            Math.Min(cap, MaximumPoints));
        var attempts = Math.Min(
            checked(pointCap * AttemptsPerPoint),
            MaximumAttempts);
        var sampled = SamplePoints(
            prepared.Tones[channel],
            geometry,
            left,
            top,
            right,
            bottom,
            spacing,
            options.Seed,
            options.InkFloor,
            pointCap,
            attempts,
            cancellationToken);
        var points = sampled.Points;
        var radius =
            Math.Max(
                options.PenDiameterMm * 0.5,
                spacing * DotRadiusFraction) *
            Math.Max(
                MinimumDotScale,
                options.DotScale);
        List<Point2[]> marks;
        if (options.Style == CmykStippleStyle.Tsp)
        {
            var route = GreedySingleLine(
                points,
                spacing,
                cancellationToken);
            marks = route.Length >= 2
                ? [route]
                : [];
            radius = 0.0;
        }
        else
        {
            marks = new List<Point2[]>(points.Count);
            foreach (var point in points)
            {
                marks.Add(
                    Circle(
                        point,
                        radius));
            }
        }

        marks = ApplyOverdraw(
            marks,
            options.Overdraw,
            spacing);
        var markPoints = marks.Sum(mark => mark.Length);
        var drawLength = marks.Sum(
            mark =>
            {
                var length = 0.0;
                for (var index = 1;
                     index < mark.Length;
                     index++)
                {
                    length +=
                        mark[index - 1].DistanceTo(
                            mark[index]);
                }
                return length;
            });
        return new CmykStippleResult(
            channel,
            marks,
            new CmykStippleStats(
                options.Style == CmykStippleStyle.Tsp
                    ? "tsp"
                    : "stipple",
                sampled.Attempts,
                points.Count,
                radius,
                options.Overdraw,
                marks.Count,
                markPoints,
                drawLength));
    }

    private static SampleResult SamplePoints(
        IReadOnlyList<float> tone,
        CmykImageGeometry geometry,
        double left,
        double top,
        double right,
        double bottom,
        double spacing,
        long seed,
        double inkFloor,
        int maximumPoints,
        int attempts,
        CancellationToken cancellationToken)
    {
        var random = new PythonMersenneTwister(seed);
        var cell = Math.Max(spacing, 1e-6);
        var minimumDistanceSquared = spacing * spacing;
        var grid =
            new Dictionary<(long X, long Y), List<Point2>>();
        var points = new List<Point2>();
        var executed = 0;

        (long X, long Y) Key(double x, double y)
        {
            return (
                (long)Math.Floor(x / cell),
                (long)Math.Floor(y / cell));
        }

        void AddPoint(double x, double y)
        {
            var key = Key(x, y);
            if (!grid.TryGetValue(key, out var bucket))
            {
                bucket = [];
                grid[key] = bucket;
            }
            bucket.Add(new Point2(x, y));
        }

        bool MinimumDistanceHolds(double x, double y)
        {
            var key = Key(x, y);
            for (var gridX = key.X - 1;
                 gridX <= key.X + 1;
                 gridX++)
            {
                for (var gridY = key.Y - 1;
                     gridY <= key.Y + 1;
                     gridY++)
                {
                    if (!grid.TryGetValue(
                            (gridX, gridY),
                            out var nearby))
                    {
                        continue;
                    }
                    foreach (var point in nearby)
                    {
                        var dx = point.X - x;
                        var dy = point.Y - y;
                        if ((dx * dx) + (dy * dy) <
                            minimumDistanceSquared)
                        {
                            return false;
                        }
                    }
                }
            }
            return true;
        }

        for (var attempt = 0;
             attempt < attempts;
             attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (points.Count >= maximumPoints)
            {
                break;
            }
            executed++;
            var x = random.Uniform(left, right);
            var y = random.Uniform(top, bottom);
            if (x < left ||
                x > right ||
                y < top ||
                y > bottom)
            {
                continue;
            }
            var toneValue = Math.Clamp(
                SampleTone(
                    tone,
                    geometry,
                    x,
                    y),
                0.0,
                1.0);
            if (toneValue < inkFloor)
            {
                continue;
            }
            if (random.NextDouble() > toneValue)
            {
                continue;
            }
            if (!MinimumDistanceHolds(x, y))
            {
                continue;
            }
            points.Add(new Point2(x, y));
            AddPoint(x, y);
        }
        return new SampleResult(points, executed);
    }

    private static Point2[] GreedySingleLine(
        IReadOnlyList<Point2> points,
        double spacing,
        CancellationToken cancellationToken)
    {
        if (points.Count == 0)
        {
            return [];
        }
        if (points.Count == 1)
        {
            return [points[0]];
        }
        var grid = new NearestGrid(points, spacing);
        var order = new List<int>(points.Count)
        {
            0
        };
        grid.Remove(0);
        var current = points[0];
        while (order.Count < points.Count)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var next = grid.FindNearest(current);
            if (next is null)
            {
                break;
            }
            order.Add(next.Value);
            grid.Remove(next.Value);
            current = points[next.Value];
        }
        return order
            .Select(index => points[index])
            .ToArray();
    }

    private static Point2[] Circle(
        Point2 center,
        double radius)
    {
        var points = new Point2[DotSteps + 1];
        for (var index = 0;
             index <= DotSteps;
             index++)
        {
            var angle =
                2.0 *
                Math.PI *
                index /
                DotSteps;
            points[index] = new Point2(
                center.X + (Math.Cos(angle) * radius),
                center.Y + (Math.Sin(angle) * radius));
        }
        points[^1] = points[0];
        return points;
    }

    private static List<Point2[]> ApplyOverdraw(
        IReadOnlyList<Point2[]> marks,
        int passes,
        double spacing)
    {
        var output = marks.ToList();
        if (passes <= 1 || marks.Count == 0)
        {
            return output;
        }
        var radius = Math.Min(
            0.25,
            Math.Max(0.04, spacing * 0.05));
        for (var pass = 1; pass < passes; pass++)
        {
            var angle =
                2.0 *
                Math.PI *
                pass /
                passes;
            var delta = new Point2(
                Math.Cos(angle) * radius * pass,
                Math.Sin(angle) * radius * pass);
            output.AddRange(
                marks.Select(
                    mark => mark
                        .Select(point => point + delta)
                        .ToArray()));
        }
        return output;
    }

    private static double SampleTone(
        IReadOnlyList<float> tone,
        CmykImageGeometry geometry,
        double x,
        double y)
    {
        var right =
            geometry.OffsetXmm + geometry.WidthMm;
        var bottom =
            geometry.OffsetYmm + geometry.HeightMm;
        if (x < geometry.OffsetXmm ||
            x > right ||
            y < geometry.OffsetYmm ||
            y > bottom)
        {
            return 0.0;
        }
        var column = Math.Clamp(
            (int)((x - geometry.OffsetXmm) /
                  geometry.WidthMm *
                  geometry.PixelWidth),
            0,
            geometry.PixelWidth - 1);
        var row = Math.Clamp(
            (int)((y - geometry.OffsetYmm) /
                  geometry.HeightMm *
                  geometry.PixelHeight),
            0,
            geometry.PixelHeight - 1);
        return tone[(row * geometry.PixelWidth) + column];
    }

    private sealed class NearestGrid
    {
        private readonly IReadOnlyList<Point2> points;
        private readonly double cell;
        private readonly Dictionary<(long X, long Y), List<int>> grid =
            [];
        private readonly (long X, long Y)[] cellOf;
        private readonly long minimumX;
        private readonly long maximumX;
        private readonly long minimumY;
        private readonly long maximumY;

        public NearestGrid(
            IReadOnlyList<Point2> points,
            double cell)
        {
            this.points = points;
            this.cell = cell;
            cellOf = new (long X, long Y)[points.Count];
            for (var index = 0;
                 index < points.Count;
                 index++)
            {
                var key = Key(points[index]);
                cellOf[index] = key;
                if (!grid.TryGetValue(
                        key,
                        out var bucket))
                {
                    bucket = [];
                    grid[key] = bucket;
                }
                bucket.Add(index);
            }
            var keys = grid.Keys.ToArray();
            minimumX = keys.Min(key => key.X);
            maximumX = keys.Max(key => key.X);
            minimumY = keys.Min(key => key.Y);
            maximumY = keys.Max(key => key.Y);
        }

        public void Remove(int index)
        {
            var key = cellOf[index];
            if (!grid.TryGetValue(
                    key,
                    out var bucket))
            {
                return;
            }
            bucket.Remove(index);
            if (bucket.Count == 0)
            {
                grid.Remove(key);
            }
        }

        public int? FindNearest(Point2 query)
        {
            if (grid.Count == 0)
            {
                return null;
            }
            var key = Key(query);
            int? bestIndex = null;
            var bestDistanceSquared =
                double.PositiveInfinity;
            var maximumRadius = Math.Max(
                Math.Max(
                    key.X - minimumX,
                    maximumX - key.X),
                Math.Max(
                    key.Y - minimumY,
                    maximumY - key.Y));
            maximumRadius = Math.Max(0L, maximumRadius);
            for (var radius = 0L;
                 radius <= maximumRadius;
                 radius++)
            {
                if (bestIndex is not null)
                {
                    var lower =
                        Math.Max(0L, radius - 1) *
                        cell;
                    if ((lower * lower) >=
                        bestDistanceSquared)
                    {
                        break;
                    }
                }
                for (var gridX = key.X - radius;
                     gridX <= key.X + radius;
                     gridX++)
                {
                    for (var gridY = key.Y - radius;
                         gridY <= key.Y + radius;
                         gridY++)
                    {
                        if (radius > 0 &&
                            Math.Max(
                                Math.Abs(gridX - key.X),
                                Math.Abs(gridY - key.Y)) !=
                            radius)
                        {
                            continue;
                        }
                        if (!grid.TryGetValue(
                                (gridX, gridY),
                                out var bucket))
                        {
                            continue;
                        }
                        foreach (var index in bucket)
                        {
                            var point = points[index];
                            var dx = point.X - query.X;
                            var dy = point.Y - query.Y;
                            var distanceSquared =
                                (dx * dx) + (dy * dy);
                            if (distanceSquared <
                                bestDistanceSquared)
                            {
                                bestDistanceSquared =
                                    distanceSquared;
                                bestIndex = index;
                            }
                        }
                    }
                }
            }
            return bestIndex;
        }

        private (long X, long Y) Key(Point2 point)
        {
            return (
                (long)Math.Floor(point.X / cell),
                (long)Math.Floor(point.Y / cell));
        }
    }

    private sealed record SampleResult(
        List<Point2> Points,
        int Attempts);
}
