using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public sealed record CmykSharedAGCodeOptions
{
    public double PageWidthMm { get; init; }

    public double PageHeightMm { get; init; }

    public double MarginMm { get; init; } = 6.0;

    public PlannerFitMode ArtworkFitMode { get; init; } =
        PlannerFitMode.Inside;

    public double ArtworkScale { get; init; } = 1.0;

    public double PlacementOffsetXmm { get; init; }

    public double PlacementOffsetYmm { get; init; }

    public double ArtworkClipRadiusMm { get; init; } =
        PlotterMachineGeometry.DrawAreaRadiusMm;

    public double ScreenSpacingMm { get; init; } = 3.0;

    public CmykFixedAngleScreenStyle ScreenStyle { get; init; } =
        CmykFixedAngleScreenStyle.Rectilinear;

    public int CrosshatchLevels { get; init; } = 4;

    public double DotScale { get; init; } = 1.0;

    public bool SolidDots { get; init; } = true;

    public int Overdraw { get; init; } = 1;

    public int MaximumMarks { get; init; } = 5000;

    public long Seed { get; init; }

    public int FieldMaximumCells { get; init; } = 60_000;

    public double PathToleranceMm { get; init; } = 0.05;

    public bool AllowVariableWaveSpacing { get; init; }

    public double WaveFrequencyVariation { get; init; } = 0.18;

    public double WavePeriodPitches { get; init; } = 2.0;

    public double WavePeriodVariation { get; init; } = 0.35;

    public double WaveDepthIntensity { get; init; } = 1.0;

    public double FidelityDensityGain { get; init; } = 1.0;

    public bool RespectPaperMask { get; init; } = true;

    public double[]? FrameCenterMm { get; init; }

    public IReadOnlyDictionary<CmykChannel, double>? ScreenAnglesDegrees
    {
        get;
        init;
    }

    public IReadOnlyDictionary<CmykChannel, double[]>? PenOffsetsMm
    {
        get;
        init;
    }
}

public sealed record CmykSharedAProgramSet(
    IReadOnlyDictionary<CmykChannel, string> Programs,
    IReadOnlyDictionary<CmykChannel, CmykFixedAngleScreenStats> ScreenStats,
    IReadOnlyDictionary<CmykChannel, double> ScreenAnglesDegrees,
    IReadOnlyDictionary<CmykChannel, double[]> PenOffsetsMm,
    double[] FrameCenterMm,
    SharedThetaSchedule Schedule,
    CmykSharedATrajectoryEvidence TrajectoryEvidence,
    CmykSetAuditReport Audit);

public static class CmykSharedAGCodeGenerator
{
    private const double Epsilon = 1e-9;

    public static CmykSharedAProgramSet Generate(
        CmykPreparedImage prepared,
        PlannerSettingsProfile profile,
        CmykSharedAGCodeOptions options,
        CancellationToken cancellationToken = default,
        IProgress<PlanningProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(options);
        PlannerSettingsProfiles.Validate(profile);
        var screenOptions = ScreenOptions(options);
        CmykFixedAngleGCodeGenerator.ValidateOptions(screenOptions);
        CmykFixedAngleGCodeGenerator.ValidatePreparedPage(
            prepared,
            screenOptions);
        var settings = profile.Settings;
        if (settings.Artwork.FitMode != PlannerFitMode.Manual)
        {
            throw new NativePlanningNotSupportedException(
                "Native shared-A CMYK generation requires manual artwork placement.");
        }
        if (!settings.Theta.ParkedARotatesXY)
        {
            throw new NativePlanningNotSupportedException(
                "Native shared-A CMYK generation requires parked_a_rotates_xy.");
        }
        var baseCompensation =
            BedCompensationProfile.LoadOptional(
                settings.Compensation.ProfilePath);
        var rowLocked =
            settings.Compensation.RowLocked &&
            baseCompensation is not null &&
            !baseCompensation.Identity;
        if (settings.Compensation.RowLocked &&
            baseCompensation is null)
        {
            throw new InvalidDataException(
                "Row-locked CMYK compensation requires a profile path.");
        }
        var angles = CmykScreenAngles.ResolveShared(
            options.ScreenAnglesDegrees,
            options.ScreenStyle);
        var offsets =
            CmykPenOffsets.Resolve(options.PenOffsetsMm);
        var frameCenter = FrameCenter(options);
        var projectionSet = rowLocked
            ? RowLockedBedCompensationSet.Create(
                baseCompensation,
                angles.Values)
            : null;
        var compensationByChannel =
            CmykSetContract.Channels.ToDictionary(
                channel => channel,
                channel =>
                    rowLocked
                        ? (IBedCompensationMap)
                          projectionSet!.ForScreenAngle(
                              angles[channel])
                        : baseCompensation);
        var compensationReserve = compensationByChannel
            .Values
            .Where(map => map is not null)
            .Select(map => map!.ReachReserveMm)
            .DefaultIfEmpty(0.0)
            .Max();
        var machineRadius =
            CmykPlanningEnvelope.MachineRadiusMm(
                settings.Machine);
        var planningRadius =
            CmykPlanningEnvelope.PlanningRadiusMm(
                settings,
                compensationReserve);
        if (planningRadius <= 0.0)
        {
            throw new InvalidDataException(
                "Pen radius and compensation reserve leave no native shared-A CMYK planning radius.");
        }

        var pageMarks =
            new Dictionary<CmykChannel, IReadOnlyList<ChannelMark>>();
        var screenStats =
            new Dictionary<CmykChannel, CmykFixedAngleScreenStats>();
        var progressTotal =
            (CmykSetContract.Channels.Count * 2) + 2;
        var progressCompleted = 0;
        foreach (var channel in CmykSetContract.Channels)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var label = CmykSetContract.Label(channel);
            progress?.Report(
                new PlanningProgress(
                    $"Screening {label} ink",
                    progressCompleted,
                    progressTotal));
            var (screenMarks, stats) =
                CmykFixedAngleGCodeGenerator.ScreenChannel(
                    prepared,
                    channel,
                    screenOptions,
                    angles[channel],
                    settings.Pen.DiameterMm,
                    cancellationToken);
            var placedMarks =
                CmykArtworkPlacement.TransformMarks(
                    screenMarks,
                    options.PageWidthMm,
                    options.PageHeightMm,
                    options.ArtworkFitMode,
                    options.ArtworkScale,
                    options.PlacementOffsetXmm,
                    options.PlacementOffsetYmm,
                    planningRadius);
            screenStats[channel] =
                CmykArtworkPlacement.DescribeTransformedStats(
                    stats,
                    placedMarks);
            progressCompleted++;
            var marks = placedMarks
                .Select(points => new ChannelMark(points, null))
                .ToList();
            marks.AddRange(
                CmykRegistrationGeometry
                    .Crosses(
                        options.PageWidthMm,
                        options.PageHeightMm,
                        options.MarginMm)
                    .Select(
                        cross =>
                            new ChannelMark(
                                cross.Points,
                                cross)));
            pageMarks[channel] = marks;
        }
        var scheduleLayers = CmykSetContract.Channels
            .Select(
                channel =>
                    (IReadOnlyList<Point2[]>)pageMarks[channel]
                        .Select(
                            mark =>
                                mark.Points
                                    .Select(
                                        point =>
                                            new Point2(
                                                point.X +
                                                offsets[channel][0],
                                                point.Y +
                                                offsets[channel][1]))
                                    .ToArray())
                        .ToArray())
            .ToArray();
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(
            new PlanningProgress(
                "Scheduling shared A trajectory",
                progressCompleted,
                progressTotal));
        var schedule = CmykSharedThetaScheduleBuilder.Build(
            scheduleLayers,
            profile,
            frameCenter,
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        progressCompleted++;
        var planningProfile = profile with
        {
            Settings = settings with
            {
                Theta = settings.Theta with
                {
                    Wrap = false
                },
                Compensation = settings.Compensation with
                {
                    RowLocked = rowLocked
                }
            }
        };
        PlannerSettingsProfiles.Validate(planningProfile);
        var programs =
            new Dictionary<CmykChannel, string>();
        var drawMoveCounts =
            new Dictionary<CmykChannel, int>();
        var drawASequenceHashes =
            new Dictionary<CmykChannel, string>();
        foreach (var channel in CmykSetContract.Channels)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var label = CmykSetContract.Label(channel);
            progress?.Report(
                new PlanningProgress(
                    $"Planning {label} program",
                    progressCompleted,
                    progressTotal));
            var compensation = compensationByChannel[channel];
            var program = PlanChannel(
                planningProfile.Settings,
                channel,
                pageMarks[channel],
                offsets[channel],
                frameCenter,
                schedule,
                compensation,
                cancellationToken);
            ValidateEnvelope(
                program,
                machineRadius,
                settings.Pen.DiameterMm / 2.0,
                channel);
            var plannedA =
                CmykSharedATrajectoryAuditor.ValidatePlanned(
                    channel,
                    program,
                    schedule,
                    settings.Theta.DriveRatio);
            if (plannedA.Errors.Count > 0)
            {
                throw new InvalidDataException(
                    "Native shared-A CMYK planned motion failed its internal " +
                    "audit: " +
                    string.Join("; ", plannedA.Errors));
            }
            drawMoveCounts[channel] =
                plannedA.DrawMoveCount;
            drawASequenceHashes[channel] =
                plannedA.DrawASequenceHash;
            programs[channel] = NativeGCodeWriter.Write(
                program,
                planningProfile,
                new NativeGCodeWriteContext(
                    "ConverterV2 native shared-A CMYK generator",
                    schedule.Identity,
                    FormattableString.Invariant(
                        $"(frame center {frameCenter[0]:0.000},{frameCenter[1]:0.000} mm, bed motion {MotionLabel(settings)}, shared A trajectory)"),
                    1.0,
                    planningRadius,
                    RegistrationHeaders(
                        pageMarks[channel],
                        offsets[channel],
                        frameCenter),
                    compensationReserve,
                    CoordinateDecimalPlaces:
                        CmykSharedATrajectoryAuditor
                            .CoordinateDecimalPlaces));
            progressCompleted++;
        }
        var trajectoryEvidence =
            new CmykSharedATrajectoryEvidence(
                schedule.Identity,
                CmykSharedATrajectoryAuditor
                    .CoordinateDecimalPlaces,
                drawMoveCounts,
                drawASequenceHashes);
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(
            new PlanningProgress(
                "Auditing generated CMYK set",
                progressCompleted,
                progressTotal));
        var audit = CmykSetAuditor.Audit(
            programs,
            planningProfile,
            new CmykSetAuditOptions
            {
                ExpectedFrameCenterMm = frameCenter,
                ExpectedProfileFingerprint =
                    baseCompensation?.Fingerprint,
                ExpectedReachRadiusMm =
                    settings.Machine.ReachRadiusMm,
                ExpectedPenOffsetsMm = offsets,
                ExpectedRowAnglesDeg =
                    rowLocked
                        ? angles
                        : null,
                ExpectedSharedATrajectoryEvidence =
                    trajectoryEvidence
            },
            baseCompensation,
            cancellationToken);
        if (!audit.Passed)
        {
            throw new InvalidDataException(
                "Native shared-A CMYK set failed its internal audit: " +
                string.Join("; ", audit.Errors));
        }
        progressCompleted++;
        progress?.Report(
            new PlanningProgress(
                "CMYK programs generated",
                progressCompleted,
                progressTotal));
        return new CmykSharedAProgramSet(
            programs,
            screenStats,
            angles,
            offsets,
            frameCenter,
            schedule,
            trajectoryEvidence,
            audit);
    }

    private static MotionProgram PlanChannel(
        PlannerSettings settings,
        CmykChannel channel,
        IReadOnlyList<ChannelMark> marks,
        double[] penOffset,
        double[] frameCenter,
        SharedThetaSchedule schedule,
        IBedCompensationMap? compensation,
        CancellationToken cancellationToken)
    {
        var solver = new RThetaMotionSolver(
            settings,
            compensation);
        var events = new List<MotionEvent>();
        var drawLength = 0.0;
        var travelLength = 0.0;
        var totalMilliseconds = 0.0;
        var firstPenDown = true;
        var pointCount = 0;
        for (var markIndex = 0;
             markIndex < marks.Count;
             markIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var mark = marks[markIndex];
            var localPoints = mark.Points
                .Select(
                    point =>
                        new Point2(
                            point.X +
                            penOffset[0] -
                            frameCenter[0],
                            point.Y +
                            penOffset[1] -
                            frameCenter[1]))
                .ToArray();
            pointCount += localPoints.Length;
            var thetas = localPoints
                .Select(
                    point =>
                        schedule.Sample(
                            point.X,
                            point.Y))
                .ToArray();
            foreach (var travel in solver.PlanTravelTo(
                         localPoints[0],
                         thetas[0],
                         force: markIndex == 0))
            {
                travelLength += Distance(
                    travel.Start,
                    travel.End);
                totalMilliseconds +=
                    travel.DurationMilliseconds;
                events.Add(
                    new MotionEvent(
                        MotionEventKind.Travel,
                        travel.Start,
                        travel.End,
                        travel.BedEnd,
                        travel.EndThetaDegrees,
                        markIndex,
                        travel.FeedRateMmPerMinute,
                        travel.DurationMilliseconds,
                        travel.Strategy));
            }
            var penDownMs = firstPenDown
                ? settings.Pen.FirstDownMs
                : settings.Pen.DownMs;
            events.Add(
                new MotionEvent(
                    MotionEventKind.PenDown,
                    solver.CurrentPosition,
                    solver.CurrentPosition,
                    localPoints[0],
                    solver.CurrentThetaDegrees,
                    markIndex,
                    settings.Motion.FeedRateMmPerMinute,
                    penDownMs,
                    "pen down"));
            totalMilliseconds += penDownMs;
            firstPenDown = false;
            foreach (var draw in solver.PlanDrawContourWithThetas(
                         localPoints,
                         thetas,
                         schedule.MaximumStepDegrees,
                         cancellationToken,
                         schedule))
            {
                drawLength += Distance(
                    draw.Start,
                    draw.End);
                totalMilliseconds += draw.DurationMilliseconds;
                events.Add(
                    new MotionEvent(
                        MotionEventKind.Draw,
                        draw.Start,
                        draw.End,
                        draw.BedEnd,
                        draw.EndThetaDegrees,
                        markIndex,
                        draw.FeedRateMmPerMinute,
                        draw.DurationMilliseconds,
                        draw.Strategy));
            }
            events.Add(
                new MotionEvent(
                    MotionEventKind.PenUp,
                    solver.CurrentPosition,
                    solver.CurrentPosition,
                    localPoints[^1],
                    solver.CurrentThetaDegrees,
                    markIndex,
                    settings.Motion.FeedRateMmPerMinute,
                    settings.Pen.UpMs,
                    "pen up"));
            totalMilliseconds += settings.Pen.UpMs;
        }
        return new MotionProgram(
            string.Empty,
            events,
            [
                new PlanMotionDiagnostic(
                    "SHARED_A_MOTION",
                    $"Native shared-A CMYK motion for {CmykSetContract.Label(channel)} " +
                    $"using {schedule.Identity}.")
            ],
            marks.Count,
            pointCount,
            drawLength,
            travelLength,
            TimeSpan.FromMilliseconds(totalMilliseconds),
            settings.ResolveRegistrationPlan(),
            compensation?.ToInfo());
    }

    private static CmykFixedAngleGCodeOptions ScreenOptions(
        CmykSharedAGCodeOptions options)
    {
        return new CmykFixedAngleGCodeOptions
        {
            PageWidthMm = options.PageWidthMm,
            PageHeightMm = options.PageHeightMm,
            MarginMm = options.MarginMm,
            ArtworkFitMode = options.ArtworkFitMode,
            ArtworkScale = options.ArtworkScale,
            PlacementOffsetXmm = options.PlacementOffsetXmm,
            PlacementOffsetYmm = options.PlacementOffsetYmm,
            ArtworkClipRadiusMm = options.ArtworkClipRadiusMm,
            ScreenSpacingMm = options.ScreenSpacingMm,
            ScreenStyle = options.ScreenStyle,
            CrosshatchLevels = options.CrosshatchLevels,
            DotScale = options.DotScale,
            SolidDots = options.SolidDots,
            Overdraw = options.Overdraw,
            MaximumMarks = options.MaximumMarks,
            Seed = options.Seed,
            FieldMaximumCells = options.FieldMaximumCells,
            PathToleranceMm = options.PathToleranceMm,
            AllowVariableWaveSpacing =
                options.AllowVariableWaveSpacing,
            WaveFrequencyVariation =
                options.WaveFrequencyVariation,
            WavePeriodPitches = options.WavePeriodPitches,
            WavePeriodVariation =
                options.WavePeriodVariation,
            WaveDepthIntensity = options.WaveDepthIntensity,
            FidelityDensityGain = options.FidelityDensityGain,
            RespectPaperMask = options.RespectPaperMask,
            FrameCenterMm = options.FrameCenterMm,
            PenOffsetsMm = options.PenOffsetsMm
        };
    }

    private static IReadOnlyDictionary<int, string>
        RegistrationHeaders(
            IReadOnlyList<ChannelMark> marks,
            double[] penOffset,
            double[] frameCenter)
    {
        var headers = new Dictionary<int, string>();
        for (var index = 0;
             index < marks.Count;
             index++)
        {
            if (marks[index].Registration is not { } registration)
            {
                continue;
            }
            headers[index] = FormattableString.Invariant(
                $"(registration mark id={registration.MarkId} arm={registration.Arm} center={registration.CenterMm[0] - frameCenter[0]:0.###},{registration.CenterMm[1] - frameCenter[1]:0.###} offset={penOffset[0]:0.###},{penOffset[1]:0.###} mm)");
        }
        return headers;
    }

    private static double[] FrameCenter(
        CmykSharedAGCodeOptions options)
    {
        return options.FrameCenterMm is { } configured
            ? (double[])configured.Clone()
            : [options.PageWidthMm / 2.0, options.PageHeightMm / 2.0];
    }

    private static string MotionLabel(
        PlannerSettings settings)
    {
        return settings.Theta.Mode switch
        {
            PlannerBedMotionMode.Fixed => "XY only",
            PlannerBedMotionMode.Tangent => "tangent",
            _ => "x_theta/y_theta"
        };
    }

    private static void ValidateEnvelope(
        MotionProgram program,
        double machineRadius,
        double penRadius,
        CmykChannel channel)
    {
        foreach (var motion in program.Events.Where(
                     motion =>
                         motion.Kind is
                             MotionEventKind.Travel or
                             MotionEventKind.Draw))
        {
            foreach (var point in new[]
                     {
                         motion.Start,
                         motion.End
                     })
            {
                var radius = Math.Sqrt(
                    (point.X * point.X) +
                    (point.Y * point.Y));
                if (radius + penRadius >
                    machineRadius + 1e-6)
                {
                    throw new InvalidDataException(
                        $"{CmykSetContract.Label(channel)} point " +
                        $"{point.X:F3},{point.Y:F3} is {radius:F3} mm from " +
                        $"bed center, beyond the {machineRadius:F3} mm " +
                        "native shared-A CMYK envelope.");
                }
            }
        }
    }

    private static double Distance(
        MachinePosition start,
        MachinePosition end)
    {
        return Math.Sqrt(
            Math.Pow(end.X - start.X, 2.0) +
            Math.Pow(end.Y - start.Y, 2.0) +
            Math.Pow(end.ADegrees - start.ADegrees, 2.0));
    }

    private sealed record ChannelMark(
        Point2[] Points,
        CmykRegistrationCross? Registration);
}
