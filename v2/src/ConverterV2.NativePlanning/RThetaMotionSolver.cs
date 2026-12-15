using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public sealed record RThetaMove(
    MachinePosition Start,
    MachinePosition End,
    Point2 BedEnd,
    double EndThetaDegrees,
    double FeedRateMmPerMinute,
    double DurationMilliseconds,
    string Strategy,
    double StartThetaDegrees);

public sealed class RThetaMotionSolver
{
    private const double Epsilon = 1e-9;

    private readonly PlannerSettings _settings;
    private readonly IBedCompensationMap? _compensation;
    private MachinePosition _currentMachine;
    private MachinePosition _currentNominalMachine;
    private Point2 _currentBedPoint = Point2.Origin;
    private double _currentTheta;

    public RThetaMotionSolver(
        PlannerSettings settings,
        IBedCompensationMap? compensation = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _compensation = compensation;
        _currentTheta = settings.Theta.OffsetDegrees;
        _currentNominalMachine = NominalMachine(
            Point2.Origin,
            _currentTheta);
        _currentMachine = MachinePoint(
            Point2.Origin,
            _currentTheta);
    }

    public MachinePosition CurrentPosition => _currentMachine;

    public double CurrentThetaDegrees => _currentTheta;

    internal ThetaResolution? LastResolvedSequence { get; private set; }

    public IReadOnlyList<RThetaMove> PlanTravelTo(Point2 bedPoint)
    {
        var moves = new List<RThetaMove>();
        if (_settings.Theta.Mode != PlannerBedMotionMode.Fixed &&
            _settings.Theta.Wrap)
        {
            var wrapped = UnwrapAngle(_currentTheta, 0.0);
            if (Math.Abs(wrapped - _currentTheta) > Epsilon)
            {
                var wrappedMachine = MachinePoint(
                    _currentBedPoint,
                    wrapped);
                moves.Add(CreateTravelMove(
                    _currentMachine,
                    wrappedMachine,
                    _currentBedPoint,
                    wrapped,
                    "wrap"));
                _currentMachine = wrappedMachine;
                _currentNominalMachine = NominalMachine(
                    _currentBedPoint,
                    wrapped);
                _currentTheta = wrapped;
            }
        }

        var target = MachinePoint(bedPoint, _currentTheta);
        if (Distance(_currentMachine, target) > Epsilon)
        {
            moves.Add(CreateTravelMove(
                _currentMachine,
                target,
                bedPoint,
                _currentTheta,
                "travel"));
            _currentMachine = target;
            _currentNominalMachine = NominalMachine(
                bedPoint,
                _currentTheta);
        }
        _currentBedPoint = bedPoint;
        return moves;
    }

    public IReadOnlyList<RThetaMove> PlanTravelTo(
        Point2 bedPoint,
        double targetThetaDegrees,
        bool force = false)
    {
        var moves = new List<RThetaMove>();
        var target = MachinePoint(
            bedPoint,
            targetThetaDegrees);
        if (force ||
            Distance(_currentMachine, target) > Epsilon)
        {
            moves.Add(CreateTravelMove(
                _currentMachine,
                target,
                bedPoint,
                targetThetaDegrees,
                "travel"));
            _currentMachine = target;
            _currentNominalMachine = NominalMachine(
                bedPoint,
                targetThetaDegrees);
            _currentTheta = targetThetaDegrees;
        }
        _currentBedPoint = bedPoint;
        return moves;
    }

    public IReadOnlyList<RThetaMove> PlanDrawContour(
        IReadOnlyList<Point2> contour,
        CancellationToken cancellationToken = default)
    {
        if (contour.Count < 2)
        {
            return [];
        }
        var moves = new List<RThetaMove>();
        var previousBed = contour[0];
        if (_currentBedPoint.DistanceTo(previousBed) > 1e-5)
        {
            throw new InvalidOperationException(
                "RTheta draw planning did not start at the travelled contour endpoint.");
        }

        var segmentPlans = ResolveSegmentSequence(
            contour,
            cancellationToken);

        var startMachine = _currentMachine;
        for (var segmentIndex = 0; segmentIndex < segmentPlans.Count; segmentIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var plan = segmentPlans[segmentIndex];
            var planEndTheta = plan.EndTheta;
            var planDelta = planEndTheta - plan.StartTheta;
            if (Math.Abs(planDelta) >
                _settings.Theta.MaximumStepDegrees)
            {
                planEndTheta =
                    plan.StartTheta +
                    Math.CopySign(
                        _settings.Theta.MaximumStepDegrees,
                        planDelta);
            }
            var planEndMachine = MachinePoint(
                plan.EndBed,
                planEndTheta);
            var nominalStart = NominalMachine(
                plan.StartBed,
                plan.StartTheta);
            var nominalEnd = NominalMachine(
                plan.EndBed,
                planEndTheta);
            var polarSteps = PolarSubdivisionSteps(
                plan.StartBed,
                plan.EndBed,
                nominalStart,
                nominalEnd,
                plan.StartTheta,
                planEndTheta,
                _settings.Artwork.ToleranceMm);
            var compensationSteps = _compensation?.SubdivisionSteps(
                plan.StartBed,
                plan.EndBed,
                plan.StartTheta,
                planEndTheta,
                true,
                _settings.Theta.DriveRatio,
                _settings.Artwork.ToleranceMm) ?? 1;
            var steps = Math.Max(polarSteps, compensationSteps);
            var stepDuration = plan.DurationMilliseconds / steps;
            var startTheta = plan.StartTheta;
            for (var step = 1; step <= steps; step++)
            {
                var fraction = (double)step / steps;
                var endBed = step == steps
                    ? plan.EndBed
                    : Interpolate(plan.StartBed, plan.EndBed, fraction);
                var endTheta = step == steps
                    ? planEndTheta
                    : plan.StartTheta +
                      ((planEndTheta - plan.StartTheta) * fraction);
                var endMachine = MachinePoint(endBed, endTheta);
                moves.Add(new RThetaMove(
                    startMachine,
                    endMachine,
                    endBed,
                    endTheta,
                    plan.FeedRateMmPerMinute,
                    stepDuration,
                    plan.Strategy,
                    startTheta));
                startMachine = endMachine;
                startTheta = endTheta;
            }
            _currentMachine = planEndMachine;
            _currentNominalMachine = nominalEnd;
            _currentTheta = planEndTheta;
            _currentBedPoint = plan.EndBed;
        }
        return moves;
    }

    public IReadOnlyList<RThetaMove> PlanDrawContourWithThetas(
        IReadOnlyList<Point2> contour,
        IReadOnlyList<double> thetas,
        double maximumScheduleStepDegrees,
        CancellationToken cancellationToken = default,
        SharedThetaSchedule? thetaSchedule = null)
    {
        ArgumentNullException.ThrowIfNull(contour);
        ArgumentNullException.ThrowIfNull(thetas);
        if (contour.Count < 2)
        {
            return [];
        }
        if (thetas.Count != contour.Count)
        {
            throw new ArgumentException(
                "A prescribed draw path requires one bed angle per point.",
                nameof(thetas));
        }
        if (_currentBedPoint.DistanceTo(contour[0]) > 1e-5)
        {
            throw new InvalidOperationException(
                "Prescribed draw planning did not start at the travelled contour endpoint.");
        }
        var scheduleStep = double.IsFinite(maximumScheduleStepDegrees) &&
                           maximumScheduleStepDegrees > 0.0
            ? maximumScheduleStepDegrees
            : 15.0;
        var moves = new List<RThetaMove>();
        for (var segmentIndex = 0;
             segmentIndex < contour.Count - 1;
             segmentIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sourceStart = contour[segmentIndex];
            var sourceEnd = contour[segmentIndex + 1];
            if (sourceStart.DistanceTo(sourceEnd) <= Epsilon)
            {
                continue;
            }
            var slices = thetaSchedule is null
                ? new[]
                {
                    (Point: sourceStart, Theta: thetas[segmentIndex]),
                    (Point: sourceEnd, Theta: thetas[segmentIndex + 1])
                }
                : SplitAtScheduleKnots(
                    sourceStart,
                    thetas[segmentIndex],
                    sourceEnd,
                    thetas[segmentIndex + 1],
                    thetaSchedule);
            for (var sliceIndex = 0;
                 sliceIndex < slices.Count - 1;
                 sliceIndex++)
            {
                var startBed = slices[sliceIndex].Point;
                var endBed = slices[sliceIndex + 1].Point;
                var startTheta = slices[sliceIndex].Theta;
                var endTheta = slices[sliceIndex + 1].Theta;
                var nominalStart = NominalMachine(
                    startBed,
                    startTheta);
                var nominalEnd = NominalMachine(
                    endBed,
                    endTheta);
                var endMachine = MachinePoint(
                    endBed,
                    endTheta);
                var feed = PlanDrawFeed(
                    startBed,
                    endBed,
                    MachinePoint(startBed, startTheta),
                    endMachine,
                    endMachine.ADegrees -
                    (startTheta * _settings.Theta.DriveRatio),
                    _settings);
                var strategy =
                    Math.Abs(endTheta - startTheta) <= Epsilon
                        ? "hold"
                        : Math.Abs(
                            nominalEnd.X - nominalStart.X) >=
                          Math.Abs(
                              nominalEnd.Y - nominalStart.Y)
                            ? "x_theta"
                            : "y_theta";
                var polarSteps = PolarSubdivisionSteps(
                    startBed,
                    endBed,
                    nominalStart,
                    nominalEnd,
                    startTheta,
                    endTheta,
                    _settings.Artwork.ToleranceMm);
                var compensationSteps =
                    _compensation?.SubdivisionSteps(
                        startBed,
                        endBed,
                        startTheta,
                        endTheta,
                        true,
                        _settings.Theta.DriveRatio,
                        _settings.Artwork.ToleranceMm) ?? 1;
                var scheduleSteps = Math.Max(
                    1,
                    (int)Math.Ceiling(
                        Math.Abs(endTheta - startTheta) /
                        scheduleStep -
                        1e-12));
                var steps = Math.Max(
                    polarSteps,
                    Math.Max(
                        compensationSteps,
                        scheduleSteps));
                var stepDuration = feed.DurationMilliseconds / steps;
                var moveStart = _currentMachine;
                for (var step = 1; step <= steps; step++)
                {
                    var fraction = (double)step / steps;
                    var subBed = step == steps
                        ? endBed
                        : Interpolate(
                            startBed,
                            endBed,
                            fraction);
                    var subTheta = step == steps
                        ? endTheta
                        : startTheta +
                          ((endTheta - startTheta) * fraction);
                    var subMachine = MachinePoint(
                        subBed,
                        subTheta);
                    moves.Add(new RThetaMove(
                        moveStart,
                        subMachine,
                        subBed,
                        subTheta,
                        feed.FeedRate,
                        stepDuration,
                        strategy,
                        moveStart.ADegrees /
                        _settings.Theta.DriveRatio));
                    moveStart = subMachine;
                }
                _currentMachine = endMachine;
                _currentNominalMachine = nominalEnd;
                _currentTheta = endTheta;
                _currentBedPoint = endBed;
            }
        }
        return moves;
    }

    private static IReadOnlyList<(Point2 Point, double Theta)>
        SplitAtScheduleKnots(
            Point2 start,
            double startTheta,
            Point2 end,
            double endTheta,
            SharedThetaSchedule schedule)
    {
        var slices =
            new List<(Point2 Point, double Theta)>
            {
                (start, startTheta)
            };
        var angle = schedule.AngleDegrees * Math.PI / 180.0;
        var axisX = Math.Cos(angle);
        var axisY = Math.Sin(angle);
        var startAlong = (start.X * axisX) + (start.Y * axisY);
        var endAlong = (end.X * axisX) + (end.Y * axisY);
        var deltaAlong = endAlong - startAlong;
        if (Math.Abs(deltaAlong) > Epsilon)
        {
            var low = Math.Min(startAlong, endAlong);
            var high = Math.Max(startAlong, endAlong);
            var index = Array.BinarySearch(
                schedule.Positions,
                low);
            if (index < 0)
            {
                index = ~index;
            }
            while (index < schedule.Positions.Length &&
                   schedule.Positions[index] <= low + Epsilon)
            {
                index++;
            }
            var indices = new List<int>();
            while (index < schedule.Positions.Length &&
                   schedule.Positions[index] < high - Epsilon)
            {
                indices.Add(index);
                index++;
            }
            if (deltaAlong < 0.0)
            {
                indices.Reverse();
            }
            foreach (var knotIndex in indices)
            {
                var fraction =
                    (schedule.Positions[knotIndex] - startAlong) /
                    deltaAlong;
                var point = Interpolate(
                    start,
                    end,
                    fraction);
                slices.Add(
                    (point, schedule.Sample(point.X, point.Y)));
            }
        }
        slices.Add((end, endTheta));
        return slices;
    }

    internal ThetaResolution ResolveDrawThetaSequence(
        IReadOnlyList<Point2> contour,
        CancellationToken cancellationToken)
    {
        if (contour.Count < 2)
        {
            return new ThetaResolution(
                contour.Select(_ => CurrentThetaDegrees).ToArray(),
                []);
        }
        var segmentPlans = ResolveSegmentSequence(
            contour,
            cancellationToken);
        var thetas = new double[segmentPlans.Count + 1];
        var strategies = new string[segmentPlans.Count];
        thetas[0] = segmentPlans[0].StartTheta;
        for (var index = 0;
             index < segmentPlans.Count;
             index++)
        {
            thetas[index + 1] =
                segmentPlans[index].EndTheta;
            strategies[index] =
                segmentPlans[index].Strategy;
        }
        return new ThetaResolution(
            thetas,
            strategies);
    }

    private IReadOnlyList<SegmentThetaPlan> ResolveSegmentSequence(
        IReadOnlyList<Point2> contour,
        CancellationToken cancellationToken)
    {
        var segmentPlans = PlanThetaSequence(
            contour,
            new HashSet<int>(),
            cancellationToken);
        if (_settings.Theta.Mode == PlannerBedMotionMode.Optimized &&
            _settings.Theta.ReversalParkMm > 0.0)
        {
            var reversalPark = ReversalParkMask(
                contour,
                segmentPlans,
                _settings.Theta.ReversalParkMm);
            if (reversalPark.Count > 0)
            {
                segmentPlans = PlanThetaSequence(
                    contour,
                    reversalPark,
                    cancellationToken);
            }
        }
        return segmentPlans;
    }

    private IReadOnlyList<SegmentThetaPlan> PlanThetaSequence(
        IReadOnlyList<Point2> contour,
        IReadOnlySet<int> parkedSegments,
        CancellationToken cancellationToken)
    {
        var resolved = DpGreedyThetaResolver.TryResolve(
            contour,
            _settings,
            _currentTheta,
            _currentNominalMachine,
            cancellationToken);
        if (resolved is not null)
        {
            LastResolvedSequence = resolved;
            return BuildResolvedThetaPlans(
                contour,
                resolved,
                cancellationToken);
        }
        var plans = new List<SegmentThetaPlan>(contour.Count - 1);
        var previousTheta = _currentTheta;
        var previousMachine = _currentNominalMachine;
        var previousCompensatedMachine = _currentMachine;
        for (var segmentIndex = 0;
             segmentIndex < contour.Count - 1;
             segmentIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var startBed = contour[segmentIndex];
            var endBed = contour[segmentIndex + 1];
            ThetaChoice choice;
            if (parkedSegments.Contains(segmentIndex) ||
                startBed.DistanceTo(endBed) <= Epsilon)
            {
                choice = new ThetaChoice(previousTheta, "hold");
            }
            else
            {
                choice = ChooseTheta(
                    startBed,
                    endBed,
                    previousTheta,
                    previousMachine);
            }

            var endNominalMachine = NominalMachine(
                endBed,
                choice.Theta);
            var endMachine = MachinePoint(endBed, choice.Theta);
            var feed = PlanDrawFeed(
                startBed,
                endBed,
                previousCompensatedMachine,
                endMachine,
                endMachine.ADegrees -
                previousCompensatedMachine.ADegrees,
                _settings);
            plans.Add(new SegmentThetaPlan(
                startBed,
                endBed,
                previousCompensatedMachine,
                endMachine,
                previousTheta,
                choice.Theta,
                feed.FeedRate,
                feed.DurationMilliseconds,
                choice.Strategy));
            previousTheta = choice.Theta;
            previousMachine = endNominalMachine;
            previousCompensatedMachine = endMachine;
        }
        return plans;
    }

    private IReadOnlyList<SegmentThetaPlan> BuildResolvedThetaPlans(
        IReadOnlyList<Point2> contour,
        ThetaResolution resolution,
        CancellationToken cancellationToken)
    {
        var plans = new List<SegmentThetaPlan>(contour.Count - 1);
        var thetas = resolution.Thetas.ToArray();
        for (var index = 1; index < thetas.Length; index++)
        {
            var delta = thetas[index] - thetas[index - 1];
            if (Math.Abs(delta) >
                _settings.Theta.MaximumStepDegrees)
            {
                thetas[index] =
                    thetas[index - 1] +
                    Math.CopySign(
                        _settings.Theta.MaximumStepDegrees,
                        delta);
            }
        }
        var previousCompensatedMachine = _currentMachine;
        for (var segmentIndex = 0;
             segmentIndex < contour.Count - 1;
             segmentIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var startBed = contour[segmentIndex];
            var endBed = contour[segmentIndex + 1];
            var startTheta = thetas[segmentIndex];
            var endTheta = thetas[segmentIndex + 1];
            var endMachine = MachinePoint(endBed, endTheta);
            var feed = PlanDrawFeed(
                startBed,
                endBed,
                previousCompensatedMachine,
                endMachine,
                endMachine.ADegrees -
                previousCompensatedMachine.ADegrees,
                _settings);
            plans.Add(new SegmentThetaPlan(
                startBed,
                endBed,
                previousCompensatedMachine,
                endMachine,
                startTheta,
                endTheta,
                feed.FeedRate,
                feed.DurationMilliseconds,
                resolution.Strategies[segmentIndex]));
            previousCompensatedMachine = endMachine;
        }
        return plans;
    }

    private ThetaChoice ChooseTheta(
        Point2 startBed,
        Point2 targetBed,
        double previousTheta,
        MachinePosition previousMachine)
    {
        if (_settings.Theta.CenterHoldDiameterMm > 0.0 &&
            Radius(targetBed) <= _settings.Theta.CenterHoldDiameterMm / 2.0)
        {
            return new ThetaChoice(previousTheta, "hold");
        }

        if (_settings.Theta.Mode == PlannerBedMotionMode.Tangent)
        {
            var tangent =
                Math.Atan2(
                    targetBed.Y - startBed.Y,
                    targetBed.X - startBed.X) *
                180.0 /
                Math.PI;
            var candidate = UnwrapAngle(
                tangent + _settings.Theta.OffsetDegrees,
                previousTheta);
            return Math.Abs(candidate - previousTheta) <=
                   _settings.Theta.MaximumStepDegrees
                ? new ThetaChoice(candidate, "tangent")
                : new ThetaChoice(previousTheta, "hold");
        }

        var xTheta = BestAxisCandidate(
            targetBed,
            axisX: false,
            previousMachine.Y,
            previousTheta,
            previousMachine);
        var yTheta = BestAxisCandidate(
            targetBed,
            axisX: true,
            previousMachine.X,
            previousTheta,
            previousMachine);
        var candidates = new[] { xTheta, yTheta }
            .Where(value => value.HasValue)
            .Select(value => value!.Value)
            .ToArray();
        if (candidates.Length == 0)
        {
            return new ThetaChoice(previousTheta, "hold");
        }
        var best = candidates
            .Select(
                theta => new
                {
                    Theta = theta,
                    Cost = CandidateCost(
                        targetBed,
                        previousMachine,
                        previousTheta,
                        theta)
                })
            .OrderBy(candidate => candidate.Cost)
            .First();
        if (Math.Abs(best.Theta - previousTheta) >
            _settings.Theta.MaximumStepDegrees)
        {
            return new ThetaChoice(previousTheta, "hold");
        }
        var bestMachine = NominalMachine(targetBed, best.Theta);
        return new ThetaChoice(
            best.Theta,
            Math.Abs(bestMachine.X - previousMachine.X) >=
            Math.Abs(bestMachine.Y - previousMachine.Y)
                ? "x_theta"
                : "y_theta");
    }

    private double? BestAxisCandidate(
        Point2 point,
        bool axisX,
        double target,
        double reference,
        MachinePosition previousMachine)
    {
        var roots = AxisLockedRoots(point, axisX, target);
        if (roots.Count == 0)
        {
            return null;
        }
        return roots
            .Select(root => UnwrapAngle(root, reference))
            .OrderBy(
                theta => CandidateCost(
                    point,
                    previousMachine,
                    reference,
                    theta))
            .First();
    }

    private IReadOnlyList<double> AxisLockedRoots(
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
            var acos = Math.Acos(value);
            return
            [
                (acos - beta) * 180.0 / Math.PI,
                (-acos - beta) * 180.0 / Math.PI
            ];
        }
        var asin = Math.Asin(value);
        return
        [
            (asin - beta) * 180.0 / Math.PI,
            (Math.PI - asin - beta) * 180.0 / Math.PI
        ];
    }

    private double CandidateCost(
        Point2 bedPoint,
        MachinePosition previousMachine,
        double previousTheta,
        double theta)
    {
        var machine = NominalMachine(bedPoint, theta);
        var xy = Math.Sqrt(
            Math.Pow(machine.X - previousMachine.X, 2.0) +
            Math.Pow(machine.Y - previousMachine.Y, 2.0));
        var motorMotion =
            Math.Abs(theta - previousTheta) * _settings.Theta.DriveRatio;
        return Math.Sqrt(
            (xy * xy) +
            Math.Pow(_settings.Theta.Weight * motorMotion, 2.0));
    }

    private HashSet<int> ReversalParkMask(
        IReadOnlyList<Point2> contour,
        IReadOnlyList<SegmentThetaPlan> plans,
        double parkDistanceMm)
    {
        var result = new HashSet<int>();
        if (parkDistanceMm <= 0.0 || contour.Count < 3 || plans.Count == 0)
        {
            return result;
        }

        var events = new List<int>();
        var lastDirection = 0;
        for (var segmentIndex = 0; segmentIndex < plans.Count; segmentIndex++)
        {
            var sweep =
                plans[segmentIndex].EndTheta - plans[segmentIndex].StartTheta;
            if (Math.Abs(sweep) <= 0.02)
            {
                continue;
            }
            var direction = sweep > 0.0 ? 1 : -1;
            if (lastDirection != 0 && direction != lastDirection)
            {
                events.Add(segmentIndex);
            }
            lastDirection = direction;
        }

        for (var eventIndex = 0;
             eventIndex < events.Count - 1;
             eventIndex++)
        {
            var first = events[eventIndex];
            var second = events[eventIndex + 1];
            var distance = 0.0;
            for (var segmentIndex = first;
                 segmentIndex < second;
                 segmentIndex++)
            {
                distance += plans[segmentIndex].StartBed.DistanceTo(
                    plans[segmentIndex].EndBed);
            }
            if (distance > parkDistanceMm)
            {
                continue;
            }
            for (var segmentIndex = first;
                 segmentIndex <= second;
                 segmentIndex++)
            {
                result.Add(segmentIndex);
            }
        }
        return result;
    }

    private RThetaMove CreateTravelMove(
        MachinePosition start,
        MachinePosition end,
        Point2 endBed,
        double endTheta,
        string strategy)
    {
        var xy = Math.Sqrt(
            Math.Pow(end.X - start.X, 2.0) +
            Math.Pow(end.Y - start.Y, 2.0));
        var motor = Math.Abs(end.ADegrees - start.ADegrees);
        var durationMinutes = Math.Max(
            xy / Math.Max(_settings.Motion.TravelRateMmPerMinute, Epsilon),
            motor / Math.Max(
                _settings.Theta.ControllerLimits.MaximumRateDegreesPerMinute,
                Epsilon));
        var motionLength = Math.Sqrt((xy * xy) + (motor * motor));
        var feed = durationMinutes <= Epsilon
            ? _settings.Motion.TravelRateMmPerMinute
            : motionLength / durationMinutes;
        return new RThetaMove(
            start,
            end,
            endBed,
            endTheta,
            feed,
            durationMinutes * 60_000.0,
            strategy,
            start.ADegrees / _settings.Theta.DriveRatio);
    }

    private static FeedPlan PlanDrawFeed(
        Point2 startBed,
        Point2 endBed,
        MachinePosition start,
        MachinePosition end,
        double motorDelta,
        PlannerSettings settings)
    {
        var xy = Math.Sqrt(
            Math.Pow(end.X - start.X, 2.0) +
            Math.Pow(end.Y - start.Y, 2.0));
        motorDelta = Math.Abs(motorDelta);
        var motionLength = Math.Sqrt((xy * xy) + (motorDelta * motorDelta));
        if (motorDelta <= Epsilon)
        {
            var duration = motionLength /
                           Math.Max(settings.Motion.FeedRateMmPerMinute, Epsilon);
            return new FeedPlan(
                settings.Motion.FeedRateMmPerMinute,
                duration * 60_000.0);
        }

        var radius = (Radius(startBed) + Radius(endBed)) / 2.0;
        var ratio = settings.Theta.DriveRatio;
        var requestedA = radius <= Epsilon
            ? double.PositiveInfinity
            : 360.0 *
              ratio *
              settings.Theta.TangentialSpeedMmPerMinute /
              (2.0 * Math.PI * radius);
        var accelerationCap = Math.Sqrt(
            motorDelta *
            settings.Theta.ControllerLimits
                .MaximumAccelerationDegreesPerSecondSquared) *
            60.0;
        var aRate = Math.Min(
            requestedA,
            Math.Min(
                settings.Theta.ControllerLimits.MaximumRateDegreesPerMinute,
                accelerationCap));
        if (!double.IsFinite(aRate) || aRate <= Epsilon)
        {
            aRate = Math.Min(
                settings.Theta.ControllerLimits.MaximumRateDegreesPerMinute,
                Math.Min(
                    accelerationCap,
                    motorDelta /
                    Math.Max(
                        xy /
                        Math.Max(
                            settings.Motion.FeedRateMmPerMinute,
                            Epsilon),
                        Epsilon)));
        }
        var durationMinutes = Math.Max(
            xy / Math.Max(settings.Motion.FeedRateMmPerMinute, Epsilon),
            motorDelta / Math.Max(aRate, Epsilon));
        var feed = motionLength / Math.Max(durationMinutes, Epsilon);
        return new FeedPlan(feed, durationMinutes * 60_000.0);
    }

    private int PolarSubdivisionSteps(
        Point2 startBed,
        Point2 endBed,
        MachinePosition machineStart,
        MachinePosition machineEnd,
        double startTheta,
        double endTheta,
        double tolerance)
    {
        if (Math.Abs(endTheta - startTheta) <= Epsilon)
        {
            return 1;
        }
        var deviation = PolarDeviation(
            startBed,
            endBed,
            machineStart,
            machineEnd,
            startTheta,
            endTheta);
        if (deviation <= tolerance)
        {
            return 1;
        }
        return Math.Clamp(
            (int)Math.Ceiling(deviation / Math.Max(tolerance, 1e-6)),
            1,
            600);
    }

    private static double PolarDeviation(
        Point2 startBed,
        Point2 endBed,
        MachinePosition machineStart,
        MachinePosition machineEnd,
        double startTheta,
        double endTheta)
    {
        var chordX = endBed.X - startBed.X;
        var chordY = endBed.Y - startBed.Y;
        var chord = Math.Sqrt((chordX * chordX) + (chordY * chordY));
        if (chord <= Epsilon)
        {
            return 0.0;
        }
        var worst = 0.0;
        for (var sample = 1; sample < 16; sample++)
        {
            var fraction = sample / 16.0;
            var machine = Interpolate(machineStart, machineEnd, fraction);
            var theta =
                startTheta + ((endTheta - startTheta) * fraction);
            var bed = MachineToBed(machine, theta);
            var distance = Math.Abs(
                ((bed.X - startBed.X) * chordY) -
                ((bed.Y - startBed.Y) * chordX)) /
                chord;
            worst = Math.Max(worst, distance);
        }
        return worst;
    }

    private MachinePosition NominalMachine(Point2 point, double theta)
    {
        var radians = theta * Math.PI / 180.0;
        var cos = Math.Cos(radians);
        var sin = Math.Sin(radians);
        return new MachinePosition(
            (point.X * cos) - (point.Y * sin),
            (point.X * sin) + (point.Y * cos),
            theta * _settings.Theta.DriveRatio);
    }

    private MachinePosition MachinePoint(Point2 point, double theta)
    {
        return _compensation?.Map(
                   point,
                   theta,
                   true,
                   _settings.Theta.DriveRatio) ??
               NominalMachine(point, theta);
    }

    private static Point2 MachineToBed(MachinePosition machine, double theta)
    {
        var radians = -theta * Math.PI / 180.0;
        var cos = Math.Cos(radians);
        var sin = Math.Sin(radians);
        return new Point2(
            (machine.X * cos) - (machine.Y * sin),
            (machine.X * sin) + (machine.Y * cos));
    }

    private static Point2 Interpolate(Point2 start, Point2 end, double fraction)
    {
        return new Point2(
            start.X + ((end.X - start.X) * fraction),
            start.Y + ((end.Y - start.Y) * fraction));
    }

    private static MachinePosition Interpolate(
        MachinePosition start,
        MachinePosition end,
        double fraction)
    {
        return new MachinePosition(
            start.X + ((end.X - start.X) * fraction),
            start.Y + ((end.Y - start.Y) * fraction),
            start.ADegrees + ((end.ADegrees - start.ADegrees) * fraction));
    }

    private static double Radius(Point2 point)
    {
        return Math.Sqrt((point.X * point.X) + (point.Y * point.Y));
    }

    private static double Distance(MachinePosition start, MachinePosition end)
    {
        return Math.Sqrt(
            Math.Pow(end.X - start.X, 2.0) +
            Math.Pow(end.Y - start.Y, 2.0) +
            Math.Pow(end.ADegrees - start.ADegrees, 2.0));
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

    private sealed record FeedPlan(
        double FeedRate,
        double DurationMilliseconds);

    private sealed record ThetaChoice(
        double Theta,
        string Strategy);

    private sealed record SegmentThetaPlan(
        Point2 StartBed,
        Point2 EndBed,
        MachinePosition StartMachine,
        MachinePosition EndMachine,
        double StartTheta,
        double EndTheta,
        double FeedRateMmPerMinute,
        double DurationMilliseconds,
        string Strategy);
}
