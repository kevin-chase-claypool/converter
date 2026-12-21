using System.Globalization;
using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public enum CmykFixedAngleScreenStyle
{
    Rectilinear,
    Lines,
    Crosshatch,
    Halftone,
    Gyroid,
    Contours,
    Stipple,
    Tsp,
    Waves,
    WavesEven,
    WavesFixed,
    WavesFidelity,
    WavesColor,
    WavesZero
}

public sealed record CmykFixedAngleGCodeOptions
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

    public bool IncludeRegistrationMarks { get; init; } = true;

    public double[]? FrameCenterMm { get; init; }

    public IReadOnlyDictionary<CmykChannel, double>? ScreenAnglesDegrees
    {
        get;
        init;
    }

    public IReadOnlyDictionary<CmykChannel, double>? BedAnglesDegrees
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

public sealed record CmykFixedAngleScreenStats(
    string Pattern,
    int Passes,
    int Rows,
    int Samples,
    int RowRuns,
    int Marks,
    int Points,
    double DrawLengthMm);

public sealed record CmykFixedAngleProgramSet(
    IReadOnlyDictionary<CmykChannel, string> Programs,
    IReadOnlyDictionary<CmykChannel, CmykFixedAngleScreenStats> ScreenStats,
    IReadOnlyDictionary<CmykChannel, double> ScreenAnglesDegrees,
    IReadOnlyDictionary<CmykChannel, double> BedAnglesDegrees,
    IReadOnlyDictionary<CmykChannel, double[]> PenOffsetsMm,
    double[] FrameCenterMm,
    bool RowLockedCompensation,
    bool RegistrationMarksIncluded,
    CmykSetAuditReport Audit);

public static class CmykFixedAngleGCodeGenerator
{
    public static CmykFixedAngleProgramSet Generate(
        CmykPreparedImage prepared,
        PlannerSettingsProfile profile,
        CmykFixedAngleGCodeOptions options,
        CancellationToken cancellationToken = default,
        IProgress<PlanningProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(options);
        PlannerSettingsProfiles.Validate(profile);
        ValidateOptions(options);
        ValidatePreparedPage(prepared, options);
        var settings = profile.Settings;
        if (settings.Artwork.FitMode != PlannerFitMode.Manual)
        {
            throw new NativePlanningNotSupportedException(
                "Native fixed-angle CMYK generation currently requires manual artwork placement.");
        }
        if (!settings.Theta.ParkedARotatesXY)
        {
            throw new NativePlanningNotSupportedException(
                "Native fixed-angle CMYK generation requires parked_a_rotates_xy.");
        }
        var screenAngles =
            CmykScreenAngles.ResolveFixedScreen(
                options.ScreenAnglesDegrees,
                options.ScreenStyle);
        var bedAngles =
            CmykScreenAngles.ResolveFixedBed(
                options.BedAnglesDegrees,
                options.ScreenStyle);
        var offsets =
            CmykPenOffsets.Resolve(options.PenOffsetsMm);
        var frameCenter =
            FrameCenter(options);
        var compensation =
            BedCompensationProfile.LoadOptional(
                settings.Compensation.ProfilePath);
        if (settings.Compensation.RowLocked &&
            compensation is null)
        {
            throw new InvalidDataException(
                "Row-locked CMYK compensation requires a profile path.");
        }
        var rowLocked =
            settings.Compensation.RowLocked &&
            compensation is not null &&
            !compensation.Identity;
        var compensationByChannel =
            CmykSetContract.Channels.ToDictionary(
                channel => channel,
                channel =>
                    rowLocked
                        ? (IBedCompensationMap)
                          RowLockedBedCompensation.FromProfile(
                              compensation!,
                              screenAngles[channel],
                              bedAngleDegrees:
                                  bedAngles[channel])
                        : compensation);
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
                "Pen radius and compensation reserve leave no native CMYK planning radius.");
        }

        var programs =
            new Dictionary<CmykChannel, string>();
        var screenStats =
            new Dictionary<CmykChannel, CmykFixedAngleScreenStats>();
        var progressTotal =
            (CmykSetContract.Channels.Count * 2) + 1;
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
            var (screenMarks, stats) = ScreenChannel(
                prepared,
                channel,
                options,
                screenAngles[channel],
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
            cancellationToken.ThrowIfCancellationRequested();
            progressCompleted++;
            progress?.Report(
                new PlanningProgress(
                    $"Planning {label} program",
                    progressCompleted,
                    progressTotal));
            var marks =
                new List<OutputMark>();
            foreach (var mark in placedMarks)
            {
                marks.Add(
                    new OutputMark(
                        mark,
                        Registration: null));
            }
            if (options.IncludeRegistrationMarks)
            {
                foreach (var registration in RegistrationCrosses(
                             options))
                {
                    marks.Add(registration);
                }
            }

            programs[channel] = WriteProgram(
                profile,
                channel,
                marks,
                frameCenter,
                offsets[channel],
                bedAngles[channel],
                machineRadius,
                planningRadius,
                compensationReserve,
                compensationByChannel[channel],
                cancellationToken);
            progressCompleted++;
        }
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(
            new PlanningProgress(
                "Auditing generated CMYK set",
                progressCompleted,
                progressTotal));
        var audit = CmykSetAuditor.Audit(
            programs,
            profile,
            new CmykSetAuditOptions
            {
                ExpectedFrameCenterMm = frameCenter,
                ExpectedProfileFingerprint =
                    compensation?.Fingerprint,
                ExpectedReachRadiusMm =
                    settings.Machine.ReachRadiusMm,
                ExpectedPenOffsetsMm = offsets,
                ExpectedRowAnglesDeg =
                    rowLocked
                        ? screenAngles
                        : null,
                ExpectedFixedBedAnglesDeg =
                    rowLocked
                        ? bedAngles
                        : null,
                VerifyRegistrationMarks =
                    options.IncludeRegistrationMarks
            },
            compensation,
            cancellationToken);
        if (!audit.Passed)
        {
            throw new InvalidDataException(
                "Native fixed-angle CMYK set failed its internal audit: " +
                string.Join("; ", audit.Errors));
        }
        progressCompleted++;
        progress?.Report(
            new PlanningProgress(
                "CMYK programs generated",
                progressCompleted,
                progressTotal));
        return new CmykFixedAngleProgramSet(
            programs,
            screenStats,
            screenAngles,
            bedAngles,
            offsets,
            frameCenter,
            rowLocked,
            options.IncludeRegistrationMarks,
            audit);
    }

    internal static (
        IReadOnlyList<Point2[]> Marks,
        CmykFixedAngleScreenStats Stats) ScreenChannel(
        CmykPreparedImage prepared,
        CmykChannel channel,
        CmykFixedAngleGCodeOptions options,
        double angleDegrees,
        double penDiameterMm,
        CancellationToken cancellationToken)
    {
        if (IsWaveStyle(options.ScreenStyle))
        {
            var effectiveScale =
                CmykArtworkPlacement.EffectiveScale(
                    options.ArtworkFitMode,
                    options.ArtworkScale);
            var waveGap =
                options.ScreenStyle switch
                {
                    CmykFixedAngleScreenStyle.WavesFidelity =>
                        CmykWaveMath.FidelityMinEdgeGapMm,
                    CmykFixedAngleScreenStyle.WavesColor =>
                        CmykWaveColorScreen
                            .TrackClearanceAllowanceMm,
                    _ => 0.25
                };
            var waveOptions =
                new CmykWaveOptions
                {
                    Style = WaveStyle(options.ScreenStyle),
                    SpacingMm = options.ScreenSpacingMm,
                    AngleDegrees = angleDegrees,
                    DotScale = options.DotScale,
                    Seed = CmykScreenAngles.UsesWaveBedSpread(
                        options.ScreenStyle)
                        ? options.Seed
                        : checked(
                            options.Seed +
                            (int)channel),
                    PathToleranceMm = options.PathToleranceMm,
                    MinimumLengthMm =
                        CmykWaveScreen.MinimumLengthMm,
                    PenDiameterMm = penDiameterMm,
                    RowClearanceMm =
                        (penDiameterMm + waveGap) /
                        effectiveScale,
                    AllowVariableWaveSpacing =
                        options.AllowVariableWaveSpacing,
                    PerRowToneSpacing =
                        options.ScreenStyle ==
                            CmykFixedAngleScreenStyle.WavesEven &&
                        options.WavePeriodVariation > 1e-9,
                    RespectPaperMask = options.RespectPaperMask,
                    DepthSource =
                        options.ScreenStyle ==
                        CmykFixedAngleScreenStyle.WavesFixed
                            ? CmykWaveDepthSource.ChannelTone
                            : CmykWaveDepthSource.SceneDepth,
                    WaveFrequencyVariation =
                        options.WaveFrequencyVariation,
                    WavePeriodPitches =
                        options.WavePeriodPitches,
                    WavePeriodVariation =
                        options.WavePeriodVariation,
                    WaveDepthIntensity =
                        options.WaveDepthIntensity,
                    FidelityDensityGain =
                        options.FidelityDensityGain,
                    ArtworkScale = options.ArtworkScale,
                    PlacementOffsetXmm =
                        options.PlacementOffsetXmm,
                    PlacementOffsetYmm =
                        options.PlacementOffsetYmm,
                    ClipRadiusMm =
                        options.ArtworkClipRadiusMm
                };
            var wave =
                options.ScreenStyle ==
                CmykFixedAngleScreenStyle.WavesColor
                    ? CmykWaveColorScreen.Generate(
                        prepared,
                        channel,
                        waveOptions,
                        cancellationToken)
                    : CmykWaveScreen.Generate(
                        prepared,
                        channel,
                        waveOptions,
                        cancellationToken);
            return (
                wave.Marks,
                new CmykFixedAngleScreenStats(
                    wave.Stats.Style,
                    1,
                    wave.Stats.CandidateRows,
                    wave.Stats.Samples,
                    wave.Stats.Marks,
                    wave.Stats.Marks,
                    wave.Stats.Points,
                    wave.Stats.DrawLengthMm));
        }

        if (options.ScreenStyle ==
            CmykFixedAngleScreenStyle.Rectilinear)
        {
            var screen = CmykRectilinearScreen.Generate(
                prepared,
                channel,
                new CmykRectilinearOptions
                {
                    SpacingMm = options.ScreenSpacingMm,
                    AngleDegrees = angleDegrees
                },
                cancellationToken);
            return (
                screen.Marks,
                new CmykFixedAngleScreenStats(
                    "rectilinear",
                    1,
                    screen.Stats.Rows,
                    screen.Stats.Samples,
                    screen.Stats.RowRuns,
                    screen.Stats.ConnectedMarks,
                    screen.Stats.Points,
                    screen.Stats.DrawLengthMm));
        }

        if (options.ScreenStyle ==
            CmykFixedAngleScreenStyle.Halftone)
        {
            var halftone = CmykHalftoneScreen.Generate(
                prepared,
                channel,
                new CmykHalftoneOptions
                {
                    SpacingMm = options.ScreenSpacingMm,
                    AngleDegrees = angleDegrees,
                    DotScale = options.DotScale,
                    SolidDots = options.SolidDots,
                    Overdraw = options.Overdraw,
                    MaximumMarks = options.MaximumMarks
                },
                cancellationToken);
            return (
                halftone.Marks,
                new CmykFixedAngleScreenStats(
                    "halftone",
                    halftone.Stats.Passes,
                    halftone.Stats.GridRows,
                    halftone.Stats.Samples,
                    halftone.Stats.BaseDots,
                    halftone.Stats.Marks,
                    halftone.Stats.Points,
                    halftone.Stats.DrawLengthMm));
        }
        if (options.ScreenStyle is
            CmykFixedAngleScreenStyle.Gyroid or
            CmykFixedAngleScreenStyle.Contours)
        {
            var field = CmykFieldContourScreen.Generate(
                prepared,
                channel,
                new CmykFieldContourOptions
                {
                    Style =
                        options.ScreenStyle ==
                        CmykFixedAngleScreenStyle.Gyroid
                            ? CmykFieldContourStyle.Gyroid
                            : CmykFieldContourStyle.Contours,
                    SpacingMm = options.ScreenSpacingMm,
                    MaximumCells =
                        options.FieldMaximumCells
                },
                cancellationToken);
            return (
                field.Marks,
                new CmykFixedAngleScreenStats(
                    field.Stats.Style,
                    1,
                    field.Stats.GridRows,
                    field.Stats.Samples,
                    field.Stats.Segments,
                    field.Stats.Marks,
                    field.Stats.Points,
                    field.Stats.DrawLengthMm));
        }
        if (options.ScreenStyle is
            CmykFixedAngleScreenStyle.Stipple or
            CmykFixedAngleScreenStyle.Tsp)
        {
            var stipple = CmykStippleScreen.Generate(
                prepared,
                channel,
                new CmykStippleOptions
                {
                    Style =
                        options.ScreenStyle ==
                        CmykFixedAngleScreenStyle.Tsp
                            ? CmykStippleStyle.Tsp
                            : CmykStippleStyle.Stipple,
                    SpacingMm = options.ScreenSpacingMm,
                    DotScale = options.DotScale,
                    Seed =
                        checked(
                            options.Seed +
                            (int)channel),
                    PenDiameterMm = penDiameterMm,
                    MaximumMarks = options.MaximumMarks,
                    Overdraw = options.Overdraw
                },
                cancellationToken);
            return (
                stipple.Marks,
                new CmykFixedAngleScreenStats(
                    stipple.Stats.Style,
                    stipple.Stats.Passes,
                    0,
                    stipple.Stats.Attempts,
                    stipple.Stats.StipplePoints,
                    stipple.Stats.Marks,
                    stipple.Stats.Points,
                    stipple.Stats.DrawLengthMm));
        }

        var style =
            options.ScreenStyle ==
            CmykFixedAngleScreenStyle.Lines
                ? CmykLineScreenStyle.Lines
                : CmykLineScreenStyle.Crosshatch;
        var lineScreen = CmykLineScreen.Generate(
            prepared,
            channel,
            new CmykLineScreenOptions
            {
                Style = style,
                SpacingMm = options.ScreenSpacingMm,
                AngleDegrees = angleDegrees,
                CrosshatchLevels =
                    options.CrosshatchLevels
            },
            cancellationToken);
        return (
            lineScreen.Marks,
            new CmykFixedAngleScreenStats(
                lineScreen.Stats.Style,
                lineScreen.Stats.Passes,
                lineScreen.Stats.Rows,
                lineScreen.Stats.Samples,
                lineScreen.Stats.RowRuns,
                lineScreen.Stats.Marks,
                lineScreen.Stats.Points,
                lineScreen.Stats.DrawLengthMm));
    }

    private static string WriteProgram(
        PlannerSettingsProfile profile,
        CmykChannel channel,
        IReadOnlyList<OutputMark> marks,
        IReadOnlyList<double> frameCenter,
        IReadOnlyList<double> penOffset,
        double bedAngleDegrees,
        double machineRadius,
        double planningRadius,
        double compensationReserve,
        IBedCompensationMap? compensation,
        CancellationToken cancellationToken)
    {
        var settings = profile.Settings;
        var motorAngle =
            bedAngleDegrees *
            settings.Theta.DriveRatio;
        var penRadius =
            settings.Pen.DiameterMm / 2.0;
        var lines = new List<string>
        {
            "(Generated by Converter V2 native fixed-angle CMYK generator)",
            FormattableString.Invariant(
                $"(theta ratio {settings.Theta.DriveRatio:0.#####} motor deg per bed deg, offset {bedAngleDegrees:0.000})"),
            FormattableString.Invariant(
                $"(reach guard {settings.Machine.ReachRadiusMm:0.000} mm, compensation reserve {compensationReserve:0.000} mm, pen radius {penRadius:0.000} mm, planning radius {planningRadius:0.000} mm)")
        };
        if (compensation is RowLockedBedCompensation rowLocked)
        {
            lines.Add(
                FormattableString.Invariant(
                    $"(bed compensation {rowLocked.FullProfileFingerprint}, coverage {rowLocked.CoverageRadiusMm:0.000} mm, row-locked projection max {rowLocked.MaxCorrectionMm:0.000} mm from full max {rowLocked.FullMaxCorrectionMm:0.000} mm at row angle {rowLocked.ScreenAngleDegrees:0.000} deg, shared translation {rowLocked.CommonTranslationMm.X:0.000},{rowLocked.CommonTranslationMm.Y:0.000} mm on a {rowLocked.CoverageRadiusMm:0.000} mm common disk, angular interpolation bed-frame)"));
        }
        else if (compensation is not null)
        {
            lines.Add(
                FormattableString.Invariant(
                    $"(bed compensation {compensation.Fingerprint}, coverage {compensation.CoverageRadiusMm:0.000} mm, max {compensation.MaxCorrectionMm:0.000} mm, angular interpolation bed-frame)"));
        }
        lines.Add("(program scale 1.000000000, A schedule fixed-bed-angle-per-layer)");
        lines.Add(
            FormattableString.Invariant(
                $"(frame center {frameCenter[0]:0.000},{frameCenter[1]:0.000} mm, bed motion XY only, ink {CmykSetContract.Label(channel)})"));
        lines.Add(
            FormattableString.Invariant(
                $"(initial A tilt {bedAngleDegrees:0.000} deg, motor A {motorAngle:0.###} deg, common origin X0 Y0 A0)"));
        lines.AddRange(
        [
            "G21",
            "G90",
            "G94",
            "G17",
            "G54",
            $"G0 F{Number(settings.Motion.TravelRateMmPerMinute)}",
            settings.Pen.UpCommand
        ]);
        AddHandshake(
            lines,
            settings,
            "G65 P115 Q0 A1 W2");
        lines.Add("(common origin)");
        lines.Add(
            FormattableString.Invariant(
                $"G1 X0 Y0 A0 F{Number(settings.Motion.TravelRateMmPerMinute)} (travel)"));
        if (Math.Abs(motorAngle) > 1e-9)
        {
            lines.Add("(initial tilt)");
            lines.Add(
                FormattableString.Invariant(
                    $"G1 X0 Y0 A{Number(motorAngle)} F{Number(settings.Motion.TravelRateMmPerMinute)} (travel)"));
        }

        MachinePosition current =
            new(0.0, 0.0, motorAngle);
        var contourIndex = 0;
        foreach (var mark in marks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var mapped = mark.Points
                .Select(
                    point => MapPoint(
                        point,
                        penOffset,
                        frameCenter,
                        bedAngleDegrees,
                        settings,
                        compensation))
                .ToArray();
            ValidateReach(
                mapped,
                machineRadius,
                penRadius,
                channel);
            if (mark.Registration is not null)
            {
                lines.Add(
                    FormattableString.Invariant(
                        $"(registration mark id={mark.Registration.MarkId} arm={mark.Registration.Arm} center={mark.Registration.CenterMm[0] - frameCenter[0]:0.###},{mark.Registration.CenterMm[1] - frameCenter[1]:0.###} offset={penOffset[0]:0.###},{penOffset[1]:0.###} mm)"));
            }
            else
            {
                lines.Add(
                    FormattableString.Invariant(
                        $"(contour {contourIndex})"));
            }
            contourIndex++;
            var first = mapped[0];
            if (first.X != current.X ||
                first.Y != current.Y)
            {
                lines.Add(
                    FormattableString.Invariant(
                        $"G1 X{Number(first.X)} Y{Number(first.Y)} F{Number(settings.Motion.TravelRateMmPerMinute)} (travel)"));
                current = current with
                {
                    X = first.X,
                    Y = first.Y
                };
            }
            lines.Add(settings.Pen.DownCommand);
            AddHandshake(
                lines,
                settings,
                "G65 P115 Q1 B12 A1 W2");
            lines.Add(
                $"G1 F{Number(settings.Motion.FeedRateMmPerMinute)}");
            for (var index = 1;
                 index < mapped.Length;
                 index++)
            {
                var end = mapped[index];
                if (end.X == current.X &&
                    end.Y == current.Y)
                {
                    continue;
                }
                lines.Add(
                    FormattableString.Invariant(
                        $"G1 X{Number(end.X)} Y{Number(end.Y)} F{Number(settings.Motion.FeedRateMmPerMinute)} (draw)"));
                current = current with
                {
                    X = end.X,
                    Y = end.Y
                };
            }
            lines.Add(settings.Pen.UpCommand);
            AddHandshake(
                lines,
                settings,
                "G65 P115 Q1 A1 W2");
        }

        if (settings.Pen.ToolheadStatusHandshake)
        {
            lines.Add("M65 P0");
            lines.Add("G4 P3.0");
            lines.Add("G65 P115 Q0 A3 W1");
            lines.Add("M64 P0");
        }
        lines.Add(
            FormattableString.Invariant(
                $"G53 G1 X{Number(settings.Machine.ParkXMachineMm)} Y{Number(settings.Machine.ParkYMachineMm)} F{Number(settings.Motion.TravelRateMmPerMinute)} (park home)"));
        lines.Add("M2");
        return string.Join('\n', lines) + "\n";
    }

    private static IReadOnlyList<OutputMark> RegistrationCrosses(
        CmykFixedAngleGCodeOptions options)
    {
        return CmykRegistrationGeometry
            .Crosses(
                options.PageWidthMm,
                options.PageHeightMm,
                options.MarginMm)
            .Select(
                cross => new OutputMark(
                    cross.Points,
                    new RegistrationMarkOutput(
                        cross.MarkId,
                        cross.Arm,
                        cross.CenterMm)))
            .ToArray();
    }

    private static MachinePosition MapPoint(
        Point2 paperPoint,
        IReadOnlyList<double> penOffset,
        IReadOnlyList<double> frameCenter,
        double bedAngleDegrees,
        PlannerSettings settings,
        IBedCompensationMap? compensation)
    {
        var bedPoint = new Point2(
            paperPoint.X +
            penOffset[0] -
            frameCenter[0],
            paperPoint.Y +
            penOffset[1] -
            frameCenter[1]);
        if (compensation is not null)
        {
            return compensation.Map(
                bedPoint,
                bedAngleDegrees,
                rotateBedGeometry: true,
                settings.Theta.DriveRatio);
        }
        var radians =
            bedAngleDegrees *
            Math.PI /
            180.0;
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        return new MachinePosition(
            (bedPoint.X * cosine) -
            (bedPoint.Y * sine),
            (bedPoint.X * sine) +
            (bedPoint.Y * cosine),
            bedAngleDegrees * settings.Theta.DriveRatio);
    }

    private static void ValidateReach(
        IReadOnlyList<MachinePosition> points,
        double machineRadius,
        double penRadius,
        CmykChannel channel)
    {
        foreach (var point in points)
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
                    "native CMYK envelope.");
            }
        }
    }

    internal static void ValidateOptions(
        CmykFixedAngleGCodeOptions options)
    {
        if (!double.IsFinite(options.PageWidthMm) ||
            !double.IsFinite(options.PageHeightMm) ||
            options.PageWidthMm <= 0.0 ||
            options.PageHeightMm <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "CMYK page dimensions must be finite and positive.");
        }
        if (!double.IsFinite(options.MarginMm) ||
            options.MarginMm < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "CMYK page margin must be finite and non-negative.");
        }
        CmykArtworkPlacement.Validate(
            options.ArtworkFitMode,
            options.ArtworkScale,
            options.PlacementOffsetXmm,
            options.PlacementOffsetYmm);
        if (!double.IsFinite(options.ArtworkClipRadiusMm) ||
            options.ArtworkClipRadiusMm <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options.ArtworkClipRadiusMm),
                "CMYK artwork clip radius must be finite and positive.");
        }
        if (!double.IsFinite(options.ScreenSpacingMm) ||
            options.ScreenSpacingMm <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "CMYK screen spacing must be finite and positive.");
        }
        if (options.ScreenStyle ==
                CmykFixedAngleScreenStyle.Crosshatch &&
            options.CrosshatchLevels < 2)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Crosshatch levels must be at least two.");
        }
        if (!double.IsFinite(options.DotScale) ||
            options.DotScale < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "CMYK dot scale must be finite and non-negative.");
        }
        if (options.Overdraw is < 1 or > 3)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "CMYK overdraw must be between one and three passes.");
        }
        if (options.MaximumMarks < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Maximum CMYK marks must be positive.");
        }
        if ((options.ScreenStyle is
                 CmykFixedAngleScreenStyle.Stipple or
                 CmykFixedAngleScreenStyle.Tsp or
                 CmykFixedAngleScreenStyle.Waves or
                 CmykFixedAngleScreenStyle.WavesZero) &&
            options.Seed > long.MaxValue - 3)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "CMYK seed must allow per-channel seed offsets.");
        }
        if (options.FieldMaximumCells <
            CmykFieldContourScreen.MinimumCells)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                $"Maximum field-contour cells must be at least {CmykFieldContourScreen.MinimumCells}.");
        }
        if (IsWaveStyle(options.ScreenStyle) &&
            (!double.IsFinite(options.PathToleranceMm) ||
             options.PathToleranceMm < 0.0 ||
             !double.IsFinite(options.WaveFrequencyVariation) ||
             options.WaveFrequencyVariation < 0.0 ||
             !double.IsFinite(options.WavePeriodPitches) ||
             options.WavePeriodPitches <= 0.0 ||
             !double.IsFinite(options.WavePeriodVariation) ||
             options.WavePeriodVariation < 0.0 ||
             !double.IsFinite(options.WaveDepthIntensity) ||
             options.WaveDepthIntensity < 0.0 ||
             !double.IsFinite(options.FidelityDensityGain) ||
             options.FidelityDensityGain <= 0.0))
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "CMYK Wave controls must be finite and within their non-negative ranges.");
        }
        if (options.FrameCenterMm is not null &&
            (options.FrameCenterMm.Length != 2 ||
             options.FrameCenterMm.Any(
                 value => !double.IsFinite(value))))
        {
            throw new ArgumentException(
                "CMYK frame center must contain two finite values.",
                nameof(options));
        }
    }

    internal static void ValidatePreparedPage(
        CmykPreparedImage prepared,
        CmykFixedAngleGCodeOptions options)
    {
        var geometry = prepared.Geometry;
        var right =
            geometry.OffsetXmm + geometry.WidthMm;
        var bottom =
            geometry.OffsetYmm + geometry.HeightMm;
        if (geometry.OffsetXmm < -1e-9 ||
            geometry.OffsetYmm < -1e-9 ||
            right > options.PageWidthMm + 1e-9 ||
            bottom > options.PageHeightMm + 1e-9)
        {
            throw new InvalidDataException(
                "Prepared CMYK image lies outside the configured output page.");
        }
    }

    private static double[] FrameCenter(
        CmykFixedAngleGCodeOptions options)
    {
        return options.FrameCenterMm is { } configured
            ? (double[])configured.Clone()
            : [options.PageWidthMm / 2.0, options.PageHeightMm / 2.0];
    }

    private static void AddHandshake(
        ICollection<string> lines,
        PlannerSettings settings,
        string command)
    {
        if (settings.Pen.ToolheadStatusHandshake)
        {
            lines.Add(command);
        }
    }

    private static string Number(double value)
    {
        if (Math.Abs(value) < 0.00005)
        {
            value = 0.0;
        }
        return value.ToString(
            "0.####",
            CultureInfo.InvariantCulture);
    }

    private static bool IsWaveStyle(
        CmykFixedAngleScreenStyle style)
    {
        return style is
            CmykFixedAngleScreenStyle.Waves or
            CmykFixedAngleScreenStyle.WavesEven or
            CmykFixedAngleScreenStyle.WavesFixed or
            CmykFixedAngleScreenStyle.WavesFidelity or
            CmykFixedAngleScreenStyle.WavesColor or
            CmykFixedAngleScreenStyle.WavesZero;
    }

    private static bool UsesWaveBedSpread(
        CmykFixedAngleScreenStyle style)
    {
        return CmykScreenAngles.UsesWaveBedSpread(style);
    }

    private static CmykWaveStyle WaveStyle(
        CmykFixedAngleScreenStyle style)
    {
        return style switch
        {
            CmykFixedAngleScreenStyle.Waves =>
                CmykWaveStyle.Waves,
            CmykFixedAngleScreenStyle.WavesEven =>
                CmykWaveStyle.WavesEven,
            CmykFixedAngleScreenStyle.WavesFixed =>
                CmykWaveStyle.WavesFixed,
            CmykFixedAngleScreenStyle.WavesFidelity =>
                CmykWaveStyle.WavesFidelity,
            CmykFixedAngleScreenStyle.WavesColor =>
                CmykWaveStyle.WavesColor,
            CmykFixedAngleScreenStyle.WavesZero =>
                CmykWaveStyle.WavesZero,
            _ => throw new ArgumentOutOfRangeException(
                nameof(style),
                $"Unsupported Wave screen style {style}.")
        };
    }

    private sealed record OutputMark(
        IReadOnlyList<Point2> Points,
        RegistrationMarkOutput? Registration);

    private sealed record RegistrationMarkOutput(
        string MarkId,
        string Arm,
        double[] CenterMm);
}
