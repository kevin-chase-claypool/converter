using System.Diagnostics;
using System.IO;
using System.Text;
using ConverterV2.Domain.Geometry;
using ConverterV2.Domain.Primitives;
using ConverterV2.Domain.Scene;
using ConverterV2.Planning;
using ConverterV2.Svg;

namespace ConverterV2.NativePlanning;

public sealed class NativePlannerBackend : IPlannerBackend
{
    private static readonly UTF8Encoding Utf8NoBom =
        new(encoderShouldEmitUTF8Identifier: false);
    private readonly object _svgSceneCacheLock = new();
    private SvgSceneCacheEntry? _svgSceneCache;

    public string Name => "Converter V2 native outline planner";

    public void CacheSvgScene(string path, SvgScene scene)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(scene);
        var fullPath = Path.GetFullPath(path);
        var file = new FileInfo(fullPath);
        lock (_svgSceneCacheLock)
        {
            _svgSceneCache = new SvgSceneCacheEntry(
                fullPath,
                file.Length,
                file.LastWriteTimeUtc.Ticks,
                scene);
        }
    }

    public NativePlanningCapability GetCapability(
        PlannerSettingsProfile? profile)
    {
        if (profile is null)
        {
            return Unsupported("A typed settings profile is required.");
        }

        PlannerSettingsProfiles.Validate(profile);

        var settings = profile.Settings;
        if (settings.Compensation.RowLocked &&
            string.IsNullOrWhiteSpace(settings.Compensation.ProfilePath))
        {
            return Unsupported(
                "Row-locked compensation requires a bed-compensation profile.");
        }
        if (settings.Artwork.FitMode != PlannerFitMode.Manual)
        {
            return Unsupported(
                "Native outline slice currently supports manual artwork placement.");
        }
        if (settings.Artwork.PaperPreset != PlannerPaperPreset.Source ||
            settings.Artwork.ThreeHolePunchKeepout ||
            settings.Artwork.FrameCenterMm is not null ||
            settings.Artwork.FitFrameMm is not null)
        {
            return Unsupported(
                "Native outline slice currently supports source-page artwork placement only.");
        }
        var waveFillEnabled =
            settings.Fill.Pattern == PlannerFillPattern.Waves &&
            settings.Fill.WaveSizeMm > 1e-9;
        var toneSineGradientEnabled =
            settings.Fill.Pattern == PlannerFillPattern.SineGradient &&
            settings.Fill.Source == PlannerFillSource.Tone;
        var latticeFillEnabled =
            HatchFillGenerator.IsLatticePattern(settings.Fill.Pattern) &&
            PatternSize(settings.Fill) > 1e-9;
        var pathFillEnabled =
            settings.Fill.Pattern is
                PlannerFillPattern.Concentric or
                PlannerFillPattern.Gyroid;
        if (settings.Fill.SpacingMm > 1e-9 ||
            waveFillEnabled ||
            toneSineGradientEnabled ||
            latticeFillEnabled ||
            pathFillEnabled)
        {
            var effectivePitch = waveFillEnabled
                ? settings.Fill.WaveSizeMm
                : toneSineGradientEnabled &&
                  settings.Fill.WaveSizeMm > 1e-9
                    ? settings.Fill.WaveSizeMm
                : latticeFillEnabled
                    ? PatternSize(settings.Fill)
                    : pathFillEnabled
                        ? PatternSize(settings.Fill)
                        : settings.Fill.SpacingMm;
            if (effectivePitch < HatchFillGenerator.MinimumSpacingMm)
            {
                return Unsupported(
                    $"Native fill/Wave pitch must be at least {HatchFillGenerator.MinimumSpacingMm:F2} mm.");
            }
            if (settings.Fill.Pattern is not (
                    PlannerFillPattern.Linear or
                    PlannerFillPattern.Crosshatch or
                    PlannerFillPattern.Diagonal or
                    PlannerFillPattern.DiagonalCrosshatch or
                    PlannerFillPattern.Cubic or
                    PlannerFillPattern.SineGradient or
                    PlannerFillPattern.Dots or
                    PlannerFillPattern.Circles or
                    PlannerFillPattern.Diamonds or
                    PlannerFillPattern.Hexagonal or
                    PlannerFillPattern.Triangular or
                    PlannerFillPattern.Concentric or
                    PlannerFillPattern.Gyroid or
                    PlannerFillPattern.Terrain or
                    PlannerFillPattern.Waves))
            {
                return Unsupported(
                    $"Native fill does not yet support pattern {settings.Fill.Pattern}.");
            }
            if (settings.Fill.Pattern == PlannerFillPattern.SineGradient &&
                settings.Fill.Source != PlannerFillSource.Tone)
            {
                return Unsupported(
                    "Native sine_gradient currently requires the image-tone fill source.");
            }
            if (settings.Fill.Source == PlannerFillSource.Tone &&
                !toneSineGradientEnabled)
            {
                return Unsupported(
                    "Native image-tone fill currently supports only sine_gradient.");
            }
            if (settings.Fill.ShadeLevels != 1 &&
                !toneSineGradientEnabled)
            {
                return Unsupported(
                    "Native fill does not yet support multi-level shade fill.");
            }
            if (settings.Geometry.KeepDownBridges)
            {
                return Unsupported(
                    "Native fill does not yet support keep-down hatch bridges.");
            }
        }
        if (settings.Geometry.CompensatePenWidth ||
            settings.Geometry.ExpandStrokes ||
            settings.Geometry.FillWideStrokes)
        {
            return Unsupported(
                "Native outline slice does not yet port stroke width/fill geometry.");
        }
        if (settings.Pen.IncludeZ ||
            !string.Equals(settings.Pen.UpCommand, "M5", StringComparison.Ordinal) ||
            !string.Equals(settings.Pen.DownCommand, "M3", StringComparison.Ordinal))
        {
            return Unsupported(
                "Native outline slice requires the M3/M5 pen contract without Z.");
        }
        if (settings.Motion.ContourOrder != PlannerContourOrder.Optimized)
        {
            return Unsupported(
                "Native outline slice currently supports planner-optimized contour order only.");
        }
        if (settings.Theta.Mode != PlannerBedMotionMode.Fixed &&
            !settings.Theta.ParkedARotatesXY)
        {
            return Unsupported(
                "Native rotating-bed motion requires parked_a_rotates_xy.");
        }

        return new NativePlanningCapability(true, "Supported native outline slice.");
    }

    private static double PatternSize(PlannerFillSettings fill)
    {
        var configured = fill.Pattern switch
        {
            PlannerFillPattern.Dots => fill.DotSpacingMm,
            PlannerFillPattern.Circles => fill.CircleSizeMm,
            PlannerFillPattern.Diamonds => fill.DiamondSizeMm,
            PlannerFillPattern.Hexagonal => fill.HexSizeMm,
            PlannerFillPattern.Triangular => fill.TriangleSizeMm,
            PlannerFillPattern.Concentric => fill.ConcentricSpacingMm,
            PlannerFillPattern.Gyroid => fill.GyroidSizeMm,
            _ => 0.0
        };
        if (fill.Pattern is
            PlannerFillPattern.Concentric or
            PlannerFillPattern.Gyroid)
        {
            return configured > 1e-9
                ? configured
                : fill.SpacingMm;
        }
        return configured > 1e-9
            ? configured
            : fill.SpacingMm *
              (fill.Pattern == PlannerFillPattern.Dots ? 1.0 : 6.0);
    }

    public async Task<PlanningResult> PlanAsync(
        PlanningRequest request,
        CancellationToken cancellationToken,
        IProgress<PlanningProgress>? progress = null)
    {
        var artifact = await PlanNativeAsync(
            request,
            progress,
            cancellationToken).ConfigureAwait(false);
        return artifact.Result;
    }

    public async Task<NativePlanningArtifact> PlanNativeAsync(
        PlanningRequest request,
        IProgress<PlanningProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return await PlanNativeCoreAsync(
            request,
            progress,
            cancellationToken,
            writeGCode: true).ConfigureAwait(false);
    }

    public async Task<NativePlanningArtifact> PlanPreviewAsync(
        PlanningRequest request,
        IProgress<PlanningProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return await PlanNativeCoreAsync(
            request,
            progress,
            cancellationToken,
            writeGCode: false).ConfigureAwait(false);
    }

    private async Task<NativePlanningArtifact> PlanNativeCoreAsync(
        PlanningRequest request,
        IProgress<PlanningProgress>? progress,
        CancellationToken cancellationToken,
        bool writeGCode)
    {
        ArgumentNullException.ThrowIfNull(request);
        var capability = GetCapability(request.SettingsProfile);
        if (!capability.IsSupported)
        {
            throw new NativePlanningNotSupportedException(capability.Reason);
        }

        var profile = request.SettingsProfile!;
        var settings = profile.Settings;
        var baseCompensation = BedCompensationProfile.LoadOptional(
            settings.Compensation.ProfilePath);
        IBedCompensationMap? compensation = baseCompensation;
        if (baseCompensation is not null &&
            settings.Compensation.RowLocked)
        {
            compensation = RowLockedBedCompensation.FromProfile(
                baseCompensation,
                settings.Compensation.RowLockScreenAngleDegrees,
                bedAngleDegrees:
                    settings.Theta.Mode == PlannerBedMotionMode.Fixed
                        ? settings.Theta.OffsetDegrees
                        : null);
        }
        var inputPath = RequireFile(request.InputPath);
        var outputPath = writeGCode
            ? Path.GetFullPath(request.OutputPath)
            : string.Empty;
        if (writeGCode)
        {
            var outputDirectory = Path.GetDirectoryName(outputPath);
            if (string.IsNullOrWhiteSpace(outputDirectory))
            {
                throw new ArgumentException(
                    "The output path must include a directory.",
                    nameof(request));
            }
            Directory.CreateDirectory(outputDirectory);
        }

        var startedAt = Stopwatch.GetTimestamp();
        var progressTotal = writeGCode ? 5 : 4;
        progress?.Report(new PlanningProgress(
            "Reading artwork",
            0,
            progressTotal));
        var toneSineGradientEnabled =
            settings.Fill.Pattern == PlannerFillPattern.SineGradient &&
            settings.Fill.Source == PlannerFillSource.Tone;
        var toneSurface = toneSineGradientEnabled
            ? SvgToneSurfaceReader.ReadFile(
                inputPath,
                settings.Fill.RasterPixelsPerUnit,
                cancellationToken)
            : null;
        cancellationToken.ThrowIfCancellationRequested();
        SvgScene? scene = null;
        if (string.Equals(
                Path.GetExtension(inputPath),
                ".svg",
                StringComparison.OrdinalIgnoreCase))
        {
            scene = ReadSvgScene(inputPath);
        }
        else if (toneSurface is null ||
                 !SvgToneSurfaceReader.IsSupportedRaster(inputPath))
        {
            throw new InvalidDataException(
                "Native planning supports SVG artwork or supported raster images.");
        }
        var blockingDiagnostics = scene?.Diagnostics
            .Where(
                diagnostic =>
                    !toneSineGradientEnabled ||
                    !IsToneRenderableDiagnostic(diagnostic))
            .ToArray() ?? [];
        if (blockingDiagnostics.Length > 0)
        {
            throw new NativePlanningNotSupportedException(
                "Native outline slice does not silently omit unsupported SVG constructs: " +
                string.Join(
                    "; ",
                    blockingDiagnostics.Select(
                        diagnostic =>
                            $"{diagnostic.ElementType}: {diagnostic.Reason}")));
        }

        progress?.Report(new PlanningProgress(
            "Building contours",
            1,
            progressTotal));
        var prepared = BuildArtworkContours(
            scene,
            toneSurface,
            settings,
            cancellationToken);
        if (prepared.Contours.Count == 0 &&
            toneSurface is null)
        {
            throw new InvalidDataException("Artwork produced no drawable contours.");
        }
        var toneSource =
            toneSurface is null || !toneSineGradientEnabled
                ? null
                : prepared.Placement.CreateToneSource(
                    toneSurface);
        progress?.Report(new PlanningProgress(
            "Post-processing geometry",
            2,
            progressTotal));
        var postProcessed = GeometryPostProcessor.Process(
            prepared.Contours,
            settings,
            cancellationToken,
            toneSource);
        if (postProcessed.Contours.Count == 0)
        {
            throw new InvalidDataException(
                "Artwork and selected fill produced no drawable contours.");
        }
        var ordered = postProcessed.Contours;
        if (!writeGCode)
        {
            var machineRadius = Math.Min(
                (settings.Machine.BedDiameterMm / 2.0) -
                settings.Machine.BedMarginMm,
                settings.Machine.ReachRadiusMm);
            var previewRadius =
                machineRadius -
                (compensation?.ReachReserveMm ?? 0.0) -
                (settings.Pen.DiameterMm / 2.0);
            if (previewRadius <= 0.0)
            {
                throw new InvalidDataException(
                    "Compensation reserve, pen radius, and machine bounds leave no preview radius.");
            }
            ordered = CmykArtworkPlacement.ClipPolylinesToCircle(
                ordered,
                centreX: 0.0,
                centreY: 0.0,
                previewRadius);
            if (ordered.Count == 0)
            {
                throw new InvalidDataException(
                    "Artwork has no drawable geometry inside the preview envelope.");
            }
        }
        ValidateReach(
            ordered,
            settings,
            compensation?.ReachReserveMm ?? 0.0);

        var motionLabel = settings.Theta.Mode switch
        {
            PlannerBedMotionMode.Fixed => "fixed-bed",
            PlannerBedMotionMode.Tangent => "tangent",
            _ => "rTheta"
        };
        progress?.Report(
            new PlanningProgress(
                $"Planning {motionLabel} motion",
                3,
                progressTotal));
        var program = BuildMotionProgram(
            inputPath,
            ordered,
            settings,
            postProcessed.Diagnostics,
            compensation,
            cancellationToken);
        ValidateEmittedReach(program, settings);
        if (compensation is not null)
        {
            program = program with
            {
                BedCompensation = compensation.ToInfo()
            };
        }

        var gcode = string.Empty;
        if (writeGCode)
        {
            progress?.Report(new PlanningProgress(
                "Writing G-code",
                4,
                progressTotal));
            gcode = NativeGCodeWriter.Write(program, profile);
            await File.WriteAllTextAsync(
                outputPath,
                gcode,
                Utf8NoBom,
                cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }

        var elapsed = Stopwatch.GetElapsedTime(startedAt);
        var lineCount = writeGCode
            ? gcode.Count(character => character == '\n')
            : 0;
        var fileSize = writeGCode
            ? new FileInfo(outputPath).Length
            : 0;
        var resolved = PlannerSettingsProfiles.ResolveForPython(profile);
        var result = new PlanningResult(
            Name,
            inputPath,
            outputPath,
            Succeeded: true,
            ExitCode: 0,
            LineCount: lineCount,
            FileSizeBytes: fileSize,
            Elapsed: elapsed,
            StandardOutput:
                $"Native {motionLabel} artwork: {program.ContourCount} contours, " +
                $"{program.PointCount} points, {program.DrawLengthMm:F1} mm draw, " +
                $"{program.TravelLengthMm:F1} mm travel; " +
                $"{postProcessed.Stats.SimplifiedPointsRemoved} simplified points, " +
                $"{postProcessed.Stats.JoinedContours} joined, " +
                $"{postProcessed.Stats.RoutedContours} routed, " +
                $"{postProcessed.Stats.ReversedContours} reversed; " +
                $"{postProcessed.Stats.Fill.HatchSegments} hatch segments, " +
                $"{postProcessed.Stats.Fill.HatchLengthMm:F1} mm hatch." +
                (compensation is null
                    ? string.Empty
                    : $" Bed compensation {compensation.Fingerprint}, " +
                      $"max {compensation.MaxCorrectionMm:F3} mm."),
            StandardError: string.Empty,
            SettingsProfileId: resolved.ProfileId,
            SettingsFingerprint: resolved.Fingerprint);
        progress?.Report(new PlanningProgress(
            writeGCode ? "Native plan ready" : "Native preview ready",
            progressTotal,
            progressTotal));
        return new NativePlanningArtifact(
            program,
            result,
            postProcessed.Stats);
    }

    private SvgScene ReadSvgScene(string inputPath)
    {
        var fullPath = Path.GetFullPath(inputPath);
        var file = new FileInfo(fullPath);
        lock (_svgSceneCacheLock)
        {
            if (_svgSceneCache is { } cached &&
                string.Equals(
                    cached.FullPath,
                    fullPath,
                    StringComparison.OrdinalIgnoreCase) &&
                cached.Length == file.Length &&
                cached.LastWriteTimeUtcTicks ==
                    file.LastWriteTimeUtc.Ticks)
            {
                return cached.Scene;
            }
        }

        var scene = SvgSceneReader.ReadFile(fullPath);
        lock (_svgSceneCacheLock)
        {
            _svgSceneCache = new SvgSceneCacheEntry(
                fullPath,
                file.Length,
                file.LastWriteTimeUtc.Ticks,
                scene);
        }
        return scene;
    }

    private sealed record SvgSceneCacheEntry(
        string FullPath,
        long Length,
        long LastWriteTimeUtcTicks,
        SvgScene Scene);

    private static PreparedArtwork BuildArtworkContours(
        SvgScene? scene,
        ToneSurface? toneSurface,
        PlannerSettings settings,
        CancellationToken cancellationToken)
    {
        var flattened = new List<Point2[]>();
        foreach (var path in scene?.Paths ?? [])
        {
            cancellationToken.ThrowIfCancellationRequested();
            var points = PathFlattener
                .Flatten(path, settings.Artwork.ToleranceMm)
                .ToArray();
            if (points.Length >= 2)
            {
                flattened.Add(RemoveDuplicatePoints(points));
            }
        }

        var flipReference = scene?.PageHeight ??
                            (toneSurface is null
                                ? 0.0
                                : toneSurface.Bounds.MinY +
                                  toneSurface.Bounds.MaxY);
        var scaled = flattened
            .Select(
                points => points
                    .Select(
                        point => ScaleAndFlip(
                            point,
                            settings,
                            flipReference))
                    .ToArray())
            .ToArray();
        var allPoints = scaled
            .SelectMany(points => points)
            .ToArray();
        GeometryBounds centerBounds;
        if (allPoints.Length > 0)
        {
            centerBounds = GeometryBounds.FromPoints(allPoints);
        }
        else if (toneSurface is not null)
        {
            centerBounds = TransformUncenteredBounds(
                toneSurface.Bounds,
                settings,
                flipReference);
        }
        else
        {
            throw new InvalidDataException(
                "Artwork produced no drawable contours.");
        }

        var placement = new ArtworkPlacement(
            settings.Artwork.Scale,
            settings.Artwork.FlipY,
            flipReference,
            centerBounds.Center,
            settings.Artwork.OffsetXmm,
            settings.Artwork.OffsetYmm);
        var contours = flattened
            .Select(
                points => (IReadOnlyList<Point2>)points
                    .Select(placement.RawToBed)
                    .ToArray())
            .Where(points => points.Count >= 2)
            .ToList();
        return new PreparedArtwork(
            contours,
            placement);
    }

    private static Point2 ScaleAndFlip(
        Point2 point,
        PlannerSettings settings,
        double flipReference)
    {
        return new Point2(
            point.X * settings.Artwork.Scale,
            (settings.Artwork.FlipY
                ? flipReference - point.Y
                : point.Y) *
            settings.Artwork.Scale);
    }

    private static GeometryBounds TransformUncenteredBounds(
        GeometryBounds bounds,
        PlannerSettings settings,
        double flipReference)
    {
        return GeometryBounds.FromPoints(
        [
            ScaleAndFlip(
                new Point2(bounds.MinX, bounds.MinY),
                settings,
                flipReference),
            ScaleAndFlip(
                new Point2(bounds.MaxX, bounds.MinY),
                settings,
                flipReference),
            ScaleAndFlip(
                new Point2(bounds.MaxX, bounds.MaxY),
                settings,
                flipReference),
            ScaleAndFlip(
                new Point2(bounds.MinX, bounds.MaxY),
                settings,
                flipReference)
        ]);
    }

    private static Point2[] RemoveDuplicatePoints(IReadOnlyList<Point2> points)
    {
        var result = new List<Point2>(points.Count)
        {
            points[0]
        };
        foreach (var point in points.Skip(1))
        {
            if (result[^1].DistanceTo(point) > 1e-9)
            {
                result.Add(point);
            }
        }
        return result.ToArray();
    }

    private static void ValidateReach(
        IReadOnlyList<Point2[]> contours,
        PlannerSettings settings,
        double compensationReserveMm)
    {
        var machineRadius = Math.Min(
            (settings.Machine.BedDiameterMm / 2.0) -
            settings.Machine.BedMarginMm,
            settings.Machine.ReachRadiusMm);
        var planningRadius =
            machineRadius -
            compensationReserveMm -
            (settings.Pen.DiameterMm / 2.0);
        if (planningRadius <= 0.0)
        {
            throw new InvalidDataException(
                "Compensation reserve, pen radius, and machine bounds leave no planning radius.");
        }
        foreach (var point in contours.SelectMany(contour => contour))
        {
            var radius = Math.Sqrt((point.X * point.X) + (point.Y * point.Y));
            if (radius > planningRadius + 1e-9)
            {
                throw new InvalidDataException(
                    $"Artwork point {point.X:F3},{point.Y:F3} is {radius:F3} mm " +
                    $"from the bed center, beyond the {planningRadius:F3} mm " +
                    "native planning envelope.");
            }
        }
    }

    private static void ValidateEmittedReach(
        MotionProgram program,
        PlannerSettings settings)
    {
        var machineRadius = Math.Min(
            (settings.Machine.BedDiameterMm / 2.0) -
            settings.Machine.BedMarginMm,
            settings.Machine.ReachRadiusMm);
        var inkLimit = machineRadius - (settings.Pen.DiameterMm / 2.0);
        if (inkLimit <= 0.0)
        {
            throw new InvalidDataException(
                "Pen radius and machine bounds leave no emitted ink radius.");
        }
        foreach (var motion in program.Events.Where(
                     motion =>
                         motion.Kind is
                             MotionEventKind.Travel or MotionEventKind.Draw))
        {
            foreach (var point in new[] { motion.Start, motion.End })
            {
                var radius = Math.Sqrt(
                    (point.X * point.X) + (point.Y * point.Y));
                if (radius > inkLimit + 1e-6)
                {
                    throw new InvalidDataException(
                        $"Emitted machine point {point.X:F3},{point.Y:F3} is {radius:F3} mm from center, beyond the {inkLimit:F3} mm ink envelope.");
                }
            }
        }
    }

    private static MotionProgram BuildMotionProgram(
        string sourcePath,
        IReadOnlyList<Point2[]> contours,
        PlannerSettings settings,
        IReadOnlyList<PlanMotionDiagnostic> postProcessDiagnostics,
        IBedCompensationMap? compensation,
        CancellationToken cancellationToken)
    {
        if (settings.Theta.Mode != PlannerBedMotionMode.Fixed)
        {
            return BuildRotatingMotionProgram(
                sourcePath,
                contours,
                settings,
                postProcessDiagnostics,
                compensation,
                cancellationToken);
        }
        var bedAngle = settings.Theta.OffsetDegrees;
        var current = MapMachine(
            Point2.Origin,
            bedAngle,
            settings,
            compensation);
        var events = new List<MotionEvent>();
        var diagnostics = new List<PlanMotionDiagnostic>(postProcessDiagnostics);
        var drawLength = 0.0;
        var travelLength = 0.0;
        var penCycleSeconds =
            (settings.Pen.UpMs + settings.Pen.DownMs) / 1000.0;
        var firstPenDown = true;

        for (var contourIndex = 0; contourIndex < contours.Count; contourIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var contour = contours[contourIndex];
            var first = MapMachine(
                contour[0],
                bedAngle,
                settings,
                compensation);
            var travel = Distance(current, first);
            if (travel > 1e-9)
            {
                travelLength += travel;
                var travelSeconds =
                    travel / settings.Motion.TravelRateMmPerMinute * 60.0;
                events.Add(new MotionEvent(
                    MotionEventKind.Travel,
                    current,
                    first,
                    contour[0],
                    bedAngle,
                    contourIndex,
                    settings.Motion.TravelRateMmPerMinute,
                    travelSeconds * 1000.0,
                    "travel"));
                current = first;
            }

            events.Add(new MotionEvent(
                MotionEventKind.PenDown,
                current,
                current,
                contour[0],
                bedAngle,
                contourIndex,
                settings.Motion.FeedRateMmPerMinute,
                (firstPenDown ? settings.Pen.FirstDownMs : settings.Pen.DownMs),
                "pen down"));
            penCycleSeconds +=
                (firstPenDown ? settings.Pen.FirstDownMs : settings.Pen.DownMs) /
                1000.0;
            firstPenDown = false;

            for (var pointIndex = 1; pointIndex < contour.Length; pointIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var startBed = contour[pointIndex - 1];
                var endBed = contour[pointIndex];
                var steps = compensation?.SubdivisionSteps(
                    startBed,
                    endBed,
                    bedAngle,
                    bedAngle,
                    settings.Theta.ParkedARotatesXY,
                    settings.Theta.DriveRatio,
                    settings.Artwork.ToleranceMm) ?? 1;
                for (var step = 1; step <= steps; step++)
                {
                    var fraction = (double)step / steps;
                    var point = step == steps
                        ? endBed
                        : Interpolate(startBed, endBed, fraction);
                    var next = MapMachine(
                        point,
                        bedAngle,
                        settings,
                        compensation);
                    var distance = Distance(current, next);
                    if (distance <= 1e-9)
                    {
                        continue;
                    }
                    drawLength += distance;
                    var drawSeconds =
                        distance /
                        settings.Motion.FeedRateMmPerMinute *
                        60.0;
                    events.Add(new MotionEvent(
                        MotionEventKind.Draw,
                        current,
                        next,
                        point,
                        bedAngle,
                        contourIndex,
                        settings.Motion.FeedRateMmPerMinute,
                        drawSeconds * 1000.0,
                        "fixed"));
                    current = next;
                }
            }

            events.Add(new MotionEvent(
                MotionEventKind.PenUp,
                current,
                current,
                contour[^1],
                bedAngle,
                contourIndex,
                settings.Motion.FeedRateMmPerMinute,
                settings.Pen.UpMs,
                "pen up"));
            penCycleSeconds += settings.Pen.UpMs / 1000.0;
        }

        diagnostics.Add(new PlanMotionDiagnostic(
            "NATIVE_MOTION",
            "Native fixed-bed motion uses the prepared contour program."));
        AddCompensationDiagnostic(
            diagnostics,
            compensation);
        return new MotionProgram(
            sourcePath,
            events,
            diagnostics,
            contours.Count,
            contours.Sum(contour => contour.Length),
            drawLength,
            travelLength,
            TimeSpan.FromSeconds(
                penCycleSeconds +
                (drawLength / settings.Motion.FeedRateMmPerMinute * 60.0) +
                (travelLength / settings.Motion.TravelRateMmPerMinute * 60.0)),
            settings.ResolveRegistrationPlan());
    }

    private static MotionProgram BuildRotatingMotionProgram(
        string sourcePath,
        IReadOnlyList<Point2[]> contours,
        PlannerSettings settings,
        IReadOnlyList<PlanMotionDiagnostic> postProcessDiagnostics,
        IBedCompensationMap? compensation,
        CancellationToken cancellationToken)
    {
        var solver = new RThetaMotionSolver(settings, compensation);
        var events = new List<MotionEvent>();
        var diagnostics = new List<PlanMotionDiagnostic>(postProcessDiagnostics);
        var drawLength = 0.0;
        var travelLength = 0.0;
        var totalMilliseconds = 0.0;
        var firstPenDown = true;

        for (var contourIndex = 0; contourIndex < contours.Count; contourIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var contour = contours[contourIndex];
            foreach (var travel in solver.PlanTravelTo(contour[0]))
            {
                travelLength += Distance(travel.Start, travel.End);
                totalMilliseconds += travel.DurationMilliseconds;
                events.Add(new MotionEvent(
                    MotionEventKind.Travel,
                    travel.Start,
                    travel.End,
                    travel.BedEnd,
                    travel.EndThetaDegrees,
                    contourIndex,
                    travel.FeedRateMmPerMinute,
                    travel.DurationMilliseconds,
                    travel.Strategy));
            }

            var penDownMs = firstPenDown
                ? settings.Pen.FirstDownMs
                : settings.Pen.DownMs;
            events.Add(new MotionEvent(
                MotionEventKind.PenDown,
                solver.CurrentPosition,
                solver.CurrentPosition,
                contour[0],
                solver.CurrentThetaDegrees,
                contourIndex,
                settings.Motion.FeedRateMmPerMinute,
                penDownMs,
                "pen down"));
            totalMilliseconds += penDownMs;
            firstPenDown = false;

            foreach (var draw in solver.PlanDrawContour(
                         contour,
                         cancellationToken))
            {
                drawLength += Distance(draw.Start, draw.End);
                totalMilliseconds += draw.DurationMilliseconds;
                events.Add(new MotionEvent(
                    MotionEventKind.Draw,
                    draw.Start,
                    draw.End,
                    draw.BedEnd,
                    draw.EndThetaDegrees,
                    contourIndex,
                    draw.FeedRateMmPerMinute,
                    draw.DurationMilliseconds,
                    draw.Strategy));
            }

            events.Add(new MotionEvent(
                MotionEventKind.PenUp,
                solver.CurrentPosition,
                solver.CurrentPosition,
                contour[^1],
                solver.CurrentThetaDegrees,
                contourIndex,
                settings.Motion.FeedRateMmPerMinute,
                settings.Pen.UpMs,
                "pen up"));
            totalMilliseconds += settings.Pen.UpMs;
        }

        diagnostics.Add(new PlanMotionDiagnostic(
            "RTHETA_MOTION",
            $"Native {settings.Theta.Mode.ToString().ToLowerInvariant()} motion " +
            $"with {settings.Theta.Resolver.ToString().ToLowerInvariant()} resolver."));
        AddCompensationDiagnostic(
            diagnostics,
            compensation);
        return new MotionProgram(
            sourcePath,
            events,
            diagnostics,
            contours.Count,
            contours.Sum(contour => contour.Length),
            drawLength,
            travelLength,
            TimeSpan.FromMilliseconds(totalMilliseconds),
            settings.ResolveRegistrationPlan());
    }

    private static MachinePosition MapMachine(
        Point2 bedPoint,
        double bedAngleDegrees,
        PlannerSettings settings,
        IBedCompensationMap? compensation)
    {
        if (compensation is not null)
        {
            return compensation.Map(
                bedPoint,
                bedAngleDegrees,
                settings.Theta.ParkedARotatesXY,
                settings.Theta.DriveRatio);
        }
        var x = bedPoint.X;
        var y = bedPoint.Y;
        if (settings.Theta.ParkedARotatesXY)
        {
            var angle = bedAngleDegrees * Math.PI / 180.0;
            var cos = Math.Cos(angle);
            var sin = Math.Sin(angle);
            x = (bedPoint.X * cos) - (bedPoint.Y * sin);
            y = (bedPoint.X * sin) + (bedPoint.Y * cos);
        }
        return new MachinePosition(
            x,
            y,
            bedAngleDegrees * settings.Theta.DriveRatio);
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

    private static void AddCompensationDiagnostic(
        ICollection<PlanMotionDiagnostic> diagnostics,
        IBedCompensationMap? compensation)
    {
        if (compensation is null)
        {
            return;
        }
        var projection = compensation is RowLockedBedCompensation
            ? "row-locked "
            : string.Empty;
        diagnostics.Add(new PlanMotionDiagnostic(
            "BED_COMPENSATION",
            $"Applied {projection}bed compensation " +
            $"{compensation.Fingerprint}, " +
            $"coverage {compensation.CoverageRadiusMm:F3} mm, " +
            $"maximum {compensation.MaxCorrectionMm:F3} mm."));
    }

    private static double Distance(MachinePosition start, MachinePosition end)
    {
        return Math.Sqrt(
            Math.Pow(end.X - start.X, 2.0) +
            Math.Pow(end.Y - start.Y, 2.0) +
            Math.Pow(end.ADegrees - start.ADegrees, 2.0));
    }

    private static bool IsToneRenderableDiagnostic(
        SvgParseDiagnostic diagnostic)
    {
        return string.Equals(
                   diagnostic.ElementType,
                   "SvgImage",
                   StringComparison.Ordinal) ||
               diagnostic.Reason.StartsWith(
                   "Gradient and pattern paint servers",
                   StringComparison.Ordinal);
    }

    private static string RequireFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        return File.Exists(fullPath)
            ? fullPath
            : throw new FileNotFoundException(
                "Native planner input SVG was not found.",
                fullPath);
    }

    private static NativePlanningCapability Unsupported(string reason)
    {
        return new NativePlanningCapability(false, reason);
    }

    private sealed record PreparedArtwork(
        List<IReadOnlyList<Point2>> Contours,
        ArtworkPlacement Placement);

    private sealed record ArtworkPlacement(
        double Scale,
        bool FlipY,
        double FlipReference,
        Point2 Center,
        double OffsetXmm,
        double OffsetYmm)
    {
        public Point2 RawToBed(Point2 raw)
        {
            var scaledX = raw.X * Scale;
            var scaledY =
                (FlipY ? FlipReference - raw.Y : raw.Y) *
                Scale;
            return new Point2(
                scaledX - Center.X + OffsetXmm,
                scaledY - Center.Y + OffsetYmm);
        }

        public Point2 BedToRaw(Point2 bed)
        {
            var scaledX =
                bed.X - OffsetXmm + Center.X;
            var scaledY =
                bed.Y - OffsetYmm + Center.Y;
            var y = scaledY / Scale;
            return new Point2(
                scaledX / Scale,
                FlipY ? FlipReference - y : y);
        }

        public GeometryBounds TransformBounds(
            GeometryBounds bounds)
        {
            return GeometryBounds.FromPoints(
            [
                RawToBed(new Point2(bounds.MinX, bounds.MinY)),
                RawToBed(new Point2(bounds.MaxX, bounds.MinY)),
                RawToBed(new Point2(bounds.MaxX, bounds.MaxY)),
                RawToBed(new Point2(bounds.MinX, bounds.MaxY))
            ]);
        }

        public NativeToneFillSource CreateToneSource(
            ToneSurface surface)
        {
            return new NativeToneFillSource(
                TransformBounds(surface.Bounds),
                point => surface.DarknessAt(BedToRaw(point)),
                $"{surface.Width}x{surface.Height} rendered tone surface");
        }
    }
}

public sealed class HybridPlannerBackend : IPlannerBackend
{
    private readonly NativePlannerBackend _native;
    private readonly IPlannerBackend _fallback;

    public HybridPlannerBackend(
        NativePlannerBackend native,
        IPlannerBackend fallback)
    {
        _native = native ?? throw new ArgumentNullException(nameof(native));
        _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
    }

    public string Name => $"{_native.Name} with {_fallback.Name} fallback";

    public async Task<PlanningResult> PlanAsync(
        PlanningRequest request,
        CancellationToken cancellationToken,
        IProgress<PlanningProgress>? progress = null)
    {
        try
        {
            return await _native.PlanAsync(
                request,
                cancellationToken,
                progress).ConfigureAwait(false);
        }
        catch (NativePlanningNotSupportedException exception)
        {
            progress?.Report(
                new PlanningProgress(
                    $"Python fallback: {exception.Message}",
                    0,
                    1));
            var result = await _fallback.PlanAsync(
                request,
                cancellationToken,
                progress).ConfigureAwait(false);
            var fallbackMessage =
                $"Native capability fallback: {exception.Message}";
            return result with
            {
                StandardOutput = string.IsNullOrWhiteSpace(result.StandardOutput)
                    ? fallbackMessage
                    : $"{fallbackMessage}{Environment.NewLine}{result.StandardOutput}"
            };
        }
    }
}
