using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

public sealed record CmykRectilinearOptions
{
    public double SpacingMm { get; init; } = 3.0;

    public double AngleDegrees { get; init; }

    public double InkFloor { get; init; } = 0.06;

    public double MinimumRunLengthMm { get; init; } = 0.8;

    public double LightToneStretch { get; init; } = 6.0;
}

public sealed record CmykRectilinearStats(
    int Rows,
    int Samples,
    int RowRuns,
    int ConnectedMarks,
    int Points,
    double DrawLengthMm);

public sealed record CmykRectilinearResult(
    CmykChannel Channel,
    IReadOnlyList<Point2[]> Marks,
    CmykRectilinearStats Stats);

public static class CmykRectilinearScreen
{
    public const int MaximumRows = 100_000;
    public const int MaximumSamples = 2_000_000;
    public const int MaximumMarks = 250_000;

    private const double Epsilon = 1e-9;

    public static CmykRectilinearResult Generate(
        CmykPreparedImage prepared,
        CmykChannel channel,
        CmykRectilinearOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        options ??= new CmykRectilinearOptions();
        if (!double.IsFinite(options.SpacingMm) ||
            options.SpacingMm <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Rectilinear spacing must be finite and positive.");
        }
        if (!double.IsFinite(options.AngleDegrees) ||
            !double.IsFinite(options.InkFloor) ||
            !double.IsFinite(options.MinimumRunLengthMm) ||
            !double.IsFinite(options.LightToneStretch) ||
            options.InkFloor < 0.0 ||
            options.MinimumRunLengthMm < 0.0 ||
            options.LightToneStretch < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Rectilinear screen controls must be finite and non-negative.");
        }

        var geometry = prepared.Geometry;
        var left = geometry.OffsetXmm;
        var top = geometry.OffsetYmm;
        var right = left + geometry.WidthMm;
        var bottom = top + geometry.HeightMm;
        var spacing = Math.Max(0.2, options.SpacingMm);
        var sampleStep = Math.Max(
            0.3,
            Math.Min(spacing * 0.5, 1.0));
        var angle =
            options.AngleDegrees *
            Math.PI /
            180.0;
        var cosine = Math.Cos(angle);
        var sine = Math.Sin(angle);
        var corners = new[]
        {
            new Point2(left, top),
            new Point2(right, top),
            new Point2(right, bottom),
            new Point2(left, bottom)
        };
        var localCorners = corners
            .Select(
                point => Rotate(
                    point,
                    -angle))
            .ToArray();
        var minimumX =
            localCorners.Min(point => point.X);
        var maximumX =
            localCorners.Max(point => point.X);
        var minimumY =
            localCorners.Min(point => point.Y);
        var maximumY =
            localCorners.Max(point => point.Y);
        var tone = prepared.Tones[channel];
        var rows =
            new List<IReadOnlyList<Point2[]>>();
        var rowRuns = 0;
        var samples = 0;
        var baseline =
            minimumY +
            (spacing * 0.5);
        double? easedTone = null;
        while (baseline <= maximumY + Epsilon)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (rows.Count >= MaximumRows)
            {
                throw new NativePlanningNotSupportedException(
                    $"Rectilinear screen exceeded the {MaximumRows} row limit.");
            }
            var runs = new List<Point2[]>();
            var current = new List<Point2>();
            var activeTone = new List<double>();
            for (var x = minimumX;
                 x <= maximumX + Epsilon;
                 x += sampleStep)
            {
                if ((samples & 4095) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
                if (samples >= MaximumSamples)
                {
                    throw new NativePlanningNotSupportedException(
                        $"Rectilinear screen exceeded the {MaximumSamples} sample limit.");
                }
                samples++;
                var world = Rotate(
                    new Point2(x, baseline),
                    angle);
                var value = SampleTone(
                    tone,
                    geometry,
                    world.X,
                    world.Y);
                if (value >= options.InkFloor)
                {
                    current.Add(
                        new Point2(x, baseline));
                    activeTone.Add(value);
                }
                else
                {
                    if (current.Count >= 2 &&
                        (current.Count - 1) * sampleStep >=
                        options.MinimumRunLengthMm)
                    {
                        runs.Add(current.ToArray());
                        rowRuns++;
                    }
                    current.Clear();
                }
            }
            if (current.Count >= 2 &&
                (current.Count - 1) * sampleStep >=
                options.MinimumRunLengthMm)
            {
                runs.Add(current.ToArray());
                rowRuns++;
            }
            rows.Add(runs);

            if (activeTone.Count > 0)
            {
                var mean = activeTone.Average();
                easedTone = easedTone is null
                    ? mean
                    : easedTone.Value +
                      ((mean - easedTone.Value) * 0.5);
            }
            else
            {
                easedTone ??= 0.0;
            }
            baseline +=
                spacing *
                (1.0 +
                 (options.LightToneStretch *
                  (1.0 - easedTone.Value)));
        }

        var localMarks = StitchRows(
            rows,
            tone,
            geometry,
            cosine,
            sine,
            options.InkFloor,
            cancellationToken);
        if (localMarks.Count > MaximumMarks)
        {
            throw new NativePlanningNotSupportedException(
                $"Rectilinear screen produced {localMarks.Count} marks, above the {MaximumMarks} limit.");
        }
        var marks = localMarks
            .Select(
                mark => mark
                    .Select(
                        point => Rotate(
                            point,
                            angle))
                    .ToArray())
            .ToArray();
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
        return new CmykRectilinearResult(
            channel,
            marks,
            new CmykRectilinearStats(
                rows.Count,
                samples,
                rowRuns,
                marks.Length,
                marks.Sum(mark => mark.Length),
                drawLength));
    }

    private static List<Point2[]> StitchRows(
        IReadOnlyList<IReadOnlyList<Point2[]>> rows,
        IReadOnlyList<float> tone,
        CmykImageGeometry geometry,
        double cosine,
        double sine,
        double inkFloor,
        CancellationToken cancellationToken)
    {
        var finished = new List<Point2[]>();
        var open = new List<Chain>();
        for (var rowIndex = 0;
             rowIndex < rows.Count;
             rowIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var continued =
                new bool[open.Count];
            var nextOpen = new List<Chain>();
            foreach (var run in rows[rowIndex])
            {
                var span = (
                    Minimum: Math.Min(
                        run[0].X,
                        run[^1].X),
                    Maximum: Math.Max(
                        run[0].X,
                        run[^1].X));
                var candidates =
                    new List<(double Overlap, int Index)>();
                for (var index = 0;
                     index < open.Count;
                     index++)
                {
                    if (continued[index])
                    {
                        continue;
                    }
                    var lastSpan = open[index].Span;
                    var overlap =
                        Math.Min(
                            lastSpan.Maximum,
                            span.Maximum) -
                        Math.Max(
                            lastSpan.Minimum,
                            span.Minimum);
                    if (overlap > 0.0)
                    {
                        candidates.Add((overlap, index));
                    }
                }
                candidates.Sort(
                    (first, second) =>
                    {
                        var overlap =
                            second.Overlap.CompareTo(
                                first.Overlap);
                        return overlap != 0
                            ? overlap
                            : second.Index.CompareTo(
                                first.Index);
                    });

                var joined = false;
                foreach (var candidate in candidates)
                {
                    var chain = open[candidate.Index];
                    var point = chain.Points[^1];
                    var oriented =
                        Math.Abs(point.X - run[0].X) <=
                        Math.Abs(point.X - run[^1].X)
                            ? run
                            : run.Reverse().ToArray();
                    var next = oriented[0];
                    if (!ConnectorHasInk(
                            point,
                            next,
                            tone,
                            geometry,
                            cosine,
                            sine,
                            inkFloor))
                    {
                        continue;
                    }
                    chain.Points.AddRange(oriented);
                    chain.Span = span;
                    continued[candidate.Index] = true;
                    nextOpen.Add(chain);
                    joined = true;
                    break;
                }
                if (!joined)
                {
                    nextOpen.Add(
                        new Chain(
                            new List<Point2>(run),
                            span));
                }
            }
            for (var index = 0;
                 index < open.Count;
                 index++)
            {
                if (!continued[index])
                {
                    finished.Add(
                        open[index].Points.ToArray());
                }
            }
            open = nextOpen;
        }
        finished.AddRange(
            open.Select(chain => chain.Points.ToArray()));
        return finished;
    }

    private static bool ConnectorHasInk(
        Point2 start,
        Point2 end,
        IReadOnlyList<float> tone,
        CmykImageGeometry geometry,
        double cosine,
        double sine,
        double inkFloor)
    {
        foreach (var fraction in new[]
                 {
                     0.25,
                     0.5,
                     0.75
                 })
        {
            var local = new Point2(
                start.X + ((end.X - start.X) * fraction),
                start.Y + ((end.Y - start.Y) * fraction));
            var world = new Point2(
                (local.X * cosine) - (local.Y * sine),
                (local.X * sine) + (local.Y * cosine));
            if (SampleTone(
                    tone,
                    geometry,
                    world.X,
                    world.Y) <
                inkFloor)
            {
                return false;
            }
        }
        return true;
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

    private static Point2 Rotate(
        Point2 point,
        double radians)
    {
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        return new Point2(
            (point.X * cosine) - (point.Y * sine),
            (point.X * sine) + (point.Y * cosine));
    }

    private sealed class Chain
    {
        public Chain(
            List<Point2> points,
            (double Minimum, double Maximum) span)
        {
            Points = points;
            Span = span;
        }

        public List<Point2> Points { get; }

        public (double Minimum, double Maximum) Span { get; set; }
    }
}
