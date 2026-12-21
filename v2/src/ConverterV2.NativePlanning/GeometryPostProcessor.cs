using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public sealed record GeometryPostProcessStats(
    int InputContours,
    int OutputContours,
    int InputPoints,
    int OutputPoints,
    int SimplifiedPointsRemoved,
    int JoinedContours,
    int RoutedContours,
    int IntersectionComponents,
    int ReversedContours,
    double SourceLengthMm,
    double RouteLengthMm,
    NativeFillStats Fill)
{
    public double RetracedLengthMm =>
        Math.Max(0.0, RouteLengthMm - SourceLengthMm);
}

public sealed record GeometryPostProcessResult(
    IReadOnlyList<Point2[]> Contours,
    GeometryPostProcessStats Stats,
    IReadOnlyList<PlanMotionDiagnostic> Diagnostics);

public static class GeometryPostProcessor
{
    private const double DuplicateTolerance = 1e-7;
    private const double IntersectionBroadPhaseMarginMm = 1e-4;

    public static GeometryPostProcessResult Process(
        IEnumerable<IReadOnlyList<Point2>> sourceContours,
        PlannerSettings settings,
        CancellationToken cancellationToken = default,
        NativeToneFillSource? toneSource = null)
    {
        ArgumentNullException.ThrowIfNull(sourceContours);
        ArgumentNullException.ThrowIfNull(settings);
        var input = sourceContours
            .Select(contour => contour.ToArray())
            .Where(contour => contour.Length >= 2)
            .ToArray();
        var inputPoints = input.Sum(contour => contour.Length);
        var contours = input
            .Select(
                contour => Simplify(
                    Deduplicate(contour),
                    settings.Artwork.ToleranceMm))
            .Where(contour => contour.Length >= 2)
            .ToList();
        var simplifiedPoints = inputPoints - contours.Sum(contour => contour.Length);

        var joined = 0;
        if (settings.Geometry.JoinTouchingContours)
        {
            var before = contours.Count;
            contours = JoinTouching(
                contours,
                settings.Geometry.PathJoinToleranceMm,
                cancellationToken);
            joined = Math.Max(0, before - contours.Count);
        }

        var routedContours = 0;
        var components = 0;
        var sourceLength = 0.0;
        var routeLength = 0.0;
        if (settings.Geometry.RouteIntersectingContours)
        {
            var routed = RouteIntersections(
                contours,
                settings.Geometry.PathJoinToleranceMm,
                cancellationToken);
            var before = contours.Count;
            contours = routed.Contours;
            routedContours = Math.Max(0, before - contours.Count);
            components = routed.Components;
            sourceLength = routed.SourceLengthMm;
            routeLength = routed.RouteLengthMm;
        }

        var fill = HatchFillGenerator.Generate(
            contours,
            settings,
            cancellationToken,
            toneSource);
        contours.AddRange(fill.HatchContours);
        var ordered = OrderContours(contours);
        var diagnostics = new List<PlanMotionDiagnostic>
        {
            new(
                "GEOMETRY_POSTPROCESS",
                $"Simplified {simplifiedPoints} points; joined {joined}; " +
                $"routed {routedContours}; reversed {ordered.ReversedCount}.")
        };
        if (fill.Diagnostic is not null)
        {
            diagnostics.Add(fill.Diagnostic);
        }
        var stats = new GeometryPostProcessStats(
            input.Length,
            ordered.Contours.Count,
            inputPoints,
            ordered.Contours.Sum(contour => contour.Length),
            simplifiedPoints,
            joined,
            routedContours,
            components,
            ordered.ReversedCount,
            sourceLength,
            routeLength,
            fill.Stats);
        return new GeometryPostProcessResult(
            ordered.Contours,
            stats,
            diagnostics);
    }

    private static Point2[] Deduplicate(Point2[] contour)
    {
        var result = new List<Point2>(contour.Length) { contour[0] };
        foreach (var point in contour.Skip(1))
        {
            if (result[^1].DistanceTo(point) > DuplicateTolerance)
            {
                result.Add(point);
            }
        }
        return result.ToArray();
    }

    private static Point2[] Simplify(Point2[] contour, double tolerance)
    {
        if (contour.Length <= 2 || tolerance <= 0.0)
        {
            return contour;
        }
        var keep = new bool[contour.Length];
        keep[0] = true;
        keep[^1] = true;
        SimplifyRange(contour, 0, contour.Length - 1, tolerance, keep);
        var result = contour
            .Where((_, index) => keep[index])
            .ToArray();
        return result.Length >= 2 ? result : contour;
    }

    private static void SimplifyRange(
        IReadOnlyList<Point2> points,
        int first,
        int last,
        double tolerance,
        bool[] keep)
    {
        if (last <= first + 1)
        {
            return;
        }
        var maximumDistance = -1.0;
        var maximumIndex = first;
        for (var index = first + 1; index < last; index++)
        {
            var distance = DistanceToSegment(
                points[index],
                points[first],
                points[last]);
            if (distance > maximumDistance)
            {
                maximumDistance = distance;
                maximumIndex = index;
            }
        }
        if (maximumDistance <= tolerance)
        {
            return;
        }
        keep[maximumIndex] = true;
        SimplifyRange(points, first, maximumIndex, tolerance, keep);
        SimplifyRange(points, maximumIndex, last, tolerance, keep);
    }

    private static List<Point2[]> JoinTouching(
        List<Point2[]> contours,
        double tolerance,
        CancellationToken cancellationToken)
    {
        if (contours.Count < 2 || tolerance <= 0.0)
        {
            return contours;
        }
        var closed = contours.Where(IsClosed).ToList();
        var open = contours.Where(contour => !IsClosed(contour)).ToList();
        var used = new bool[open.Count];
        var joined = new List<Point2[]>(contours.Count);
        var endpointCellSize = EndpointCellSize(tolerance);
        var endpointGrid = BuildEndpointGrid(
            open,
            endpointCellSize);
        var candidateIndexes = new List<int>();
        var candidateMarks = new int[open.Count];
        var candidateStamp = 0;

        for (var start = 0; start < open.Count; start++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (used[start])
            {
                continue;
            }
            used[start] = true;
            var chain = new List<Point2>(open[start]);
            var grew = true;
            while (grew)
            {
                cancellationToken.ThrowIfCancellationRequested();
                grew = false;
                var tail = chain[^1];
                var tailIncoming = ChainDirection(chain, fromTail: true);
                var tailCandidate = default((int Index, bool Reverse, double Distance, double Turn));
                var tailFound = false;
                var head = chain[0];
                var headOutgoing = ChainDirection(chain, fromTail: false);
                var headCandidate = default((int Index, bool Reverse, double Distance, double Turn));
                var headFound = false;

                candidateIndexes.Clear();
                candidateStamp++;
                AddNearbyCandidates(
                    endpointGrid,
                    tail,
                    endpointCellSize,
                    candidateStamp,
                    candidateMarks,
                    candidateIndexes);
                AddNearbyCandidates(
                    endpointGrid,
                    head,
                    endpointCellSize,
                    candidateStamp,
                    candidateMarks,
                    candidateIndexes);
                candidateIndexes.Sort();

                foreach (var index in candidateIndexes)
                {
                    if (used[index])
                    {
                        continue;
                    }
                    var candidate = open[index];
                    EvaluateConnection(
                        tail,
                        tailIncoming,
                        candidate,
                        out var tailReverse,
                        out var tailDistance,
                        out var tailTurn);
                    if (tailDistance <= tolerance &&
                        (!tailFound ||
                         tailDistance < tailCandidate.Distance - 1e-9 ||
                         (Math.Abs(tailDistance - tailCandidate.Distance) <= 1e-9 &&
                          tailTurn < tailCandidate.Turn)))
                    {
                        tailCandidate = (index, tailReverse, tailDistance, tailTurn);
                        tailFound = true;
                    }

                    EvaluateConnection(
                        head,
                        headOutgoing,
                        candidate,
                        out var headReverse,
                        out var headDistance,
                        out var headTurn);
                    if (headDistance <= tolerance &&
                        (!headFound ||
                         headDistance < headCandidate.Distance - 1e-9 ||
                         (Math.Abs(headDistance - headCandidate.Distance) <= 1e-9 &&
                          headTurn < headCandidate.Turn)))
                    {
                        headCandidate = (index, !headReverse, headDistance, headTurn);
                        headFound = true;
                    }
                }

                if (tailFound && (!headFound || tailCandidate.Distance <= headCandidate.Distance))
                {
                    used[tailCandidate.Index] = true;
                    var candidate = tailCandidate.Reverse
                        ? open[tailCandidate.Index].Reverse().ToArray()
                        : open[tailCandidate.Index];
                    chain.AddRange(candidate.Skip(1));
                    grew = true;
                }
                else if (headFound)
                {
                    used[headCandidate.Index] = true;
                    var candidate = headCandidate.Reverse
                        ? open[headCandidate.Index]
                        : open[headCandidate.Index].Reverse().ToArray();
                    chain.InsertRange(0, candidate.Take(candidate.Length - 1));
                    grew = true;
                }
            }
            joined.Add(chain.ToArray());
        }
        joined.AddRange(closed);
        return joined;
    }

    private static double EndpointCellSize(double tolerance)
    {
        return Math.Max(tolerance * 2.0, 1e-6);
    }

    private static Dictionary<(long X, long Y), List<int>>
        BuildEndpointGrid(
            IReadOnlyList<Point2[]> contours,
            double cellSize)
    {
        var grid =
            new Dictionary<(long X, long Y), List<int>>();
        for (var index = 0; index < contours.Count; index++)
        {
            AddEndpoint(grid, contours[index][0], cellSize, index);
            AddEndpoint(grid, contours[index][^1], cellSize, index);
        }
        return grid;
    }

    private static void AddEndpoint(
        IDictionary<(long X, long Y), List<int>> grid,
        Point2 point,
        double cellSize,
        int contourIndex)
    {
        var key = (
            (long)Math.Floor(point.X / cellSize),
            (long)Math.Floor(point.Y / cellSize));
        if (!grid.TryGetValue(key, out var bucket))
        {
            bucket = [];
            grid[key] = bucket;
        }
        bucket.Add(contourIndex);
    }

    private static void AddNearbyCandidates(
        IReadOnlyDictionary<(long X, long Y), List<int>> grid,
        Point2 point,
        double cellSize,
        int stamp,
        int[] marks,
        ICollection<int> candidates)
    {
        var centerX = (long)Math.Floor(point.X / cellSize);
        var centerY = (long)Math.Floor(point.Y / cellSize);
        for (var offsetX = -1; offsetX <= 1; offsetX++)
        {
            for (var offsetY = -1; offsetY <= 1; offsetY++)
            {
                if (!grid.TryGetValue(
                        (centerX + offsetX, centerY + offsetY),
                        out var bucket))
                {
                    continue;
                }
                foreach (var index in bucket)
                {
                    if (marks[index] == stamp)
                    {
                        continue;
                    }
                    marks[index] = stamp;
                    candidates.Add(index);
                }
            }
        }
    }

    private static Point2 ChainDirection(
        IReadOnlyList<Point2> chain,
        bool fromTail)
    {
        if (chain.Count < 2)
        {
            return Point2.Origin;
        }
        return fromTail
            ? chain[^1] - chain[^2]
            : chain[1] - chain[0];
    }

    private static void EvaluateConnection(
        Point2 endpoint,
        Point2 incoming,
        IReadOnlyList<Point2> candidate,
        out bool reverse,
        out double distance,
        out double turn)
    {
        var startDistance = endpoint.DistanceTo(candidate[0]);
        var endDistance = endpoint.DistanceTo(candidate[^1]);
        if (startDistance <= endDistance)
        {
            reverse = false;
            distance = startDistance;
            turn = TurnPenalty(incoming, candidate[1] - candidate[0]);
        }
        else
        {
            reverse = true;
            distance = endDistance;
            turn = TurnPenalty(
                incoming,
                candidate[^2] - candidate[^1]);
        }
    }

    private static double TurnPenalty(Point2 incoming, Point2 outgoing)
    {
        var incomingLength = incoming.DistanceTo(Point2.Origin);
        var outgoingLength = outgoing.DistanceTo(Point2.Origin);
        if (incomingLength <= 1e-12 || outgoingLength <= 1e-12)
        {
            return 1.0;
        }
        var cosine =
            ((incoming.X * outgoing.X) + (incoming.Y * outgoing.Y)) /
            (incomingLength * outgoingLength);
        return 1.0 - Math.Clamp(cosine, -1.0, 1.0);
    }

    private static RoutedResult RouteIntersections(
        IReadOnlyList<Point2[]> contours,
        double tolerance,
        CancellationToken cancellationToken)
    {
        var closed = contours.Where(IsClosed).ToArray();
        var open = contours.Where(contour => !IsClosed(contour)).ToArray();
        if (open.Length == 0)
        {
            return new RoutedResult(contours.ToList(), 0, 0.0, 0.0);
        }
        var segments = new List<Segment>();
        for (var contourIndex = 0; contourIndex < open.Length; contourIndex++)
        {
            for (var pointIndex = 1; pointIndex < open[contourIndex].Length; pointIndex++)
            {
                segments.Add(new Segment(
                    open[contourIndex][pointIndex - 1],
                    open[contourIndex][pointIndex],
                    contourIndex));
            }
        }
        cancellationToken.ThrowIfCancellationRequested();

        // Sweep by minimum X so only segments with overlapping expanded
        // bounding boxes reach the exact parametric intersection test. The
        // lower original segment index always drives TryIntersection, keeping
        // split parameters bit-for-bit compatible with the all-pairs form.
        var sweepOrder = Enumerable.Range(0, segments.Count)
            .OrderBy(index => segments[index].MinX)
            .ThenBy(index => index)
            .ToArray();
        var maximumSegmentLength = segments.Count == 0
            ? 0.0
            : segments.Max(
                segment => segment.Start.DistanceTo(segment.End));
        var broadPhaseMargin = Math.Max(
            IntersectionBroadPhaseMarginMm,
            maximumSegmentLength * 2e-9);
        var active = new List<int>();
        for (var sweepIndex = 0;
             sweepIndex < sweepOrder.Length;
             sweepIndex++)
        {
            if ((sweepIndex & 255) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            var currentIndex = sweepOrder[sweepIndex];
            var current = segments[currentIndex];
            active.RemoveAll(
                activeIndex =>
                    segments[activeIndex].MaxX +
                    broadPhaseMargin <
                    current.MinX);
            foreach (var activeIndex in active)
            {
                var activeSegment = segments[activeIndex];
                if (activeSegment.MaxY +
                        broadPhaseMargin <
                        current.MinY ||
                    current.MaxY +
                        broadPhaseMargin <
                        activeSegment.MinY)
                {
                    continue;
                }
                var firstIndex = Math.Min(activeIndex, currentIndex);
                var secondIndex = Math.Max(activeIndex, currentIndex);
                var first = segments[firstIndex];
                var second = segments[secondIndex];
                if (first.ContourIndex == second.ContourIndex &&
                    Math.Abs(first.End.DistanceTo(second.Start)) <=
                    DuplicateTolerance)
                {
                    continue;
                }
                if (TryIntersection(
                        first,
                        second,
                        out var firstT,
                        out var secondT))
                {
                    first.Splits.Add(firstT);
                    second.Splits.Add(secondT);
                }
            }
            active.Add(currentIndex);
        }

        var nodeIds = new Dictionary<(long X, long Y), int>();
        var points = new Dictionary<int, Point2>();
        var edges = new List<GraphEdge>();
        var sourceLength = 0.0;
        var nodeTolerance = Math.Max(tolerance, 1e-6);

        int NodeId(Point2 point)
        {
            var key = (
                (long)Math.Round(point.X / nodeTolerance),
                (long)Math.Round(point.Y / nodeTolerance));
            if (!nodeIds.TryGetValue(key, out var id))
            {
                id = nodeIds.Count;
                nodeIds[key] = id;
                points[id] = point;
            }
            return id;
        }

        foreach (var segment in segments)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var values = segment.Splits
                .Append(0.0)
                .Append(1.0)
                .Where(value => value >= -1e-9 && value <= 1.0 + 1e-9)
                .Select(value => Math.Clamp(value, 0.0, 1.0))
                .OrderBy(value => value)
                .ToList();
            var unique = new List<double>(values.Count);
            foreach (var value in values)
            {
                if (unique.Count == 0 || Math.Abs(unique[^1] - value) > 1e-9)
                {
                    unique.Add(value);
                }
            }
            for (var index = 1; index < unique.Count; index++)
            {
                var start = Interpolate(segment.Start, segment.End, unique[index - 1]);
                var end = Interpolate(segment.Start, segment.End, unique[index]);
                var length = start.DistanceTo(end);
                if (length <= DuplicateTolerance)
                {
                    continue;
                }
                sourceLength += length;
                edges.Add(new GraphEdge(NodeId(start), NodeId(end), length));
            }
        }

        var adjacency = new Dictionary<int, List<(int To, int Edge)>>();
        for (var edgeIndex = 0; edgeIndex < edges.Count; edgeIndex++)
        {
            var edge = edges[edgeIndex];
            AddAdjacency(adjacency, edge.Start, edge.End, edgeIndex);
            AddAdjacency(adjacency, edge.End, edge.Start, edgeIndex);
        }
        var visitedEdges = new bool[edges.Count];
        var routed = new List<Point2[]>();
        var components = 0;
        var routeLength = 0.0;
        var nextUnvisitedEdge = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            while (nextUnvisitedEdge < visitedEdges.Length &&
                   visitedEdges[nextUnvisitedEdge])
            {
                nextUnvisitedEdge++;
            }
            if (nextUnvisitedEdge >= visitedEdges.Length)
            {
                break;
            }
            var componentRoute = RouteComponent(
                nextUnvisitedEdge,
                edges,
                adjacency,
                visitedEdges,
                cancellationToken);
            if (componentRoute.Count < 2)
            {
                continue;
            }
            var route = new List<Point2>(componentRoute.Count);
            foreach (var node in componentRoute)
            {
                if (route.Count == 0 ||
                    route[^1].DistanceTo(points[node]) > DuplicateTolerance)
                {
                    route.Add(points[node]);
                }
            }
            if (route.Count >= 2)
            {
                for (var index = 1; index < route.Count; index++)
                {
                    routeLength += route[index - 1].DistanceTo(route[index]);
                }
                routed.Add(route.ToArray());
                components++;
            }
        }
        routed.AddRange(closed);
        return new RoutedResult(routed, components, sourceLength, routeLength);
    }

    private static List<int> RouteComponent(
        int firstEdgeIndex,
        IReadOnlyList<GraphEdge> edges,
        IReadOnlyDictionary<int, List<(int To, int Edge)>>
            sourceAdjacency,
        bool[] visitedComponentEdges,
        CancellationToken cancellationToken)
    {
        var firstEdge = edges[firstEdgeIndex];
        var componentNodes = new List<int>();
        var seenNodes = new HashSet<int>();
        var pendingNodes = new Queue<int>();
        var componentEdgeIndexes = new List<int>();
        pendingNodes.Enqueue(firstEdge.Start);
        seenNodes.Add(firstEdge.Start);
        while (pendingNodes.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = pendingNodes.Dequeue();
            componentNodes.Add(node);
            if (!sourceAdjacency.TryGetValue(
                    node,
                    out var incident))
            {
                continue;
            }
            foreach (var (other, edgeIndex) in incident)
            {
                if (!visitedComponentEdges[edgeIndex])
                {
                    visitedComponentEdges[edgeIndex] = true;
                    componentEdgeIndexes.Add(edgeIndex);
                }
                if (seenNodes.Add(other))
                {
                    pendingNodes.Enqueue(other);
                }
            }
        }

        componentEdgeIndexes.Sort();
        var componentEdges =
            new List<GraphEdge>(componentEdgeIndexes.Count);
        foreach (var edgeIndex in componentEdgeIndexes)
        {
            componentEdges.Add(edges[edgeIndex]);
        }

        var baseAdjacency = BuildAdjacency(componentEdges);
        var oddNodes = componentNodes
            .Where(node =>
                baseAdjacency.TryGetValue(node, out var incident) &&
                (incident.Count % 2) == 1)
            .OrderBy(node => baseAdjacency[node].Count)
            .ThenBy(node => node)
            .ToList();
        var routeEdges = componentEdges;
        int routeStart;
        if (oddNodes.Count <= 2)
        {
            routeStart = oddNodes.Count > 0
                ? oddNodes[0]
                : componentNodes.Min();
        }
        else
        {
            var endpoints = (
                First: oddNodes[0],
                Second: oddNodes[^1]);
            var remainingOdd = oddNodes
                .Where(node =>
                    node != endpoints.First &&
                    node != endpoints.Second)
                .ToList();
            var duplicates = TreeJoinDuplicates(
                componentNodes,
                componentEdges,
                remainingOdd);
            routeEdges = componentEdges
                .Concat(duplicates)
                .ToList();
            routeStart = endpoints.First;
        }
        return EulerRoute(
            routeStart,
            routeEdges,
            BuildAdjacency(routeEdges));
    }

    private static Dictionary<int, List<(int To, int Edge)>>
        BuildAdjacency(IReadOnlyList<GraphEdge> edges)
    {
        var adjacency =
            new Dictionary<int, List<(int To, int Edge)>>();
        for (var edgeIndex = 0;
             edgeIndex < edges.Count;
             edgeIndex++)
        {
            var edge = edges[edgeIndex];
            AddAdjacency(
                adjacency,
                edge.Start,
                edge.End,
                edgeIndex);
            AddAdjacency(
                adjacency,
                edge.End,
                edge.Start,
                edgeIndex);
        }
        return adjacency;
    }

    private static List<GraphEdge> TreeJoinDuplicates(
        IReadOnlyList<int> componentNodes,
        IReadOnlyList<GraphEdge> edges,
        IReadOnlyList<int> oddNodes)
    {
        var parent = componentNodes.ToDictionary(
            node => node,
            node => node);
        var rank = componentNodes.ToDictionary(
            node => node,
            _ => 0);
        int Find(int node)
        {
            while (parent[node] != node)
            {
                parent[node] = parent[parent[node]];
                node = parent[node];
            }
            return node;
        }
        bool Union(int first, int second)
        {
            var firstRoot = Find(first);
            var secondRoot = Find(second);
            if (firstRoot == secondRoot)
            {
                return false;
            }
            if (rank[firstRoot] < rank[secondRoot])
            {
                (firstRoot, secondRoot) =
                    (secondRoot, firstRoot);
            }
            parent[secondRoot] = firstRoot;
            if (rank[firstRoot] == rank[secondRoot])
            {
                rank[firstRoot]++;
            }
            return true;
        }

        var treeAdjacency =
            new Dictionary<int, List<(int To, int Edge)>>();
        var treeEdges = 0;
        var orderedEdges = Enumerable.Range(0, edges.Count)
            .OrderBy(index => edges[index].Length)
            .ThenBy(index => edges[index].Start)
            .ThenBy(index => edges[index].End)
            .ThenBy(index => index)
            .ToArray();
        foreach (var edgeIndex in orderedEdges)
        {
            var edge = edges[edgeIndex];
            if (!Union(edge.Start, edge.End))
            {
                continue;
            }
            AddAdjacency(
                treeAdjacency,
                edge.Start,
                edge.End,
                edgeIndex);
            AddAdjacency(
                treeAdjacency,
                edge.End,
                edge.Start,
                edgeIndex);
            treeEdges++;
            if (treeEdges >= componentNodes.Count - 1)
            {
                break;
            }
        }

        var desiredOdd = oddNodes.ToHashSet();
        var root = oddNodes[0];
        var traversal = new List<int> { root };
        var parentEdge =
            new Dictionary<int, (int Parent, int Edge)>
            {
                [root] = (root, -1)
            };
        for (var traversalIndex = 0;
             traversalIndex < traversal.Count;
             traversalIndex++)
        {
            var node = traversal[traversalIndex];
            if (!treeAdjacency.TryGetValue(
                    node,
                    out var incident))
            {
                continue;
            }
            foreach (var (other, edgeIndex) in incident)
            {
                if (parentEdge.ContainsKey(other))
                {
                    continue;
                }
                parentEdge[other] = (node, edgeIndex);
                traversal.Add(other);
            }
        }
        var parity = componentNodes.ToDictionary(
            node => node,
            node => desiredOdd.Contains(node) ? 1 : 0);
        var duplicates = new List<GraphEdge>();
        for (var index = traversal.Count - 1;
             index >= 1;
             index--)
        {
            var child = traversal[index];
            var (parentNode, edgeIndex) =
                parentEdge[child];
            if ((parity[child] % 2) == 1)
            {
                duplicates.Add(edges[edgeIndex]);
            }
            parity[parentNode] += parity[child];
        }
        return duplicates;
    }

    private static List<int> EulerRoute(
        int start,
        IReadOnlyList<GraphEdge> edges,
        IReadOnlyDictionary<int, List<(int To, int Edge)>> adjacency)
    {
        var used = new bool[edges.Count];
        var cursor = new Dictionary<int, int>();
        var stack = new Stack<int>();
        var circuit = new List<int>();
        stack.Push(start);
        while (stack.Count > 0)
        {
            var node = stack.Peek();
            cursor.TryGetValue(node, out var nextIndex);
            var incident = adjacency.TryGetValue(
                node,
                out var available)
                ? available
                : [];
            while (nextIndex < incident.Count &&
                   used[incident[nextIndex].Edge])
            {
                nextIndex++;
            }
            cursor[node] = nextIndex;
            if (nextIndex < incident.Count)
            {
                var next = incident[nextIndex];
                cursor[node] = nextIndex + 1;
                used[next.Edge] = true;
                stack.Push(next.To);
            }
            else
            {
                circuit.Add(stack.Pop());
            }
        }
        circuit.Reverse();
        return circuit;
    }

    private static void AddAdjacency(
        IDictionary<int, List<(int To, int Edge)>> adjacency,
        int from,
        int to,
        int edge)
    {
        if (!adjacency.TryGetValue(from, out var list))
        {
            list = [];
            adjacency[from] = list;
        }
        list.Add((to, edge));
    }

    private static bool TryIntersection(
        Segment first,
        Segment second,
        out double firstT,
        out double secondT)
    {
        firstT = 0.0;
        secondT = 0.0;
        var r = first.End - first.Start;
        var s = second.End - second.Start;
        var denominator = Cross(r, s);
        if (Math.Abs(denominator) <= 1e-12)
        {
            return false;
        }
        var difference = second.Start - first.Start;
        firstT = Cross(difference, s) / denominator;
        secondT = Cross(difference, r) / denominator;
        return firstT is >= -1e-9 and <= 1.0 + 1e-9 &&
               secondT is >= -1e-9 and <= 1.0 + 1e-9;
    }

    private static double Cross(Point2 first, Point2 second)
    {
        return (first.X * second.Y) - (first.Y * second.X);
    }

    private static Point2 Interpolate(Point2 start, Point2 end, double fraction)
    {
        return new Point2(
            start.X + ((end.X - start.X) * fraction),
            start.Y + ((end.Y - start.Y) * fraction));
    }

    private static (List<Point2[]> Contours, int ReversedCount) OrderContours(
        List<Point2[]> contours)
    {
        var remaining = new List<Point2[]>(contours);
        var ordered = new List<Point2[]>(contours.Count);
        var current = Point2.Origin;
        var reversedCount = 0;
        while (remaining.Count > 0)
        {
            var bestIndex = 0;
            var reverse = false;
            var bestDistance = double.PositiveInfinity;
            for (var index = 0; index < remaining.Count; index++)
            {
                var startDistance = current.DistanceTo(remaining[index][0]);
                if (startDistance < bestDistance)
                {
                    bestDistance = startDistance;
                    bestIndex = index;
                    reverse = false;
                }
                var endDistance = current.DistanceTo(remaining[index][^1]);
                if (endDistance < bestDistance)
                {
                    bestDistance = endDistance;
                    bestIndex = index;
                    reverse = true;
                }
            }
            var selected = remaining[bestIndex];
            remaining.RemoveAt(bestIndex);
            if (reverse)
            {
                selected = selected.Reverse().ToArray();
                reversedCount++;
            }
            ordered.Add(selected);
            current = selected[^1];
        }
        return (ordered, reversedCount);
    }

    private static bool IsClosed(IReadOnlyList<Point2> contour)
    {
        return contour.Count > 2 &&
               contour[0].DistanceTo(contour[^1]) <= DuplicateTolerance;
    }

    private static double DistanceToSegment(
        Point2 point,
        Point2 start,
        Point2 end)
    {
        var delta = end - start;
        var lengthSquared = (delta.X * delta.X) + (delta.Y * delta.Y);
        if (lengthSquared <= 1e-24)
        {
            return point.DistanceTo(start);
        }
        var projection =
            (((point.X - start.X) * delta.X) + ((point.Y - start.Y) * delta.Y)) /
            lengthSquared;
        projection = Math.Clamp(projection, 0.0, 1.0);
        return point.DistanceTo(Interpolate(start, end, projection));
    }

    private sealed class Segment
    {
        public Segment(Point2 start, Point2 end, int contourIndex)
        {
            Start = start;
            End = end;
            ContourIndex = contourIndex;
            Splits = [0.0, 1.0];
        }

        public Point2 Start { get; }

        public Point2 End { get; }

        public int ContourIndex { get; }

        public double MinX => Math.Min(Start.X, End.X);

        public double MaxX => Math.Max(Start.X, End.X);

        public double MinY => Math.Min(Start.Y, End.Y);

        public double MaxY => Math.Max(Start.Y, End.Y);

        public List<double> Splits { get; }
    }

    private sealed record GraphEdge(int Start, int End, double Length);

    private sealed record RoutedResult(
        List<Point2[]> Contours,
        int Components,
        double SourceLengthMm,
        double RouteLengthMm);
}
