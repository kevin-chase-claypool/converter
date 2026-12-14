using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

public static partial class CmykWaveScreen
{
    private static WavePositionResult SolvePositions(
        WavePositionState state,
        CancellationToken cancellationToken)
    {
        if (state.EqualSpacing && !state.PerRowEqualTone)
        {
            return TranslatedSharedWave(state);
        }
        if (state.EqualSpacing && state.PerRowEqualTone)
        {
            return PerRowToneWave(
                state,
                cancellationToken);
        }
        if (state.FixedBaselineDepth)
        {
            return FixedBaselineWave(
                state,
                cancellationToken);
        }
        if (state.ZeroAnchoredDepth)
        {
            return ZeroAnchoredWave(
                state,
                cancellationToken);
        }
        return BoundedRowDepthWave(state);
    }

    private static WavePositionResult TranslatedSharedWave(
        WavePositionState state)
    {
        var positions = EmptyPositions(state);
        for (var rowIndex = 0;
             rowIndex < state.RowYs.Count;
             rowIndex++)
        {
            var y = state.RowYs[rowIndex];
            for (var column = 0;
                 column < state.XValues.Count;
                 column++)
            {
                if (state.CoverageRows[rowIndex][column] >=
                    CmykWaveMath.InkFloor)
                {
                    var offset =
                        state.AmplitudeMaximum *
                        state.SharedTone[column] *
                        Math.Sin(state.WavePhases[column]);
                    positions[rowIndex][column] =
                        new Point2(
                            state.XValues[column],
                            y + offset);
                }
            }
        }
        return new WavePositionResult(
            positions,
            new double?[state.RowYs.Count],
            "translated_shared_wave");
    }

    private static WavePositionResult PerRowToneWave(
        WavePositionState state,
        CancellationToken cancellationToken)
    {
        var clearanceTarget =
            ClearanceForState(state) +
            CmykWaveMath.ClearanceSafetyMarginMm;
        if (clearanceTarget > state.Spacing + Epsilon)
        {
            throw new InvalidOperationException(
                "Wave screen cannot keep adjacent pen strokes apart: the effective pitch is smaller than the pen width plus edge gap.");
        }
        var maximumAmplitude = Math.Min(
            state.AmplitudeMaximum,
            Math.Max(
                0.0,
                state.Spacing - clearanceTarget) * 0.48);
        var scales = state.RowYs
            .Select(
                _ =>
                    Enumerable.Repeat(
                            1.0,
                            state.XValues.Count)
                        .ToArray())
            .ToArray();
        var positions = CandidatePositions(
            state,
            scales,
            (row, column) =>
                maximumAmplitude *
                state.EqualAmplitudeToneRows[row][column] *
                Math.Sin(
                    state.RowWavePhases![row][column]));
        for (var iteration = 0;
             iteration < 16;
             iteration++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var conflicts =
                CmykWaveGeometry.WaveClearanceConflictRows(
                    positions,
                    clearanceTarget);
            if (conflicts.Count == 0)
            {
                break;
            }
            var localConflicts =
                CmykWaveGeometry
                    .WaveClearanceConflictColumns(
                        positions,
                        state.RowYs,
                        clearanceTarget);
            var changed = false;
            var neighbourSpan = Math.Max(
                1,
                (int)Math.Round(
                    0.12 /
                    state.SampleStep));
            foreach (var (rowIndex, columns) in localConflicts)
            {
                foreach (var (column, factor) in columns)
                {
                    var low = Math.Max(
                        0,
                        column - neighbourSpan);
                    var high = Math.Min(
                        state.XValues.Count,
                        column + neighbourSpan + 1);
                    for (var local = low;
                         local < high;
                         local++)
                    {
                        if (scales[rowIndex][local] <= 0.01)
                        {
                            continue;
                        }
                        scales[rowIndex][local] *= factor;
                        changed = true;
                    }
                }
            }
            if (!changed)
            {
                foreach (var rowIndex in conflicts)
                {
                    if (scales[rowIndex].Min() <= 0.01)
                    {
                        continue;
                    }
                    for (var column = 0;
                         column < scales[rowIndex].Length;
                         column++)
                    {
                        scales[rowIndex][column] *= 0.65;
                    }
                    changed = true;
                }
            }
            if (!changed)
            {
                break;
            }
            positions = CandidatePositions(
                state,
                scales,
                (row, column) =>
                    maximumAmplitude *
                    state.EqualAmplitudeToneRows[row][column] *
                    Math.Sin(
                        state.RowWavePhases![row][column]));
        }
        if (!CmykWaveGeometry.WaveClearanceOk(
                positions,
                clearanceTarget))
        {
            var flat = state.RowYs
                .Select(
                    _ =>
                        Enumerable.Repeat(
                                0.0,
                                state.XValues.Count)
                            .ToArray())
                .ToArray();
            var flatPositions = CandidatePositions(
                state,
                flat,
                (row, column) =>
                    maximumAmplitude *
                    state.EqualAmplitudeToneRows[row][column] *
                    Math.Sin(
                        state.RowWavePhases![row][column]));
            if (!CmykWaveGeometry.WaveClearanceOk(
                    flatPositions,
                    clearanceTarget))
            {
                throw new InvalidOperationException(
                    "Wave screen cannot keep the fixed baseline rows apart.");
            }
            positions = flatPositions;
            scales = flat;
        }
        return new WavePositionResult(
            positions,
            scales.Select(row => (double?)row.Min()).ToArray(),
            "per_row_tone_baselines");
    }

    private static WavePositionResult FixedBaselineWave(
        WavePositionState state,
        CancellationToken cancellationToken)
    {
        var clearance = ClearanceForState(state);
        var tightParallelCarrier =
            state.TightFidelityLattice;
        var clearanceTarget =
            state.FidelityRowDensity
                ? CmykWaveMath.FidelityTightCenterlineClearanceMm
                : clearance +
                  CmykWaveMath.ClearanceSafetyMarginMm;
        if (clearanceTarget >
            state.Spacing + Epsilon)
        {
            throw new InvalidOperationException(
                "Wave screen cannot keep adjacent pen strokes apart: the effective pitch is smaller than the pen width plus edge gap.");
        }
        var radiansPerMillimetre =
            2.0 *
            Math.PI /
            state.Wavelength;
        var commonPhaseOffset =
            2.0 *
            Math.PI *
            CmykWaveMath.FractionalPart(
                state.Seed * 0.6180339887498949);
        var span = Math.Max(
            state.MaximumX - state.MinimumX,
            state.Wavelength);
        var rowPhases =
            new double[state.RowYs.Count][];
        if (state.FidelityRowDensity)
        {
            for (var rowIndex = 0;
                 rowIndex < state.SmoothedTone.Length;
                 rowIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var phases =
                    new double[state.XValues.Count];
                phases[0] =
                    commonPhaseOffset +
                    (rowIndex % 2 == 0 ? 0.0 : Math.PI);
                for (var column = 1;
                     column < state.XValues.Count;
                     column++)
                {
                    var deltaX =
                        state.XValues[column] -
                        state.XValues[column - 1];
                    var frequencyScale = Math.Max(
                        0.5,
                        1.0 +
                        CommonFrequencyVariation(
                            state,
                            span,
                            column,
                            commonPhaseOffset) +
                        (state.PeriodVariation *
                         (state.SmoothedTone[rowIndex][column] -
                          0.5)));
                    phases[column] =
                        phases[column - 1] +
                        (radiansPerMillimetre *
                         frequencyScale *
                         deltaX);
                }
                rowPhases[rowIndex] = phases;
            }
        }
        else
        {
            var sharedPhases =
                new double[state.XValues.Count];
            sharedPhases[0] = commonPhaseOffset;
            for (var column = 1;
                 column < state.XValues.Count;
                 column++)
            {
                var deltaX =
                    state.XValues[column] -
                    state.XValues[column - 1];
                var frequencyScale = Math.Max(
                    0.5,
                    1.0 +
                    CommonFrequencyVariation(
                        state,
                        span,
                        column,
                        commonPhaseOffset) +
                    (state.PeriodVariation *
                     (state.FixedPhaseTone[column] - 0.5)));
                sharedPhases[column] =
                    sharedPhases[column - 1] +
                    (radiansPerMillimetre *
                     frequencyScale *
                     deltaX);
            }
            var windowLength =
                state.Wavelength *
                CmykWaveMath.FixedRowPhaseWindowWavelengths;
            for (var rowIndex = 0;
                 rowIndex < state.SmoothedTone.Length;
                 rowIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var toneRow = state.SmoothedTone[rowIndex];
                var rawDeviation = 0.0;
                var windowIndex = 0;
                var phases =
                    new double[state.XValues.Count];
                phases[0] = commonPhaseOffset;
                for (var column = 1;
                     column < state.XValues.Count;
                     column++)
                {
                    var deltaX =
                        state.XValues[column] -
                        state.XValues[column - 1];
                    var nextWindow = (int)(
                        (state.XValues[column] -
                         state.MinimumX) /
                        Math.Max(windowLength, 1e-9));
                    if (nextWindow != windowIndex)
                    {
                        windowIndex = nextWindow;
                        rawDeviation = 0.0;
                    }
                    rawDeviation +=
                        radiansPerMillimetre *
                        state.PeriodVariation *
                        (toneRow[column] -
                         state.FixedPhaseTone[column]) *
                        deltaX;
                    var windowPosition =
                        (state.XValues[column] -
                         state.MinimumX -
                         (windowIndex * windowLength)) /
                        Math.Max(windowLength, 1e-9);
                    var windowWeight = Math.Max(
                        0.0,
                        1.0 -
                        Math.Abs(
                            (2.0 * windowPosition) - 1.0));
                    var deviation =
                        CmykWaveMath.FixedRowPhaseLimitRadians *
                        Math.Tanh(
                            windowWeight *
                            rawDeviation /
                            CmykWaveMath.FixedRowPhaseLimitRadians);
                    phases[column] =
                        sharedPhases[column] +
                        deviation;
                }
                rowPhases[rowIndex] = phases;
            }
        }
        var analyticClearance =
            state.FidelityRowDensity
                ? clearanceTarget
                : clearanceTarget +
                  CmykWaveMath.AnalyticClearanceMarginMm;
        var availableStep = Math.Max(
            0.0,
            state.Spacing - analyticClearance);
        var uncappedWaveAmplitude =
            state.WaveAmplitude;
        var waveAmplitude =
            tightParallelCarrier
                ? uncappedWaveAmplitude
                : CmykWaveGeometry
                    .ClearanceLimitedWaveAmplitude(
                        uncappedWaveAmplitude,
                        state.Spacing,
                        analyticClearance,
                        0.0,
                        radiansPerMillimetre *
                        state.MaximumFrequencyScale);
        if (state.FidelityRowDensity)
        {
            var fidelityDepthGain =
                0.82 +
                (0.22 *
                 Math.Min(
                     1.0,
                     Math.Max(
                         0.0,
                         (state.DepthIntensity - 0.5) /
                         1.0)));
            waveAmplitude *=
                fidelityDepthGain *
                CmykWaveMath.FidelityCarrierScale;
        }
        var depthNormalization = 1.0;
        if (!state.HasContrastRows &&
            waveAmplitude <
            uncappedWaveAmplitude - 1e-12)
        {
            var intensityFill = Math.Min(
                1.0,
                1.0 -
                CmykWaveMath.DepthIntensityHeadroom +
                (CmykWaveMath.DepthIntensityHeadroom *
                 Math.Min(
                     1.5,
                     Math.Max(0.0, state.DepthIntensity)) /
                 1.5));
            waveAmplitude *= intensityFill;
            var depthPeak = 0.0;
            for (var rowIndex = 0;
                 rowIndex < state.SmoothedTone.Length;
                 rowIndex++)
            {
                for (var column = 0;
                     column < state.XValues.Count;
                     column++)
                {
                    if (state.CoverageRows[rowIndex][column] >=
                        CmykWaveMath.InkFloor)
                    {
                        depthPeak = Math.Max(
                            depthPeak,
                            state.SmoothedTone[rowIndex][column]);
                    }
                }
            }
            if (depthPeak > 1e-12)
            {
                depthNormalization = 1.0 / depthPeak;
            }
        }
        var boundedAmplitudes =
            new double[state.RowYs.Count][];
        for (var rowIndex = 0;
             rowIndex < state.RowYs.Count;
             rowIndex++)
        {
            boundedAmplitudes[rowIndex] =
                new double[state.XValues.Count];
            for (var column = 0;
                 column < state.XValues.Count;
                 column++)
            {
                var value = Math.Min(
                    1.0,
                    state.AmplitudeTone[rowIndex][column] *
                    depthNormalization);
                boundedAmplitudes[rowIndex][column] =
                    waveAmplitude * value;
            }
        }
        for (var column = 0;
             column < state.XValues.Count;
             column++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var columnAmplitudes =
                new double[state.RowYs.Count];
            for (var rowIndex = 0;
                 rowIndex < state.RowYs.Count;
                 rowIndex++)
            {
                columnAmplitudes[rowIndex] =
                    boundedAmplitudes[rowIndex][column];
            }
            var boundedColumn =
                state.FidelityRowDensity
                    ? CmykWaveMath
                        .BoundVisibleFixedBaselineAmplitudes(
                            columnAmplitudes,
                            Enumerable.Range(
                                    0,
                                    state.RowYs.Count)
                                .Select(
                                    rowIndex =>
                                        state.DensityVisible[
                                            rowIndex][column])
                                .ToArray(),
                            state.Spacing,
                            analyticClearance)
                    : CmykWaveMath.BoundFixedBaselineAmplitudes(
                        columnAmplitudes,
                        availableStep);
            for (var rowIndex = 0;
                 rowIndex < state.RowYs.Count;
                 rowIndex++)
            {
                boundedAmplitudes[rowIndex][column] =
                    boundedColumn[rowIndex];
            }
        }

        Point2?[][] Candidate(double[][] scales)
        {
            return CandidatePositions(
                state,
                scales,
                (row, column) =>
                    boundedAmplitudes[row][column] *
                    Math.Sin(rowPhases[row][column]));
        }

        double[][] Uniform(double value)
        {
            return state.RowYs
                .Select(
                    _ => Enumerable.Repeat(
                            value,
                            state.XValues.Count)
                        .ToArray())
                .ToArray();
        }

        Point2?[][] finalPositions;
        double[][] scaleMatrix;
        double[] rowClearanceScales;
        if (tightParallelCarrier)
        {
            var lowScale = 0.0;
            var highScale = 1.0;
            var scaled = Candidate(Uniform(1.0));
            if (CmykWaveGeometry.WaveClearanceOk(
                    scaled,
                    clearanceTarget,
                    trimEndpoints: true))
            {
                lowScale = 1.0;
                finalPositions = scaled;
            }
            else
            {
                var best = Candidate(Uniform(0.0));
                for (var iteration = 0;
                     iteration < 20;
                     iteration++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var middle =
                        0.5 * (lowScale + highScale);
                    var candidate = Candidate(Uniform(middle));
                    if (CmykWaveGeometry.WaveClearanceOk(
                            candidate,
                            clearanceTarget,
                            trimEndpoints: true))
                    {
                        lowScale = middle;
                        best = candidate;
                    }
                    else
                    {
                        highScale = middle;
                    }
                }
                finalPositions = best;
            }
            scaleMatrix = Uniform(lowScale);
            rowClearanceScales =
                Enumerable.Repeat(
                        lowScale,
                        state.RowYs.Count)
                    .ToArray();
        }
        else
        {
            scaleMatrix = Uniform(1.0);
            finalPositions = Candidate(scaleMatrix);
            for (var iteration = 0;
                 iteration < 16;
                 iteration++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var conflicts =
                    CmykWaveGeometry.WaveClearanceConflictRows(
                        finalPositions,
                        clearanceTarget,
                        trimEndpoints:
                            state.FidelityRowDensity);
                if (conflicts.Count == 0)
                {
                    break;
                }
                var localConflicts =
                    CmykWaveGeometry
                        .WaveClearanceConflictColumns(
                            finalPositions,
                            state.RowYs,
                            clearanceTarget);
                var changed = false;
                if (localConflicts.Count > 0)
                {
                    var neighbourSpan = Math.Max(
                        1,
                        (int)Math.Round(
                            0.12 /
                            state.SampleStep));
                    foreach (var (rowIndex, columns) in
                             localConflicts)
                    {
                        foreach (var (column, factor) in columns)
                        {
                            var low = Math.Max(
                                0,
                                column - neighbourSpan);
                            var high = Math.Min(
                                state.XValues.Count,
                                column + neighbourSpan + 1);
                            for (var local = low;
                                 local < high;
                                 local++)
                            {
                                if (scaleMatrix[rowIndex][local] <=
                                    0.01)
                                {
                                    continue;
                                }
                                scaleMatrix[rowIndex][local] *=
                                    factor;
                                changed = true;
                            }
                        }
                    }
                }
                if (!changed)
                {
                    foreach (var rowIndex in conflicts)
                    {
                        if (scaleMatrix[rowIndex].Min() <= 0.01)
                        {
                            continue;
                        }
                        for (var column = 0;
                             column <
                             scaleMatrix[rowIndex].Length;
                             column++)
                        {
                            scaleMatrix[rowIndex][column] *= 0.65;
                        }
                        changed = true;
                    }
                }
                if (!changed)
                {
                    break;
                }
                finalPositions = Candidate(scaleMatrix);
            }
            if (!CmykWaveGeometry.WaveClearanceOk(
                    finalPositions,
                    clearanceTarget,
                    trimEndpoints:
                        state.FidelityRowDensity))
            {
                var flat = Uniform(0.0);
                var flatPositions = Candidate(flat);
                if (!CmykWaveGeometry.WaveClearanceOk(
                        flatPositions,
                        clearanceTarget,
                        trimEndpoints:
                            state.FidelityRowDensity))
                {
                    throw new InvalidOperationException(
                        "Wave screen cannot keep the fixed baseline rows apart.");
                }
                finalPositions = flatPositions;
                scaleMatrix = flat;
            }
            rowClearanceScales = scaleMatrix
                .Select(row => row.Min())
                .ToArray();
        }
        return new WavePositionResult(
            finalPositions,
            rowClearanceScales
                .Select(value => (double?)value)
                .ToArray(),
            state.TightFidelityLattice
                ? "normal_offset_parallel_rows"
                : "fixed_baselines");
    }

    private static WavePositionResult ZeroAnchoredWave(
        WavePositionState state,
        CancellationToken cancellationToken)
    {
        var clearance = ClearanceForState(state);
        if (clearance >
            state.Spacing + Epsilon)
        {
            throw new InvalidOperationException(
                "Wave screen cannot keep adjacent pen strokes apart: the effective pitch is smaller than the pen width plus edge gap.");
        }

        Point2?[][] Candidate(double depthScale)
        {
            var positions = EmptyPositions(state);
            for (var column = 0;
                 column < state.XValues.Count;
                 column++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var x = state.XValues[column];
                for (var rowIndex = 0;
                     rowIndex < state.RowYs.Count;
                     rowIndex++)
                {
                    if (state.CoverageRows[rowIndex][column] <
                        CmykWaveMath.InkFloor)
                    {
                        continue;
                    }
                    var offset =
                        state.AmplitudeMaximum *
                        depthScale *
                        state.SmoothedTone[rowIndex][column] *
                        Math.Sin(state.BasePhases[column]);
                    positions[rowIndex][column] =
                        new Point2(
                            x,
                            state.RowYs[rowIndex] + offset);
                }
            }
            return positions;
        }

        var positions = Candidate(1.0);
        if (!CmykWaveGeometry.WaveClearanceOk(
                positions,
                clearance))
        {
            var flat = Candidate(0.0);
            if (!CmykWaveGeometry.WaveClearanceOk(
                    flat,
                    clearance))
            {
                throw new InvalidOperationException(
                    "Wave screen cannot keep adjacent pen strokes apart: the effective pitch is too small for the configured pen width and edge gap.");
            }
            var low = 0.0;
            var high = 1.0;
            var best = flat;
            for (var step = 0;
                 step < 7;
                 step++)
            {
                var depthScale =
                    0.5 * (low + high);
                var candidate = Candidate(depthScale);
                if (CmykWaveGeometry.WaveClearanceOk(
                        candidate,
                        clearance))
                {
                    low = depthScale;
                    best = candidate;
                }
                else
                {
                    high = depthScale;
                }
            }
            positions = best;
        }
        return new WavePositionResult(
            positions,
            new double?[state.RowYs.Count],
            "phase_locked_row_depth");
    }

    private static WavePositionResult BoundedRowDepthWave(
        WavePositionState state)
    {
        var maximumToneStep = Math.Min(
            1.0,
            state.Spacing * 0.12 /
            state.AmplitudeMaximum);
        var depthTone =
            new double[state.XValues.Count][];
        for (var column = 0;
             column < state.XValues.Count;
             column++)
        {
            var values = new double[state.SmoothedTone.Length];
            for (var rowIndex = 0;
                 rowIndex < state.SmoothedTone.Length;
                 rowIndex++)
            {
                var current =
                    state.SmoothedTone[rowIndex][column];
                if (rowIndex > 0)
                {
                    current =
                        values[rowIndex - 1] +
                        Math.Clamp(
                            current - values[rowIndex - 1],
                            -maximumToneStep,
                            maximumToneStep);
                }
                values[rowIndex] = current;
            }
            depthTone[column] = values;
        }
        var positions = EmptyPositions(state);
        for (var rowIndex = 0;
             rowIndex < state.RowYs.Count;
             rowIndex++)
        {
            for (var column = 0;
                 column < state.XValues.Count;
                 column++)
            {
                if (state.CoverageRows[rowIndex][column] >=
                    CmykWaveMath.InkFloor)
                {
                    var offset =
                        state.AmplitudeMaximum *
                        depthTone[column][rowIndex] *
                        Math.Sin(state.BasePhases[column]);
                    positions[rowIndex][column] =
                        new Point2(
                            state.XValues[column],
                            state.RowYs[rowIndex] + offset);
                }
            }
        }
        return new WavePositionResult(
            positions,
            new double?[state.RowYs.Count],
            "bounded_row_depth");
    }

    private static Point2?[][] CandidatePositions(
        WavePositionState state,
        IReadOnlyList<double[]> scales,
        Func<int, int, double> offset)
    {
        var positions = EmptyPositions(state);
        for (var rowIndex = 0;
             rowIndex < state.RowYs.Count;
             rowIndex++)
        {
            for (var column = 0;
                 column < state.XValues.Count;
                 column++)
            {
                if (state.CoverageRows[rowIndex][column] <
                    CmykWaveMath.InkFloor)
                {
                    continue;
                }
                positions[rowIndex][column] =
                    new Point2(
                        state.XValues[column],
                        state.RowYs[rowIndex] +
                        (scales[rowIndex][column] *
                         offset(rowIndex, column)));
            }
        }
        return positions;
    }

    private static Point2?[][] EmptyPositions(
        WavePositionState state)
    {
        return state.RowYs
            .Select(
                _ => new Point2?[state.XValues.Count])
            .ToArray();
    }

    private static double CommonFrequencyVariation(
        WavePositionState state,
        double span,
        int column,
        double phaseOffset)
    {
        if (state.FrequencyVariation <= Epsilon)
        {
            return 0.0;
        }
        var x = state.XValues[column] - state.MinimumX;
        return
            state.FrequencyVariation *
            ((0.6 *
              Math.Sin(
                  (2.0 *
                   Math.PI *
                   x /
                   Math.Max(
                       span * 0.71,
                       state.Wavelength * 5.0)) +
                  (phaseOffset * 0.37))) +
             (0.4 *
              Math.Sin(
                  (2.0 *
                   Math.PI *
                   x /
                   Math.Max(
                       span * 0.29,
                       state.Wavelength * 2.2)) +
                  (phaseOffset * 0.83))));
    }

    private static double ClearanceForState(
        WavePositionState state)
    {
        // The caller only reaches the clearance-sensitive branches for
        // Wave styles whose edge gap matches the option-derived clearance.
        return state.ClearanceMm;
    }
}
