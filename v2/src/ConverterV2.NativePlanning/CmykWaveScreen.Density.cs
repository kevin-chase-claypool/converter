namespace ConverterV2.NativePlanning;

public static partial class CmykWaveScreen
{
    private static bool[][] BuildFidelityDensityVisibility(
        int rowCount,
        IReadOnlyList<double> xValues,
        double minimumX,
        double spacing,
        double[][] coverageRows,
        double[][] quantityRows,
        double[][] densityTone,
        IReadOnlyList<double[]> contrastRows,
        CmykWaveOptions options,
        bool tightFidelityLattice,
        out double[][] gatedCoverageRows)
    {
        var densityGain = Math.Max(
            0.1,
            options.FidelityDensityGain);
        var penDiameter = Math.Max(
            0.0,
            options.PenDiameterMm);
        var lineCoverage = Math.Clamp(
            CmykWaveMath.FidelityLineCoverageScale *
            penDiameter /
            spacing,
            0.02,
            1.0);
        var cellWidth = Math.Clamp(
            spacing *
            Math.Max(0.01, options.FidelityCellPitches),
            CmykWaveMath.FidelityMinCellMm,
            CmykWaveMath.FidelityMaxCellMm);
        var cellIndexes = xValues
            .Select(x => (int)((x - minimumX) / cellWidth))
            .ToArray();
        var cellCount = cellIndexes.Length == 0
            ? 0
            : Math.Max(cellIndexes.Max() + 1, 0);
        var contrastRowsByCell =
            new Dictionary<int, Dictionary<int, List<double>>>();
        for (var rowIndex = 0;
             rowIndex < contrastRows.Count;
             rowIndex++)
        {
            var row = contrastRows[rowIndex];
            for (var valueIndex = 0;
                 valueIndex < cellIndexes.Length;
                 valueIndex++)
            {
                var cellIndex = cellIndexes[valueIndex];
                if (!contrastRowsByCell.TryGetValue(
                        cellIndex,
                        out var rowSamples))
                {
                    rowSamples =
                        new Dictionary<int, List<double>>();
                    contrastRowsByCell[cellIndex] = rowSamples;
                }
                if (!rowSamples.TryGetValue(
                        rowIndex,
                        out var samples))
                {
                    samples = [];
                    rowSamples[rowIndex] = samples;
                }
                samples.Add(row[valueIndex]);
            }
        }
        var contrastCells =
            new Dictionary<int, int[]>();
        if (!tightFidelityLattice)
        {
            foreach (var (cellIndex, rowSamples) in
                     contrastRowsByCell)
            {
                var highRows = rowSamples
                    .Where(
                        pair =>
                            (pair.Value.Count == 0
                                ? 0.0
                                : pair.Value.Max()) >=
                            CmykWaveMath
                                .FidelityContrastContinuityThreshold)
                    .Select(pair => pair.Key)
                    .ToArray();
                if (highRows.Length == 0)
                {
                    continue;
                }
                var selectedRows = Enumerable
                    .Range(0, rowCount)
                    .Where(index => index % 2 == 0)
                    .ToArray();
                foreach (var candidate in new[]
                         {
                             cellIndex - 1,
                             cellIndex,
                             cellIndex + 1
                         })
                {
                    if (candidate >= 0 &&
                        candidate < cellCount)
                    {
                        contrastCells[candidate] = selectedRows;
                    }
                }
            }
        }
        var densityVisible = new bool[rowCount][];
        for (var rowIndex = 0;
             rowIndex < rowCount;
             rowIndex++)
        {
            var thresholds =
                CmykWaveMath.OrderedDensityThresholds(
                    options.Seed,
                    tightFidelityLattice ? 0 : rowIndex,
                    cellCount);
            var cellSamples =
                new Dictionary<int, List<double>>();
            var sceneCellSamples =
                new Dictionary<int, List<double>>();
            for (var valueIndex = 0;
                 valueIndex < cellIndexes.Length;
                 valueIndex++)
            {
                var cellIndex = cellIndexes[valueIndex];
                if (!cellSamples.TryGetValue(
                        cellIndex,
                        out var samples))
                {
                    samples = [];
                    cellSamples[cellIndex] = samples;
                }
                samples.Add(
                    quantityRows[rowIndex][valueIndex]);
                if (!sceneCellSamples.TryGetValue(
                        cellIndex,
                        out var sceneSamples))
                {
                    sceneSamples = [];
                    sceneCellSamples[cellIndex] = sceneSamples;
                }
                sceneSamples.Add(
                    densityTone[rowIndex][valueIndex]);
            }
            var visibleCells =
                new Dictionary<int, bool>();
            foreach (var (cellIndex, samples) in cellSamples)
            {
                var sceneSamples =
                    sceneCellSamples.TryGetValue(
                        cellIndex,
                        out var available)
                        ? available
                        : [0.0];
                var sceneTone =
                    sceneSamples.Sum() /
                    Math.Max(sceneSamples.Count, 1);
                var coverage =
                    samples.Sum() /
                    Math.Max(samples.Count, 1);
                var sceneProbability =
                    CmykWaveMath.FidelityDensityProbability(
                        sceneTone,
                        densityGain);
                var coverageProbability = Math.Min(
                    1.0,
                    coverage / lineCoverage);
                var dutyScale =
                    CmykWaveMath.FidelityChannelDutyScale(
                        sceneProbability,
                        coverageProbability);
                var toneProbability =
                    sceneProbability * dutyScale;
                visibleCells[cellIndex] =
                    coverage >= CmykWaveMath.InkFloor &&
                    thresholds[cellIndex] <= toneProbability;
            }
            var visibleValues =
                new bool[cellCount];
            var cellCoverage = new double[cellCount];
            for (var cellIndex = 0;
                 cellIndex < cellCount;
                 cellIndex++)
            {
                visibleValues[cellIndex] =
                    visibleCells.GetValueOrDefault(
                        cellIndex,
                        false);
                cellCoverage[cellIndex] =
                    cellSamples.TryGetValue(
                        cellIndex,
                        out var samples) &&
                    samples.Count > 0
                        ? samples.Average()
                        : 0.0;
            }
            visibleValues =
                CmykWaveMath.FillShortDensityGaps(
                    visibleValues,
                    cellCoverage,
                    CmykWaveMath.FidelityBridgeMinCoverage *
                    lineCoverage,
                    CmykWaveMath.FidelityBridgeCells);
            if (contrastCells.Count > 0)
            {
                foreach (var (cellIndex, selectedRows) in
                         contrastCells)
                {
                    if (selectedRows.Contains(rowIndex))
                    {
                        visibleValues[cellIndex] = true;
                    }
                    else if (selectedRows.Any(
                                 selected =>
                                     Math.Abs(
                                         rowIndex -
                                         selected) <= 1))
                    {
                        visibleValues[cellIndex] = false;
                    }
                }
            }
            var visibleRow = new bool[xValues.Count];
            for (var valueIndex = 0;
                 valueIndex < xValues.Count;
                 valueIndex++)
            {
                visibleRow[valueIndex] =
                    visibleValues[cellIndexes[valueIndex]] &&
                    coverageRows[rowIndex][valueIndex] >=
                    CmykWaveMath.InkFloor;
            }
            densityVisible[rowIndex] = visibleRow;
        }
        gatedCoverageRows = new double[rowCount][];
        for (var rowIndex = 0;
             rowIndex < rowCount;
             rowIndex++)
        {
            var row = new double[xValues.Count];
            for (var column = 0;
                 column < row.Length;
                 column++)
            {
                row[column] =
                    densityVisible[rowIndex][column]
                        ? coverageRows[rowIndex][column]
                        : 0.0;
            }
            gatedCoverageRows[rowIndex] = row;
        }
        return densityVisible;
    }
}
