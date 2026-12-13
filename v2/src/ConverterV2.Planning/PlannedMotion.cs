using ConverterV2.Domain.Primitives;

namespace ConverterV2.Planning;

public readonly record struct MachinePosition(
    double X,
    double Y,
    double ADegrees);

public enum MotionEventKind
{
    Travel,
    PenDown,
    Draw,
    PenUp
}

public sealed record MotionEvent(
    MotionEventKind Kind,
    MachinePosition Start,
    MachinePosition End,
    Point2 BedPoint,
    double BedAngleDegrees,
    int ContourIndex,
    double FeedRateMmPerMinute,
    double DurationMilliseconds,
    string Comment);

public sealed record PlanMotionDiagnostic(
    string Code,
    string Message);

public sealed record MotionProgram(
    string SourcePath,
    IReadOnlyList<MotionEvent> Events,
    IReadOnlyList<PlanMotionDiagnostic> Diagnostics,
    int ContourCount,
    int PointCount,
    double DrawLengthMm,
    double TravelLengthMm,
    TimeSpan EstimatedDuration,
    PlannerRegistrationPlan RegistrationPlan,
    BedCompensationInfo? BedCompensation = null);

public sealed record BedCompensationInfo(
    string Fingerprint,
    double CoverageRadiusMm,
    double MaxCorrectionMm,
    double ReachReserveMm,
    string SourcePath,
    bool RowLocked = false,
    string? FullProfileFingerprint = null,
    double? ScreenAngleDegrees = null,
    double? FullMaxCorrectionMm = null,
    double CommonTranslationXmm = 0.0,
    double CommonTranslationYmm = 0.0,
    double TranslationDomainRadiusMm = 0.0,
    int TranslationSamplesPerAxis = 0);
