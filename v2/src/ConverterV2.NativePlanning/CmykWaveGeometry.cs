using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

internal readonly record struct CmykWaveSegment(
    Point2 Start,
    Point2 End);

internal sealed record CmykWaveVisibleRow(
    int RowIndex,
    IReadOnlyList<CmykWaveSegment> Segments,
    double MinimumX,
    double MaximumX,
    double MinimumY,
    double MaximumY);

internal static class CmykWaveGeometry
{
    private const double Epsilon = 1e-9;

    public static IReadOnlyList<CmykWaveSegment> PolylineSegments(
        IReadOnlyList<Point2?> points)
    {
        var result = new List<CmykWaveSegment>();
        for (var index = 1;
             index < points.Count;
             index++)
        {
            if (points[index - 1] is { } first &&
                points[index] is { } second)
            {
                result.Add(new CmykWaveSegment(first, second));
            }
        }
        return result;
    }

    public static IReadOnlyList<CmykWaveSegment> InteriorRunSegments(
        IReadOnlyList<Point2?> row,
        int trimSegments = 1)
    {
        trimSegments = Math.Max(0, trimSegments);
        var result = new List<CmykWaveSegment>();
        var current = new List<Point2?>();
        for (var index = 0;
             index <= row.Count;
             index++)
        {
            if (index < row.Count &&
                row[index] is { } point)
            {
                current.Add(point);
                continue;
            }
            if (current.Count >= 2)
            {
                var segments = PolylineSegments(current);
                if (trimSegments > 0 &&
                    segments.Count > (2 * trimSegments))
                {
                    for (var segment = trimSegments;
                         segment < segments.Count - trimSegments;
                         segment++)
                    {
                        result.Add(segments[segment]);
                    }
                }
                else
                {
                    result.AddRange(segments);
                }
            }
            current.Clear();
        }
        return result;
    }

    public static bool PolylinePairIsClear(
        IReadOnlyList<CmykWaveSegment> firstSegments,
        IReadOnlyList<CmykWaveSegment> secondSegments,
        double minimum)
    {
        if (firstSegments.Count == 0 ||
            secondSegments.Count == 0)
        {
            return true;
        }
        var secondIndex = 0;
        foreach (var first in firstSegments)
        {
            var firstMinimumX =
                Math.Min(first.Start.X, first.End.X);
            var firstMaximumX =
                Math.Max(first.Start.X, first.End.X);
            while (secondIndex < secondSegments.Count &&
                   Math.Max(
                       secondSegments[secondIndex].Start.X,
                       secondSegments[secondIndex].End.X) <
                   firstMinimumX - minimum)
            {
                secondIndex++;
            }
            var checkIndex = secondIndex;
            while (checkIndex < secondSegments.Count)
            {
                var second = secondSegments[checkIndex];
                var secondMinimumX =
                    Math.Min(second.Start.X, second.End.X);
                var secondMaximumX =
                    Math.Max(second.Start.X, second.End.X);
                if (secondMinimumX >
                    firstMaximumX + minimum)
                {
                    break;
                }
                if (SegmentDistance(
                        first.Start,
                        first.End,
                        second.Start,
                        second.End) <
                    minimum - Epsilon)
                {
                    return false;
                }
                checkIndex++;
            }
        }
        return true;
    }

    public static bool UpperPolylineStaysAbove(
        IReadOnlyList<CmykWaveSegment> lowerSegments,
        IReadOnlyList<CmykWaveSegment> upperSegments,
        double tolerance = Epsilon)
    {
        foreach (var lower in lowerSegments)
        {
            var lowerMinimumX =
                Math.Min(lower.Start.X, lower.End.X);
            var lowerMaximumX =
                Math.Max(lower.Start.X, lower.End.X);
            foreach (var upper in upperSegments)
            {
                var overlapStart = Math.Max(
                    lowerMinimumX,
                    Math.Min(upper.Start.X, upper.End.X));
                var overlapEnd = Math.Min(
                    lowerMaximumX,
                    Math.Max(upper.Start.X, upper.End.X));
                if (overlapStart > overlapEnd + tolerance)
                {
                    continue;
                }
                var startGap =
                    InterpolateY(lower, overlapStart) -
                    InterpolateY(upper, overlapStart);
                var endGap =
                    InterpolateY(lower, overlapEnd) -
                    InterpolateY(upper, overlapEnd);
                if (startGap < -tolerance ||
                    endGap < -tolerance)
                {
                    return false;
                }
            }
        }
        return true;
    }

    public static bool WaveClearanceOk(
        IReadOnlyList<IReadOnlyList<Point2?>> positions,
        double minimumClearanceMm,
        bool trimEndpoints = false)
    {
        var minimumClearance =
            Math.Max(0.0, minimumClearanceMm);
        var visibleRows = VisibleRowGeometry(
            positions,
            trimEndpoints);
        for (var visibleIndex = 0;
             visibleIndex < visibleRows.Count;
             visibleIndex++)
        {
            var upper = visibleRows[visibleIndex];
            for (var lowerIndex = visibleIndex + 1;
                 lowerIndex < visibleRows.Count;
                 lowerIndex++)
            {
                var lower = visibleRows[lowerIndex];
                if (!RowBoxesCanConflict(
                        upper,
                        lower,
                        minimumClearance))
                {
                    continue;
                }
                if (!OrderedRowsAreClear(
                        upper.Segments,
                        lower.Segments,
                        minimumClearance))
                {
                    return false;
                }
            }
        }
        return true;
    }

    public static HashSet<int> WaveClearanceConflictRows(
        IReadOnlyList<IReadOnlyList<Point2?>> positions,
        double minimumClearanceMm,
        bool trimEndpoints = false)
    {
        var minimumClearance =
            Math.Max(0.0, minimumClearanceMm);
        var visibleRows = VisibleRowGeometry(
            positions,
            trimEndpoints);
        var conflicts = new HashSet<int>();
        for (var visibleIndex = 0;
             visibleIndex < visibleRows.Count;
             visibleIndex++)
        {
            var upper = visibleRows[visibleIndex];
            for (var lowerIndex = visibleIndex + 1;
                 lowerIndex < visibleRows.Count;
                 lowerIndex++)
            {
                var lower = visibleRows[lowerIndex];
                if (!RowBoxesCanConflict(
                        upper,
                        lower,
                        minimumClearance))
                {
                    continue;
                }
                if (!OrderedRowsAreClear(
                        upper.Segments,
                        lower.Segments,
                        minimumClearance))
                {
                    conflicts.Add(upper.RowIndex);
                    conflicts.Add(lower.RowIndex);
                }
            }
        }
        return conflicts;
    }

    public static Dictionary<int, Dictionary<int, double>>
        WaveClearanceConflictColumns(
            IReadOnlyList<IReadOnlyList<Point2?>> positions,
            IReadOnlyList<double> baselines,
            double minimumClearanceMm)
    {
        var minimumClearance =
            Math.Max(0.0, minimumClearanceMm);
        var visible = new List<(int Index, IReadOnlyList<Point2?> Row)>();
        for (var index = 0;
             index < positions.Count;
             index++)
        {
            if (positions[index].Any(point => point is not null))
            {
                visible.Add((index, positions[index]));
            }
        }
        var conflicts =
            new Dictionary<int, Dictionary<int, double>>();
        for (var visibleIndex = 0;
             visibleIndex + 1 < visible.Count;
             visibleIndex++)
        {
            var (upperIndex, upper) = visible[visibleIndex];
            var (lowerIndex, lower) = visible[visibleIndex + 1];
            var count = Math.Min(upper.Count, lower.Count);
            for (var column = 0;
                 column < count;
                 column++)
            {
                if (upper[column] is not { } upperPoint ||
                    lower[column] is not { } lowerPoint ||
                    lowerPoint.Y - upperPoint.Y >=
                    minimumClearance - Epsilon)
                {
                    continue;
                }
                var upperOffset =
                    Math.Abs(upperPoint.Y - baselines[upperIndex]);
                var lowerOffset =
                    Math.Abs(lowerPoint.Y - baselines[lowerIndex]);
                var smallerIndex =
                    upperOffset <= lowerOffset
                        ? upperIndex
                        : lowerIndex;
                var largerIndex =
                    smallerIndex == upperIndex
                        ? lowerIndex
                        : upperIndex;
                AddConflict(
                    conflicts,
                    smallerIndex,
                    column,
                    0.65);
                AddConflict(
                    conflicts,
                    largerIndex,
                    column,
                    0.90);
            }
        }
        return conflicts;
    }

    public static double ClearanceLimitedWaveAmplitude(
        double requestedAmplitude,
        double spacing,
        double clearance,
        double maximumAmplitudeDifference,
        double maximumPhaseSlope)
    {
        var requested =
            Math.Max(0.0, requestedAmplitude);
        spacing = Math.Max(0.0, spacing);
        clearance = Math.Max(0.0, clearance);
        var difference =
            Math.Max(0.0, maximumAmplitudeDifference);
        var phaseSlope =
            Math.Max(0.0, maximumPhaseSlope);
        if (requested <= 1e-12 ||
            spacing <= clearance)
        {
            return spacing <= clearance ? 0.0 : requested;
        }

        bool IsClear(double amplitude)
        {
            for (var sample = 0; sample < 64; sample++)
            {
                var phase =
                    Math.PI * sample / 63.0;
                var vertical =
                    spacing -
                    (difference * Math.Abs(Math.Sin(phase)));
                var tangent =
                    amplitude *
                    phaseSlope *
                    Math.Abs(Math.Cos(phase));
                if (vertical /
                    Math.Sqrt(1.0 + (tangent * tangent)) <
                    clearance)
                {
                    return false;
                }
            }
            return true;
        }

        if (IsClear(requested))
        {
            return requested;
        }
        var low = 0.0;
        var high = requested;
        for (var iteration = 0;
             iteration < 28;
             iteration++)
        {
            var middle = 0.5 * (low + high);
            if (IsClear(middle))
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }
        return low;
    }

    private static List<CmykWaveVisibleRow> VisibleRowGeometry(
        IReadOnlyList<IReadOnlyList<Point2?>> positions,
        bool trimEndpoints)
    {
        var result = new List<CmykWaveVisibleRow>();
        for (var rowIndex = 0;
             rowIndex < positions.Count;
             rowIndex++)
        {
            var row = positions[rowIndex];
            var segments = PolylineSegments(row);
            if (segments.Count == 0)
            {
                continue;
            }
            if (trimEndpoints && segments.Count > 2)
            {
                segments = InteriorRunSegments(
                    row,
                    CmykWaveMath.FidelityClearanceBoundaryTrimSegments);
            }
            if (segments.Count == 0)
            {
                continue;
            }
            var minimumX = double.PositiveInfinity;
            var maximumX = double.NegativeInfinity;
            var minimumY = double.PositiveInfinity;
            var maximumY = double.NegativeInfinity;
            foreach (var segment in segments)
            {
                minimumX = Math.Min(
                    minimumX,
                    Math.Min(segment.Start.X, segment.End.X));
                maximumX = Math.Max(
                    maximumX,
                    Math.Max(segment.Start.X, segment.End.X));
                minimumY = Math.Min(
                    minimumY,
                    Math.Min(segment.Start.Y, segment.End.Y));
                maximumY = Math.Max(
                    maximumY,
                    Math.Max(segment.Start.Y, segment.End.Y));
            }
            result.Add(
                new CmykWaveVisibleRow(
                    rowIndex,
                    segments,
                    minimumX,
                    maximumX,
                    minimumY,
                    maximumY));
        }
        return result;
    }

    private static bool RowBoxesCanConflict(
        CmykWaveVisibleRow upper,
        CmykWaveVisibleRow lower,
        double minimumClearance)
    {
        if (lower.MaximumX <
                upper.MinimumX - minimumClearance ||
            lower.MinimumX >
                upper.MaximumX + minimumClearance)
        {
            return false;
        }
        return lower.MinimumY <
               upper.MaximumY +
               minimumClearance -
               Epsilon;
    }

    private static bool OrderedRowsAreClear(
        IReadOnlyList<CmykWaveSegment> upperSegments,
        IReadOnlyList<CmykWaveSegment> lowerSegments,
        double minimumClearance)
    {
        return minimumClearance <= Epsilon
            ? UpperPolylineStaysAbove(
                lowerSegments,
                upperSegments)
            : PolylinePairIsClear(
                upperSegments,
                lowerSegments,
                minimumClearance);
    }

    private static double InterpolateY(
        CmykWaveSegment segment,
        double x)
    {
        var deltaX = segment.End.X - segment.Start.X;
        var fraction = Math.Abs(deltaX) > 1e-12
            ? Math.Clamp(
                (x - segment.Start.X) / deltaX,
                0.0,
                1.0)
            : 0.0;
        return segment.Start.Y +
               (fraction *
                (segment.End.Y - segment.Start.Y));
    }

    private static double SegmentDistance(
        Point2 firstStart,
        Point2 firstEnd,
        Point2 secondStart,
        Point2 secondEnd)
    {
        var firstX = firstEnd.X - firstStart.X;
        var firstY = firstEnd.Y - firstStart.Y;
        var secondX = secondEnd.X - secondStart.X;
        var secondY = secondEnd.Y - secondStart.Y;
        var denominator =
            (firstX * secondY) -
            (firstY * secondX);
        if (Math.Abs(denominator) > 1e-12)
        {
            var deltaX = secondStart.X - firstStart.X;
            var deltaY = secondStart.Y - firstStart.Y;
            var firstFraction =
                ((deltaX * secondY) -
                 (deltaY * secondX)) /
                denominator;
            var secondFraction =
                ((deltaX * firstY) -
                 (deltaY * firstX)) /
                denominator;
            if (firstFraction is >= 0.0 and <= 1.0 &&
                secondFraction is >= 0.0 and <= 1.0)
            {
                return 0.0;
            }
        }
        return Math.Min(
            PointSegmentDistance(
                firstStart,
                secondStart,
                secondEnd),
            Math.Min(
                PointSegmentDistance(
                    firstEnd,
                    secondStart,
                    secondEnd),
                Math.Min(
                    PointSegmentDistance(
                        secondStart,
                        firstStart,
                        firstEnd),
                    PointSegmentDistance(
                        secondEnd,
                        firstStart,
                        firstEnd))));
    }

    private static double PointSegmentDistance(
        Point2 point,
        Point2 start,
        Point2 end)
    {
        var vectorX = end.X - start.X;
        var vectorY = end.Y - start.Y;
        var lengthSquared =
            (vectorX * vectorX) +
            (vectorY * vectorY);
        if (lengthSquared <= 1e-18)
        {
            return Math.Sqrt(
                ((point.X - start.X) *
                 (point.X - start.X)) +
                ((point.Y - start.Y) *
                 (point.Y - start.Y)));
        }
        var fraction = Math.Clamp(
            (((point.X - start.X) * vectorX) +
             ((point.Y - start.Y) * vectorY)) /
            lengthSquared,
            0.0,
            1.0);
        var deltaX =
            point.X - (start.X + (fraction * vectorX));
        var deltaY =
            point.Y - (start.Y + (fraction * vectorY));
        return Math.Sqrt(
            (deltaX * deltaX) +
            (deltaY * deltaY));
    }

    private static void AddConflict(
        IDictionary<int, Dictionary<int, double>> conflicts,
        int rowIndex,
        int column,
        double factor)
    {
        if (!conflicts.TryGetValue(
                rowIndex,
                out var rowConflicts))
        {
            rowConflicts = new Dictionary<int, double>();
            conflicts[rowIndex] = rowConflicts;
        }
        rowConflicts[column] =
            rowConflicts.TryGetValue(
                column,
                out var existing)
                ? Math.Min(existing, factor)
                : factor;
    }
}
