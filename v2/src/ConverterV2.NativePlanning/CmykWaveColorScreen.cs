using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

public static class CmykWaveColorScreen
{
    public const string StyleName = "waves_color";
    public const double MinimumTone = 0.005;
    public const double TrackClearanceAllowanceMm = 0.05;
    // Includes the sine arc length and round-tip overlap at the default
    // 0.95 mm pen / 1 mm parallel-track lattice.
    public const double RowCoverageScale = 1.10;
    public const int DitherSize = 8;
    public const int MaximumRows = 100_000;
    public const int MaximumSamples = 2_000_000;

    private const double Epsilon = 1e-9;
    private const string Policy = "color_area_sine_rows";

    private static readonly double[,] BayerThresholds =
        BuildBayerThresholds();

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
                "Color-matched sine rows require WavesColor.");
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
            CmykWaveColorScreen.TrackClearanceAllowanceMm,
            CmykWaveScreen.Clearance(options));
        var trackCount = Math.Max(
            1,
            (int)Math.Round(
                spacing / clearance,
                MidpointRounding.AwayFromZero));
        var trackPitch = spacing / trackCount;
        var effectivePenDiameter = Math.Max(
            0.0,
            clearance -
            TrackClearanceAllowanceMm);
        var rowCoverage = Math.Clamp(
            RowCoverageScale *
            effectivePenDiameter /
            trackPitch,
            0.05,
            16.0);
        var amplitudeMaximum =
            spacing *
            0.5 *
            Math.Max(0.05, options.DotScale);
        var wavelength =
            spacing *
            Math.Max(0.5, options.WavePeriodPitches);
        var radiansPerMillimetre =
            2.0 *
            Math.PI /
            wavelength;
        var maximumFrequencyScale =
            1.0 +
            options.WaveFrequencyVariation +
            (0.5 * options.WavePeriodVariation);
        var curvature =
            amplitudeMaximum *
            Math.Pow(
                radiansPerMillimetre *
                maximumFrequencyScale,
                2.0);
        var toleranceStep =
            Math.Sqrt(
                (8.0 *
                 Math.Max(
                     0.001,
                     options.PathToleranceMm)) /
                Math.Max(curvature, Epsilon));
        var sampleStep = Math.Max(
            0.05,
            Math.Min(
                0.8,
                Math.Min(
                    trackPitch * 0.5,
                    toleranceStep)));

        var rowYs = BuildRows(
            minimumY,
            maximumY,
            trackPitch);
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
        var channelDepth =
            options.DepthSource ==
            CmykWaveDepthSource.ChannelTone;
        var depthSum = new double[xValues.Count];
        var depth = prepared.Depth.Span;
        for (var rowIndex = 0;
             rowIndex < rowYs.Count;
             rowIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rowY = rowYs[rowIndex];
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
                depthSum[column] +=
                    channelDepth
                        ? CmykWaveMath.SampleTone(
                            tone,
                            geometry,
                            worldX,
                            worldY)
                        : SampleDepth(
                            depth,
                            geometry,
                            worldX,
                            worldY);
            }
        }
        var sharedTone = new double[xValues.Count];
        for (var column = 0;
             column < xValues.Count;
             column++)
        {
            sharedTone[column] = Math.Clamp(
                (depthSum[column] / rowYs.Count) *
                Math.Max(0.0, options.WaveDepthIntensity),
                0.0,
                1.0);
        }

        var phases = BuildPhases(
            xValues,
            minimumX,
            maximumX,
            wavelength,
            options,
            sharedTone);
        var amplitudes = new double[xValues.Count];
        for (var column = 0;
             column < xValues.Count;
             column++)
        {
            amplitudes[column] =
                amplitudeMaximum *
                sharedTone[column] *
                Math.Sin(phases[column]);
        }

        var paperMask = prepared.PaperMask.Span;
        // A retained segment must contain at least one complete carrier
        // wavelength; shorter fragments read as stipple rather than sine
        // linework to the operator.
        var cellWidth = Math.Max(
            wavelength,
            Math.Clamp(
                spacing * 0.75,
                0.8,
                1.6));
        var cellCount = Math.Max(
            1,
            (int)Math.Ceiling(
                (maximumX - minimumX) /
                cellWidth));
        var densityGain = Math.Max(
            0.1,
            options.FidelityDensityGain);
        var seedCell =
            (int)(
                ((options.Seed %
                  (DitherSize * DitherSize)) +
                 (DitherSize * DitherSize)) %
                (DitherSize * DitherSize));
        var rowShift = seedCell / DitherSize;
        var cellShift = seedCell % DitherSize;
        var minimumLength =
            Math.Max(0.0, options.MinimumLengthMm);
        var rows = new List<CmykWaveRow>();
        for (var rowIndex = 0;
             rowIndex < rowYs.Count;
             rowIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rowY = rowYs[rowIndex];
            var toneSamples = new double[xValues.Count];
            var cellTone = new double[cellCount];
            var cellSamples = new int[cellCount];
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
                var value = CmykWaveMath.SampleTone(
                    tone,
                    geometry,
                    worldX,
                    worldY);
                if (options.RespectPaperMask &&
                    CmykWaveMath.SampleMask(
                        paperMask,
                        geometry,
                        worldX,
                        worldY) >= 0.5)
                {
                    value = 0.0;
                }
                toneSamples[column] = value;
                var cellIndex = Math.Clamp(
                    (int)((xValues[column] - minimumX) /
                          cellWidth),
                    0,
                    cellCount - 1);
                cellTone[cellIndex] += value;
                cellSamples[cellIndex]++;
            }

            var visibleCells = new bool[cellCount];
            for (var cellIndex = 0;
                 cellIndex < cellCount;
                 cellIndex++)
            {
                if (cellSamples[cellIndex] == 0)
                {
                    continue;
                }
                var targetTone =
                    cellTone[cellIndex] /
                    cellSamples[cellIndex];
                if (targetTone < MinimumTone)
                {
                    continue;
                }
                var probability = Math.Clamp(
                    densityGain *
                    targetTone /
                    rowCoverage,
                    0.0,
                    1.0);
                visibleCells[cellIndex] =
                    BayerThresholds[
                        (rowIndex + rowShift) % DitherSize,
                        (cellIndex + cellShift) % DitherSize] <
                    probability;
            }

            var runStart = -1;
            for (var column = 0;
                 column <= xValues.Count;
                 column++)
            {
                var visible = false;
                if (column < xValues.Count &&
                    toneSamples[column] >= MinimumTone)
                {
                    var cellIndex = Math.Clamp(
                        (int)((xValues[column] - minimumX) /
                              cellWidth),
                        0,
                        cellCount - 1);
                    visible = visibleCells[cellIndex];
                }
                if (visible)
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
                        amplitudes,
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
        IReadOnlyList<double> amplitudes,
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
                amplitudes[index];
            points[index - start] = new Point2(
                (xValues[index] * cosine) -
                (localY * sine),
                (xValues[index] * sine) +
                (localY * cosine));
        }
        var baselineY = rowY;
        rows.Add(
            new CmykWaveRow(
                rowIndex,
                points,
                new Point2(
                    (minimumX * cosine) -
                    (baselineY * sine),
                    (minimumX * sine) +
                    (baselineY * cosine)),
                null,
                Policy,
                options.WavePeriodPitches,
                options.WavePeriodVariation,
                options.WaveDepthIntensity));
    }

    private static double[] BuildPhases(
        IReadOnlyList<double> xValues,
        double minimumX,
        double maximumX,
        double wavelength,
        CmykWaveOptions options,
        IReadOnlyList<double> sharedTone)
    {
        var span = Math.Max(
            maximumX - minimumX,
            wavelength);
        var phaseOffset =
            2.0 *
            Math.PI *
            CmykWaveMath.FractionalPart(
                options.Seed *
                0.6180339887498949);
        var shortPhaseOffset =
            2.0 *
            Math.PI *
            CmykWaveMath.FractionalPart(
                (options.Seed *
                 0.4142135623730950) +
                0.31);
        var radiansPerMillimetre =
            2.0 *
            Math.PI /
            wavelength;
        var frequencyScales = new double[xValues.Count];
        for (var index = 0;
             index < xValues.Count;
             index++)
        {
            var x = xValues[index] - minimumX;
            var commonVariation =
                options.WaveFrequencyVariation *
                ((0.6 *
                  Math.Sin(
                      (2.0 *
                       Math.PI *
                       x /
                       Math.Max(
                           span * 0.71,
                           wavelength * 5.0)) +
                      (phaseOffset * 0.37))) +
                 (0.4 *
                  Math.Sin(
                      (2.0 *
                       Math.PI *
                       x /
                       Math.Max(
                           span * 0.29,
                           wavelength * 2.2)) +
                      (shortPhaseOffset * 0.83))));
            frequencyScales[index] = Math.Max(
                0.5,
                1.0 +
                commonVariation +
                (options.WavePeriodVariation *
                 (sharedTone[index] - 0.5)));
        }
        var phases = new double[xValues.Count];
        for (var index = 1;
             index < xValues.Count;
             index++)
        {
            var deltaX =
                xValues[index] -
                xValues[index - 1];
            phases[index] =
                phases[index - 1] +
                (radiansPerMillimetre *
                 0.5 *
                 (frequencyScales[index - 1] +
                  frequencyScales[index]) *
                 deltaX);
        }
        return phases;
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

    private static double SampleDepth(
        ReadOnlySpan<float> depth,
        CmykImageGeometry geometry,
        double x,
        double y)
    {
        var right = geometry.OffsetXmm + geometry.WidthMm;
        var bottom = geometry.OffsetYmm + geometry.HeightMm;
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
        return depth[(row * geometry.PixelWidth) + column];
    }

    private static double[,] BuildBayerThresholds()
    {
        var matrix = new double[1, 1];
        var size = 1;
        while (size < DitherSize)
        {
            var expanded = new double[size * 2, size * 2];
            for (var row = 0;
                 row < size;
                 row++)
            {
                for (var column = 0;
                     column < size;
                     column++)
                {
                    var value = matrix[row, column] * 4.0;
                    expanded[row, column] = value;
                    expanded[row, column + size] = value + 2.0;
                    expanded[row + size, column] = value + 3.0;
                    expanded[row + size, column + size] =
                        value + 1.0;
                }
            }
            matrix = expanded;
            size *= 2;
        }
        var thresholds = new double[DitherSize, DitherSize];
        for (var row = 0;
             row < DitherSize;
             row++)
        {
            for (var column = 0;
                 column < DitherSize;
                 column++)
            {
                thresholds[row, column] =
                    (matrix[row, column] + 0.5) /
                    (DitherSize * DitherSize);
            }
        }
        return thresholds;
    }
}
