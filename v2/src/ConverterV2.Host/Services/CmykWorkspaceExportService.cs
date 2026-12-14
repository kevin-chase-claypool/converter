using System.IO;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Host.Services;

public enum CmykWorkspaceMotionMode
{
    SharedRotatingA,
    FixedAngle
}

public sealed record CmykWorkspaceExportRequest(
    string ImagePath,
    string BaseOutputPath,
    CmykWorkspaceMotionMode MotionMode,
    CmykFixedAngleScreenStyle ScreenStyle,
    double PageWidthMm,
    double PageHeightMm,
    double MarginMm,
    double ScreenSpacingMm,
    double PenDiameterMm,
    int ResolutionPixels,
    long Seed,
    bool RowLockedCompensation);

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
        ValidateRequest(request);
        cancellationToken.ThrowIfCancellationRequested();

        var fixedAngle =
            request.MotionMode ==
            CmykWorkspaceMotionMode.FixedAngle;
        var profile = CreateProfile(
            baseProfile,
            request,
            fixedAngle);
        var prepared = CmykImagePreparer.PrepareFile(
            request.ImagePath,
            new CmykImagePreparationOptions
            {
                PageWidthMm = request.PageWidthMm,
                PageHeightMm = request.PageHeightMm,
                MarginMm = request.MarginMm,
                ResolutionPixels = request.ResolutionPixels
            },
            cancellationToken);
        var frameCenter = new[]
        {
            request.PageWidthMm / 2.0,
            request.PageHeightMm / 2.0
        };
        var compensation =
            BedCompensationProfile.LoadOptional(
                profile.Settings.Compensation.ProfilePath);

        if (fixedAngle)
        {
            var set = CmykFixedAngleGCodeGenerator.Generate(
                prepared,
                profile,
                new CmykFixedAngleGCodeOptions
                {
                    PageWidthMm = request.PageWidthMm,
                    PageHeightMm = request.PageHeightMm,
                    MarginMm = request.MarginMm,
                    ScreenSpacingMm = request.ScreenSpacingMm,
                    ScreenStyle = request.ScreenStyle,
                    Seed = request.Seed,
                    FrameCenterMm = frameCenter
                },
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
                request.ScreenStyle,
                "fixed-bed-angle-per-layer",
                set.ScreenStats.Values.Sum(stats => stats.Marks),
                set.ScreenStats.Values.Sum(stats => stats.Points),
                published.Programs.Count);
        }

        var shared = CmykSharedAGCodeGenerator.Generate(
            prepared,
            profile,
            new CmykSharedAGCodeOptions
            {
                PageWidthMm = request.PageWidthMm,
                PageHeightMm = request.PageHeightMm,
                MarginMm = request.MarginMm,
                ScreenSpacingMm = request.ScreenSpacingMm,
                ScreenStyle = request.ScreenStyle,
                Seed = request.Seed,
                FrameCenterMm = frameCenter
            },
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
            request.ScreenStyle,
            shared.Schedule.Identity,
            shared.ScreenStats.Values.Sum(stats => stats.Marks),
            shared.ScreenStats.Values.Sum(stats => stats.Points),
            sharedPublished.Programs.Count);
    }

    private static PlannerSettingsProfile CreateProfile(
        PlannerSettingsProfile baseProfile,
        CmykWorkspaceExportRequest request,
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
                    FrameCenterMm =
                    [
                        request.PageWidthMm / 2.0,
                        request.PageHeightMm / 2.0
                    ]
                },
                Pen = settings.Pen with
                {
                    DiameterMm = request.PenDiameterMm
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
                        request.RowLockedCompensation &&
                        !fixedAngle
                }
            }
        };
        PlannerSettingsProfiles.Validate(profile);
        return profile;
    }

    private static void ValidateRequest(
        CmykWorkspaceExportRequest request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            request.ImagePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(
            request.BaseOutputPath);
        if (request.MotionMode ==
                CmykWorkspaceMotionMode.SharedRotatingA &&
            request.ScreenStyle is
                CmykFixedAngleScreenStyle.WavesEven or
                CmykFixedAngleScreenStyle.WavesFixed or
                CmykFixedAngleScreenStyle.WavesFidelity)
        {
            throw new ArgumentException(
                "Production Wave screens require fixed parked bed angles.",
                nameof(request));
        }
        if (request.MotionMode ==
                CmykWorkspaceMotionMode.FixedAngle &&
            request.RowLockedCompensation)
        {
            throw new ArgumentException(
                "Fixed-angle CMYK export does not support row-locked compensation.",
                nameof(request));
        }
        RequirePositive(
            request.PageWidthMm,
            nameof(request.PageWidthMm));
        RequirePositive(
            request.PageHeightMm,
            nameof(request.PageHeightMm));
        RequireNonNegative(
            request.MarginMm,
            nameof(request.MarginMm));
        if ((request.MarginMm * 2.0) >=
            Math.Min(
                request.PageWidthMm,
                request.PageHeightMm))
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.MarginMm),
                "CMYK margin must fit inside both page dimensions.");
        }
        RequirePositive(
            request.ScreenSpacingMm,
            nameof(request.ScreenSpacingMm));
        RequirePositive(
            request.PenDiameterMm,
            nameof(request.PenDiameterMm));
        if (request.ResolutionPixels is < 16 or > 4096)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.ResolutionPixels),
                "CMYK preview resolution must be between 16 and 4096 pixels.");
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
