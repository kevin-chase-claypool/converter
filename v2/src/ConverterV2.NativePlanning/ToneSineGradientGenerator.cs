using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public sealed record NativeToneFillSource(
    GeometryBounds Bounds,
    Func<Point2, double> DarknessAt,
    string Label);

public static class ToneSineGradientGenerator
{
    public const double InkFloor = 0.04;
    public const int SamplesPerWavelength = 24;
    public const int MaximumRows = 100_000;
    public const int MaximumSamples = 2_000_000;
    public const int MaximumContours = 250_000;

    private const double Epsilon = 1e-9;

    public static HatchFillResult Generate(
        NativeToneFillSource tone,
        PlannerSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tone);
        ArgumentNullException.ThrowIfNull(settings);
        var pitch = settings.Fill.WaveSizeMm > Epsilon
            ? settings.Fill.WaveSizeMm
            : settings.Fill.SpacingMm;
        if (pitch < HatchFillGenerator.MinimumSpacingMm)
        {
            throw new NativePlanningNotSupportedException(
                $"Native sine-gradient pitch {pitch:F3} mm is below the " +
                $"{HatchFillGenerator.MinimumSpacingMm:F2} mm density limit.");
        }

        var bounds = tone.Bounds;
        if (bounds.Width <= 0.0 ||
            bounds.Height <= 0.0)
        {
            return Empty();
        }

        var amplitude =
            pitch *
            Math.Clamp(
                settings.Fill.GradientWaveAmplitudePercent,
                0.0,
                100.0) /
            100.0;
        var density =
            Math.Max(
                0.0,
                settings.Fill.GradientWaveDensityPercent) /
            100.0;
        var wavelength = pitch * 2.0;
        var waveNumber =
            2.0 * Math.PI /
            Math.Max(wavelength, Epsilon);
        var step = Math.Max(
            wavelength / SamplesPerWavelength,
            1e-6);
        var center = bounds.Center;
        var angle =
            settings.Fill.AngleDegrees *
            Math.PI /
            180.0;
        var cosine = Math.Cos(angle);
        var sine = Math.Sin(angle);

        Point2 ToLocal(Point2 point)
        {
            var x = point.X - center.X;
            var y = point.Y - center.Y;
            return new Point2(
                (x * cosine) + (y * sine),
                (-x * sine) + (y * cosine));
        }

        Point2 ToWorld(double localX, double localY)
        {
            return new Point2(
                center.X +
                (localX * cosine) -
                (localY * sine),
                center.Y +
                (localX * sine) +
                (localY * cosine));
        }

        var corners = new[]
        {
            ToLocal(new Point2(bounds.MinX, bounds.MinY)),
            ToLocal(new Point2(bounds.MaxX, bounds.MinY)),
            ToLocal(new Point2(bounds.MaxX, bounds.MaxY)),
            ToLocal(new Point2(bounds.MinX, bounds.MaxY))
        };
        var minimumX =
            corners.Min(point => point.X) - pitch;
        var maximumX =
            corners.Max(point => point.X) + pitch;
        var minimumY =
            corners.Min(point => point.Y) - pitch;
        var maximumY =
            corners.Max(point => point.Y) + pitch;
        var width = maximumX - minimumX;
        if (width <= Epsilon ||
            maximumY <= minimumY)
        {
            return Empty();
        }

        var sampleCountValue =
            Math.Ceiling(width / step) + 1.0;
        if (sampleCountValue > MaximumSamples)
        {
            throw new NativePlanningNotSupportedException(
                $"Native sine-gradient fill would require {sampleCountValue:F0} " +
                $"samples per row, above the {MaximumSamples} limit.");
        }
        var sampleCount = Math.Max(
            2,
            (int)sampleCountValue);
        var sampleStep = width / sampleCount;
        var firstRow = Math.Floor(
            minimumY / pitch);
        var lastRow = Math.Ceiling(
            maximumY / pitch);
        var rowCountValue =
            lastRow - firstRow + 1.0;
        if (rowCountValue <= 0.0)
        {
            return Empty();
        }
        if (rowCountValue > MaximumRows)
        {
            throw new NativePlanningNotSupportedException(
                $"Native sine-gradient fill would require {rowCountValue:F0} rows, " +
                $"above the {MaximumRows} limit.");
        }
        var rowCount = (int)rowCountValue;
        var sampleTotal =
            (long)rowCount * (sampleCount + 1L);
        if (sampleTotal > MaximumSamples)
        {
            throw new NativePlanningNotSupportedException(
                $"Native sine-gradient fill would sample {sampleTotal} points, " +
                $"above the {MaximumSamples} limit.");
        }

        var runsPerRow =
            new List<IReadOnlyList<Point2[]>>(rowCount);
        for (var row = 0; row < rowCount; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var baseline = (firstRow + row) * pitch;
            var phase = (row & 1) == 1
                ? Math.PI
                : 0.0;
            var runs = new List<Point2[]>();
            var current = new List<Point2>();
            for (var sample = 0;
                 sample <= sampleCount;
                 sample++)
            {
                if ((sample & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
                var localX =
                    minimumX +
                    (sample * sampleStep);
                var basePoint = ToWorld(
                    localX,
                    baseline);
                var toneValue = Math.Clamp(
                    tone.DarknessAt(basePoint),
                    0.0,
                    1.0);
                if (toneValue < InkFloor)
                {
                    FlushRun(current, runs);
                    continue;
                }

                phase +=
                    waveNumber *
                    (1.0 + (density * toneValue)) *
                    sampleStep;
                var offset =
                    amplitude *
                    toneValue *
                    Math.Sin(phase);
                current.Add(
                    ToWorld(
                        localX,
                        baseline + offset));
            }
            FlushRun(current, runs);
            runsPerRow.Add(runs);
        }

        var contours = settings.Geometry.SineRowsConnected
            ? ConnectRows(runsPerRow, tone, pitch)
            : runsPerRow
                .SelectMany(runs => runs)
                .Select(run => run.ToArray())
                .ToArray();
        if (contours.Count > MaximumContours)
        {
            throw new NativePlanningNotSupportedException(
                $"Native sine-gradient fill produced {contours.Count} contours, " +
                $"above the {MaximumContours} limit.");
        }

        var length = contours.Sum(
            contour =>
            {
                var total = 0.0;
                for (var index = 1;
                     index < contour.Length;
                     index++)
                {
                    total += contour[index - 1]
                        .DistanceTo(contour[index]);
                }
                return total;
            });
        return new HatchFillResult(
            contours,
            new NativeFillStats(
                "sine_gradient",
                0,
                rowCount,
                contours.Count,
                length),
            new PlanMotionDiagnostic(
                "TONE_SINE_GRADIENT",
                $"Generated {contours.Count} tone-driven sine contours over " +
                $"{rowCount} rows from {tone.Label} ({tone.Bounds.Width:F1} x " +
                $"{tone.Bounds.Height:F1} source bounds)."));
    }

    private static IReadOnlyList<Point2[]> ConnectRows(
        IReadOnlyList<IReadOnlyList<Point2[]>> runsPerRow,
        NativeToneFillSource tone,
        double pitch)
    {
        var paths = new List<Point2[]>();
        var current = new List<Point2>();
        for (var row = 0;
             row < runsPerRow.Count;
             row++)
        {
            var runs = runsPerRow[row];
            if ((row & 1) == 0)
            {
                foreach (var run in runs)
                {
                    AppendRun(
                        current,
                        run,
                        tone,
                        pitch,
                        paths);
                }
                continue;
            }

            for (var runIndex = runs.Count - 1;
                 runIndex >= 0;
                 runIndex--)
            {
                AppendRun(
                    current,
                    runs[runIndex].Reverse().ToArray(),
                    tone,
                    pitch,
                    paths);
            }
        }
        FlushPath(current, paths);
        return paths;
    }

    private static void AppendRun(
        List<Point2> current,
        Point2[] run,
        NativeToneFillSource tone,
        double pitch,
        ICollection<Point2[]> paths)
    {
        if (current.Count > 0)
        {
            var previous = current[^1];
            var next = run[0];
            var midpoint = new Point2(
                (previous.X + next.X) / 2.0,
                (previous.Y + next.Y) / 2.0);
            if (previous.DistanceTo(next) > pitch * 2.0 ||
                tone.DarknessAt(midpoint) < InkFloor)
            {
                FlushPath(current, paths);
            }
        }
        current.AddRange(run);
    }

    private static void FlushRun(
        List<Point2> current,
        ICollection<Point2[]> runs)
    {
        if (current.Count >= 2)
        {
            runs.Add(current.ToArray());
        }
        current.Clear();
    }

    private static void FlushPath(
        List<Point2> current,
        ICollection<Point2[]> paths)
    {
        if (current.Count >= 2)
        {
            paths.Add(current.ToArray());
        }
        current.Clear();
    }

    private static HatchFillResult Empty()
    {
        return new HatchFillResult(
            [],
            new NativeFillStats(
                "sine_gradient",
                0,
                0,
                0,
                0.0),
            null);
    }
}
