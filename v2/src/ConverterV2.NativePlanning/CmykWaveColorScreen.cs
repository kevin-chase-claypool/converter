using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

public static class CmykWaveColorScreen
{
    public const string StyleName = "waves_color";
    public const double TrackClearanceAllowanceMm = 0.05;
    public const double AmplitudeFraction = 0.44;
    public const double MaximumToneFrequencyRadPerMm = 5.5;
    public const int MaximumRows = 100_000;
    public const int MaximumSamples = 2_000_000;

    private const double Epsilon = 1e-9;
    private const double GoldenRatioFraction = 0.6180339887498949;
    private const double AvailableExcursionFraction = 0.48;
    private const string Policy =
        "continuous_tone_frequency_sine_rows";
    private const double ReferencePenRatio = 0.19;
    private const double MinimumCalibratedAmplitudeRatio = 0.06;
    private const double MaximumCalibratedAmplitudeRatio = 0.44;
    private const double InkCoverageFloor = 0.06;
    private const double LocalDetailContrast = 1.4;
    private const double DetailProbeFraction = 0.32;
    private const double SceneDetailInfluence = 0.55;

    private static readonly double[] ReferenceFrequencyPitch =
    [
        3.14,
        5.00,
        7.50,
        10.00,
        12.50,
        15.00,
        20.00,
        25.00,
        30.00,
        35.00,
        40.00,
        50.00
    ];

    private static readonly double[] ReferenceAmplitudeRatios =
    [
        0.06,
        0.10,
        0.15,
        0.25,
        0.35,
        0.44
    ];

    private static readonly double[][]
        ReferenceCoverageByAmplitude =
        [
            [0.188, 0.188, 0.190, 0.196, 0.203, 0.211, 0.232, 0.247, 0.259, 0.269, 0.274, 0.281],
            [0.188, 0.192, 0.202, 0.217, 0.235, 0.255, 0.290, 0.315, 0.332, 0.344, 0.352, 0.360],
            [0.191, 0.202, 0.226, 0.256, 0.286, 0.315, 0.371, 0.408, 0.431, 0.446, 0.455, 0.465],
            [0.202, 0.236, 0.288, 0.341, 0.396, 0.447, 0.534, 0.592, 0.625, 0.645, 0.654, 0.664],
            [0.222, 0.279, 0.356, 0.434, 0.506, 0.578, 0.709, 0.780, 0.821, 0.843, 0.853, 0.864],
            [0.238, 0.310, 0.412, 0.504, 0.596, 0.699, 0.847, 0.928, 0.968, 0.989, 0.995, 1.000]
        ];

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
        var rowStride = channel == CmykChannel.Cyan
            ? 2
            : 1;
        var rowSpacing = spacing * rowStride;
        var clearance = Math.Max(
            TrackClearanceAllowanceMm,
            CmykWaveScreen.Clearance(options));
        var effectivePenDiameter = Math.Max(
            Epsilon,
            clearance *
            (options.PenDiameterMm /
             Math.Max(
                 options.PenDiameterMm +
                 TrackClearanceAllowanceMm,
                 Epsilon)));
        var amplitudeScale = Math.Clamp(
            options.DotScale,
            0.05,
            1.3) *
            Math.Clamp(
                options.WaveDepthIntensity,
                0.25,
                1.5);
        var effectiveScale = Math.Max(
            Epsilon,
            options.PenDiameterMm /
            effectivePenDiameter);
        var maximumFrequency =
            MaximumToneFrequencyRadPerMm *
            effectiveScale;
        var wavelength =
            spacing *
            Math.Max(0.5, options.WavePeriodPitches);
        var baseFrequency =
            2.0 *
            Math.PI /
            wavelength;
        var maximumPaperFrequency =
            MaximumToneFrequencyRadPerMm;
        var sampleStep = Math.Clamp(
            2.0 *
            Math.PI /
            (maximumPaperFrequency * 6.0) /
            effectiveScale,
            0.18 / effectiveScale,
            0.28 / effectiveScale);
        var rowYs = BuildRows(
            minimumY,
            maximumY,
            rowSpacing);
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
        var sceneDepth = prepared.Depth.ToArray();
        var paperMask = prepared.PaperMask.Span;
        var phaseOffset =
            2.0 *
            Math.PI *
            CmykWaveMath.FractionalPart(
                options.Seed *
                GoldenRatioFraction);
        var sharedCarrierPhases =
            CmykWaveScreen.CommonWavePhases(
                xValues,
                minimumX,
                maximumX,
                wavelength,
                options.WaveFrequencyVariation,
                options.Seed);
        var penRatio = effectivePenDiameter /
            Math.Max(spacing, Epsilon);
        var penScale = Math.Pow(
            penRatio / ReferencePenRatio,
            2.0 / 3.0);
        var rowCoverageFloor = effectivePenDiameter /
            Math.Max(rowSpacing, Epsilon);
        var floorCompensation = SolveCoverageGain(
            tone,
            geometry,
            paperMask,
            options,
            rowCoverageFloor,
            out var channelMeanTone);
        var normalizedMeanTone = channelMeanTone <= penRatio
            ? 0.0
            : (channelMeanTone - penRatio) /
              Math.Max(1.0 - penRatio, 1e-4);
        var clearanceAmplitudeRatio = Math.Max(
            0.0,
            spacing - clearance) *
            AvailableExcursionFraction /
            Math.Max(spacing, Epsilon);
        var maximumAmplitudeRatio = Math.Min(
            clearanceAmplitudeRatio,
            Math.Min(
                AmplitudeFraction * amplitudeScale,
                (MinimumCalibratedAmplitudeRatio +
                 ((MaximumCalibratedAmplitudeRatio -
                   MinimumCalibratedAmplitudeRatio) *
                  Math.Sqrt(normalizedMeanTone))) *
                Math.Max(amplitudeScale, 0.05)));
        var maximumAmplitude = spacing * maximumAmplitudeRatio;
        var densityGain = Math.Max(
            0.1,
            options.FidelityDensityGain *
            floorCompensation);
        var minimumLength =
            Math.Max(0.0, options.MinimumLengthMm);
        var rows = new List<CmykWaveRow>();
        var phases = new double[xValues.Count];
        var visible = new bool[xValues.Count];
        var insideSamples = new bool[xValues.Count];
        var amplitudes = new double[xValues.Count];
        var sampledTones = new double[xValues.Count];
        var sampledDepths = new double[xValues.Count];
        for (var rowIndex = 0;
             rowIndex < rowYs.Count;
             rowIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rowY = rowYs[rowIndex];
            var visibleCount = 0;
            var maskedCount = 0;
            var insideCount = 0;
            var toneSum = 0.0;
            var depthSum = 0.0;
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
                insideSamples[column] = inside;
                if (keep)
                {
                    maskedCount++;
                }
                sampledTones[column] =
                    CmykWaveMath.SampleTone(
                        tone,
                        geometry,
                        worldX,
                        worldY);
                sampledDepths[column] =
                    CmykWaveMath.SampleTone(
                        sceneDepth,
                        geometry,
                        worldX,
                        worldY);
                if (inside)
                {
                    toneSum += sampledTones[column];
                    depthSum += sampledDepths[column];
                    insideCount++;
                }
            }
            if (maskedCount == 0 || insideCount == 0)
            {
                continue;
            }
            var meanTone = toneSum / insideCount;
            var meanDepth = depthSum / insideCount;
            visibleCount = 0;
            var adjustedSum = 0.0;
            for (var column = 0;
                 column < xValues.Count;
                 column++)
            {
                if (!insideSamples[column])
                {
                    sampledTones[column] = 0.0;
                    continue;
                }
                var rawTone =
                    sampledTones[column];
                var coverageTone = rawTone;
                var detailTone =
                    rawTone;
                var detailDeviation =
                    Math.Abs(
                        rawTone - meanTone);
                var depthTone =
                    sampledDepths[column];
                var depthDeviation =
                    Math.Abs(
                        depthTone - meanDepth);
                for (var probe = -1;
                     probe <= 1;
                     probe += 2)
                {
                    var probeY =
                        rowY +
                        (probe *
                         DetailProbeFraction *
                         rowSpacing);
                    var probeWorldX =
                        (xValues[column] * cosine) -
                        (probeY * sine);
                    var probeWorldY =
                        (xValues[column] * sine) +
                        (probeY * cosine);
                    if (probeWorldX < left - Epsilon ||
                        probeWorldX > right + Epsilon ||
                        probeWorldY < top - Epsilon ||
                        probeWorldY > bottom + Epsilon)
                    {
                        continue;
                    }
                    var candidate =
                        CmykWaveMath.SampleTone(
                            tone,
                            geometry,
                            probeWorldX,
                            probeWorldY);
                    if (candidate > coverageTone)
                    {
                        coverageTone = candidate;
                    }
                    var candidateDepth =
                        CmykWaveMath.SampleTone(
                            sceneDepth,
                            geometry,
                            probeWorldX,
                            probeWorldY);
                    var deviation =
                        Math.Abs(
                            candidate - meanTone);
                    if (deviation > detailDeviation)
                    {
                        detailDeviation = deviation;
                        detailTone = candidate;
                    }
                    var candidateDepthDeviation =
                        Math.Abs(
                            candidateDepth - meanDepth);
                    if (candidateDepthDeviation >
                        depthDeviation)
                    {
                        depthDeviation =
                            candidateDepthDeviation;
                        depthTone = candidateDepth;
                    }
                }
                sampledTones[column] = Math.Clamp(
                    meanTone +
                    ((detailTone -
                      meanTone) *
                     LocalDetailContrast) +
                    ((depthTone -
                      meanDepth) *
                     SceneDetailInfluence),
                    0.0,
                    1.0);
                if (visible[column] &&
                    coverageTone >= InkCoverageFloor)
                {
                    visibleCount++;
                }
                else
                {
                    visible[column] = false;
                }
                adjustedSum += sampledTones[column];
            }
            if (visibleCount == 0)
            {
                continue;
            }
            var targetMean = Math.Min(
                1.0,
                meanTone);
            var adjustedMean =
                adjustedSum / insideCount;
            var toneScale = adjustedMean > Epsilon
                ? targetMean / adjustedMean
                : 0.0;
            for (var column = 0;
                 column < xValues.Count;
                 column++)
            {
                if (insideSamples[column])
                {
                    sampledTones[column] *= toneScale;
                }
            }
            var previousExtraFrequency = 0.0;
            for (var column = 0;
                 column < xValues.Count;
                 column++)
            {
                var toneValue = Math.Clamp(
                    sampledTones[column] *
                    densityGain,
                    0.0,
                    1.0);
                var toneFrequency =
                    CalibratedToneFrequencyPitch(
                        toneValue,
                        penRatio,
                        penScale,
                        maximumAmplitudeRatio) /
                    Math.Max(rowSpacing, Epsilon);
                var frequency = Math.Max(
                    baseFrequency,
                    toneFrequency);
                amplitudes[column] = maximumAmplitude;
                frequency *=
                    1.0 +
                    (options.WavePeriodVariation *
                     (toneValue - 0.5));
                frequency = Math.Clamp(
                    frequency,
                    baseFrequency * 0.5,
                    maximumFrequency);
                var extraFrequency =
                    frequency -
                    baseFrequency;
                var sharedPhaseDelta =
                    column == 0
                        ? sharedCarrierPhases[column]
                        : sharedCarrierPhases[column] -
                          sharedCarrierPhases[column - 1];
                phases[column] =
                    column == 0
                        ? phaseOffset +
                          sharedCarrierPhases[column]
                        : phases[column - 1] +
                          sharedPhaseDelta +
                          (0.5 *
                           (previousExtraFrequency +
                            extraFrequency) *
                           (xValues[column] -
                            xValues[column - 1]));
                previousExtraFrequency = extraFrequency;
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
        IReadOnlyList<double> phases,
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
                (amplitudes[index] *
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

    private static double CalibratedToneFrequencyPitch(
        double tone,
        double penRatio,
        double penScale,
        double maximumAmplitudeRatio)
    {
        tone = Math.Clamp(
            tone,
            0.0,
            1.0);
        penRatio = Math.Clamp(
            penRatio,
            1e-4,
            0.95);
        var normalized = tone <= penRatio
            ? 0.0
            : (tone - penRatio) /
              Math.Max(1.0 - penRatio, 1e-4);
        var amplitudeRatio = Math.Min(
            0.48,
            maximumAmplitudeRatio);
        var targetCoverage =
            ReferencePenRatio +
            (normalized *
             (1.0 - ReferencePenRatio));
        var upperAmplitude = 1;
        while (upperAmplitude <
                   ReferenceAmplitudeRatios.Length - 1 &&
               ReferenceAmplitudeRatios[upperAmplitude] <
                   amplitudeRatio)
        {
            upperAmplitude++;
        }
        var lowerAmplitude = Math.Max(0, upperAmplitude - 1);
        var amplitudeSpan =
            ReferenceAmplitudeRatios[upperAmplitude] -
            ReferenceAmplitudeRatios[lowerAmplitude];
        var amplitudeFraction = amplitudeSpan > Epsilon
            ? Math.Clamp(
                (amplitudeRatio -
                 ReferenceAmplitudeRatios[lowerAmplitude]) /
                amplitudeSpan,
                0.0,
                1.0)
            : 0.0;
        Span<double> coverage =
            stackalloc double[
                ReferenceFrequencyPitch.Length];
        for (var frequencyIndex = 0;
             frequencyIndex < coverage.Length;
             frequencyIndex++)
        {
            coverage[frequencyIndex] =
                ReferenceCoverageByAmplitude[lowerAmplitude][frequencyIndex] +
                ((ReferenceCoverageByAmplitude[upperAmplitude][frequencyIndex] -
                  ReferenceCoverageByAmplitude[lowerAmplitude][frequencyIndex]) *
                 amplitudeFraction);
        }
        var upperFrequency = 1;
        while (upperFrequency < coverage.Length - 1 &&
               coverage[upperFrequency] < targetCoverage)
        {
            upperFrequency++;
        }
        var lowerFrequency = Math.Max(0, upperFrequency - 1);
        var coverageSpan =
            coverage[upperFrequency] -
            coverage[lowerFrequency];
        var coverageFraction = coverageSpan > Epsilon
            ? Math.Clamp(
                (targetCoverage - coverage[lowerFrequency]) /
                coverageSpan,
                0.0,
                1.0)
            : 0.0;
        var referenceFrequencyPitch =
            ReferenceFrequencyPitch[lowerFrequency] +
            ((ReferenceFrequencyPitch[upperFrequency] -
              ReferenceFrequencyPitch[lowerFrequency]) *
             coverageFraction);
        return referenceFrequencyPitch /
            Math.Max(penScale, 1e-4);
    }

    private static double SolveCoverageGain(
        IReadOnlyList<float> tone,
        CmykImageGeometry geometry,
        ReadOnlySpan<byte> paperMask,
        CmykWaveOptions options,
        double coverageFloor,
        out double targetMean)
    {
        targetMean = 0.0;
        Span<int> histogram = stackalloc int[256];
        var centreX =
            geometry.OffsetXmm +
            (geometry.WidthMm / 2.0);
        var centreY =
            geometry.OffsetYmm +
            (geometry.HeightMm / 2.0);
        var count = 0;
        var total = 0.0;
        for (var index = 0; index < tone.Count; index++)
        {
            if (options.RespectPaperMask &&
                paperMask[index] >= 0.5)
            {
                continue;
            }
            if (options.ClipRadiusMm is { } clipRadius)
            {
                var column =
                    index % geometry.PixelWidth;
                var row =
                    index / geometry.PixelWidth;
                var pixelX =
                    geometry.OffsetXmm +
                    (((column + 0.5) /
                      geometry.PixelWidth) *
                     geometry.WidthMm);
                var pixelY =
                    geometry.OffsetYmm +
                    (((row + 0.5) /
                      geometry.PixelHeight) *
                     geometry.HeightMm);
                var dx =
                    ((pixelX - centreX) *
                     options.ArtworkScale) +
                    options.PlacementOffsetXmm;
                var dy =
                    ((pixelY - centreY) *
                     options.ArtworkScale) +
                    options.PlacementOffsetYmm;
                if ((dx * dx) + (dy * dy) >
                    (clipRadius * clipRadius) +
                    Epsilon)
                {
                    continue;
                }
            }
            var value = Math.Clamp(tone[index], 0.0f, 1.0f);
            histogram[(int)((value * 255.0f) + 0.5f)]++;
            total += value;
            count++;
        }
        if (count == 0)
        {
            return 1.0;
        }
        var target = total / count;
        targetMean = target;
        coverageFloor = Math.Clamp(coverageFloor, 0.0, 1.0);
        if (target <= coverageFloor + Epsilon)
        {
            return 0.0;
        }
        var low = 0.0;
        var high = 1.0;
        for (var iteration = 0; iteration < 24; iteration++)
        {
            var middle = 0.5 * (low + high);
            var output = 0.0;
            for (var bin = 0;
                 bin < histogram.Length;
                 bin++)
            {
                if (histogram[bin] == 0)
                {
                    continue;
                }
                var value = bin / 255.0;
                output += histogram[bin] *
                    Math.Max(
                        coverageFloor,
                        middle * value);
            }
            if (output / count < target)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }
        return 0.5 * (low + high);
    }
}
