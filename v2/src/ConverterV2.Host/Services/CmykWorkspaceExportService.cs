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
    double FidelityDensityGain);

public sealed record CmykWorkspaceExportRequest(
    string ImagePath,
    string BaseOutputPath,
    CmykWorkspaceSettings Settings);

public sealed record CmykWorkspacePreviewRequest(
    string ImagePath,
    CmykWorkspaceSettings Settings,
    int ResolutionPixels = 256);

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
    public CmykWorkspaceExportResult Export(
        CmykWorkspaceExportRequest request,
        PlannerSettingsProfile baseProfile,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(baseProfile);
        ArgumentException.ThrowIfNullOrWhiteSpace(
            request.BaseOutputPath);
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
        var prepared = Prepare(
            request.ImagePath,
            settings,
            settings.ResolutionPixels,
            cancellationToken);
        var frameCenter = FrameCenter(settings);
        var compensation =
            BedCompensationProfile.LoadOptional(
                profile.Settings.Compensation.ProfilePath);

        if (fixedAngle)
        {
            var set = CmykFixedAngleGCodeGenerator.Generate(
                prepared,
                profile,
                CreateFixedOptions(settings, frameCenter),
                cancellationToken);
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
                                set.PenOffsetsMm
                        },
                        SourcePath: request.ImagePath),
                    cancellationToken)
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
            CreateSharedOptions(settings, frameCenter),
            cancellationToken);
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
                    SharedThetaTrajectory: shared.Schedule),
                cancellationToken)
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

    internal static CmykPreparedImage Prepare(
        string imagePath,
        CmykWorkspaceSettings settings,
        int resolutionPixels,
        CancellationToken cancellationToken)
    {
        return CmykImagePreparer.PrepareFile(
            imagePath,
            new CmykImagePreparationOptions
            {
                PageWidthMm = settings.PageWidthMm,
                PageHeightMm = settings.PageHeightMm,
                MarginMm = settings.MarginMm,
                ResolutionPixels = resolutionPixels
            },
            cancellationToken);
    }

    internal static CmykFixedAngleGCodeOptions CreateFixedOptions(
        CmykWorkspaceSettings settings,
        double[] frameCenter)
    {
        return new CmykFixedAngleGCodeOptions
        {
            PageWidthMm = settings.PageWidthMm,
            PageHeightMm = settings.PageHeightMm,
            MarginMm = settings.MarginMm,
            ScreenSpacingMm = settings.ScreenSpacingMm,
            ScreenStyle = settings.ScreenStyle,
            CrosshatchLevels = settings.CrosshatchLevels,
            DotScale = settings.DotScale,
            SolidDots = settings.SolidDots,
            Overdraw = settings.Overdraw,
            MaximumMarks = settings.MaximumMarks,
            Seed = settings.Seed,
            FieldMaximumCells = settings.FieldMaximumCells,
            PathToleranceMm = settings.PathToleranceMm,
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
            FrameCenterMm = frameCenter
        };
    }

    private static CmykSharedAGCodeOptions CreateSharedOptions(
        CmykWorkspaceSettings settings,
        double[] frameCenter)
    {
        return new CmykSharedAGCodeOptions
        {
            PageWidthMm = settings.PageWidthMm,
            PageHeightMm = settings.PageHeightMm,
            MarginMm = settings.MarginMm,
            ScreenSpacingMm = settings.ScreenSpacingMm,
            ScreenStyle = settings.ScreenStyle,
            CrosshatchLevels = settings.CrosshatchLevels,
            DotScale = settings.DotScale,
            SolidDots = settings.SolidDots,
            Overdraw = settings.Overdraw,
            MaximumMarks = settings.MaximumMarks,
            Seed = settings.Seed,
            FieldMaximumCells = settings.FieldMaximumCells,
            PathToleranceMm = settings.PathToleranceMm,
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
            FrameCenterMm = frameCenter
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
                    Scale = 1.0,
                    OffsetXmm = 0.0,
                    OffsetYmm = 0.0,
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
                        selected.RowLockedCompensation &&
                        !fixedAngle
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
        if (settings.MotionMode ==
                CmykWorkspaceMotionMode.SharedRotatingA &&
            settings.ScreenStyle is
                CmykFixedAngleScreenStyle.WavesEven or
                CmykFixedAngleScreenStyle.WavesFixed or
                CmykFixedAngleScreenStyle.WavesFidelity)
        {
            throw new ArgumentException(
                "Production Wave screens require fixed parked bed angles.",
                nameof(settings));
        }
        if (settings.MotionMode ==
                CmykWorkspaceMotionMode.FixedAngle &&
            settings.RowLockedCompensation)
        {
            throw new ArgumentException(
                "Fixed-angle CMYK export does not support row-locked compensation.",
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
}
