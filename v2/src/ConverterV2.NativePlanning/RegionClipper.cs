using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

internal static class RegionClipper
{
    private const double Epsilon = 1e-9;

    public static IReadOnlyList<Point2[]> ClipSegment(
        Point2 start,
        Point2 end,
        IReadOnlyList<Point2[]> polygons,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var splits = new List<double> { 0.0, 1.0 };
        foreach (var polygon in polygons)
        {
            for (var edgeIndex = 1;
                 edgeIndex < polygon.Length;
                 edgeIndex++)
            {
                if (TrySegmentIntersection(
                        start,
                        end,
                        polygon[edgeIndex - 1],
                        polygon[edgeIndex],
                        out var fraction))
                {
                    splits.Add(fraction);
                }
            }
        }
        splits.Sort();
        var unique = DeduplicateFractions(splits);
        var result = new List<Point2[]>();
        for (var splitIndex = 1;
             splitIndex < unique.Count;
             splitIndex++)
        {
            var first = unique[splitIndex - 1];
            var second = unique[splitIndex];
            if (second - first <= Epsilon)
            {
                continue;
            }
            var midpoint = Interpolate(
                start,
                end,
                (first + second) / 2.0);
            if (!PointInside(midpoint, polygons))
            {
                continue;
            }
            var clippedStart = Interpolate(start, end, first);
            var clippedEnd = Interpolate(start, end, second);
            if (clippedStart.DistanceTo(clippedEnd) > 1e-8)
            {
                result.Add([clippedStart, clippedEnd]);
            }
        }
        return result;
    }

    public static IReadOnlyList<Point2[]> ClipPolyline(
        IReadOnlyList<Point2> points,
        IReadOnlyList<Point2[]> polygons,
        CancellationToken cancellationToken)
    {
        var result = new List<Point2[]>();
        for (var index = 1; index < points.Count; index++)
        {
            result.AddRange(
                ClipSegment(
                    points[index - 1],
                    points[index],
                    polygons,
                    cancellationToken));
        }
        return result;
    }

    public static IReadOnlyList<Point2[]> ChainSegments(
        IReadOnlyList<Point2[]> segments,
        int precision = 5,
        CancellationToken cancellationToken = default)
    {
        var clean = segments
            .Where(
                segment =>
                    segment.Length >= 2 &&
                    segment[0].DistanceTo(segment[^1]) > Epsilon)
            .Select(segment => (Start: segment[0], End: segment[^1]))
            .ToArray();
        if (clean.Length == 0)
        {
            return [];
        }

        var points = new Dictionary<(double X, double Y), Point2>();
        var adjacency =
            new Dictionary<(double X, double Y), List<(int Edge, (double X, double Y) Other)>>();
        for (var index = 0; index < clean.Length; index++)
        {
            var firstKey = Key(clean[index].Start, precision);
            var secondKey = Key(clean[index].End, precision);
            points.TryAdd(firstKey, clean[index].Start);
            points.TryAdd(secondKey, clean[index].End);
            AddAdjacency(adjacency, firstKey, secondKey, index);
            AddAdjacency(adjacency, secondKey, firstKey, index);
        }

        var unused = new HashSet<int>(
            Enumerable.Range(0, clean.Length));
        var paths = new List<Point2[]>();
        while (unused.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var start = ChooseStart(adjacency, unused);
            if (start is null)
            {
                break;
            }
            var path = new List<(double X, double Y)> { start.Value };
            var current = start.Value;
            (double X, double Y)? previous = null;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var next = TakeNext(
                    adjacency,
                    unused,
                    current,
                    previous);
                if (next is null)
                {
                    break;
                }
                unused.Remove(next.Value.Edge);
                previous = current;
                current = next.Value.Other;
                path.Add(current);
            }
            if (path.Count >= 2)
            {
                paths.Add(
                    path.Select(key => points[key]).ToArray());
            }
        }
        return paths;
    }

    public static bool PointInside(
        Point2 point,
        IReadOnlyList<Point2[]> polygons)
    {
        var inside = false;
        foreach (var polygon in polygons)
        {
            for (int first = 0, second = polygon.Length - 1;
                 first < polygon.Length;
                 second = first++)
            {
                var a = polygon[first];
                var b = polygon[second];
                if ((a.Y > point.Y) == (b.Y > point.Y))
                {
                    continue;
                }
                var crossingX =
                    ((b.X - a.X) *
                     (point.Y - a.Y) /
                     (b.Y - a.Y)) +
                    a.X;
                if (point.X < crossingX)
                {
                    inside = !inside;
                }
            }
        }
        return inside;
    }

    public static bool PointInRegion(
        Point2 point,
        IReadOnlyList<Point2[]> polygons,
        double boundaryTolerance = 1e-7)
    {
        if (polygons.Any(
                polygon => PointOnBoundary(
                    point,
                    polygon,
                    boundaryTolerance)))
        {
            return true;
        }
        return PointInside(point, polygons);
    }

    private static bool PointOnBoundary(
        Point2 point,
        IReadOnlyList<Point2> polygon,
        double tolerance)
    {
        for (var index = 1; index < polygon.Count; index++)
        {
            var start = polygon[index - 1];
            var end = polygon[index];
            var deltaX = end.X - start.X;
            var deltaY = end.Y - start.Y;
            var lengthSquared =
                (deltaX * deltaX) + (deltaY * deltaY);
            if (lengthSquared <= tolerance * tolerance)
            {
                if (point.DistanceTo(start) <= tolerance)
                {
                    return true;
                }
                continue;
            }
            var cross =
                ((point.X - start.X) * deltaY) -
                ((point.Y - start.Y) * deltaX);
            if (Math.Abs(cross) >
                tolerance * Math.Sqrt(lengthSquared))
            {
                continue;
            }
            var dot =
                ((point.X - start.X) * deltaX) +
                ((point.Y - start.Y) * deltaY);
            if (dot >= -tolerance &&
                dot <= lengthSquared + tolerance)
            {
                return true;
            }
        }
        return false;
    }

    private static (double X, double Y) Key(
        Point2 point,
        int precision)
    {
        return (
            Math.Round(point.X, precision),
            Math.Round(point.Y, precision));
    }

    private static void AddAdjacency(
        IDictionary<
            (double X, double Y),
            List<(int Edge, (double X, double Y) Other)>> adjacency,
        (double X, double Y) from,
        (double X, double Y) to,
        int edge)
    {
        if (!adjacency.TryGetValue(from, out var list))
        {
            list = [];
            adjacency[from] = list;
        }
        list.Add((edge, to));
    }

    private static (double X, double Y)? ChooseStart(
        IReadOnlyDictionary<
            (double X, double Y),
            List<(int Edge, (double X, double Y) Other)>> adjacency,
        IReadOnlySet<int> unused)
    {
        (double X, double Y)? bestOdd = null;
        var bestOddDegree = int.MaxValue;
        (double X, double Y)? first = null;
        foreach (var pair in adjacency)
        {
            var degree = UnusedDegree(
                adjacency[pair.Key],
                unused);
            if (degree <= 0)
            {
                continue;
            }
            first ??= pair.Key;
            if (degree % 2 == 1 && degree < bestOddDegree)
            {
                bestOdd = pair.Key;
                bestOddDegree = degree;
            }
        }
        return bestOdd ?? first;
    }

    private static (int Edge, (double X, double Y) Other)? TakeNext(
        IReadOnlyDictionary<
            (double X, double Y),
            List<(int Edge, (double X, double Y) Other)>> adjacency,
        IReadOnlySet<int> unused,
        (double X, double Y) current,
        (double X, double Y)? previous)
    {
        if (!adjacency.TryGetValue(current, out var candidates))
        {
            return null;
        }
        var available = candidates
            .Where(candidate => unused.Contains(candidate.Edge))
            .ToArray();
        if (available.Length == 0)
        {
            return null;
        }
        if (previous is not null)
        {
            var nonBacktrack = available
                .Where(candidate => candidate.Other != previous.Value)
                .ToArray();
            if (nonBacktrack.Length > 0)
            {
                available = nonBacktrack;
            }
        }
        return available
            .OrderBy(
                candidate => UnusedDegree(
                    adjacency[candidate.Other],
                    unused))
            .First();
    }

    private static int UnusedDegree(
        IReadOnlyList<(int Edge, (double X, double Y) Other)> edges,
        IReadOnlySet<int> unused)
    {
        return edges.Count(edge => unused.Contains(edge.Edge));
    }

    private static IReadOnlyList<double> DeduplicateFractions(
        IReadOnlyList<double> values)
    {
        var unique = new List<double>(values.Count);
        foreach (var value in values)
        {
            var clamped = Math.Clamp(value, 0.0, 1.0);
            if (unique.Count == 0 ||
                Math.Abs(unique[^1] - clamped) > 1e-9)
            {
                unique.Add(clamped);
            }
        }
        return unique;
    }

    private static bool TrySegmentIntersection(
        Point2 firstStart,
        Point2 firstEnd,
        Point2 secondStart,
        Point2 secondEnd,
        out double firstFraction)
    {
        firstFraction = 0.0;
        var firstX = firstEnd.X - firstStart.X;
        var firstY = firstEnd.Y - firstStart.Y;
        var secondX = secondEnd.X - secondStart.X;
        var secondY = secondEnd.Y - secondStart.Y;
        var denominator =
            (firstX * secondY) -
            (firstY * secondX);
        if (Math.Abs(denominator) <= 1e-12)
        {
            return false;
        }
        var deltaX = secondStart.X - firstStart.X;
        var deltaY = secondStart.Y - firstStart.Y;
        firstFraction =
            ((deltaX * secondY) -
             (deltaY * secondX)) /
            denominator;
        var secondFraction =
            ((deltaX * firstY) -
             (deltaY * firstX)) /
            denominator;
        return firstFraction is >= -1e-9 and <= 1.0 + 1e-9 &&
               secondFraction is >= -1e-9 and <= 1.0 + 1e-9;
    }

    private static Point2 Interpolate(
        Point2 start,
        Point2 end,
        double fraction)
    {
        return new Point2(
            start.X + ((end.X - start.X) * fraction),
            start.Y + ((end.Y - start.Y) * fraction));
    }
}
