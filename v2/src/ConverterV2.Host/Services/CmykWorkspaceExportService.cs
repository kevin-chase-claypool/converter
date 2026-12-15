using System.IO;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Host.Services;

public enum CmykWorkspaceMotionMode
{
    SharedRotatingA,
    FixedAngle
}

public sealed record CmykWorkspaceSettings(
    CmykWorkspaceMotionMode MotionMode,
    CmykFixedAngleScreenStyle ScreenStyle,
    double PageWidthMm,
    double PageHeightMm,
    double MarginMm,
    double ScreenSpacingMm,
    double PenDiameterMm,
    int ResolutionPixels,
    long Seed,
    bool RowLockedCompensation,
    int CrosshatchLevels,
    double DotScale,
    bool SolidDots,
    int Overdraw,
    int MaximumMarks,
    double PathToleranceMm,
    int FieldMaximumCells,
    double WaveFrequencyVariation,
    double WavePeriodPitches,
    double WavePeriodVariation,
    double WaveDepthIntensity,
    double FidelityDensityGain)
{
    public CmykWorkspaceImageSettings Image { get; init; } = new();

    public CmykWorkspaceRegistrationSettings Registration { get; init; } =
        new();

    public bool RegistrationMarksEnabled { get; init; } = true;

    public PlannerFitMode ArtworkFitMode { get; init; } =
        PlannerFitMode.Inside;

    public double ArtworkScalePercent { get; init; } = 100.0;

    public double PlacementOffsetXmm { get; init; }

    public double PlacementOffsetYmm { get; init; }
}

public sealed record CmykWorkspaceExportRequest(
    string ImagePath,
    string BaseOutputPath,
    CmykWorkspaceSettings Settings);

public sealed record CmykWorkspacePreviewRequest(
    string ImagePath,
    CmykWorkspaceSettings Settings,
    int ResolutionPixels = 512,
    PlannerSettingsProfile? BaseProfile = null);

public sealed record CmykWorkspaceExportProgress(
    string Stage,
    double Fraction);

public sealed record CmykWorkspaceExportResult(
    string ManifestPath,
    IReadOnlyList<string> ProgramPaths,
    CmykWorkspaceMotionMode MotionMode,
    CmykFixedAngleScreenStyle ScreenStyle,
    string AScheduleIdentity,
    int TotalMarks,
    int TotalPoints,
    int ProgramCount);

public sealed class CmykWorkspaceExportService
{
    private const string LegacyProductionCompensationFile =
        "bed-error-compensation-2026-11-01-dense-v3-360mm-reach-extrapolated.json";

    private const string DrawableProductionCompensationFile =
        "bed-error-compensation-2026-11-26-dense-v3-368mm-stock-extrapolated.json";

    public CmykWorkspaceExportResult Export(
        CmykWorkspaceExportRequest request,
        PlannerSettingsProfile baseProfile,
        CancellationToken cancellationToken = default,
        IProgress<CmykWorkspaceExportProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(baseProfile);
        ArgumentException.ThrowIfNullOrWhiteSpace(
            request.BaseOutputPath);
        cancellationToken.ThrowIfCancellationRequested();
        baseProfile = ResolveWorkspaceProfile(baseProfile);
        progress?.Report(
            new CmykWorkspaceExportProgress(
                "Validating CMYK export settings",
                0.0));
        ValidateSettings(request.Settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(
            request.ImagePath);
        cancellationToken.ThrowIfCancellationRequested();

        var settings = request.Settings;
        var fixedAngle =
            settings.MotionMode ==
            CmykWorkspaceMotionMode.FixedAngle;
        var profile = CreateProfile(
            baseProfile,
            settings,
            fixedAngle);
        progress?.Report(
            new CmykWorkspaceExportProgress(
                "Preparing tones and CMYK separation",
                0.03));
        var prepared = Prepare(
            request.ImagePath,
            settings,
            settings.ResolutionPixels,
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var frameCenter = FrameCenter(settings);
        var compensation =
            BedCompensationProfile.LoadOptional(
                profile.Settings.Compensation.ProfilePath);
        var artworkClipRadius =
            CmykPlanningEnvelope.ResolvePlanningRadiusMm(
                profile.Settings,
                compensation);
        if (artworkClipRadius <= 0.0)
        {
            throw new InvalidDataException(
                "Pen radius and compensation reserve leave no native CMYK planning radius.");
        }
        const double generationStart = 0.25;
        const double generationEnd = 0.80;
        const double publicationStart = 0.82;
        const double publicationEnd = 1.0;
        var generationProgress =
            CreateProgressBridge(
                progress,
                generationStart,
                generationEnd);
        var publicationProgress =
            CreateProgressBridge(
                progress,
                publicationStart,
                publicationEnd);
        var inkProfile =
            settings.Image.Separation.InkProfile is { } inkModel
                ? new CmykInkProfileEvidence(
                    inkModel.Name,
                    inkModel.ToTransmittances())
                : null;

        if (fixedAngle)
        {
            var set = CmykFixedAngleGCodeGenerator.Generate(
                prepared,
                profile,
                CreateFixedOptions(
                    settings,
                    frameCenter,
                    artworkClipRadius),
                cancellationToken,
                generationProgress);
            cancellationToken.ThrowIfCancellationRequested();
            var published = new CmykSetPublisher()
                .PublishAsync(
                    new CmykSetPublicationRequest(
                        request.BaseOutputPath,
                        set.Programs,
                        profile,
                        new CmykSetAuditOptions
                        {
                            ExpectedFrameCenterMm =
                                set.FrameCenterMm,
                            ExpectedProfileFingerprint =
                                compensation?.Fingerprint,
                            ExpectedReachRadiusMm =
                                profile.Settings.Machine
                                    .ReachRadiusMm,
                            ExpectedPenOffsetsMm =
                                set.PenOffsetsMm,
                            ExpectedRowAnglesDeg =
                                set.RowLockedCompensation
                                    ? set.ScreenAnglesDegrees
                                    : null,
                            ExpectedFixedBedAnglesDeg =
                                set.RowLockedCompensation
                                    ? set.BedAnglesDegrees
                                    : null,
                            VerifyRegistrationMarks =
                                set.RegistrationMarksIncluded
                        },
                        SourcePath: request.ImagePath,
                        InkProfileEvidence: inkProfile),
                    cancellationToken,
                    publicationProgress)
                .GetAwaiter()
                .GetResult();
            return new CmykWorkspaceExportResult(
                published.ManifestPath,
                published.Programs
                    .Select(program => program.Path)
                    .ToArray(),
                CmykWorkspaceMotionMode.FixedAngle,
                settings.ScreenStyle,
                "fixed-bed-angle-per-layer",
                set.ScreenStats.Values.Sum(stats => stats.Marks),
                set.ScreenStats.Values.Sum(stats => stats.Points),
                published.Programs.Count);
        }

        var shared = CmykSharedAGCodeGenerator.Generate(
            prepared,
            profile,
            CreateSharedOptions(
                settings,
                frameCenter,
                artworkClipRadius),
            cancellationToken,
            generationProgress);
        cancellationToken.ThrowIfCancellationRequested();
        var rowLocked =
            profile.Settings.Compensation.RowLocked &&
            compensation is not null &&
            !compensation.Identity;
        var sharedPublished = new CmykSetPublisher()
            .PublishAsync(
                new CmykSetPublicationRequest(
                    request.BaseOutputPath,
                    shared.Programs,
                    profile,
                    new CmykSetAuditOptions
                    {
                        ExpectedFrameCenterMm =
                            shared.FrameCenterMm,
                        ExpectedProfileFingerprint =
                            compensation?.Fingerprint,
                        ExpectedReachRadiusMm =
                            profile.Settings.Machine.ReachRadiusMm,
                        ExpectedPenOffsetsMm =
                            shared.PenOffsetsMm,
                        ExpectedRowAnglesDeg =
                            rowLocked
                                ? shared.ScreenAnglesDegrees
                                : null
                    },
                    SourcePath: request.ImagePath,
                    SharedThetaTrajectory: shared.Schedule,
                    InkProfileEvidence: inkProfile),
                cancellationToken,
                publicationProgress)
            .GetAwaiter()
            .GetResult();
        return new CmykWorkspaceExportResult(
            sharedPublished.ManifestPath,
            sharedPublished.Programs
                .Select(program => program.Path)
                .ToArray(),
            CmykWorkspaceMotionMode.SharedRotatingA,
            settings.ScreenStyle,
            shared.Schedule.Identity,
            shared.ScreenStats.Values.Sum(stats => stats.Marks),
            shared.ScreenStats.Values.Sum(stats => stats.Points),
            sharedPublished.Programs.Count);
    }

    private static IProgress<PlanningProgress>?
        CreateProgressBridge(
            IProgress<CmykWorkspaceExportProgress>? progress,
            double start,
            double end)
    {
        if (progress is null)
        {
            return null;
        }
        return new InlineProgress<PlanningProgress>(
            update =>
            {
                var ratio = update.Total > 0
                    ? Math.Clamp(
                        (double)update.Completed /
                            update.Total,
                        0.0,
                        1.0)
                    : 0.0;
                progress.Report(
                    new CmykWorkspaceExportProgress(
                        update.Stage,
                        start + ((end - start) * ratio)));
            });
    }

    internal static CmykPreparedImage Prepare(
        string imagePath,
        CmykWorkspaceSettings settings,
        int resolutionPixels,
        CancellationToken cancellationToken)
    {
        return CmykImagePreparer.PrepareFile(
            imagePath,
            CreateImageOptions(settings, resolutionPixels),
            cancellationToken);
    }

    public static CmykImagePreparationOptions CreateImageOptions(
        CmykWorkspaceSettings settings,
        int resolutionPixels)
    {
        var image = settings.Image;
        var separation = image.Separation;
        return new CmykImagePreparationOptions
        {
            PageWidthMm = settings.PageWidthMm,
            PageHeightMm = settings.PageHeightMm,
            MarginMm = settings.MarginMm,
            FitMode = settings.ArtworkFitMode,
            ArtworkScale = settings.ArtworkScalePercent / 100.0,
            ResolutionPixels = resolutionPixels,
            AutoLevels = image.AutoLevels,
            LevelClipPercent = image.LevelClipPercent,
            Saturation = image.Saturation,
            Contrast = image.Contrast,
            BrightnessPercent = image.BrightnessPercent,
            WhitePaperThreshold = image.WhitePaperThreshold,
            SharpenAmountPercent =
                image.Sharpen
                    ? image.SharpenAmountPercent
                    : 0.0,
            SharpenRadiusMm = image.SharpenRadiusMm,
            KOnlyShadows = image.KOnlyShadows,
            KOnlyShadowThresholdPercent =
                image.KOnlyShadowThresholdPercent,
            KOnlyColorTolerancePercent =
                image.KOnlyColorTolerancePercent,
            KOnlyRadiusMm =
                settings.PenDiameterMm / 2.0,
            Separation = new CmykSeparationOptions
            {
                Gcr = separation.Gcr,
                Gamma = separation.Gamma,
                Transmittances =
                    separation.InkProfile?
                        .ToTransmittances(),
                Weights = new Dictionary<CmykChannel, double>
                {
                    [CmykChannel.Cyan] =
                        separation.CyanWeight,
                    [CmykChannel.Magenta] =
                        separation.MagentaWeight,
                    [CmykChannel.Yellow] =
                        separation.YellowWeight,
                    [CmykChannel.Black] =
                        separation.BlackWeight
                },
                InkLimit = separation.InkLimit,
                Iterations = separation.Iterations
            }
        };
    }

    internal static CmykFixedAngleGCodeOptions CreateFixedOptions(
        CmykWorkspaceSettings settings,
        double[] frameCenter,
        double artworkClipRadiusMm =
            PlotterMachineGeometry.DrawAreaRadiusMm)
    {
        var effectiveScale =
            CmykArtworkPlacement.EffectiveScale(
                settings.ArtworkFitMode,
                settings.ArtworkScalePercent / 100.0);
        return new CmykFixedAngleGCodeOptions
        {
            PageWidthMm = settings.PageWidthMm,
            PageHeightMm = settings.PageHeightMm,
            MarginMm = settings.MarginMm,
            ArtworkFitMode = settings.ArtworkFitMode,
            ArtworkScale = settings.ArtworkScalePercent / 100.0,
            PlacementOffsetXmm = settings.PlacementOffsetXmm,
            PlacementOffsetYmm = settings.PlacementOffsetYmm,
            ArtworkClipRadiusMm = artworkClipRadiusMm,
            ScreenSpacingMm =
                settings.ScreenSpacingMm /
                effectiveScale,
            ScreenStyle = settings.ScreenStyle,
            CrosshatchLevels = settings.CrosshatchLevels,
            DotScale = settings.DotScale,
            SolidDots = settings.SolidDots,
            Overdraw = settings.Overdraw,
            MaximumMarks = settings.MaximumMarks,
            Seed = settings.Seed,
            FieldMaximumCells = settings.FieldMaximumCells,
            PathToleranceMm =
                settings.PathToleranceMm / effectiveScale,
            WaveFrequencyVariation =
                settings.WaveFrequencyVariation,
            WavePeriodPitches = settings.WavePeriodPitches,
            WavePeriodVariation =
                settings.WavePeriodVariation,
            WaveDepthIntensity =
                settings.WaveDepthIntensity,
            FidelityDensityGain =
                settings.FidelityDensityGain,
            RespectPaperMask = true,
            IncludeRegistrationMarks =
                settings.RegistrationMarksEnabled,
            PenOffsetsMm = CreatePenOffsets(settings),
            FrameCenterMm = frameCenter
        };
    }

    private static CmykSharedAGCodeOptions CreateSharedOptions(
        CmykWorkspaceSettings settings,
        double[] frameCenter,
        double artworkClipRadiusMm =
            PlotterMachineGeometry.DrawAreaRadiusMm)
    {
        var effectiveScale =
            CmykArtworkPlacement.EffectiveScale(
                settings.ArtworkFitMode,
                settings.ArtworkScalePercent / 100.0);
        return new CmykSharedAGCodeOptions
        {
            PageWidthMm = settings.PageWidthMm,
            PageHeightMm = settings.PageHeightMm,
            MarginMm = settings.MarginMm,
            ArtworkFitMode = settings.ArtworkFitMode,
            ArtworkScale = settings.ArtworkScalePercent / 100.0,
            PlacementOffsetXmm = settings.PlacementOffsetXmm,
            PlacementOffsetYmm = settings.PlacementOffsetYmm,
            ArtworkClipRadiusMm = artworkClipRadiusMm,
            ScreenSpacingMm =
                settings.ScreenSpacingMm /
                effectiveScale,
            ScreenStyle = settings.ScreenStyle,
            CrosshatchLevels = settings.CrosshatchLevels,
            DotScale = settings.DotScale,
            SolidDots = settings.SolidDots,
            Overdraw = settings.Overdraw,
            MaximumMarks = settings.MaximumMarks,
            Seed = settings.Seed,
            FieldMaximumCells = settings.FieldMaximumCells,
            PathToleranceMm =
                settings.PathToleranceMm / effectiveScale,
            WaveFrequencyVariation =
                settings.WaveFrequencyVariation,
            WavePeriodPitches = settings.WavePeriodPitches,
            WavePeriodVariation =
                settings.WavePeriodVariation,
            WaveDepthIntensity =
                settings.WaveDepthIntensity,
            FidelityDensityGain =
                settings.FidelityDensityGain,
            RespectPaperMask = true,
            PenOffsetsMm = CreatePenOffsets(settings),
            FrameCenterMm = frameCenter
        };
    }

    internal static PlannerSettingsProfile ResolveWorkspaceProfile(
        PlannerSettingsProfile baseProfile)
    {
        ArgumentNullException.ThrowIfNull(baseProfile);
        var configuredPath =
            baseProfile.Settings.Compensation.ProfilePath;
        if (string.IsNullOrWhiteSpace(configuredPath) ||
            !string.Equals(
                Path.GetFileName(configuredPath),
                LegacyProductionCompensationFile,
                StringComparison.OrdinalIgnoreCase))
        {
            return baseProfile;
        }
        var directory = Path.GetDirectoryName(
            Path.GetFullPath(configuredPath));
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new InvalidDataException(
                "The default CMYK compensation profile path has no directory.");
        }
        var drawableProfile =
            Path.Combine(
                directory,
                DrawableProductionCompensationFile);
        if (!File.Exists(drawableProfile))
        {
            throw new FileNotFoundException(
                "The drawable-area CMYK compensation profile is missing.",
                drawableProfile);
        }
        return baseProfile with
        {
            Settings = baseProfile.Settings with
            {
                Machine = baseProfile.Settings.Machine with
                {
                    ReachRadiusMm =
                        PlotterMachineGeometry.DrawAreaRadiusMm
                },
                Compensation =
                    baseProfile.Settings.Compensation with
                    {
                        ProfilePath = drawableProfile
                    }
            }
        };
    }

    internal static double ResolveArtworkClipRadius(
        PlannerSettingsProfile baseProfile,
        CmykWorkspaceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(baseProfile);
        ArgumentNullException.ThrowIfNull(settings);
        var workspace =
            ResolveWorkspaceProfile(baseProfile);
        var selected = workspace with
        {
            Settings = workspace.Settings with
            {
                Pen = workspace.Settings.Pen with
                {
                    DiameterMm = settings.PenDiameterMm
                }
            }
        };
        var compensation =
            BedCompensationProfile.LoadOptional(
                selected.Settings.Compensation.ProfilePath);
        var radius =
            CmykPlanningEnvelope.ResolvePlanningRadiusMm(
                selected.Settings,
                compensation);
        if (radius <= 0.0)
        {
            throw new InvalidDataException(
                "Pen radius and compensation reserve leave no native CMYK planning radius.");
        }
        return radius;
    }

    internal static IReadOnlyDictionary<CmykChannel, double[]>
        CreatePenOffsets(CmykWorkspaceSettings settings)
    {
        var registration = settings.Registration;
        return new Dictionary<CmykChannel, double[]>
        {
            [CmykChannel.Cyan] =
            [
                registration.Cyan.Xmm,
                registration.Cyan.Ymm
            ],
            [CmykChannel.Magenta] =
            [
                registration.Magenta.Xmm,
                registration.Magenta.Ymm
            ],
            [CmykChannel.Yellow] =
            [
                registration.Yellow.Xmm,
                registration.Yellow.Ymm
            ],
            [CmykChannel.Black] =
            [
                registration.Black.Xmm,
                registration.Black.Ymm
            ]
        };
    }

    private static PlannerSettingsProfile CreateProfile(
        PlannerSettingsProfile baseProfile,
        CmykWorkspaceSettings selected,
        bool fixedAngle)
    {
        var settings = baseProfile.Settings;
        var profile = baseProfile with
        {
            ProfileId = "converter-v2-native-cmyk",
            DisplayName = "Converter V2 native CMYK",
            Settings = settings with
            {
                Artwork = settings.Artwork with
                {
                    FitMode = PlannerFitMode.Manual,
                    Scale =
                        CmykArtworkPlacement.EffectiveScale(
                            selected.ArtworkFitMode,
                            selected.ArtworkScalePercent / 100.0),
                    OffsetXmm = selected.PlacementOffsetXmm,
                    OffsetYmm = selected.PlacementOffsetYmm,
                    FrameCenterMm = FrameCenter(selected)
                },
                Pen = settings.Pen with
                {
                    DiameterMm = selected.PenDiameterMm
                },
                Theta = settings.Theta with
                {
                    Mode = fixedAngle
                        ? PlannerBedMotionMode.Fixed
                        : PlannerBedMotionMode.Optimized,
                    Resolver = PlannerThetaResolver.Rtheta,
                    OffsetDegrees = 0.0,
                    ParkedARotatesXY = true,
                    Wrap = !fixedAngle
                },
                Compensation = settings.Compensation with
                {
                    RowLocked =
                        selected.RowLockedCompensation
                }
            }
        };
        PlannerSettingsProfiles.Validate(profile);
        return profile;
    }

    internal static double[] FrameCenter(
        CmykWorkspaceSettings settings)
    {
        return
        [
            settings.PageWidthMm / 2.0,
            settings.PageHeightMm / 2.0
        ];
    }

    internal static void ValidateSettings(
        CmykWorkspaceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.ScreenStyle ==
            CmykFixedAngleScreenStyle.Stipple)
        {
            throw new ArgumentException(
                "Stipple dots are not available in the Converter V2 CMYK workspace.",
                nameof(settings));
        }
        ValidateImageSettings(settings.Image);
        ValidateRegistrationSettings(settings.Registration);
        if (settings.MotionMode ==
                CmykWorkspaceMotionMode.SharedRotatingA &&
            settings.ScreenStyle is
                CmykFixedAngleScreenStyle.WavesEven or
                CmykFixedAngleScreenStyle.WavesFixed or
                CmykFixedAngleScreenStyle.WavesFidelity or
                CmykFixedAngleScreenStyle.WavesColor)
        {
            throw new ArgumentException(
                "Production Wave screens require fixed parked bed angles.",
                nameof(settings));
        }
        RequirePositive(
            settings.PageWidthMm,
            nameof(settings.PageWidthMm));
        RequirePositive(
            settings.PageHeightMm,
            nameof(settings.PageHeightMm));
        RequireNonNegative(
            settings.MarginMm,
            nameof(settings.MarginMm));
        CmykArtworkPlacement.Validate(
            settings.ArtworkFitMode,
            settings.ArtworkScalePercent / 100.0,
            settings.PlacementOffsetXmm,
            settings.PlacementOffsetYmm);
        if ((settings.MarginMm * 2.0) >=
            Math.Min(
                settings.PageWidthMm,
                settings.PageHeightMm))
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.MarginMm),
                "CMYK margin must fit inside both page dimensions.");
        }
        RequirePositive(
            settings.ScreenSpacingMm,
            nameof(settings.ScreenSpacingMm));
        RequirePositive(
            settings.PenDiameterMm,
            nameof(settings.PenDiameterMm));
        if (settings.ResolutionPixels is < 16 or > 4096)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.ResolutionPixels),
                "CMYK preview resolution must be between 16 and 4096 pixels.");
        }
        if (settings.CrosshatchLevels is < 2 or > 16)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.CrosshatchLevels),
                "Crosshatch levels must be between 2 and 16.");
        }
        RequirePositive(
            settings.DotScale,
            nameof(settings.DotScale));
        if (settings.Overdraw is < 1 or > 3)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.Overdraw),
                "Overdraw must be between one and three passes.");
        }
        if (settings.MaximumMarks is < 16 or > 60_000)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.MaximumMarks),
                "Maximum marks must be between 16 and 60,000.");
        }
        if (!double.IsFinite(settings.PathToleranceMm) ||
            settings.PathToleranceMm is < 0.005 or > 5.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.PathToleranceMm),
                "Path tolerance must be between 0.005 and 5.0 mm.");
        }
        if (settings.FieldMaximumCells is < 4 or > 2_000_000)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.FieldMaximumCells),
                "Field cell cap must be between 4 and 2,000,000.");
        }
        if (!double.IsFinite(settings.WaveFrequencyVariation) ||
            settings.WaveFrequencyVariation is < 0.0 or > 0.45)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.WaveFrequencyVariation),
                "Wave frequency variation must be between 0 and 45 percent.");
        }
        if (!double.IsFinite(settings.WavePeriodPitches) ||
            settings.WavePeriodPitches is < 0.5 or > 12.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.WavePeriodPitches),
                "Wave period must be between 0.5 and 12.0 pitches.");
        }
        if (!double.IsFinite(settings.WavePeriodVariation) ||
            settings.WavePeriodVariation is < 0.0 or > 1.5)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.WavePeriodVariation),
                "Wave period variation must be between 0 and 150 percent.");
        }
        if (!double.IsFinite(settings.WaveDepthIntensity) ||
            settings.WaveDepthIntensity is < 0.0 or > 3.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.WaveDepthIntensity),
                "Wave depth intensity must be between 0 and 300 percent.");
        }
        if (!double.IsFinite(settings.FidelityDensityGain) ||
            settings.FidelityDensityGain is < 0.25 or > 3.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.FidelityDensityGain),
                "Fidelity density gain must be between 25 and 300 percent.");
        }
    }

    private static void ValidateImageSettings(
        CmykWorkspaceImageSettings image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (image.AutoLevels &&
            (!double.IsFinite(image.LevelClipPercent) ||
             image.LevelClipPercent is < 0.0 or > 20.0))
        {
            throw new ArgumentOutOfRangeException(
                nameof(image.LevelClipPercent),
                "Auto-level clip must be between 0 and 20 percent.");
        }
        if (!double.IsFinite(image.Saturation) ||
            image.Saturation is < 0.0 or > 2.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(image.Saturation),
                "Saturation must be between 0 and 200 percent.");
        }
        if (!double.IsFinite(image.Contrast) ||
            image.Contrast is < 0.25 or > 3.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(image.Contrast),
                "Contrast must be between 25 and 300 percent.");
        }
        if (!double.IsFinite(image.BrightnessPercent) ||
            image.BrightnessPercent is < 20.0 or > 200.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(image.BrightnessPercent),
                "Brightness must be between 20 and 200 percent.");
        }
        if (!double.IsFinite(image.WhitePaperThreshold) ||
            image.WhitePaperThreshold <
                CmykImagePreparer.MinimumWhitePaperThreshold ||
            image.WhitePaperThreshold >
                CmykImagePreparer.MaximumWhitePaperThreshold)
        {
            throw new ArgumentOutOfRangeException(
                nameof(image.WhitePaperThreshold),
                $"White threshold must be between {CmykImagePreparer.MinimumWhitePaperThreshold:0.00} and {CmykImagePreparer.MaximumWhitePaperThreshold:0.00}.");
        }
        if (!double.IsFinite(image.SharpenAmountPercent) ||
            image.SharpenAmountPercent is < 0.0 or > 200.0 ||
            (image.Sharpen &&
             image.SharpenAmountPercent < 10.0))
        {
            throw new ArgumentOutOfRangeException(
                nameof(image.SharpenAmountPercent),
                "Sharpen amount must be between 10 and 200 percent when enabled.");
        }
        if (!double.IsFinite(image.SharpenRadiusMm) ||
            image.SharpenRadiusMm is < 0.2 or > 5.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(image.SharpenRadiusMm),
                "Sharpen radius must be between 0.2 and 5.0 mm.");
        }
        if (!double.IsFinite(
                image.KOnlyShadowThresholdPercent) ||
            image.KOnlyShadowThresholdPercent is < 40.0 or > 95.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(image.KOnlyShadowThresholdPercent),
                "K-only shadow threshold must be between 40 and 95 percent.");
        }
        if (!double.IsFinite(
                image.KOnlyColorTolerancePercent) ||
            image.KOnlyColorTolerancePercent is < 2.0 or > 30.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(image.KOnlyColorTolerancePercent),
                "K-only color tolerance must be between 2 and 30 percent.");
        }
        var separation = image.Separation;
        ArgumentNullException.ThrowIfNull(separation);
        CmykInkProfileService.Validate(
            separation.InkProfile);
        if (!double.IsFinite(separation.Gcr) ||
            separation.Gcr is < 0.0 or > 1.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(separation.Gcr),
                "GCR must be between 0 and 100 percent.");
        }
        if (!double.IsFinite(separation.Gamma) ||
            separation.Gamma is < 0.2 or > 3.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(separation.Gamma),
                "Ink gamma must be between 0.2 and 3.0.");
        }
        RequireWeight(separation.CyanWeight, "Cyan weight");
        RequireWeight(
            separation.MagentaWeight,
            "Magenta weight");
        RequireWeight(
            separation.YellowWeight,
            "Yellow weight");
        RequireWeight(separation.BlackWeight, "Black weight");
        if (!double.IsFinite(separation.InkLimit) ||
            separation.InkLimit is < 0.5 or > 4.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(separation.InkLimit),
                "Total ink limit must be between 0.5 and 4.0.");
        }
        if (separation.Iterations is < 1 or > 32)
        {
            throw new ArgumentOutOfRangeException(
                nameof(separation.Iterations),
                "Separation iterations must be between 1 and 32.");
        }
    }

    private static void ValidateRegistrationSettings(
        CmykWorkspaceRegistrationSettings registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        ValidatePenOffset(
            registration.Cyan,
            nameof(registration.Cyan));
        ValidatePenOffset(
            registration.Magenta,
            nameof(registration.Magenta));
        ValidatePenOffset(
            registration.Yellow,
            nameof(registration.Yellow));
        ValidatePenOffset(
            registration.Black,
            nameof(registration.Black));
    }

    private static void ValidatePenOffset(
        CmykWorkspacePenOffset offset,
        string name)
    {
        ArgumentNullException.ThrowIfNull(offset);
        if (!double.IsFinite(offset.Xmm) ||
            !double.IsFinite(offset.Ymm) ||
            Math.Abs(offset.Xmm) >
                CmykWorkspaceRegistrationSettings
                    .MaximumOffsetMm ||
            Math.Abs(offset.Ymm) >
                CmykWorkspaceRegistrationSettings
                    .MaximumOffsetMm)
        {
            throw new ArgumentOutOfRangeException(
                name,
                $"CMYK pen offsets must be between -{CmykWorkspaceRegistrationSettings.MaximumOffsetMm:0} and +{CmykWorkspaceRegistrationSettings.MaximumOffsetMm:0} mm.");
        }
    }

    private static void RequireWeight(
        double value,
        string name)
    {
        if (!double.IsFinite(value) ||
            value is < 0.0 or > 1.5)
        {
            throw new ArgumentOutOfRangeException(
                name,
                $"{name} must be between 0 and 150 percent.");
        }
    }

    private static void RequirePositive(
        double value,
        string name)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                name,
                $"{name} must be finite and positive.");
        }
    }

    private static void RequireNonNegative(
        double value,
        string name)
    {
        if (!double.IsFinite(value) || value < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                name,
                $"{name} must be finite and non-negative.");
        }
    }

    private sealed class InlineProgress<T> : IProgress<T>
    {
        private readonly Action<T> _report;

        public InlineProgress(Action<T> report)
        {
            _report = report;
        }

        public void Report(T value)
        {
            _report(value);
        }
    }
}
