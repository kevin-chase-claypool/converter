using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public sealed record SharedThetaSchedule(
    double[] Positions,
    double[] Thetas,
    double AngleDegrees,
    double MaximumStepDegrees,
    double PeakDegrees,
    double TravelDegrees,
    string Fingerprint)
{
    public string Identity => $"shared-a-{Fingerprint}";

    public double Sample(double frameLocalX, double frameLocalY)
    {
        var angle =
            AngleDegrees *
            Math.PI /
            180.0;
        var along =
            (frameLocalX * Math.Cos(angle)) +
            (frameLocalY * Math.Sin(angle));
        var right = Array.BinarySearch(Positions, along);
        if (right < 0)
        {
            right = ~right;
        }
        else
        {
            while (right < Positions.Length &&
                   Positions[right] <= along)
            {
                right++;
            }
        }
        if (right <= 0)
        {
            return Thetas[0];
        }
        if (right >= Positions.Length)
        {
            return Thetas[^1];
        }
        var left = right - 1;
        var span = Positions[right] - Positions[left];
        var fraction = span <= 1e-12
            ? 0.0
            : (along - Positions[left]) / span;
        return Thetas[left] +
               (fraction *
                (Thetas[right] - Thetas[left]));
    }
}

public static class CmykSharedThetaScheduleBuilder
{
    private const double Epsilon = 1e-9;
    // Wave paths can contain knots only micrometres apart. Sampling those raw
    // knots after G-code's four-decimal coordinate rounding turns tiny X errors
    // into large apparent A errors. A stable coordinate grid keeps every file
    // on one numerically reproducible A(X) curve.
    private const double MinimumScheduleSpacingMm = 0.25;

    public static SharedThetaSchedule Build(
        IReadOnlyList<IReadOnlyList<Point2[]>> layers,
        PlannerSettingsProfile profile,
        double[] frameCenterMm,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(layers);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(frameCenterMm);
        PlannerSettingsProfiles.Validate(profile);
        if (frameCenterMm.Length != 2 ||
            frameCenterMm.Any(value => !double.IsFinite(value)))
        {
            throw new ArgumentException(
                "Shared A trajectory requires a finite frame center.",
                nameof(frameCenterMm));
        }
        var settings = profile.Settings;
        var candidates =
            new List<(double Span, Point2[] Path)>();
        var globalAlongLow = double.PositiveInfinity;
        var globalAlongHigh = double.NegativeInfinity;
        foreach (var contours in layers)
        {
            (double Span, Point2[] Path)? layerCandidate = null;
            foreach (var path in contours)
            {
                if (path.Length < 2)
                {
                    continue;
                }
                var minimumAlong = double.PositiveInfinity;
                var maximumAlong = double.NegativeInfinity;
                foreach (var point in path)
                {
                    var along = point.X - frameCenterMm[0];
                    minimumAlong = Math.Min(minimumAlong, along);
                    maximumAlong = Math.Max(maximumAlong, along);
                }
                globalAlongLow = Math.Min(
                    globalAlongLow,
                    minimumAlong);
                globalAlongHigh = Math.Max(
                    globalAlongHigh,
                    maximumAlong);
                var span = maximumAlong - minimumAlong;
                if (layerCandidate is null ||
                    span > layerCandidate.Value.Span)
                {
                    layerCandidate = (span, path);
                }
            }
            if (layerCandidate is not null)
            {
                candidates.Add(layerCandidate.Value);
            }
        }
        if (candidates.Count == 0 ||
            !double.IsFinite(globalAlongLow) ||
            !double.IsFinite(globalAlongHigh) ||
            globalAlongHigh - globalAlongLow <= Epsilon)
        {
            return Fixed(settings.Theta.OffsetDegrees);
        }

        var evaluated =
            new List<EvaluatedTrajectory>();
        foreach (var candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var screenPoints = candidate.Path
                .Select(
                    point =>
                        new Point2(
                            point.X - frameCenterMm[0],
                            point.Y - frameCenterMm[1]))
                .OrderBy(point => point.X)
                .ThenBy(point => point.Y)
                .ToArray();
            var baseline =
                Median(
                    screenPoints
                        .Select(point => point.Y)
                        .ToArray());
            var guide = screenPoints
                .Select(
                    point =>
                        new Point2(
                            point.X,
                            point.Y - baseline))
                .ToList();
            ExtendGuide(
                guide,
                globalAlongLow,
                globalAlongHigh);
            var thetas = PlanGuide(
                guide,
                settings,
                cancellationToken);
            if (thetas.Length != guide.Count)
            {
                continue;
            }
            var turns = Math.Round(
                thetas[0] / 360.0,
                MidpointRounding.ToEven);
            if (turns != 0.0)
            {
                for (var index = 0;
                     index < thetas.Length;
                     index++)
                {
                    thetas[index] -= 360.0 * turns;
                }
            }
            var (positions, deduplicated) =
                DeduplicateAlong(guide, thetas);
            if (positions.Length < 2)
            {
                continue;
            }
            (positions, deduplicated) =
                StabilizeScheduleSpacing(
                    positions,
                    deduplicated);
            var peak = deduplicated
                .Select(Math.Abs)
                .DefaultIfEmpty(0.0)
                .Max();
            var travel = 0.0;
            for (var index = 1;
                 index < deduplicated.Length;
                 index++)
            {
                travel += Math.Abs(
                    deduplicated[index] -
                    deduplicated[index - 1]);
            }
            evaluated.Add(
                new EvaluatedTrajectory(
                    positions,
                    deduplicated,
                    peak,
                    travel));
        }
        if (evaluated.Count == 0)
        {
            return Fixed(settings.Theta.OffsetDegrees);
        }
        var moving = evaluated
            .Where(trajectory => trajectory.PeakDegrees > 1e-6)
            .ToArray();
        IEnumerable<EvaluatedTrajectory> pool =
            moving.Length > 0 ? moving : evaluated;
        var selected = pool
            .OrderBy(trajectory => trajectory.PeakDegrees)
            .ThenBy(trajectory => trajectory.TravelDegrees)
            .First();
        var payload = string.Join(
            ';',
            selected.Positions
                .Zip(
                    selected.Thetas,
                    (position, theta) => FormattableString.Invariant(
                        $"{position:0.000000000},{theta:0.000000000}")));
        var fingerprint = Convert
            .ToHexStringLower(
                SHA256.HashData(
                    Encoding.UTF8.GetBytes(payload)))
            [..12];
        return new SharedThetaSchedule(
            selected.Positions,
            selected.Thetas,
            0.0,
            Math.Max(
                0.01,
                settings.Theta.MaximumStepDegrees),
            selected.PeakDegrees,
            selected.TravelDegrees,
            fingerprint);
    }

    public static SharedThetaSchedule Fixed(double thetaDegrees)
    {
        if (!double.IsFinite(thetaDegrees))
        {
            throw new ArgumentOutOfRangeException(
                nameof(thetaDegrees),
                "Fixed shared A angle must be finite.");
        }
        var positions = new[] { -1.0, 1.0 };
        var thetas = new[]
        {
            thetaDegrees,
            thetaDegrees
        };
        var payload = string.Create(
            CultureInfo.InvariantCulture,
            $"{positions[0]:0.000000000},{thetas[0]:0.000000000};{positions[1]:0.000000000},{thetas[1]:0.000000000}");
        var fingerprint = Convert
            .ToHexStringLower(
                SHA256.HashData(
                    Encoding.UTF8.GetBytes(payload)))
            [..12];
        return new SharedThetaSchedule(
            positions,
            thetas,
            0.0,
            0.01,
            Math.Abs(thetaDegrees),
            0.0,
            fingerprint);
    }

    private static double[] PlanGuide(
        IReadOnlyList<Point2> guide,
        PlannerSettings settings,
        CancellationToken cancellationToken)
    {
        if (settings.Theta.Mode ==
                PlannerBedMotionMode.Optimized &&
            settings.Theta.Resolver ==
                PlannerThetaResolver.Rtheta)
        {
            var solver = new RThetaMotionSolver(settings);
            solver.PlanTravelTo(guide[0]);
            var resolution = solver.ResolveDrawThetaSequence(
                guide,
                cancellationToken);
            return resolution.Thetas.ToArray();
        }
        var shared = DpGreedyThetaResolver.TryResolveSharedGuide(
            guide,
            settings,
            cancellationToken);
        return shared?.Thetas.ToArray() ??
               guide.Select(_ => settings.Theta.OffsetDegrees).ToArray();
    }

    private static (double[] Positions, double[] Thetas)
        DeduplicateAlong(
            IReadOnlyList<Point2> guide,
            IReadOnlyList<double> thetas)
    {
        var positions = new List<double>();
        var values = new List<double>();
        for (var index = 0;
             index < guide.Count;
             index++)
        {
            var along = guide[index].X;
            if (positions.Count > 0 &&
                Math.Abs(along - positions[^1]) <= Epsilon)
            {
                values[^1] = thetas[index];
            }
            else
            {
                positions.Add(along);
                values.Add(thetas[index]);
            }
        }
        return (positions.ToArray(), values.ToArray());
    }

    private static (double[] Positions, double[] Thetas)
        StabilizeScheduleSpacing(
            double[] positions,
            double[] thetas)
    {
        var hasDenseInterval = false;
        for (var index = 1; index < positions.Length; index++)
        {
            if (positions[index] - positions[index - 1] <
                MinimumScheduleSpacingMm)
            {
                hasDenseInterval = true;
                break;
            }
        }
        if (!hasDenseInterval)
        {
            return (positions, thetas);
        }
        var start = positions[0];
        var end = positions[^1];
        var span = end - start;
        if (span < MinimumScheduleSpacingMm)
        {
            var theta = 0.5 * (thetas[0] + thetas[^1]);
            return (
                [start, end],
                [theta, theta]);
        }
        var intervals = Math.Max(
            1,
            (int)Math.Ceiling(
                span / MinimumScheduleSpacingMm));
        var stablePositions = new double[intervals + 1];
        var stableThetas = new double[intervals + 1];
        var right = 1;
        for (var index = 0; index <= intervals; index++)
        {
            var position =
                start + (span * index / intervals);
            while (right < positions.Length - 1 &&
                   positions[right] < position)
            {
                right++;
            }
            var left = right - 1;
            var interval =
                positions[right] - positions[left];
            var fraction = interval <= Epsilon
                ? 0.0
                : (position - positions[left]) / interval;
            stablePositions[index] = position;
            stableThetas[index] =
                thetas[left] +
                (fraction * (thetas[right] - thetas[left]));
        }
        return (stablePositions, stableThetas);
    }

    private static void ExtendGuide(
        List<Point2> guide,
        double lowAlong,
        double highAlong)
    {
        if (guide.Count == 0)
        {
            return;
        }
        if (guide[0].X > lowAlong)
        {
            guide.Insert(
                0,
                new Point2(lowAlong, guide[0].Y));
        }
        if (guide[^1].X < highAlong)
        {
            guide.Add(
                new Point2(highAlong, guide[^1].Y));
        }
    }

    private static double Median(double[] values)
    {
        if (values.Length == 0)
        {
            return 0.0;
        }
        Array.Sort(values);
        var middle = values.Length / 2;
        return values.Length % 2 == 1
            ? values[middle]
            : 0.5 * (values[middle - 1] + values[middle]);
    }

    private sealed record EvaluatedTrajectory(
        double[] Positions,
        double[] Thetas,
        double PeakDegrees,
        double TravelDegrees);
}
