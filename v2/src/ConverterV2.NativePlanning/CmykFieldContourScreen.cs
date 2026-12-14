using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

public enum CmykFieldContourStyle
{
    Gyroid,
    Contours
}

public sealed record CmykFieldContourOptions
{
    public CmykFieldContourStyle Style { get; init; } =
        CmykFieldContourStyle.Contours;

    public double SpacingMm { get; init; } = 3.0;

    public int MaximumCells { get; init; } = 60_000;
}

public sealed record CmykFieldContourStats(
    string Style,
    int GridRows,
    int GridColumns,
    int Samples,
    int Levels,
    int Segments,
    int Marks,
    int Points,
    double DrawLengthMm,
    double ToneMinimum,
    double ToneMaximum,
    double MeanGradient,
    double LevelIntervalMm);

public sealed record CmykFieldContourResult(
    CmykChannel Channel,
    IReadOnlyList<Point2[]> Marks,
    CmykFieldContourStats Stats);

public static class CmykFieldContourScreen
{
    public const int MinimumCells = 4;
    public const int MinimumToneLevels = 6;
    public const int MaximumToneLevels = 256;
    public const double LineSeparationFraction = 0.5;

    private const double InkFloor = 0.04;
    private const double Epsilon = 1e-9;

    public static CmykFieldContourResult Generate(
        CmykPreparedImage prepared,
        CmykChannel channel,
        CmykFieldContourOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        options ??= new CmykFieldContourOptions();
        if (!double.IsFinite(options.SpacingMm) ||
            options.SpacingMm <= 0.0 ||
            options.MaximumCells < MinimumCells)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                $"Field contour spacing must be positive and maximum cells must be at least {MinimumCells}.");
        }

        var geometry = prepared.Geometry;
        var left = geometry.OffsetXmm;
        var top = geometry.OffsetYmm;
        var right = left + geometry.WidthMm;
        var bottom = top + geometry.HeightMm;
        var pixelMillimetres = Math.Max(
            geometry.WidthMm /
            Math.Max(1, geometry.PixelWidth),
            geometry.HeightMm /
            Math.Max(1, geometry.PixelHeight));
        var step = Math.Max(
            pixelMillimetres,
            Math.Min(
                options.SpacingMm * 0.4,
                pixelMillimetres * 4.0));
        var (xs, ys) = GridGeometry(
            left,
            top,
            right,
            bottom,
            step,
            options.MaximumCells);
        var stepX = (right - left) / (xs.Length - 1);
        var stepY = (bottom - top) / (ys.Length - 1);
        var tone = prepared.Tones[channel];
        var values = new double[xs.Length, ys.Length];
        var samples = 0;
        var gyroid = options.Style == CmykFieldContourStyle.Gyroid;
        var waveNumber =
            2.0 *
            Math.PI /
            Math.Max(0.5, options.SpacingMm);
        for (var row = 0; row < ys.Length; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var column = 0;
                 column < xs.Length;
                 column++)
            {
                if ((samples & 4095) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
                samples++;
                var baseTone = SampleTone(
                    tone,
                    geometry,
                    xs[column],
                    ys[row]);
                if (!gyroid)
                {
                    values[column, row] = Math.Clamp(
                        baseTone,
                        0.0,
                        1.0);
                    continue;
                }
                if (baseTone <= 0.0)
                {
                    values[column, row] = 0.0;
                    continue;
                }
                var wave =
                    (Math.Sin(waveNumber * xs[column]) *
                     Math.Cos(waveNumber * ys[row])) +
                    (Math.Sin(waveNumber * ys[row]) *
                     Math.Cos(waveNumber * xs[column]));
                values[column, row] = Math.Clamp(
                    0.5 + (0.25 * baseTone * wave),
                    0.0,
                    1.0);
            }
        }

        var blur = gyroid
            ? 0.0
            : options.SpacingMm * 0.25;
        if (blur > 0.0)
        {
            var cell =
                0.5 *
                (stepX + stepY);
            var radius = Math.Max(
                1,
                (int)Math.Round(
                    blur /
                    Math.Max(cell, Epsilon)));
            values = BoxBlur(
                values,
                xs.Length,
                ys.Length,
                radius);
        }

        var gradient = 0.0;
        var inked = 0;
        var toneMinimum = 1.0;
        var toneMaximum = 0.0;
        for (var row = 0; row < ys.Length - 1; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var column = 0;
                 column < xs.Length - 1;
                 column++)
            {
                var cellTone =
                    (values[column, row] +
                     values[column + 1, row] +
                     values[column + 1, row + 1] +
                     values[column, row + 1]) *
                    0.25;
                if (cellTone <= InkFloor)
                {
                    continue;
                }
                var dx =
                    (values[column + 1, row] -
                     values[column, row]) /
                    stepX;
                var dy =
                    (values[column, row + 1] -
                     values[column, row]) /
                    stepY;
                gradient += Math.Sqrt(
                    (dx * dx) + (dy * dy));
                toneMinimum = Math.Min(
                    toneMinimum,
                    cellTone);
                toneMaximum = Math.Max(
                    toneMaximum,
                    cellTone);
                inked++;
            }
        }
        if (inked == 0)
        {
            return Empty(
                channel,
                options,
                ys.Length,
                xs.Length,
                samples);
        }
        var meanGradient = gradient / inked;
        if (meanGradient <= 1e-12 ||
            toneMaximum - toneMinimum <= 1e-6)
        {
            return Empty(
                channel,
                options,
                ys.Length,
                xs.Length,
                samples);
        }
        var span = toneMaximum - toneMinimum;
        var interval =
            options.SpacingMm * meanGradient;
        if (interval < 1.0 / MaximumToneLevels)
        {
            interval = 1.0 / MaximumToneLevels;
        }
        var levelCount = Math.Clamp(
            (int)Math.Round(span / interval),
            MinimumToneLevels,
            MaximumToneLevels);
        var levels = new double[levelCount];
        for (var index = 0;
             index < levelCount;
             index++)
        {
            levels[index] =
                toneMinimum +
                ((index + 0.5) *
                 span /
                 levelCount);
        }
        var buckets =
            new SortedDictionary<int, List<Segment>>();
        MarchingSquares(
            values,
            xs,
            ys,
            levels,
            buckets,
            cancellationToken);
        var minimumSeparation =
            options.SpacingMm *
            LineSeparationFraction;
        var segments =
            buckets.Count > 1 &&
            minimumSeparation > 0.0
                ? ThinSegments(
                    buckets,
                    minimumSeparation)
                : buckets.Values
                    .SelectMany(bucket => bucket)
                    .ToList();
        var marks = StitchSegments(segments);
        var points = marks.Sum(mark => mark.Length);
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
        return new CmykFieldContourResult(
            channel,
            marks,
            new CmykFieldContourStats(
                options.Style.ToString().ToLowerInvariant(),
                ys.Length,
                xs.Length,
                samples,
                levels.Length,
                segments.Count,
                marks.Count,
                points,
                drawLength,
                toneMinimum,
                toneMaximum,
                meanGradient,
                interval));
    }

    private static (double[] Xs, double[] Ys) GridGeometry(
        double left,
        double top,
        double right,
        double bottom,
        double step,
        int maximumCells)
    {
        step = Math.Max(step, 1e-6);
        var columns = Math.Max(
            1,
            (int)Math.Ceiling((right - left) / step));
        var rows = Math.Max(
            1,
            (int)Math.Ceiling((bottom - top) / step));
        while ((columns + 1L) * (rows + 1L) >
               maximumCells)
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

    private static double[,] BoxBlur(
        double[,] values,
        int width,
        int height,
        int radius)
    {
        var rows = new double[width, height];
        for (var row = 0; row < height; row++)
        {
            var line = new double[width];
            for (var column = 0;
                 column < width;
                 column++)
            {
                line[column] = values[column, row];
            }
            var blurred = BlurLine(line, radius);
            for (var column = 0;
                 column < width;
                 column++)
            {
                rows[column, row] = blurred[column];
            }
        }

        var output = new double[width, height];
        for (var column = 0; column < width; column++)
        {
            var line = new double[height];
            for (var row = 0; row < height; row++)
            {
                line[row] = rows[column, row];
            }
            var blurred = BlurLine(line, radius);
            for (var row = 0; row < height; row++)
            {
                output[column, row] = blurred[row];
            }
        }
        return output;
    }

    private static double[] BlurLine(
        IReadOnlyList<double> line,
        int radius)
    {
        var count = line.Count;
        var prefix = new double[count + 1];
        var running = 0.0;
        for (var index = 0; index < count; index++)
        {
            running += line[index];
            prefix[index + 1] = running;
        }
        var output = new double[count];
        for (var index = 0; index < count; index++)
        {
            var low = Math.Max(0, index - radius);
            var high = Math.Min(
                count,
                index + radius + 1);
            output[index] =
                (prefix[high] - prefix[low]) /
                (high - low);
        }
        return output;
    }

    private static void MarchingSquares(
        double[,] values,
        IReadOnlyList<double> xs,
        IReadOnlyList<double> ys,
        IReadOnlyList<double> levels,
        IDictionary<int, List<Segment>> buckets,
        CancellationToken cancellationToken)
    {
        for (var row = 0; row < ys.Count - 1; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var y0 = ys[row];
            var y1 = ys[row + 1];
            for (var column = 0;
                 column < xs.Count - 1;
                 column++)
            {
                var v00 = values[column, row];
                var v10 = values[column + 1, row];
                var v11 = values[column + 1, row + 1];
                var v01 = values[column, row + 1];
                var low = Math.Min(
                    Math.Min(v00, v10),
                    Math.Min(v11, v01));
                var high = Math.Max(
                    Math.Max(v00, v10),
                    Math.Max(v11, v01));
                var start = UpperBound(levels, low);
                if (start >= levels.Count ||
                    levels[start] > high)
                {
                    continue;
                }
                var x0 = xs[column];
                var x1 = xs[column + 1];
                for (var levelIndex = start;
                     levelIndex < levels.Count;
                     levelIndex++)
                {
                    var level = levels[levelIndex];
                    if (level > high)
                    {
                        break;
                    }
                    if (!buckets.TryGetValue(
                            levelIndex,
                            out var bucket))
                    {
                        bucket = [];
                        buckets[levelIndex] = bucket;
                    }
                    var top = TerrainCrossing(
                        x0,
                        y0,
                        v00,
                        x1,
                        y0,
                        v10,
                        level);
                    var right = TerrainCrossing(
                        x1,
                        y0,
                        v10,
                        x1,
                        y1,
                        v11,
                        level);
                    var bottom = TerrainCrossing(
                        x0,
                        y1,
                        v01,
                        x1,
                        y1,
                        v11,
                        level);
                    var left = TerrainCrossing(
                        x0,
                        y0,
                        v00,
                        x0,
                        y1,
                        v01,
                        level);
                    var marchingCase =
                        (v00 > level ? 1 : 0) |
                        (v10 > level ? 2 : 0) |
                        (v11 > level ? 4 : 0) |
                        (v01 > level ? 8 : 0);
                    switch (marchingCase)
                    {
                        case 1:
                        case 14:
                            bucket.Add(new Segment(left, top));
                            break;
                        case 2:
                        case 13:
                            bucket.Add(new Segment(top, right));
                            break;
                        case 3:
                        case 12:
                            bucket.Add(new Segment(left, right));
                            break;
                        case 4:
                        case 11:
                            bucket.Add(new Segment(right, bottom));
                            break;
                        case 6:
                        case 9:
                            bucket.Add(new Segment(top, bottom));
                            break;
                        case 7:
                        case 8:
                            bucket.Add(new Segment(left, bottom));
                            break;
                        case 5:
                            if ((v00 + v10 + v11 + v01) *
                                0.25 >
                                level)
                            {
                                bucket.Add(new Segment(top, right));
                                bucket.Add(new Segment(left, bottom));
                            }
                            else
                            {
                                bucket.Add(new Segment(left, top));
                                bucket.Add(new Segment(right, bottom));
                            }
                            break;
                        case 10:
                            if ((v00 + v10 + v11 + v01) *
                                0.25 >
                                level)
                            {
                                bucket.Add(new Segment(left, top));
                                bucket.Add(new Segment(right, bottom));
                            }
                            else
                            {
                                bucket.Add(new Segment(top, right));
                                bucket.Add(new Segment(left, bottom));
                            }
                            break;
                    }
                }
            }
        }
    }

    private static int UpperBound(
        IReadOnlyList<double> sorted,
        double value)
    {
        var low = 0;
        var high = sorted.Count;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (sorted[middle] <= value)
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

    private static Point2 TerrainCrossing(
        double x0,
        double y0,
        double v0,
        double x1,
        double y1,
        double v1,
        double level)
    {
        var denominator = v1 - v0;
        var fraction = Math.Abs(denominator) < 1e-12
            ? 0.5
            : (level - v0) / denominator;
        fraction = Math.Clamp(fraction, 0.0, 1.0);
        return new Point2(
            x0 + ((x1 - x0) * fraction),
            y0 + ((y1 - y0) * fraction));
    }

    private static List<Segment> ThinSegments(
        SortedDictionary<int, List<Segment>> buckets,
        double minimumSeparation)
    {
        var occupied =
            new Dictionary<(long X, long Y), List<Point2>>();
        var separationSquared =
            minimumSeparation * minimumSeparation;

        (long X, long Y) Key(Point2 point)
        {
            return (
                (long)Math.Floor(point.X / minimumSeparation),
                (long)Math.Floor(point.Y / minimumSeparation));
        }

        bool Crowded(Point2 point)
        {
            var key = Key(point);
            for (var x = key.X - 1; x <= key.X + 1; x++)
            {
                for (var y = key.Y - 1;
                     y <= key.Y + 1;
                     y++)
                {
                    if (!occupied.TryGetValue(
                            (x, y),
                            out var points))
                    {
                        continue;
                    }
                    foreach (var existing in points)
                    {
                        var dx = existing.X - point.X;
                        var dy = existing.Y - point.Y;
                        if ((dx * dx) + (dy * dy) <
                            separationSquared)
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        var ordered = buckets
            .OrderBy(
                pair => -pair.Value.Sum(
                    segment =>
                    {
                        var dx =
                            segment.End.X -
                            segment.Start.X;
                        var dy =
                            segment.End.Y -
                            segment.Start.Y;
                        return (dx * dx) + (dy * dy);
                    }))
            .ThenBy(pair => -pair.Key)
            .Select(
                pair => pair.Value)
            .ToList();
        var kept = new List<Segment>();
        foreach (var bucket in ordered)
        {
            var levelKept = new List<Segment>();
            foreach (var segment in bucket)
            {
                if (Crowded(segment.Start) ||
                    Crowded(segment.End))
                {
                    continue;
                }
                levelKept.Add(segment);
            }
            kept.AddRange(levelKept);
            foreach (var segment in levelKept)
            {
                AddOccupied(
                    occupied,
                    Key(segment.Start),
                    segment.Start);
                AddOccupied(
                    occupied,
                    Key(segment.End),
                    segment.End);
            }
        }
        return kept;
    }

    private static void AddOccupied(
        IDictionary<(long X, long Y), List<Point2>> occupied,
        (long X, long Y) key,
        Point2 point)
    {
        if (!occupied.TryGetValue(
                key,
                out var points))
        {
            points = [];
            occupied[key] = points;
        }
        points.Add(point);
    }

    private static List<Point2[]> StitchSegments(
        IReadOnlyList<Segment> segments)
    {
        if (segments.Count == 0)
        {
            return [];
        }
        var endpoints =
            new Dictionary<Point2, List<(int Index, int End)>>();
        for (var index = 0;
             index < segments.Count;
             index++)
        {
            AddEndpoint(
                endpoints,
                segments[index].Start,
                (index, 0));
            AddEndpoint(
                endpoints,
                segments[index].End,
                (index, 1));
        }
        var used = new bool[segments.Count];

        (int Index, int End)? Take(Point2 point)
        {
            if (!endpoints.TryGetValue(
                    point,
                    out var bucket))
            {
                return null;
            }
            while (bucket.Count > 0)
            {
                var value = bucket[^1];
                bucket.RemoveAt(bucket.Count - 1);
                if (!used[value.Index])
                {
                    return value;
                }
            }
            return null;
        }

        var paths = new List<Point2[]>();
        for (var index = 0;
             index < segments.Count;
             index++)
        {
            if (used[index])
            {
                continue;
            }
            used[index] = true;
            var line = new LinkedList<Point2>();
            line.AddLast(segments[index].Start);
            line.AddLast(segments[index].End);
            while (Take(line.Last!.Value) is { } item)
            {
                used[item.Index] = true;
                var segment = segments[item.Index];
                line.AddLast(
                    item.End == 0
                        ? segment.End
                        : segment.Start);
            }
            while (Take(line.First!.Value) is { } item)
            {
                used[item.Index] = true;
                var segment = segments[item.Index];
                line.AddFirst(
                    item.End == 0
                        ? segment.End
                        : segment.Start);
            }
            paths.Add(line.ToArray());
        }
        return paths;
    }

    private static void AddEndpoint(
        IDictionary<Point2, List<(int Index, int End)>> endpoints,
        Point2 point,
        (int Index, int End) value)
    {
        if (!endpoints.TryGetValue(
                point,
                out var bucket))
        {
            bucket = [];
            endpoints[point] = bucket;
        }
        bucket.Add(value);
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

    private static CmykFieldContourResult Empty(
        CmykChannel channel,
        CmykFieldContourOptions options,
        int rows,
        int columns,
        int samples)
    {
        return new CmykFieldContourResult(
            channel,
            [],
            new CmykFieldContourStats(
                options.Style.ToString().ToLowerInvariant(),
                rows,
                columns,
                samples,
                0,
                0,
                0,
                0,
                0.0,
                0.0,
                0.0,
                0.0,
                0.0));
    }

    private readonly record struct Segment(
        Point2 Start,
        Point2 End);
}
