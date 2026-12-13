using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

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
    double DurationMilliseconds,
    string Comment);

public sealed record NativePlanDiagnostic(
    string Code,
    string Message);

public sealed record MotionProgram(
    string SourcePath,
    IReadOnlyList<MotionEvent> Events,
    IReadOnlyList<NativePlanDiagnostic> Diagnostics,
    int ContourCount,
    int PointCount,
    double DrawLengthMm,
    double TravelLengthMm,
    TimeSpan EstimatedDuration,
    PlannerRegistrationPlan RegistrationPlan);

public sealed record NativePlanningArtifact(
    MotionProgram Program,
    PlanningResult Result);

public sealed record NativePlanningCapability(
    bool IsSupported,
    string Reason);

public sealed class NativePlanningNotSupportedException : Exception
{
    public NativePlanningNotSupportedException(string message)
        : base(message)
    {
    }
}
