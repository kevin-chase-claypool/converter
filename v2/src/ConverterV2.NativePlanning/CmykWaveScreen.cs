using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

public enum CmykWaveStyle
{
    Waves,
    WavesEven,
    WavesFixed,
    WavesFidelity,
    WavesZero,
    WavesColor
}

public enum CmykWaveDepthSource
{
    ChannelTone,
    SceneDepth
}

public sealed record CmykWaveOptions
{
    public CmykWaveStyle Style { get; init; } =
        CmykWaveStyle.WavesEven;

    public double SpacingMm { get; init; } = 3.0;

    public double AngleDegrees { get; init; }

    public double DotScale { get; init; } = 1.0;

    public long Seed { get; init; }

    public double PathToleranceMm { get; init; } = 0.05;

    public double MinimumLengthMm { get; init; } = 0.8;

    public double PenDiameterMm { get; init; } = 0.3;

    public double? RowClearanceMm { get; init; }

    public bool AllowVariableWaveSpacing { get; init; }

    public bool PerRowToneSpacing { get; init; }

    public bool RespectPaperMask { get; init; }

    public CmykWaveDepthSource DepthSource { get; init; } =
        CmykWaveDepthSource.ChannelTone;

    public double WaveFrequencyVariation { get; init; }

    public double WavePeriodPitches { get; init; } = 2.0;

    public double WavePeriodVariation { get; init; } = 0.35;

    public double WaveDepthIntensity { get; init; } = 1.0;

    public double FidelityDensityGain { get; init; } = 1.0;

    public double ArtworkScale { get; init; } = 1.0;

    public double PlacementOffsetXmm { get; init; }

    public double PlacementOffsetYmm { get; init; }

    public double? ClipRadiusMm { get; init; }

    public double FidelityCellPitches { get; init; } =
        CmykWaveMath.FidelityCellPitches;
}

public sealed record CmykWaveRow(
    int RowIndex,
    Point2[] Points,
    Point2 BaselineMm,
    double? ClearanceScale,
    string Policy,
    double PeriodPitches,
    double PeriodVariation,
    double DepthIntensity);

public sealed record CmykWaveStats(
    string Style,
    int CandidateRows,
    int Samples,
    int Marks,
    int Points,
    double DrawLengthMm,
    string Policy,
    bool PromotedToEvenSpacing);

public sealed record CmykWaveResult(
    CmykChannel Channel,
    IReadOnlyList<CmykWaveRow> Rows,
    IReadOnlyList<Point2[]> Marks,
    CmykWaveStats Stats);

public static partial class CmykWaveScreen
{
    public const int MaximumRows = 100_000;
    public const int MaximumSamples = 2_000_000;
    public const double MinimumSpacingMm = 0.2;
    public const double MinimumLengthMm = 0.8;

    private const double Epsilon = 1e-9;

    public static CmykWaveResult Generate(
        CmykPreparedImage prepared,
        CmykChannel channel,
        CmykWaveOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        options ??= new CmykWaveOptions();
        ValidateOptions(options);
        if (options.Style == CmykWaveStyle.WavesColor)
        {
            throw new NativePlanningNotSupportedException(
                "Color-matched sine rows use CmykWaveColorScreen.");
        }
        cancellationToken.ThrowIfCancellationRequested();

        var requestedStyle = options.Style;
        var promoted =
            requestedStyle is
                CmykWaveStyle.Waves or
                CmykWaveStyle.WavesZero &&
            !options.AllowVariableWaveSpacing;
        var style = promoted
            ? CmykWaveStyle.WavesEven
            : requestedStyle;
        var styleName = StyleName(style);
        var fidelityRowDensity =
            style == CmykWaveStyle.WavesFidelity;
        var fixedBaselineDepth =
            style is
                CmykWaveStyle.WavesFixed or
                CmykWaveStyle.WavesFidelity;
        var equalSpacing =
            style == CmykWaveStyle.WavesEven;
        var zeroAnchoredDepth =
            style == CmykWaveStyle.WavesZero;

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
            sine) = LocalFrame(
                left,
                top,
                right,
                bottom,
                options.AngleDegrees);
        var spacing = Math.Max(
            MinimumSpacingMm,
            options.SpacingMm);
        var amplitudeScale = Math.Max(
            0.05,
            options.DotScale);
        var tightFidelityLattice =
            fidelityRowDensity &&
            spacing -
            Clearance(options) <=
            CmykWaveMath.FidelityTightLatticeGapMm;
        if (zeroAnchoredDepth)
        {
            amplitudeScale = Math.Min(1.0, amplitudeScale);
        }
        var amplitudeMaximum =
            spacing * 0.5 * amplitudeScale;
        var clearance = Clearance(options);
        if (fixedBaselineDepth)
        {
            if (clearance > spacing + Epsilon)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(options.SpacingMm),
                    "Wave screen cannot keep adjacent pen strokes apart: the effective pitch is smaller than the pen width plus edge gap.");
            }
            var requiredPitch =
                CmykWaveMath.FixedWaveMinimumPitchMm(
                    clearance,
                    fidelityRowDensity);
            if (spacing < requiredPitch - Epsilon)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(options.SpacingMm),
                    FormattableString.Invariant(
                        $"Variable-depth Wave needs a larger effective pitch: current {spacing:0.000} mm, minimum {requiredPitch:0.000} mm."));
            }
        }
        var wavelength =
            equalSpacing || fixedBaselineDepth
                ? spacing *
                  Math.Max(
                      0.5,
                      options.WavePeriodPitches)
                : spacing * 2.0;
        var frequencyVariation = Math.Clamp(
            options.WaveFrequencyVariation,
            0.0,
            0.45);
        var periodVariation = Math.Max(
            0.0,
            options.WavePeriodVariation);
        var maxFrequencyScale =
            1.0 +
            (equalSpacing || fixedBaselineDepth
                ? frequencyVariation
                : 0.0) +
            (fixedBaselineDepth &&
             options.WavePeriodVariation <= 0.0
                ? CmykWaveMath.FixedFrequencyToneGain * 0.5
                : fixedBaselineDepth ||
                  equalSpacing
                    ? periodVariation * 0.5
                    : 0.0);
        double waveAmplitude;
        double baseWavenumber;
        if (fixedBaselineDepth)
        {
            waveAmplitude =
                Math.Min(
                    spacing,
                    wavelength *
                    CmykWaveMath.AmplitudeFraction) *
                amplitudeScale;
            baseWavenumber =
                2.0 *
                Math.PI /
                wavelength;
        }
        else
        {
            waveAmplitude = amplitudeMaximum;
            baseWavenumber = Math.PI / spacing;
        }
        var curvature =
            waveAmplitude *
            Math.Pow(
                baseWavenumber *
                maxFrequencyScale,
                2.0);
        var toleranceStep =
            Math.Sqrt(
                (8.0 *
                 Math.Max(0.001, options.PathToleranceMm)) /
                curvature);
        var sampleStep = Math.Max(
            0.05,
            Math.Min(
                spacing * 0.25,
                Math.Min(0.8, toleranceStep)));
        var rowYs = BuildRows(
            minimumY,
            maximumY,
            spacing);
        var xValues = BuildSamples(
            minimumX,
            maximumX,
            sampleStep);
        var sampleCount = checked(
            rowYs.Count * xValues.Count);
        if (rowYs.Count > MaximumRows ||
            sampleCount > MaximumSamples)
        {
            throw new NativePlanningNotSupportedException(
                $"Wave screen exceeds the {MaximumRows} row or {MaximumSamples} sample limit.");
        }
        var basePhases = xValues
            .Select(
                x =>
                    2.0 *
                    Math.PI *
                    (x - minimumX) /
                    wavelength)
            .ToArray();
        var wavePhases = basePhases;
        var perRowEqualTone =
            equalSpacing &&
            options.PerRowToneSpacing &&
            periodVariation > Epsilon &&
            xValues.Count > 1;
        if (equalSpacing &&
            !options.PerRowToneSpacing &&
            frequencyVariation > Epsilon &&
            xValues.Count > 1)
        {
            wavePhases = CommonWavePhases(
                xValues,
                minimumX,
                maximumX,
                wavelength,
                frequencyVariation,
                options.Seed);
        }
        if (equalSpacing &&
            perRowEqualTone &&
            clearance +
            CmykWaveMath.ClearanceSafetyMarginMm >
            spacing + Epsilon)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options.SpacingMm),
                "Wave screen cannot keep per-row strokes apart: the effective pitch is smaller than the configured clearance.");
        }

        var tone = prepared.Tones[channel];
        var depthTone = prepared.Depth;
        var paperMask = prepared.PaperMask.Span;
        var toneRows = new double[rowYs.Count][];
        var depthRows = new double[rowYs.Count][];
        var blankRows =
            options.RespectPaperMask
                ? new bool[rowYs.Count][]
                : null;
        var samples = 0;
        for (var rowIndex = 0;
             rowIndex < rowYs.Count;
             rowIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var y = rowYs[rowIndex];
            var toneRow = new double[xValues.Count];
            var depthRow = new double[xValues.Count];
            var blankRow =
                blankRows is null
                    ? null
                    : new bool[xValues.Count];
            for (var column = 0;
                 column < xValues.Count;
                 column++)
            {
                if ((samples & 4095) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
                var x = xValues[column];
                var worldX =
                    (x * cosine) - (y * sine);
                var worldY =
                    (x * sine) + (y * cosine);
                toneRow[column] = CmykWaveMath.SampleTone(
                    tone,
                    geometry,
                    worldX,
                    worldY);
                depthRow[column] =
                    options.DepthSource ==
                    CmykWaveDepthSource.SceneDepth
                        ? SampleDepth(
                            depthTone,
                            geometry,
                            worldX,
                            worldY)
                        : toneRow[column];
                if (blankRow is not null)
                {
                    blankRow[column] =
                        CmykWaveMath.SampleMask(
                            paperMask,
                            geometry,
                            worldX,
                            worldY) >= 0.5;
                }
                samples++;
            }
            toneRows[rowIndex] = toneRow;
            depthRows[rowIndex] = depthRow;
            if (blankRow is not null)
            {
                blankRows![rowIndex] = blankRow;
            }
        }

        var coverageRows = toneRows;
        double[][]? contrastRows = null;
        double[][] quantityRows;
        double[][] smoothedTone;
        if (fixedBaselineDepth && xValues.Count > 2)
        {
            if (fidelityRowDensity)
            {
                Func<double, double, double> depthSampler =
                    options.DepthSource ==
                    CmykWaveDepthSource.SceneDepth
                        ? (x, y) => SampleDepth(
                            depthTone,
                            geometry,
                            x,
                            y)
                        : (x, y) => CmykWaveMath.SampleTone(
                            tone,
                            geometry,
                            x,
                            y);
                var sourceStep = Math.Min(
                    geometry.WidthMm /
                    geometry.PixelWidth,
                    geometry.HeightMm /
                    geometry.PixelHeight);
                contrastRows =
                    CmykWaveMath.WindowedToneContrast(
                        depthRows,
                        xValues,
                        rowYs,
                        minimumX,
                        maximumX,
                        cosine,
                        sine,
                        sourceStep,
                        depthSampler);
            }
            var depthSpanSamples = Math.Max(
                1,
                (int)Math.Round(
                    CmykWaveMath.DepthAlongSmoothingPitches *
                    spacing /
                    Math.Max(sampleStep, 1e-9)));
            var coverageSpanSamples = Math.Max(
                1,
                (int)Math.Round(
                    CmykWaveMath.CoverageAlongSmoothingPitches *
                    spacing /
                    Math.Max(sampleStep, 1e-9)));
            coverageRows =
                CmykWaveMath.SmoothToneRows(
                    toneRows,
                    Math.Max(0, coverageSpanSamples / 2),
                    CmykWaveMath.CoverageRowWindow);
            coverageRows =
                CmykWaveMath.ZeroBlankToneRows(
                    coverageRows,
                    blankRows);
            quantityRows =
                CmykWaveMath.ZeroBlankToneRows(
                    toneRows,
                    blankRows);
            smoothedTone =
                CmykWaveMath.SmoothToneRows(
                    depthRows,
                    Math.Max(0, depthSpanSamples / 2),
                    CmykWaveMath.DepthRowWindow);
        }
        else
        {
            quantityRows = toneRows;
            smoothedTone =
                CmykWaveMath.SmoothToneRows(
                    depthRows,
                    0,
                    CmykWaveMath.DepthRowWindow);
        }
        var smoothedAbsoluteTone = smoothedTone
            .Select(row => row.ToArray())
            .ToArray();
        var densityTone = smoothedAbsoluteTone;
        if (fidelityRowDensity)
        {
            densityTone = NormalizeVisibleTone(
                smoothedAbsoluteTone,
                coverageRows);
        }
        var depthIntensity = Math.Max(
            0.0,
            options.WaveDepthIntensity);
        smoothedTone = ShapeToneDepth(
            smoothedTone,
            coverageRows,
            depthIntensity);
        var sharedTone = new double[xValues.Count];
        for (var column = 0;
             column < xValues.Count;
             column++)
        {
            var sum = 0.0;
            for (var rowIndex = 0;
                 rowIndex < smoothedTone.Length;
                 rowIndex++)
            {
                sum += smoothedTone[rowIndex][column];
            }
            sharedTone[column] =
                sum / Math.Max(smoothedTone.Length, 1);
        }
        var equalAmplitudeToneRows = smoothedTone
            .Select(row => row.ToArray())
            .ToArray();
        double[][]? rowWavePhases = null;
        if (perRowEqualTone)
        {
            var normalized = NormalizeVisibleTone(
                smoothedTone,
                coverageRows);
            for (var rowIndex = 0;
                 rowIndex < normalized.Length;
                 rowIndex++)
            {
                for (var column = 0;
                     column < normalized[rowIndex].Length;
                     column++)
                {
                    normalized[rowIndex][column] =
                        0.10 +
                        (0.90 * normalized[rowIndex][column]);
                }
            }
            equalAmplitudeToneRows = normalized;
            rowWavePhases = PerRowWavePhases(
                xValues,
                equalAmplitudeToneRows,
                minimumX,
                maximumX,
                wavelength,
                frequencyVariation,
                periodVariation,
                options.Seed);
        }
        var fixedPhaseTone =
            fixedBaselineDepth && smoothedTone.Length > 0
                ? Enumerable.Range(0, xValues.Count)
                    .Select(
                        column =>
                            smoothedTone.Max(
                                row => row[column]))
                    .ToArray()
                : sharedTone;
        var amplitudeTone = smoothedTone;
        if (contrastRows is not null)
        {
            amplitudeTone =
                BuildFidelityAmplitudeTone(
                    smoothedAbsoluteTone,
                    contrastRows,
                    depthIntensity);
        }
        var densityVisible = rowYs
            .Select(
                _ =>
                    Enumerable.Repeat(
                            true,
                            xValues.Count)
                        .ToArray())
            .ToArray();
        if (fidelityRowDensity)
        {
            densityVisible =
                BuildFidelityDensityVisibility(
                    rowYs.Count,
                    xValues,
                    minimumX,
                    spacing,
                    coverageRows,
                    quantityRows,
                    densityTone,
                    contrastRows!,
                    options,
                    tightFidelityLattice,
                    out coverageRows);
        }

        var state = new WavePositionState(
            rowYs,
            xValues,
            coverageRows,
            smoothedTone,
            amplitudeTone,
            sharedTone,
            equalAmplitudeToneRows,
            rowWavePhases,
            wavePhases,
            basePhases,
            amplitudeMaximum,
            waveAmplitude,
            wavelength,
            baseWavenumber,
            maxFrequencyScale,
            frequencyVariation,
            periodVariation,
            depthIntensity,
            spacing,
            clearance,
            minimumX,
            maximumX,
            options.Seed,
            equalSpacing,
            perRowEqualTone,
            fixedBaselineDepth,
            zeroAnchoredDepth,
            fidelityRowDensity,
            tightFidelityLattice,
            densityVisible,
            fixedPhaseTone,
            sampleStep,
            cosine,
            sine,
            contrastRows is not null);
        var solved = SolvePositions(
            state,
            cancellationToken);
        var rows = new List<CmykWaveRow>();
        for (var rowIndex = 0;
             rowIndex < rowYs.Count;
             rowIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var baselineX =
                (minimumX * cosine) -
                (rowYs[rowIndex] * sine);
            var baselineY =
                (minimumX * sine) +
                (rowYs[rowIndex] * cosine);
            var current = new List<Point2>();
            var positionsRow = solved.Positions[rowIndex];
            for (var column = 0;
                 column <= positionsRow.Count;
                 column++)
            {
                if (column < positionsRow.Count &&
                    positionsRow[column] is { } point)
                {
                    current.Add(point);
                    continue;
                }
                if (current.Count > 0)
                {
                    var runLength =
                        current[^1].X - current[0].X;
                    if (runLength >=
                        options.MinimumLengthMm)
                    {
                        rows.Add(
                            new CmykWaveRow(
                                rowIndex,
                                current
                                    .Select(
                                        local =>
                                            new Point2(
                                                (local.X * cosine) -
                                                (local.Y * sine),
                                                (local.X * sine) +
                                                (local.Y * cosine)))
                                    .ToArray(),
                                new Point2(
                                    baselineX,
                                    baselineY),
                                solved.ClearanceScales[rowIndex],
                                solved.Policy,
                                options.WavePeriodPitches,
                                options.WavePeriodVariation,
                                options.WaveDepthIntensity));
                    }
                    current.Clear();
                }
            }
        }
        var marks = SerpentineMarks(rows);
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
                styleName,
                rowYs.Count,
                samples,
                marks.Length,
                marks.Sum(mark => mark.Length),
                drawLength,
                solved.Policy,
                promoted));
    }

    internal static Point2[][] SerpentineMarks(
        IReadOnlyList<CmykWaveRow> rows)
    {
        var marks = new List<Point2[]>(rows.Count);
        var reverse = false;
        foreach (var group in rows
                     .GroupBy(item => item.RowIndex)
                     .OrderBy(item => item.Key))
        {
            var row = group.ToArray();
            if (reverse)
            {
                for (var index = row.Length - 1;
                     index >= 0;
                     index--)
                {
                    var points = (Point2[])row[index]
                        .Points
                        .Clone();
                    Array.Reverse(points);
                    marks.Add(points);
                }
            }
            else
            {
                foreach (var waveRow in row)
                {
                    marks.Add(waveRow.Points);
                }
            }

            reverse = !reverse;
        }

        return marks.ToArray();
    }

    internal static void ValidateOptions(
        CmykWaveOptions options)
    {
        if (!double.IsFinite(options.SpacingMm) ||
            options.SpacingMm <= 0.0 ||
            !double.IsFinite(options.AngleDegrees) ||
            !double.IsFinite(options.DotScale) ||
            options.DotScale < 0.0 ||
            !double.IsFinite(options.PathToleranceMm) ||
            options.PathToleranceMm < 0.0 ||
            !double.IsFinite(options.MinimumLengthMm) ||
            options.MinimumLengthMm < 0.0 ||
            !double.IsFinite(options.PenDiameterMm) ||
            options.PenDiameterMm < 0.0 ||
            !double.IsFinite(options.ArtworkScale) ||
            options.ArtworkScale <= 0.0 ||
            !double.IsFinite(options.PlacementOffsetXmm) ||
            !double.IsFinite(options.PlacementOffsetYmm) ||
            options.ClipRadiusMm is { } clipRadius &&
            (!double.IsFinite(clipRadius) ||
             clipRadius <= 0.0) ||
            options.RowClearanceMm is { } clearance &&
            (!double.IsFinite(clearance) ||
             clearance < 0.0) ||
            !double.IsFinite(options.WaveFrequencyVariation) ||
            options.WaveFrequencyVariation < 0.0 ||
            !double.IsFinite(options.WavePeriodPitches) ||
            options.WavePeriodPitches <= 0.0 ||
            !double.IsFinite(options.WavePeriodVariation) ||
            options.WavePeriodVariation < 0.0 ||
            !double.IsFinite(options.WaveDepthIntensity) ||
            options.WaveDepthIntensity < 0.0 ||
            !double.IsFinite(options.FidelityDensityGain) ||
            options.FidelityDensityGain <= 0.0 ||
            !double.IsFinite(options.FidelityCellPitches) ||
            options.FidelityCellPitches <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Wave screen controls must be finite and within their non-negative ranges.");
        }
    }

    private static string StyleName(CmykWaveStyle style)
    {
        return style switch
        {
            CmykWaveStyle.Waves => "waves",
            CmykWaveStyle.WavesEven => "waves_even",
            CmykWaveStyle.WavesFixed => "waves_fixed",
            CmykWaveStyle.WavesFidelity => "waves_fidelity",
            CmykWaveStyle.WavesZero => "waves_zero",
            CmykWaveStyle.WavesColor => "waves_color",
            _ => throw new ArgumentOutOfRangeException(
                nameof(style),
                $"Unsupported Wave style {style}.")
        };
    }

    internal static double Clearance(CmykWaveOptions options)
    {
        return options.RowClearanceMm is { } configured
            ? Math.Max(0.0, configured)
            : Math.Max(0.0, options.PenDiameterMm) +
              (options.Style switch
              {
                  CmykWaveStyle.WavesFidelity =>
                      CmykWaveMath.FidelityMinEdgeGapMm,
                  CmykWaveStyle.WavesColor =>
                      CmykWaveColorScreen.TrackClearanceAllowanceMm,
                  _ => 0.25
              });
    }

    internal static (
        double MinimumX,
        double MaximumX,
        double MinimumY,
        double MaximumY,
        double Cosine,
        double Sine) LocalFrame(
            double left,
            double top,
            double right,
            double bottom,
            double angleDegrees)
    {
        var angle =
            angleDegrees *
            Math.PI /
            180.0;
        var cosine = Math.Cos(angle);
        var sine = Math.Sin(angle);
        var inverseCosine = Math.Cos(-angle);
        var inverseSine = Math.Sin(-angle);
        var corners = new[]
        {
            new Point2(left, top),
            new Point2(right, top),
            new Point2(right, bottom),
            new Point2(left, bottom)
        };
        var rotated = corners
            .Select(
                point =>
                    new Point2(
                        (point.X * inverseCosine) -
                        (point.Y * inverseSine),
                        (point.X * inverseSine) +
                        (point.Y * inverseCosine)))
            .ToArray();
        return (
            rotated.Min(point => point.X),
            rotated.Max(point => point.X),
            rotated.Min(point => point.Y),
            rotated.Max(point => point.Y),
            cosine,
            sine);
    }

    private static List<double> BuildRows(
        double minimumY,
        double maximumY,
        double spacing)
    {
        var rows = new List<double>();
        var y = minimumY + (spacing * 0.5);
        while (y <= maximumY)
        {
            rows.Add(y);
            y += spacing;
        }
        return rows;
    }

    private static List<double> BuildSamples(
        double minimumX,
        double maximumX,
        double sampleStep)
    {
        var values = new List<double>();
        var x = minimumX;
        while (x <= maximumX)
        {
            values.Add(x);
            x += sampleStep;
        }
        return values;
    }

    internal static double[] CommonWavePhases(
        IReadOnlyList<double> xValues,
        double minimumX,
        double maximumX,
        double wavelength,
        double frequencyVariation,
        long seed)
    {
        var span = Math.Max(
            maximumX - minimumX,
            wavelength);
        var longPeriod = Math.Max(
            wavelength * 7.0,
            span * 0.73);
        var shortPeriod = Math.Max(
            wavelength * 2.2,
            span * 0.29);
        var phaseOffset =
            2.0 *
            Math.PI *
            CmykWaveMath.FractionalPart(
                seed * 0.6180339887498949);
        var shortPhaseOffset =
            2.0 *
            Math.PI *
            CmykWaveMath.FractionalPart(
                (seed * 0.4142135623730950) +
                0.31);
        var frequencyScales = xValues
            .Select(
                x =>
                    1.0 +
                    (frequencyVariation *
                     ((0.67 *
                       Math.Sin(
                           (2.0 *
                            Math.PI *
                            (x - minimumX) /
                            longPeriod) +
                           phaseOffset)) +
                      (0.33 *
                       Math.Sin(
                           (2.0 *
                            Math.PI *
                            (x - minimumX) /
                            shortPeriod) +
                           shortPhaseOffset)))))
            .ToArray();
        var radiansPerMillimetre =
            2.0 *
            Math.PI /
            wavelength;
        var phases = new double[xValues.Count];
        for (var index = 1;
             index < xValues.Count;
             index++)
        {
            var deltaX =
                xValues[index] - xValues[index - 1];
            var meanFrequencyScale =
                0.5 *
                (frequencyScales[index - 1] +
                 frequencyScales[index]);
            phases[index] =
                phases[index - 1] +
                (radiansPerMillimetre *
                 meanFrequencyScale *
                 deltaX);
        }
        return phases;
    }

    private static double[][] PerRowWavePhases(
        IReadOnlyList<double> xValues,
        IReadOnlyList<double[]> toneRows,
        double minimumX,
        double maximumX,
        double wavelength,
        double frequencyVariation,
        double periodVariation,
        long seed)
    {
        var span = Math.Max(
            maximumX - minimumX,
            wavelength);
        var longPeriod = Math.Max(
            wavelength * 7.0,
            span * 0.73);
        var shortPeriod = Math.Max(
            wavelength * 2.2,
            span * 0.29);
        var phaseOffset =
            2.0 *
            Math.PI *
            CmykWaveMath.FractionalPart(
                seed * 0.6180339887498949);
        var shortPhaseOffset =
            2.0 *
            Math.PI *
            CmykWaveMath.FractionalPart(
                (seed * 0.4142135623730950) +
                0.31);
        var radiansPerMillimetre =
            2.0 *
            Math.PI /
            wavelength;
        var result = new double[toneRows.Count][];
        for (var rowIndex = 0;
             rowIndex < toneRows.Count;
             rowIndex++)
        {
            var toneRow = toneRows[rowIndex];
            var phases = new double[xValues.Count];
            phases[0] = phaseOffset;
            for (var column = 1;
                 column < xValues.Count;
                 column++)
            {
                var deltaX =
                    xValues[column] - xValues[column - 1];
                var first = FrequencyScale(
                    column - 1,
                    toneRow[column - 1]);
                var second = FrequencyScale(
                    column,
                    toneRow[column]);
                phases[column] =
                    phases[column - 1] +
                    (radiansPerMillimetre *
                     0.5 *
                     (first + second) *
                     deltaX);
            }
            result[rowIndex] = phases;
        }
        return result;

        double FrequencyScale(
            int index,
            double tone)
        {
            var x = xValues[index];
            var commonVariation =
                frequencyVariation > Epsilon
                    ? frequencyVariation *
                      ((0.67 *
                        Math.Sin(
                            (2.0 *
                             Math.PI *
                             (x - minimumX) /
                             longPeriod) +
                            phaseOffset)) +
                       (0.33 *
                        Math.Sin(
                            (2.0 *
                             Math.PI *
                             (x - minimumX) /
                             shortPeriod) +
                            shortPhaseOffset)))
                    : 0.0;
            return Math.Max(
                0.5,
                1.0 +
                commonVariation +
                (periodVariation *
                 (tone - 0.5)));
        }
    }

    private static double[][] NormalizeVisibleTone(
        IReadOnlyList<double[]> toneRows,
        IReadOnlyList<double[]> coverageRows)
    {
        var visible = new List<float>();
        for (var rowIndex = 0;
             rowIndex < toneRows.Count;
             rowIndex++)
        {
            for (var column = 0;
                 column < toneRows[rowIndex].Length;
                 column++)
            {
                if (coverageRows[rowIndex][column] >=
                    CmykWaveMath.InkFloor)
                {
                    visible.Add(
                        (float)toneRows[rowIndex][column]);
                }
            }
        }
        var result = toneRows
            .Select(row => row.ToArray())
            .ToArray();
        if (visible.Count == 0)
        {
            return result;
        }
        var low = CmykWaveMath.Percentile(visible, 5.0);
        var high = CmykWaveMath.Percentile(visible, 95.0);
        var span = high - low;
        if (span <= 1e-3)
        {
            return result;
        }
        for (var rowIndex = 0;
             rowIndex < result.Length;
             rowIndex++)
        {
            for (var column = 0;
                 column < result[rowIndex].Length;
                 column++)
            {
                result[rowIndex][column] =
                    Math.Clamp(
                        (result[rowIndex][column] - low) /
                        span,
                        0.0,
                        1.0);
            }
        }
        return result;
    }

    private static double[][] ShapeToneDepth(
        IReadOnlyList<double[]> toneRows,
        IReadOnlyList<double[]> coverageRows,
        double depthIntensity)
    {
        if (depthIntensity <= Epsilon)
        {
            return toneRows
                .Select(row => new double[row.Length])
                .ToArray();
        }
        if (Math.Abs(depthIntensity - 1.0) <= Epsilon)
        {
            return toneRows
                .Select(row => row.ToArray())
                .ToArray();
        }
        var visible = new List<double>();
        for (var rowIndex = 0;
             rowIndex < toneRows.Count;
             rowIndex++)
        {
            for (var column = 0;
                 column < toneRows[rowIndex].Length;
                 column++)
            {
                if (coverageRows[rowIndex][column] >=
                    CmykWaveMath.InkFloor)
                {
                    visible.Add(toneRows[rowIndex][column]);
                }
            }
        }
        var anchor = visible.Count == 0
            ? 0.5
            : CmykWaveMath.Median(visible);
        var shaped = new double[toneRows.Count][];
        for (var rowIndex = 0;
             rowIndex < toneRows.Count;
             rowIndex++)
        {
            var row = new double[toneRows[rowIndex].Length];
            for (var column = 0;
                 column < row.Length;
                 column++)
            {
                var value = Math.Clamp(
                    toneRows[rowIndex][column],
                    0.0,
                    1.0);
                if (depthIntensity < 1.0)
                {
                    row[column] =
                        anchor +
                        ((value - anchor) * depthIntensity);
                    continue;
                }
                var band = Math.Max(
                    0.08,
                    0.5 / depthIntensity);
                var normalized = Math.Clamp(
                    0.5 +
                    ((value - anchor) / (2.0 * band)),
                    0.0,
                    1.0);
                var smooth =
                    normalized *
                    normalized *
                    (3.0 - (2.0 * normalized));
                var linear = Math.Clamp(
                    anchor +
                    ((value - anchor) * depthIntensity),
                    0.0,
                    1.0);
                var weight = Math.Min(
                    1.0,
                    depthIntensity - 1.0);
                row[column] =
                    (linear * (1.0 - weight)) +
                    (smooth * weight);
            }
            shaped[rowIndex] = row;
        }
        return shaped;
    }

    private static double[][] BuildFidelityAmplitudeTone(
        IReadOnlyList<double[]> smoothedAbsoluteTone,
        IReadOnlyList<double[]> contrastRows,
        double depthIntensity)
    {
        var contrastGain =
            Math.Max(0.0, depthIntensity) *
            CmykWaveMath.FidelityContrastGain;
        var absoluteExponent =
            depthIntensity > 1.0
                ? 1.0 / depthIntensity
                : 1.0;
        var result = new double[contrastRows.Count][];
        for (var rowIndex = 0;
             rowIndex < contrastRows.Count;
             rowIndex++)
        {
            var row =
                new double[contrastRows[rowIndex].Length];
            for (var column = 0;
                 column < row.Length;
                 column++)
            {
                var absolute = Math.Min(
                    1.0,
                    Math.Pow(
                        Math.Clamp(
                            smoothedAbsoluteTone[rowIndex][column],
                            0.0,
                            1.0),
                        absoluteExponent) *
                    Math.Min(1.0, depthIntensity));
                row[column] = Math.Min(
                    1.0,
                    Math.Max(
                        absolute,
                        contrastRows[rowIndex][column] *
                        contrastGain));
            }
            result[rowIndex] = row;
        }
        return result;
    }

    private static double SampleDepth(
        ReadOnlyMemory<float> depth,
        CmykImageGeometry geometry,
        double x,
        double y)
    {
        return CmykImageSampling.SampleTone(
            depth,
            geometry,
            x,
            y);
    }

    private sealed record WavePositionState(
        IReadOnlyList<double> RowYs,
        IReadOnlyList<double> XValues,
        double[][] CoverageRows,
        double[][] SmoothedTone,
        double[][] AmplitudeTone,
        double[] SharedTone,
        double[][] EqualAmplitudeToneRows,
        double[][]? RowWavePhases,
        double[] WavePhases,
        double[] BasePhases,
        double AmplitudeMaximum,
        double WaveAmplitude,
        double Wavelength,
        double BaseWavenumber,
        double MaximumFrequencyScale,
        double FrequencyVariation,
        double PeriodVariation,
        double DepthIntensity,
        double Spacing,
        double ClearanceMm,
        double MinimumX,
        double MaximumX,
        long Seed,
        bool EqualSpacing,
        bool PerRowEqualTone,
        bool FixedBaselineDepth,
        bool ZeroAnchoredDepth,
        bool FidelityRowDensity,
        bool TightFidelityLattice,
        bool[][] DensityVisible,
        double[] FixedPhaseTone,
        double SampleStep,
        double Cosine,
        double Sine,
        bool HasContrastRows);

    private sealed record WavePositionResult(
        IReadOnlyList<IReadOnlyList<Point2?>> Positions,
        double?[] ClearanceScales,
        string Policy);
}
