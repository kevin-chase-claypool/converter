using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

public static class CmykWaveColorScreen
{
    public const string StyleName = "waves_color";
    public const double TrackClearanceAllowanceMm = 0.05;
    public const double AmplitudeFraction = 0.35;
    public const double RowCoverageScale = 0.95;
    public const double MaximumToneFrequencyRadPerMm = 5.5;
    public const int MaximumRows = 100_000;
    public const int MaximumSamples = 2_000_000;

    private const double Epsilon = 1e-9;
    private const string Policy =
        "continuous_tone_frequency_sine_rows";

    public static CmykWaveResult Generate(
        CmykPreparedImage prepared,
        CmykChannel channel,
        CmykWaveOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        ArgumentNullException.ThrowIfNull(options);
        CmykWaveScreen.ValidateOptions(options);
        if (options.Style != CmykWaveStyle.WavesColor)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Continuous color sine rows require WavesColor.");
        }
        cancellationToken.ThrowIfCancellationRequested();

        var geometry = prepared.Geometry;
        var left = geometry.OffsetXmm;
        var top = geometry.OffsetYmm;
        var right = left + geometry.WidthMm;
        var bottom = top + geometry.HeightMm;
        var (
            minimumX,
            maximumX,
            minimumY,
            maximumY,
            cosine,
            sine) = CmykWaveScreen.LocalFrame(
                left,
                top,
                right,
                bottom,
                options.AngleDegrees);
        var spacing = Math.Max(
            CmykWaveScreen.MinimumSpacingMm,
            options.SpacingMm);
        var clearance = Math.Max(
            TrackClearanceAllowanceMm,
            CmykWaveScreen.Clearance(options));
        var effectivePenDiameter = Math.Max(
            Epsilon,
            clearance -
            TrackClearanceAllowanceMm);
        var amplitude = Math.Min(
            spacing * 0.48,
            spacing *
            AmplitudeFraction *
            Math.Clamp(options.DotScale, 0.05, 1.3) *
            Math.Clamp(
                options.WaveDepthIntensity,
                0.25,
                1.5));
        var effectiveScale = Math.Max(
            Epsilon,
            options.PenDiameterMm /
            effectivePenDiameter);
        var maximumFrequency = Math.Min(
            MaximumToneFrequencyRadPerMm,
            MaximumToneFrequencyRadPerMm /
            effectiveScale);
        var baseFrequency =
            2.0 *
            Math.PI /
            (spacing *
             Math.Max(0.5, options.WavePeriodPitches));
        var sampleStep = Math.Clamp(
            spacing * 0.04,
            0.18,
            0.28);
        var rowYs = BuildRows(
            minimumY,
            maximumY,
            spacing);
        var xValues = BuildSamples(
            minimumX,
            maximumX,
            sampleStep);
        var sampleCount = checked(
            rowYs.Count *
            xValues.Count);
        if (rowYs.Count > MaximumRows ||
            sampleCount > MaximumSamples)
        {
            throw new NativePlanningNotSupportedException(
                $"Color-matched Wave screen exceeds the {MaximumRows} row or {MaximumSamples} sample limit.");
        }

        var tone = prepared.Tones[channel];
        var paperMask = prepared.PaperMask.Span;
        var phaseOffset =
            2.0 *
            Math.PI *
            CmykWaveMath.FractionalPart(
                options.Seed *
                0.6180339887498949);
        var densityGain = Math.Max(
            0.1,
            options.FidelityDensityGain);
        var minimumLength =
            Math.Max(0.0, options.MinimumLengthMm);
        var rows = new List<CmykWaveRow>();
        var phases = new double[xValues.Count];
        var visible = new bool[xValues.Count];
        var frequencies = new double[xValues.Count];
        for (var rowIndex = 0;
             rowIndex < rowYs.Count;
             rowIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rowY = rowYs[rowIndex];
            var previousFrequency = baseFrequency;
            for (var column = 0;
                 column < xValues.Count;
                 column++)
            {
                var worldX =
                    (xValues[column] * cosine) -
                    (rowY * sine);
                var worldY =
                    (xValues[column] * sine) +
                    (rowY * cosine);
                var inside =
                    worldX >= left - Epsilon &&
                    worldX <= right + Epsilon &&
                    worldY >= top - Epsilon &&
                    worldY <= bottom + Epsilon;
                var keep =
                    inside &&
                    (!options.RespectPaperMask ||
                     CmykWaveMath.SampleMask(
                         paperMask,
                         geometry,
                         worldX,
                         worldY) < 0.5);
                visible[column] = keep;
                if (!keep)
                {
                    frequencies[column] = 0.0;
                    phases[column] =
                        column == 0
                            ? phaseOffset
                            : phases[column - 1];
                    previousFrequency = 0.0;
                    continue;
                }
                var toneValue = Math.Clamp(
                    CmykWaveMath.SampleTone(
                        tone,
                        geometry,
                        worldX,
                        worldY) *
                    densityGain,
                    0.0,
                    1.0);
                var requestedArc = Math.Max(
                    1.0,
                    toneValue *
                    spacing /
                    (effectivePenDiameter *
                     RowCoverageScale));
                var toneFrequency =
                    amplitude <= Epsilon
                        ? baseFrequency
                        : Math.Sqrt(
                            2.0 *
                            Math.Max(
                                0.0,
                                (requestedArc *
                                 requestedArc) -
                                1.0)) /
                          amplitude;
                var frequency = Math.Max(
                    baseFrequency,
                    toneFrequency);
                frequency *=
                    1.0 +
                    (options.WavePeriodVariation *
                     (toneValue - 0.5));
                if (options.WaveFrequencyVariation > Epsilon)
                {
                    var span = Math.Max(
                        maximumX - minimumX,
                        Math.Max(0.5, spacing));
                    var carrierX =
                        xValues[column] -
                        minimumX;
                    frequency *=
                        1.0 +
                        (options.WaveFrequencyVariation *
                         ((0.6 *
                           Math.Sin(
                               (2.0 *
                                Math.PI *
                                carrierX /
                                (span * 0.71)) +
                               (phaseOffset * 0.37))) +
                          (0.4 *
                           Math.Sin(
                               (2.0 *
                                Math.PI *
                                carrierX /
                                (span * 0.29)) +
                               (phaseOffset * 0.83)))));
                }
                frequency = Math.Clamp(
                    frequency,
                    baseFrequency * 0.5,
                    maximumFrequency);
                frequencies[column] = frequency;
                phases[column] =
                    column == 0
                        ? phaseOffset
                        : phases[column - 1] +
                          (0.5 *
                           (previousFrequency +
                            frequency) *
                           (xValues[column] -
                            xValues[column - 1]));
                previousFrequency = frequency;
            }

            var runStart = -1;
            for (var column = 0;
                 column <= xValues.Count;
                 column++)
            {
                var keep =
                    column < xValues.Count &&
                    visible[column];
                if (keep)
                {
                    if (runStart < 0)
                    {
                        runStart = column;
                    }
                    continue;
                }
                if (runStart >= 0)
                {
                    AddRun(
                        rows,
                        rowIndex,
                        rowY,
                        runStart,
                        column,
                        minimumLength,
                        xValues,
                        phases,
                        amplitude,
                        minimumX,
                        cosine,
                        sine,
                        options);
                    runStart = -1;
                }
            }
        }

        var marks = rows
            .Select(row => row.Points)
            .ToArray();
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
        return new CmykWaveResult(
            channel,
            rows,
            marks,
            new CmykWaveStats(
                StyleName,
                rowYs.Count,
                sampleCount,
                marks.Length,
                points,
                drawLength,
                Policy,
                false));
    }

    private static void AddRun(
        List<CmykWaveRow> rows,
        int rowIndex,
        double rowY,
        int start,
        int end,
        double minimumLength,
        IReadOnlyList<double> xValues,
        IReadOnlyList<double> phases,
        double amplitude,
        double minimumX,
        double cosine,
        double sine,
        CmykWaveOptions options)
    {
        if (end - start < 2 ||
            xValues[end - 1] - xValues[start] <
            minimumLength)
        {
            return;
        }
        var points = new Point2[end - start];
        for (var index = start;
             index < end;
             index++)
        {
            var localY =
                rowY +
                (amplitude *
                 Math.Sin(phases[index]));
            points[index - start] = new Point2(
                (xValues[index] * cosine) -
                (localY * sine),
                (xValues[index] * sine) +
                (localY * cosine));
        }
        rows.Add(
            new CmykWaveRow(
                rowIndex,
                points,
                new Point2(
                    (minimumX * cosine) -
                    (rowY * sine),
                    (minimumX * sine) +
                    (rowY * cosine)),
                null,
                Policy,
                options.WavePeriodPitches,
                options.WavePeriodVariation,
                options.WaveDepthIntensity));
    }

    private static List<double> BuildRows(
        double minimumY,
        double maximumY,
        double spacing)
    {
        var rows = new List<double>();
        for (var y = minimumY + (spacing * 0.5);
             y <= maximumY + Epsilon;
             y += spacing)
        {
            rows.Add(y);
        }
        return rows;
    }

    private static List<double> BuildSamples(
        double minimumX,
        double maximumX,
        double step)
    {
        var samples = new List<double>();
        for (var x = minimumX;
             x <= maximumX + Epsilon;
             x += step)
        {
            samples.Add(Math.Min(x, maximumX));
        }
        if (samples.Count == 0 ||
            samples[^1] < maximumX - Epsilon)
        {
            samples.Add(maximumX);
        }
        return samples;
    }
}
