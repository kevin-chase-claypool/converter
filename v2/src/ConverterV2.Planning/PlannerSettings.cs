using System.Text.Json;

namespace ConverterV2.Planning;

public enum PlannerFitMode
{
    Fill,
    Inside,
    Manual
}

public enum PlannerFillSource
{
    Auto,
    Shapes,
    Tone
}

public enum PlannerFillPattern
{
    Linear,
    Crosshatch,
    SineGradient,
    Diagonal,
    DiagonalCrosshatch,
    Triangular,
    Cubic,
    Diamonds,
    Hexagonal,
    Circles,
    Dots,
    Stipple,
    Halftone,
    Tsp,
    Waves,
    Gyroid,
    Concentric,
    Terrain
}

public enum PlannerBedMotionMode
{
    Optimized,
    Fixed,
    Tangent
}

public enum PlannerThetaResolver
{
    Rtheta,
    Dp,
    Greedy
}

public enum PlannerContourOrder
{
    Optimized,
    RowsAscending,
    RowsDescending
}

public enum PlannerPaperPreset
{
    Source,
    LetterPortrait,
    LetterLandscape
}

public enum PlannerThreeHoleSide
{
    Primary,
    Mirrored
}

public enum PlannerRegistrationPlanKind
{
    CenterOnly,
    CenterAndOuterIndex
}

public sealed record PlannerRegistrationPlan(
    PlannerRegistrationPlanKind Kind,
    bool RequiresOuterIndex,
    string MacroSequence,
    string Summary);

public sealed record PlannerArtworkSettings
{
    public double Scale { get; init; } = 1.0;

    public PlannerFitMode FitMode { get; init; } = PlannerFitMode.Fill;

    public double ToleranceMm { get; init; } = 0.25;

    public double OffsetXmm { get; init; }

    public double OffsetYmm { get; init; }

    public bool FlipY { get; init; } = true;

    public PlannerPaperPreset PaperPreset { get; init; } = PlannerPaperPreset.Source;

    public bool ThreeHolePunchKeepout { get; init; }

    public PlannerThreeHoleSide ThreeHoleSide { get; init; } = PlannerThreeHoleSide.Primary;

    public double ThreeHoleClearanceMm { get; init; } = 4.0;

    public double[]? FrameCenterMm { get; init; }

    public double[]? FitFrameMm { get; init; }
}

public sealed record PlannerGeometrySettings
{
    public bool CompensatePenWidth { get; init; } = true;

    public bool ExpandStrokes { get; init; }

    public bool FillWideStrokes { get; init; }

    public double StrokeFillRatio { get; init; } = 2.0;

    public bool KeepDownBridges { get; init; }

    public bool JoinTouchingContours { get; init; }

    public double PathJoinToleranceMm { get; init; } = 0.02;

    public bool RouteIntersectingContours { get; init; }

    public bool SineRowsConnected { get; init; } = true;
}

public sealed record PlannerFillSettings
{
    public double SpacingMm { get; init; }

    public double AngleDegrees { get; init; } = 45.0;

    public PlannerFillPattern Pattern { get; init; } = PlannerFillPattern.Crosshatch;

    public double TriangleSizeMm { get; init; }

    public double DiamondSizeMm { get; init; }

    public double HexSizeMm { get; init; }

    public double CircleSizeMm { get; init; }

    public double DotSpacingMm { get; init; }

    public double WaveSizeMm { get; init; }

    public double GradientWaveAmplitudePercent { get; init; } = 50.0;

    public double GradientWaveDensityPercent { get; init; } = 100.0;

    public double GyroidSizeMm { get; init; }

    public double CubicSizeMm { get; init; }

    public double ConcentricSpacingMm { get; init; }

    public double TerrainSizeMm { get; init; }

    public int ShadeLevels { get; init; } = 1;

    public double ShadeAngleStepDegrees { get; init; } = 90.0;

    public PlannerFillSource Source { get; init; } = PlannerFillSource.Auto;

    public double RasterPixelsPerUnit { get; init; } = 2.0;
}

public sealed record PlannerPenSettings
{
    public double DiameterMm { get; init; } = 0.20;

    public double CycleMs { get; init; } = 100.0;

    public double UpMs { get; init; } = 1000.0;

    public double DownMs { get; init; } = 2500.0;

    public double FirstDownMs { get; init; } = 10000.0;

    public string UpCommand { get; init; } = "M5";

    public string DownCommand { get; init; } = "M3";

    public bool ToolheadStatusHandshake { get; init; } = true;

    public bool ToolheadHandshakeRecover { get; init; } = true;

    public bool IncludeZ { get; init; }

    public double SafeZMm { get; init; } = 5.0;

    public double WorkZMm { get; init; }
}

public sealed record PlannerMotionSettings
{
    public double FeedRateMmPerMinute { get; init; } = 700.0;

    public double TravelRateMmPerMinute { get; init; } = 3000.0;

    public PlannerContourOrder ContourOrder { get; init; } = PlannerContourOrder.Optimized;
}

public sealed record PlannerThetaControllerLimits
{
    public double MaximumRateDegreesPerMinute { get; init; } = 30000.0;

    public double MaximumAccelerationDegreesPerSecondSquared { get; init; } = 6000.0;
}

public sealed record PlannerThetaSettings
{
    public string Axis { get; init; } = "A";

    public double OffsetDegrees { get; init; }

    public double DriveRatio { get; init; } = 12.03324;

    public double TangentialSpeedMmPerMinute { get; init; } = 700.0;

    public PlannerThetaControllerLimits ControllerLimits { get; init; } = new();

    public PlannerBedMotionMode Mode { get; init; } = PlannerBedMotionMode.Optimized;

    public PlannerThetaResolver Resolver { get; init; } = PlannerThetaResolver.Rtheta;

    public double Weight { get; init; } = 1.0;

    public double MaximumStepDegrees { get; init; } = 15.0;

    public double ReversalParkMm { get; init; } = 2.5;

    public double CenterHoldDiameterMm { get; init; } = 60.0;

    public bool Wrap { get; init; } = true;

    public bool ParkedARotatesXY { get; init; } = true;

    public double RoundBias { get; init; } = 0.05;

    public double SmoothnessFactor { get; init; } = 1.0;

    public int SmoothWindow { get; init; } = 2;

    public bool Monotonic { get; init; } = true;
}

public sealed record PlannerMachineSettings
{
    public double BedDiameterMm { get; init; } = 381.0;

    public double BedMarginMm { get; init; } = 6.35;

    public double ReachRadiusMm { get; init; } = 180.0;

    public double ParkXMachineMm { get; init; } = -10.0;

    public double ParkYMachineMm { get; init; } = -436.0;
}

public sealed record PlannerCompensationSettings
{
    public string ProfilePath { get; init; } = string.Empty;

    public bool RowLocked { get; init; }

    public double RowLockScreenAngleDegrees { get; init; }

    public bool ExactPreview { get; init; }
}

public sealed record PlannerPreviewSettings
{
    public double PlaybackSpeedMmPerSecond { get; init; } = 100.0;

    public double MotionEstimateScale { get; init; } = 75.05 / 160.58;
}

public sealed record GeneratorRecipe
{
    public string GeneratorId { get; init; } = string.Empty;

    public int SchemaVersion { get; init; } = 1;

    public Dictionary<string, JsonElement> Values { get; init; } = [];
}

public sealed record PlannerSettings
{
    public PlannerArtworkSettings Artwork { get; init; } = new();

    public PlannerGeometrySettings Geometry { get; init; } = new();

    public PlannerFillSettings Fill { get; init; } = new();

    public PlannerPenSettings Pen { get; init; } = new();

    public PlannerMotionSettings Motion { get; init; } = new();

    public PlannerThetaSettings Theta { get; init; } = new();

    public PlannerMachineSettings Machine { get; init; } = new();

    public PlannerCompensationSettings Compensation { get; init; } = new();

    public PlannerPreviewSettings Preview { get; init; } = new();

    public PlannerRegistrationPlan ResolveRegistrationPlan()
    {
        return Theta.Mode == PlannerBedMotionMode.Fixed
            ? new PlannerRegistrationPlan(
                PlannerRegistrationPlanKind.CenterOnly,
                RequiresOuterIndex: false,
                "G65 P111 -> G65 P100 Q3",
                "XY-only output requires the bed center/G54 registration and skips the outer A index.")
            : new PlannerRegistrationPlan(
                PlannerRegistrationPlanKind.CenterAndOuterIndex,
                RequiresOuterIndex: true,
                "G65 P113",
                "Rotating-bed output requires center and outer A-index registration.");
    }
}

public sealed record PlannerSettingsProfile
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public string ProfileId { get; init; } = "default";

    public string DisplayName { get; init; } = "Production default";

    public PlannerSettings Settings { get; init; } = new();

    public GeneratorRecipe[] GeneratorRecipes { get; init; } = [];
}
