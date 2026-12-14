using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

internal sealed record ThetaResolution(
    IReadOnlyList<double> Thetas,
    IReadOnlyList<string> Strategies);

internal static class DpGreedyThetaResolver
{
    private const double Epsilon = 1e-9;
    private const double DpDedupeDegrees = 0.5;
    private const double DpHoldGridDegrees = 45.0;

    public static ThetaResolution? TryResolve(
        IReadOnlyList<Point2> path,
        PlannerSettings settings,
        double previousTheta,
        MachinePosition previousNominalMachine,
        CancellationToken cancellationToken)
    {
        if (settings.Theta.Mode != PlannerBedMotionMode.Optimized)
        {
            return null;
        }
        return settings.Theta.Resolver switch
        {
            PlannerThetaResolver.Dp => PlanDp(
                path,
                settings,
                previousTheta,
                previousNominalMachine,
                cancellationToken,
                sharedGuide: false),
            PlannerThetaResolver.Greedy => PlanGreedy(
                path,
                settings,
                previousTheta,
                previousNominalMachine,
                cancellationToken,
                sharedGuide: false),
            _ => null
        };
    }

    public static ThetaResolution? TryResolveSharedGuide(
        IReadOnlyList<Point2> path,
        PlannerSettings settings,
        CancellationToken cancellationToken)
    {
        if (path.Count < 2)
        {
            return new ThetaResolution(
                path.Select(_ => settings.Theta.OffsetDegrees).ToArray(),
                []);
        }
        if (settings.Theta.Mode == PlannerBedMotionMode.Optimized)
        {
            return settings.Theta.Resolver switch
            {
                PlannerThetaResolver.Dp => PlanDp(
                    path,
                    settings,
                    previousTheta: null,
                    previousNominalMachine: null,
                    cancellationToken,
                    sharedGuide: true),
                PlannerThetaResolver.Greedy => PlanGreedy(
                    path,
                    settings,
                    previousTheta: null,
                    previousNominalMachine: null,
                    cancellationToken,
                    sharedGuide: true),
                _ => null
            };
        }
        return PlanSimpleSharedGuide(
            path,
            settings,
            cancellationToken);
    }

    private static ThetaResolution PlanGreedy(
        IReadOnlyList<Point2> path,
        PlannerSettings settings,
        double? previousTheta,
        MachinePosition? previousNominalMachine,
        CancellationToken cancellationToken,
        bool sharedGuide)
    {
        var thetas = new double[path.Count];
        var strategies = new string[path.Count - 1];
        thetas[0] = previousTheta ??
            (SegmentTangent(path[0], path[1]) +
             settings.Theta.OffsetDegrees);
        var theta = thetas[0];
        var machine = NominalMachine(
            path[0],
            theta,
            settings);
        for (var index = 0; index < path.Count - 1; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (path[index].DistanceTo(path[index + 1]) <= Epsilon)
            {
                thetas[index + 1] = theta;
                strategies[index] = "tangent";
                continue;
            }
            var segment = PlanSegment(
                path[index],
                path[index + 1],
                settings,
                theta,
                machine);
            thetas[index + 1] = segment.Theta;
            strategies[index] = segment.Strategy;
            theta = segment.Theta;
            machine = NominalMachine(
                path[index + 1],
                theta,
                settings);
        }
        if (settings.Theta.SmoothWindow > 0)
        {
            thetas = SmoothSequence(
                thetas,
                settings.Theta.SmoothWindow);
        }
        if (previousTheta is { } initialTheta)
        {
            thetas[0] = initialTheta;
        }
        if (!sharedGuide)
        {
            EnforceMaximumStep(
                path,
                thetas,
                strategies,
                settings);
        }
        ApplyCenterHold(
            path,
            thetas,
            strategies,
            previousTheta ?? thetas[0],
            settings);
        return new ThetaResolution(thetas, strategies);
    }

    private static ThetaResolution PlanSimpleSharedGuide(
        IReadOnlyList<Point2> path,
        PlannerSettings settings,
        CancellationToken cancellationToken)
    {
        var thetas = new double[path.Count];
        var tangentMode =
            settings.Theta.Mode == PlannerBedMotionMode.Tangent;
        thetas[0] = tangentMode
            ? SegmentTangent(path[0], path[1]) +
              settings.Theta.OffsetDegrees
            : settings.Theta.OffsetDegrees;
        for (var index = 0;
             index < path.Count - 1;
             index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (path[index].DistanceTo(path[index + 1]) <= Epsilon)
            {
                thetas[index + 1] = thetas[index];
                continue;
            }
            thetas[index + 1] = tangentMode
                ? UnwrapAngle(
                    SegmentTangent(
                        path[index],
                        path[index + 1]) +
                    settings.Theta.OffsetDegrees,
                    thetas[index])
                : thetas[index];
        }
        if (settings.Theta.SmoothWindow > 0)
        {
            thetas = SmoothSequence(
                thetas,
                settings.Theta.SmoothWindow);
        }
        var strategies = new string[path.Count - 1];
        for (var index = 0;
             index < strategies.Length;
             index++)
        {
            strategies[index] =
                Math.Abs(thetas[index + 1] - thetas[index]) <=
                Epsilon
                    ? "hold"
                    : "tangent";
        }
        ApplyCenterHold(
            path,
            thetas,
            strategies,
            thetas[0],
            settings);
        return new ThetaResolution(thetas, strategies);
    }

    private static ThetaChoice PlanSegment(
        Point2 start,
        Point2 end,
        PlannerSettings settings,
        double previousTheta,
        MachinePosition previousMachine)
    {
        var tangent = SegmentTangent(start, end) +
                      settings.Theta.OffsetDegrees;
        var tangentCandidates = Enumerable.Range(-8, 17)
            .Select(
                index => UnwrapAngle(
                    tangent + (index * 180.0),
                    previousTheta))
            .ToArray();
        var candidates = new List<(double Theta, string Strategy)>();
        foreach (var root in AxisLockedRoots(
                     end,
                     axisX: false,
                     previousMachine.Y))
        {
            candidates.Add((
                UnwrapAngle(root, previousTheta),
                "x_theta"));
        }
        foreach (var root in AxisLockedRoots(
                     end,
                     axisX: true,
                     previousMachine.X))
        {
            candidates.Add((
                UnwrapAngle(root, previousTheta),
                "y_theta"));
        }
        candidates.AddRange(
            tangentCandidates.Select(
                theta => (theta, "tangent")));
        if (candidates.Count == 0)
        {
            var fallback = tangentCandidates
                .OrderBy(theta => Math.Abs(theta - previousTheta))
                .First();
            return new ThetaChoice(fallback, "tangent");
        }

        var best = candidates
            .Select(
                candidate => new
                {
                    candidate.Theta,
                    candidate.Strategy,
                    Cost = CandidateCost(
                        end,
                        previousMachine,
                        previousTheta,
                        candidate.Theta,
                        tangent,
                        settings)
                })
            .OrderBy(candidate => candidate.Cost)
            .First();
        if (Math.Abs(best.Theta - previousTheta) >
            settings.Theta.MaximumStepDegrees)
        {
            return new ThetaChoice(previousTheta, "hold");
        }
        var machine = NominalMachine(
            end,
            best.Theta,
            settings);
        var dx = Math.Abs(machine.X - previousMachine.X);
        var dy = Math.Abs(machine.Y - previousMachine.Y);
        return new ThetaChoice(
            best.Theta,
            dx >= dy ? "x_theta" : "y_theta");
    }

    private static ThetaResolution PlanDp(
        IReadOnlyList<Point2> path,
        PlannerSettings settings,
        double? previousTheta,
        MachinePosition? previousNominalMachine,
        CancellationToken cancellationToken,
        bool sharedGuide)
    {
        var count = path.Count;
        var ratio = Math.Max(settings.Theta.DriveRatio, Epsilon);
        var thetaWeight = Math.Max(settings.Theta.Weight, 0.0);
        var smoothness = Math.Max(
            settings.Theta.SmoothnessFactor,
            0.0);
        var roundBias = Math.Max(
                           settings.Theta.RoundBias,
                           0.0) *
                       smoothness;
        var holdPenalty = HoldPenalty(smoothness);
        var baseTangents = new double[count - 1];
        for (var index = 0; index < count - 1; index++)
        {
            baseTangents[index] =
                SegmentTangent(path[index], path[index + 1]) +
                settings.Theta.OffsetDegrees;
        }

        var nominalAngles = new double[count];
        nominalAngles[0] = baseTangents[0];
        for (var index = 1; index < count; index++)
        {
            nominalAngles[index] = baseTangents[index - 1];
        }
        var nominalMachines = new MachinePosition[count];
        for (var index = 0; index < count; index++)
        {
            nominalMachines[index] = NominalMachine(
                path[index],
                nominalAngles[index],
                settings);
        }

        var candidates = new IReadOnlyList<DpCandidate>[count];
        var machines = new MachinePosition[count][];
        for (var pointIndex = 0; pointIndex < count; pointIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var tangentLines = new List<double>(2);
            if (pointIndex - 1 >= 0)
            {
                tangentLines.Add(baseTangents[pointIndex - 1]);
            }
            if (pointIndex <= count - 2)
            {
                tangentLines.Add(baseTangents[pointIndex]);
            }
            var previousMachine = pointIndex >= 1
                ? nominalMachines[pointIndex - 1]
                : previousNominalMachine;
            candidates[pointIndex] = PointCandidates(
                path[pointIndex],
                tangentLines,
                previousMachine);
            machines[pointIndex] = candidates[pointIndex]
                .Select(
                    candidate => NominalMachine(
                        path[pointIndex],
                        candidate.Angle,
                        settings))
                .ToArray();
        }

        var costs = previousTheta is { } initialTheta
            ? candidates[0]
                .Select(
                    candidate =>
                        thetaWeight *
                        Math.Abs(Wrap180(
                            candidate.Angle - initialTheta)) *
                        ratio +
                        (candidate.Label == "hold"
                            ? holdPenalty
                            : 0.0))
                .ToArray()
            : new double[candidates[0].Count];
        var back = new int[count][];
        back[0] = Enumerable.Repeat(-1, candidates[0].Count).ToArray();
        for (var pointIndex = 0; pointIndex < count - 1; pointIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var nextCosts = Enumerable
                .Repeat(double.PositiveInfinity, candidates[pointIndex + 1].Count)
                .ToArray();
            var nextBack = Enumerable
                .Repeat(-1, candidates[pointIndex + 1].Count)
                .ToArray();
            for (var next = 0;
                 next < candidates[pointIndex + 1].Count;
                 next++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var candidate = candidates[pointIndex + 1][next];
                var machine = machines[pointIndex + 1][next];
                var bestCost = double.PositiveInfinity;
                var bestPrevious = -1;
                for (var current = 0;
                     current < candidates[pointIndex].Count;
                     current++)
                {
                    var edge = DpEdgeCost(
                        machines[pointIndex][current],
                        machine,
                        candidates[pointIndex][current].Angle,
                        candidate.Angle,
                        candidate.Label,
                        baseTangents[pointIndex],
                        ratio,
                        thetaWeight,
                        roundBias,
                        holdPenalty);
                    var total = costs[current] + edge;
                    if (total < bestCost)
                    {
                        bestCost = total;
                        bestPrevious = current;
                    }
                }
                nextCosts[next] = bestCost;
                nextBack[next] = bestPrevious;
            }
            costs = nextCosts;
            back[pointIndex + 1] = nextBack;
        }

        var last = 0;
        for (var index = 1; index < costs.Length; index++)
        {
            if (costs[index] < costs[last])
            {
                last = index;
            }
        }
        var selected = new int[count];
        selected[^1] = last;
        for (var index = count - 1; index > 0; index--)
        {
            selected[index - 1] = back[index][selected[index]];
        }

        var thetas = new double[count];
        var principals = selected
            .Select(
                (candidateIndex, pointIndex) =>
                    candidates[pointIndex][candidateIndex].Angle)
            .ToArray();
        thetas[0] = previousTheta is { } startTheta
            ? UnwrapAngle(principals[0], startTheta)
            : principals[0];
        for (var index = 1; index < count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            thetas[index] = UnwrapAngle(
                principals[index],
                thetas[index - 1]);
        }
        var smoothWindow = settings.Theta.SmoothWindow <= 0
            ? 0
            : (int)Math.Round(
                settings.Theta.SmoothWindow * smoothness);
        if (smoothWindow > 0)
        {
            thetas = SmoothSequence(thetas, smoothWindow);
        }
        if (previousTheta is { } resetTheta)
        {
            thetas[0] = resetTheta;
        }
        var strategies = new string[count - 1];
        for (var segmentIndex = 0;
             segmentIndex < count - 1;
             segmentIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var start = NominalMachine(
                path[segmentIndex],
                thetas[segmentIndex],
                settings);
            var end = NominalMachine(
                path[segmentIndex + 1],
                thetas[segmentIndex + 1],
                settings);
            strategies[segmentIndex] =
                Math.Abs(end.X - start.X) >=
                Math.Abs(end.Y - start.Y)
                    ? "x_theta"
                    : "y_theta";
        }
        if (!sharedGuide)
        {
            EnforceMaximumStep(
                path,
                thetas,
                strategies,
                settings);
        }
        ApplyCenterHold(
            path,
            thetas,
            strategies,
            previousTheta ?? thetas[0],
            settings);
        return new ThetaResolution(thetas, strategies);
    }

    private static void EnforceMaximumStep(
        IReadOnlyList<Point2> path,
        double[] thetas,
        string[] strategies,
        PlannerSettings settings)
    {
        var original = thetas.ToArray();
        var cap = settings.Theta.MaximumStepDegrees;
        for (var index = 1; index < thetas.Length; index++)
        {
            var delta = thetas[index] - thetas[index - 1];
            if (Math.Abs(delta) > cap)
            {
                thetas[index] =
                    thetas[index - 1] +
                    Math.CopySign(cap, delta);
            }
        }
        RelabelChangedSegments(
            path,
            original,
            thetas,
            strategies,
            settings);
    }

    private static IReadOnlyList<DpCandidate> PointCandidates(
        Point2 point,
        IReadOnlyList<double> tangentLines,
        MachinePosition? previousNominalMachine)
    {
        var raw = new List<DpCandidate>();
        foreach (var tangent in tangentLines)
        {
            raw.Add(new DpCandidate(
                Normalize360(tangent),
                "tangent"));
            raw.Add(new DpCandidate(
                Normalize360(tangent + 180.0),
                "tangent"));
        }
        if (previousNominalMachine is { } previousMachine)
        {
            foreach (var root in AxisLockedRoots(
                         point,
                         axisX: false,
                         previousMachine.Y))
            {
                raw.Add(new DpCandidate(
                    Normalize360(root),
                    "x_theta"));
            }
            foreach (var root in AxisLockedRoots(
                         point,
                         axisX: true,
                         previousMachine.X))
            {
                raw.Add(new DpCandidate(
                    Normalize360(root),
                    "y_theta"));
            }
        }
        for (var angle = 0;
             angle < 360;
             angle += (int)DpHoldGridDegrees)
        {
            raw.Add(new DpCandidate(angle, "hold"));
        }

        raw.Sort((first, second) => first.Angle.CompareTo(second.Angle));
        var deduped = new List<DpCandidate>(raw.Count);
        foreach (var candidate in raw)
        {
            if (deduped.Count > 0 &&
                Math.Abs(candidate.Angle - deduped[^1].Angle) <
                DpDedupeDegrees)
            {
                continue;
            }
            deduped.Add(candidate);
        }
        if (deduped.Count > 1 &&
            (deduped[0].Angle + 360.0 - deduped[^1].Angle) <
            DpDedupeDegrees)
        {
            deduped.RemoveAt(deduped.Count - 1);
        }
        return deduped;
    }

    private static double DpEdgeCost(
        MachinePosition start,
        MachinePosition end,
        double startAngle,
        double endAngle,
        string endLabel,
        double tangent,
        double ratio,
        double thetaWeight,
        double roundBias,
        double holdPenalty)
    {
        var xy = Math.Sqrt(
            Math.Pow(end.X - start.X, 2.0) +
            Math.Pow(end.Y - start.Y, 2.0));
        var motor =
            Math.Abs(Wrap180(endAngle - startAngle)) * ratio;
        var cost = Math.Sqrt(
            (xy * xy) +
            Math.Pow(thetaWeight * motor, 2.0));
        if (roundBias > 0.0)
        {
            var deviation = (endAngle - tangent) % 180.0;
            if (deviation > 90.0)
            {
                deviation -= 180.0;
            }
            cost += roundBias * Math.Abs(deviation) * ratio;
        }
        if (endLabel == "hold")
        {
            cost += holdPenalty;
        }
        return cost;
    }

    private static void ApplyCenterHold(
        IReadOnlyList<Point2> path,
        double[] thetas,
        string[] strategies,
        double previousTheta,
        PlannerSettings settings)
    {
        var holdRadius = settings.Theta.CenterHoldDiameterMm / 2.0;
        if (holdRadius <= 0.0 || thetas.Length < 2)
        {
            return;
        }
        var radii = path
            .Select(Radius)
            .ToArray();
        if (radii.All(radius => radius > holdRadius))
        {
            return;
        }
        var original = thetas.ToArray();
        double? holdTheta = null;
        for (var index = 0; index < thetas.Length; index++)
        {
            if (radii[index] <= holdRadius)
            {
                holdTheta ??= index == 0
                    ? previousTheta
                    : thetas[index - 1];
                thetas[index] = holdTheta.Value;
            }
            else
            {
                holdTheta = null;
            }
        }
        var cap = settings.Theta.MaximumStepDegrees;
        for (var index = 1; index < thetas.Length; index++)
        {
            var delta = thetas[index] - thetas[index - 1];
            if (Math.Abs(delta) > cap)
            {
                thetas[index] =
                    thetas[index - 1] +
                    Math.CopySign(cap, delta);
            }
        }
        RelabelChangedSegments(
            path,
            original,
            thetas,
            strategies,
            settings);
    }

    private static void RelabelChangedSegments(
        IReadOnlyList<Point2> path,
        IReadOnlyList<double> original,
        IReadOnlyList<double> thetas,
        string[] strategies,
        PlannerSettings settings)
    {
        for (var index = 0; index < thetas.Count - 1; index++)
        {
            var changed =
                Math.Abs(thetas[index] - original[index]) > Epsilon ||
                Math.Abs(thetas[index + 1] - original[index + 1]) > Epsilon;
            if (!changed)
            {
                continue;
            }
            if (Math.Abs(thetas[index + 1] - thetas[index]) <= Epsilon)
            {
                strategies[index] = "hold";
                continue;
            }
            var start = NominalMachine(
                path[index],
                thetas[index],
                settings);
            var end = NominalMachine(
                path[index + 1],
                thetas[index + 1],
                settings);
            strategies[index] =
                Math.Abs(end.X - start.X) >=
                Math.Abs(end.Y - start.Y)
                    ? "x_theta"
                    : "y_theta";
        }
    }

    private static double CandidateCost(
        Point2 bedPoint,
        MachinePosition previousMachine,
        double previousTheta,
        double theta,
        double tangent,
        PlannerSettings settings)
    {
        var machine = NominalMachine(
            bedPoint,
            theta,
            settings);
        var xy = Math.Sqrt(
            Math.Pow(machine.X - previousMachine.X, 2.0) +
            Math.Pow(machine.Y - previousMachine.Y, 2.0));
        var motor =
            Math.Abs(theta - previousTheta) *
            settings.Theta.DriveRatio;
        var cost = Math.Sqrt(
            (xy * xy) +
            Math.Pow(settings.Theta.Weight * motor, 2.0));
        var roundBias =
            settings.Theta.RoundBias *
            settings.Theta.SmoothnessFactor;
        if (roundBias > 0.0)
        {
            var deviation = (theta - tangent) % 180.0;
            if (deviation > 90.0)
            {
                deviation -= 180.0;
            }
            cost +=
                roundBias *
                Math.Abs(deviation) *
                settings.Theta.DriveRatio;
        }
        return cost;
    }

    private static IReadOnlyList<double> AxisLockedRoots(
        Point2 point,
        bool axisX,
        double target)
    {
        var radius = Radius(point);
        if (radius <= Epsilon)
        {
            return [];
        }
        var beta = Math.Atan2(point.Y, point.X);
        var value = target / radius;
        if (value < -1.0 - Epsilon || value > 1.0 + Epsilon)
        {
            return [];
        }
        value = Math.Clamp(value, -1.0, 1.0);
        if (axisX)
        {
            var angle = Math.Acos(value);
            return
            [
                (angle - beta) * 180.0 / Math.PI,
                (-angle - beta) * 180.0 / Math.PI
            ];
        }
        var asin = Math.Asin(value);
        return
        [
            (asin - beta) * 180.0 / Math.PI,
            (Math.PI - asin - beta) * 180.0 / Math.PI
        ];
    }

    private static MachinePosition NominalMachine(
        Point2 point,
        double theta,
        PlannerSettings settings)
    {
        var radians = theta * Math.PI / 180.0;
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        return new MachinePosition(
            (point.X * cosine) - (point.Y * sine),
            (point.X * sine) + (point.Y * cosine),
            theta * settings.Theta.DriveRatio);
    }

    private static double[] SmoothSequence(
        double[] values,
        int window)
    {
        if (window <= 0 || values.Length <= 2)
        {
            return values;
        }
        var result = new double[values.Length];
        for (var index = 0; index < values.Length; index++)
        {
            var low = Math.Max(0, index - window);
            var high = Math.Min(values.Length, index + window + 1);
            var sum = 0.0;
            for (var sample = low; sample < high; sample++)
            {
                sum += values[sample];
            }
            result[index] = sum / (high - low);
        }
        return result;
    }

    private static double HoldPenalty(double smoothness)
    {
        var smooth = Math.Min(smoothness, 1.0);
        if (smooth >= 1.0)
        {
            return double.PositiveInfinity;
        }
        if (smooth <= 0.0)
        {
            return 0.0;
        }
        return 5.0 * smooth / Math.Max(1.0 - smooth, 1e-9);
    }

    private static double SegmentTangent(Point2 start, Point2 end)
    {
        return Math.Atan2(
                   end.Y - start.Y,
                   end.X - start.X) *
               180.0 /
               Math.PI;
    }

    private static double Wrap180(double value)
    {
        var wrapped = (value + 180.0) % 360.0 - 180.0;
        return wrapped <= -180.0 ? wrapped + 360.0 : wrapped;
    }

    private static double UnwrapAngle(double angle, double previous)
    {
        while (angle - previous > 180.0)
        {
            angle -= 360.0;
        }
        while (angle - previous < -180.0)
        {
            angle += 360.0;
        }
        return angle;
    }

    private static double Normalize360(double angle)
    {
        var value = angle % 360.0;
        return value < 0.0 ? value + 360.0 : value;
    }

    private static double Radius(Point2 point)
    {
        return Math.Sqrt((point.X * point.X) + (point.Y * point.Y));
    }

    private sealed record DpCandidate(
        double Angle,
        string Label);

    private sealed record ThetaChoice(
        double Theta,
        string Strategy);
}
