using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

internal sealed record CmykLineRunOptions(
    double SpacingMm,
    double AngleDegrees,
    double Threshold,
    bool Adaptive,
    bool Connect,
    double LightToneStretch,
    double MinimumRunLengthMm,
    double? MaximumConnectorMm,
    double MinimumConnectionSavings);

internal sealed record CmykLineRunResult(
    IReadOnlyList<Point2[]> Marks,
    int Rows,
    int Samples,
    int RowRuns,
    int Points,
    double DrawLengthMm);

internal static class CmykLineRunsGenerator
{
    public const int MaximumRows = 100_000;
    public const int MaximumSamples = 2_000_000;
    public const int MaximumMarks = 250_000;

    private const double Epsilon = 1e-9;

    public static CmykLineRunResult Generate(
        CmykPreparedImage prepared,
        CmykChannel channel,
        CmykLineRunOptions options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        ArgumentNullException.ThrowIfNull(options);
        if (!double.IsFinite(options.SpacingMm) ||
            options.SpacingMm <= 0.0 ||
            !double.IsFinite(options.AngleDegrees) ||
            !double.IsFinite(options.Threshold) ||
            !double.IsFinite(options.LightToneStretch) ||
            !double.IsFinite(options.MinimumRunLengthMm) ||
            !double.IsFinite(options.MinimumConnectionSavings) ||
            options.Threshold < 0.0 ||
            options.LightToneStretch < 0.0 ||
            options.MinimumRunLengthMm < 0.0 ||
            options.MinimumConnectionSavings is < 0.0 or > 1.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "CMYK line-run controls must be finite and non-negative.");
        }
        if (options.MaximumConnectorMm is { } maximumConnector &&
            (!double.IsFinite(maximumConnector) ||
             maximumConnector < 0.0))
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Maximum connector length must be finite and non-negative.");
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
        var localCorners = new[]
        {
            new Point2(left, top),
            new Point2(right, top),
            new Point2(right, bottom),
            new Point2(left, bottom)
        }
            .Select(point => Rotate(point, -angle))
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
                    $"CMYK line screen exceeded the {MaximumRows} row limit.");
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
                        $"CMYK line screen exceeded the {MaximumSamples} sample limit.");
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
                if (value >= options.Threshold)
                {
                    current.Add(
                        new Point2(x, baseline));
                    activeTone.Add(value);
                }
                else
                {
                    FlushRun(
                        current,
                        runs,
                        sampleStep,
                        options.MinimumRunLengthMm,
                        ref rowRuns);
                }
            }
            FlushRun(
                current,
                runs,
                sampleStep,
                options.MinimumRunLengthMm,
                ref rowRuns);
            rows.Add(runs);

            if (options.Adaptive)
            {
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
            else
            {
                baseline += spacing;
            }
        }

        var separateGroups = SerpentineRows(rows);
        IReadOnlyList<Point2[]> localMarks;
        if (!options.Connect)
        {
            localMarks = separateGroups;
        }
        else
        {
            var connected = StitchRows(
                rows,
                tone,
                geometry,
                cosine,
                sine,
                options,
                cancellationToken);
            var minimumReduction =
                separateGroups.Length *
                (1.0 -
                 options.MinimumConnectionSavings);
            localMarks =
                connected.Count <= minimumReduction
                    ? connected
                    : separateGroups;
        }
        if (localMarks.Count > MaximumMarks)
        {
            throw new NativePlanningNotSupportedException(
                $"CMYK line screen produced {localMarks.Count} marks, above the {MaximumMarks} limit.");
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
        return new CmykLineRunResult(
            marks,
            rows.Count,
            samples,
            rowRuns,
            marks.Sum(mark => mark.Length),
            drawLength);
    }

    private static void FlushRun(
        List<Point2> current,
        ICollection<Point2[]> runs,
        double sampleStep,
        double minimumRunLengthMm,
        ref int rowRuns)
    {
        if (current.Count >= 2 &&
            (current.Count - 1) * sampleStep >=
            minimumRunLengthMm)
        {
            runs.Add(current.ToArray());
            rowRuns++;
        }
        current.Clear();
    }

    private static Point2[][] SerpentineRows(
        IReadOnlyList<IReadOnlyList<Point2[]>> rows)
    {
        var marks = new List<Point2[]>();
        var reverse = false;
        foreach (var row in rows)
        {
            if (row.Count == 0)
            {
                continue;
            }

            if (reverse)
            {
                for (var index = row.Count - 1;
                     index >= 0;
                     index--)
                {
                    var points = (Point2[])row[index]
                        .Clone();
                    Array.Reverse(points);
                    marks.Add(points);
                }
            }
            else
            {
                marks.AddRange(row);
            }

            reverse = !reverse;
        }

        return marks.ToArray();
    }

    private static List<Point2[]> StitchRows(
        IReadOnlyList<IReadOnlyList<Point2[]>> rows,
        IReadOnlyList<float> tone,
        CmykImageGeometry geometry,
        double cosine,
        double sine,
        CmykLineRunOptions options,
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
                    if (options.MaximumConnectorMm is { } maximum &&
                        point.DistanceTo(next) > maximum)
                    {
                        continue;
                    }
                    if (!ConnectorHasInk(
                            point,
                            next,
                            tone,
                            geometry,
                            cosine,
                            sine,
                            options.Threshold))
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
        double threshold)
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
                threshold)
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
        return CmykImageSampling.SampleTone(
            tone,
            geometry,
            x,
            y);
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
