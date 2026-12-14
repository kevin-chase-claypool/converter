namespace ConverterV2.NativePlanning;

internal static class CmykWaveMath
{
    public const double InkFloor = 0.06;
    public const int DepthRowWindow = 7;
    public const double DepthAlongSmoothingPitches = 1.5;
    public const double CoverageAlongSmoothingPitches = 2.5;
    public const int CoverageRowWindow = 3;
    public const double FrequencyVariation = 0.18;
    public const double FixedFrequencyToneGain = 0.32;
    public const double FixedRowPhaseWindowWavelengths = 2.0;
    public const double FixedRowPhaseLimitRadians = 0.9;
    public const double ClearanceSafetyMarginMm = 0.02;
    public const double AnalyticClearanceMarginMm = 0.001;
    public const double FidelityMinEdgeGapMm = 0.0;
    public const double FidelityTightCenterlineClearanceMm = 0.0;
    public const double FidelityMaxDensity = 0.72;
    public const double FidelityTightLatticeGapMm = 0.05;
    public const double FidelityChannelDutyFullRatio = 0.30;
    public const double NestedPitchSafetyFactor = 1.05;
    public const double DepthIntensityHeadroom = 0.02;
    public const double FidelityLineCoverageScale = 0.88;
    public const double FidelityCellPitches = 0.75;
    public const double FidelityMinCellMm = 0.8;
    public const double FidelityMaxCellMm = 1.6;
    public const int FidelityCellSmoothingCells = 8;
    public const int FidelityBridgeCells = 1;
    public const double FidelityBridgeMinCoverage = 0.65;
    public const double FidelityContrastGain = 4.0;
    public const double FidelityContrastEdgeThreshold = 0.025;
    public const double FidelityContrastContinuityThreshold = 0.38;
    public const int FidelityClearanceBoundaryTrimSegments = 3;
    public const double FidelityCarrierScale = 1.08;
    public const double AmplitudeFraction = 0.25;

    public static double FixedWaveMinimumPitchMm(
        double clearanceMm,
        bool tightLattice)
    {
        var clearance = Math.Max(0.0, clearanceMm);
        if (tightLattice)
        {
            return clearance;
        }
        return
            (clearance + ClearanceSafetyMarginMm) *
            NestedPitchSafetyFactor;
    }

    public static double FractionalPart(double value)
    {
        var result = value % 1.0;
        return result < 0.0 ? result + 1.0 : result;
    }

    public static double SampleTone(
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

    public static double SampleMask(
        ReadOnlySpan<byte> mask,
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
        return mask[(row * geometry.PixelWidth) + column];
    }

    public static double Percentile(
        IReadOnlyList<float> values,
        double percentile)
    {
        if (values.Count == 0)
        {
            return 0.0;
        }
        var sorted = values.ToArray();
        Array.Sort(sorted);
        var position =
            (sorted.Length - 1) *
            Math.Clamp(percentile, 0.0, 100.0) /
            100.0;
        var lower = (int)Math.Floor(position);
        var upper = Math.Min(
            lower + 1,
            sorted.Length - 1);
        var fraction = position - lower;
        return
            (sorted[lower] * (1.0 - fraction)) +
            (sorted[upper] * fraction);
    }

    public static double Median(IReadOnlyList<double> values)
    {
        if (values.Count == 0)
        {
            return 0.5;
        }
        var ordered = values.ToArray();
        Array.Sort(ordered);
        var middle = ordered.Length / 2;
        return ordered.Length % 2 == 1
            ? ordered[middle]
            : 0.5 * (ordered[middle - 1] + ordered[middle]);
    }

    public static double[] SmoothToneRow(
        IReadOnlyList<double> values,
        int radius)
    {
        if (radius <= 0 || values.Count < 3)
        {
            return values.ToArray();
        }
        var prefix = new double[values.Count + 1];
        for (var index = 0;
             index < values.Count;
             index++)
        {
            prefix[index + 1] =
                prefix[index] + values[index];
        }
        var smoothed = new double[values.Count];
        var last = values.Count - 1;
        for (var index = 0;
             index < values.Count;
             index++)
        {
            var low = Math.Max(0, index - radius);
            var high = Math.Min(last, index + radius);
            smoothed[index] =
                (prefix[high + 1] - prefix[low]) /
                Math.Max(high - low + 1, 1);
        }
        return smoothed;
    }

    public static double[][] SmoothToneRows(
        IReadOnlyList<double[]> rows,
        int alongRadius,
        int rowWindow)
    {
        if (rows.Count == 0)
        {
            return [];
        }
        var horizontallySmoothed = rows
            .Select(row => SmoothToneRow(row, alongRadius))
            .ToArray();
        var window = Math.Min(
            Math.Max(1, rowWindow),
            horizontallySmoothed.Length);
        if (window <= 1)
        {
            return horizontallySmoothed;
        }
        var smoothed =
            new double[horizontallySmoothed.Length][];
        for (var rowIndex = 0;
             rowIndex < horizontallySmoothed.Length;
             rowIndex++)
        {
            var low = Math.Min(
                Math.Max(0, rowIndex - (window / 2)),
                horizontallySmoothed.Length - window);
            var row = new double[horizontallySmoothed[rowIndex].Length];
            for (var column = 0;
                 column < row.Length;
                 column++)
            {
                var sum = 0.0;
                for (var index = low;
                     index < low + window;
                     index++)
                {
                    sum += horizontallySmoothed[index][column];
                }
                row[column] = sum / window;
            }
            smoothed[rowIndex] = row;
        }
        return smoothed;
    }

    public static double[][] ZeroBlankToneRows(
        IReadOnlyList<double[]> rows,
        IReadOnlyList<bool[]>? blankRows)
    {
        if (blankRows is null || blankRows.Count == 0)
        {
            return rows.Select(row => row.ToArray()).ToArray();
        }
        var result = new double[rows.Count][];
        for (var rowIndex = 0;
             rowIndex < rows.Count;
             rowIndex++)
        {
            var source = rows[rowIndex];
            var blank = blankRows[rowIndex];
            var row = new double[source.Length];
            for (var column = 0;
                 column < source.Length;
                 column++)
            {
                row[column] =
                    blank[column] ? 0.0 : source[column];
            }
            result[rowIndex] = row;
        }
        return result;
    }

    public static double[][] DirectionalToneContrast(
        IReadOnlyList<double[]> rows)
    {
        var result = new double[rows.Count][];
        for (var rowIndex = 0;
             rowIndex < rows.Count;
             rowIndex++)
        {
            var row = rows[rowIndex];
            var contrast = new double[row.Length];
            for (var index = 0;
                 index < row.Length;
                 index++)
            {
                var maximum = 0.0;
                if (index > 0)
                {
                    maximum = Math.Max(
                        maximum,
                        Math.Abs(row[index] - row[index - 1]));
                }
                if (index + 1 < row.Length)
                {
                    maximum = Math.Max(
                        maximum,
                        Math.Abs(row[index] - row[index + 1]));
                }
                contrast[index] = Math.Min(1.0, maximum);
            }
            result[rowIndex] = contrast;
        }
        return result;
    }

    public static double[][] WindowedToneContrast(
        IReadOnlyList<double[]> rows,
        IReadOnlyList<double> xValues,
        IReadOnlyList<double> rowYs,
        double minimumX,
        double maximumX,
        double cosine,
        double sine,
        double sourceStepMm,
        Func<double, double, double> sampler)
    {
        var sourceStep = Math.Max(0.0, sourceStepMm);
        if (sourceStep <= 1e-9)
        {
            return DirectionalToneContrast(rows);
        }
        var result = new double[rowYs.Count][];
        for (var rowIndex = 0;
             rowIndex < rowYs.Count;
             rowIndex++)
        {
            var y = rowYs[rowIndex];
            var contrast = new double[xValues.Count];
            for (var column = 0;
                 column < xValues.Count;
                 column++)
            {
                var x = xValues[column];
                var center = rows[rowIndex][column];
                var leftX = Math.Max(
                    minimumX,
                    x - sourceStep);
                var rightX = Math.Min(
                    maximumX,
                    x + sourceStep);
                var left = sampler(
                    (leftX * cosine) - (y * sine),
                    (leftX * sine) + (y * cosine));
                var right = sampler(
                    (rightX * cosine) - (y * sine),
                    (rightX * sine) + (y * cosine));
                var difference =
                    Math.Max(center, Math.Max(left, right)) -
                    Math.Min(center, Math.Min(left, right));
                contrast[column] =
                    Math.Max(
                        0.0,
                        difference -
                        FidelityContrastEdgeThreshold) /
                    (1.0 -
                     FidelityContrastEdgeThreshold);
            }
            result[rowIndex] = contrast;
        }
        return result;
    }

    public static double[] BoundFixedBaselineAmplitudes(
        IReadOnlyList<double> amplitudes,
        double maximumStep)
    {
        maximumStep = Math.Max(0.0, maximumStep);
        var bounded = amplitudes
            .Select(amplitude => Math.Max(0.0, amplitude))
            .ToArray();
        for (var index = 1;
             index < bounded.Length;
             index++)
        {
            bounded[index] = Math.Max(
                bounded[index],
                bounded[index - 1] - maximumStep);
        }
        for (var index = bounded.Length - 2;
             index >= 0;
             index--)
        {
            bounded[index] = Math.Max(
                bounded[index],
                bounded[index + 1] - maximumStep);
        }
        return bounded;
    }

    public static double[] BoundVisibleFixedBaselineAmplitudes(
        IReadOnlyList<double> amplitudes,
        IReadOnlyList<bool> visible,
        double spacing,
        double clearance)
    {
        spacing = Math.Max(0.0, spacing);
        clearance = Math.Max(0.0, clearance);
        var bounded = new double[amplitudes.Count];
        var active = new List<int>();
        for (var index = 0;
             index < visible.Count;
             index++)
        {
            if (!visible[index])
            {
                continue;
            }
            bounded[index] = Math.Max(0.0, amplitudes[index]);
            active.Add(index);
        }

        void Enforce(bool forward)
        {
            var indexes = forward
                ? active
                : Enumerable.Reverse(active).ToList();
            int? previous = null;
            foreach (var index in indexes)
            {
                if (previous is { } prior)
                {
                    var rowGap = Math.Abs(index - prior);
                    var maximumStep = Math.Max(
                        0.0,
                        (rowGap * spacing) - clearance);
                    bounded[index] = Math.Max(
                        bounded[index],
                        bounded[prior] - maximumStep);
                }
                previous = index;
            }
        }
        Enforce(forward: true);
        Enforce(forward: false);
        return bounded;
    }

    public static double OrderedCellThreshold(
        long seed,
        int rowIndex,
        int cellIndex)
    {
        var value = unchecked(
            ((uint)rowIndex * 0x9E3779B1u) ^
            ((uint)cellIndex * 0x85EBCA77u) ^
            ((uint)seed * 0xC2B2AE3Du));
        var reversed = 0u;
        for (var bit = 0; bit < 32; bit++)
        {
            reversed =
                (reversed << 1) |
                (value & 1u);
            value >>= 1;
        }
        return (reversed + 0.5) / 4294967296.0;
    }

    public static double[] OrderedDensityThresholds(
        long seed,
        int rowIndex,
        int cellCount)
    {
        if (cellCount <= 0)
        {
            return [];
        }
        var thresholds = new double[cellCount];
        for (var cellIndex = 0;
             cellIndex < cellCount;
             cellIndex++)
        {
            thresholds[cellIndex] =
                OrderedCellThreshold(
                    seed,
                    rowIndex,
                    cellIndex);
        }
        var radius = Math.Min(
            FidelityCellSmoothingCells,
            Math.Max(0, (cellCount - 1) / 2));
        var smoothed =
            SmoothToneRow(thresholds, radius);
        var low = smoothed.Min();
        var high = smoothed.Max();
        if (high - low <= 1e-12)
        {
            return thresholds;
        }
        for (var index = 0;
             index < smoothed.Length;
             index++)
        {
            smoothed[index] =
                (smoothed[index] - low) /
                (high - low);
        }
        return smoothed;
    }

    public static double FidelityDensityProbability(
        double sceneTone,
        double densityGain)
    {
        var tone = Math.Clamp(sceneTone, 0.0, 1.0);
        var gain = Math.Max(0.1, densityGain);
        var probability =
            Math.Pow(tone, 1.0 / Math.Sqrt(gain));
        if (gain <= 1.0)
        {
            return probability;
        }
        var contrast =
            1.0 + (0.75 * (gain - 1.0));
        var shaped = Math.Clamp(
            0.5 +
            ((probability - 0.5) * contrast),
            0.0,
            1.0);
        return Math.Min(
            FidelityMaxDensity,
            shaped * shaped * (3.0 - (2.0 * shaped)));
    }

    public static double FidelityChannelDutyScale(
        double sceneProbability,
        double coverageProbability)
    {
        sceneProbability =
            Math.Clamp(sceneProbability, 0.0, 1.0);
        coverageProbability =
            Math.Clamp(coverageProbability, 0.0, 1.0);
        if (sceneProbability <= 1e-9)
        {
            return 1.0;
        }
        var dutyRatio =
            coverageProbability / sceneProbability;
        return Math.Min(
            1.0,
            dutyRatio / FidelityChannelDutyFullRatio);
    }

    public static bool[] FillShortDensityGaps(
        IReadOnlyList<bool> visibleCells,
        IReadOnlyList<double> cellCoverage,
        double minimumCoverage,
        int bridgeCells)
    {
        var visible = visibleCells.ToArray();
        if (visible.Length < 3 || bridgeCells <= 0)
        {
            return visible;
        }
        var index = 0;
        while (index < visible.Length)
        {
            if (visible[index])
            {
                index++;
                continue;
            }
            var gapStart = index;
            while (index < visible.Length &&
                   !visible[index])
            {
                index++;
            }
            var gapEnd = index;
            if (gapStart <= 0 ||
                gapEnd >= visible.Length ||
                !visible[gapStart - 1] ||
                !visible[gapEnd] ||
                gapEnd - gapStart > bridgeCells)
            {
                continue;
            }
            var sum = 0.0;
            for (var sample = gapStart;
                 sample < gapEnd;
                 sample++)
            {
                sum += cellCoverage[sample];
            }
            if (sum / Math.Max(gapEnd - gapStart, 1) >=
                Math.Max(InkFloor, minimumCoverage))
            {
                for (var sample = gapStart;
                     sample < gapEnd;
                     sample++)
                {
                    visible[sample] = true;
                }
            }
        }
        return visible;
    }
}
