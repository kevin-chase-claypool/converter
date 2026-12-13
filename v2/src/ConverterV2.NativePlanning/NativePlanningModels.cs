using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public sealed record NativePlanningArtifact(
    MotionProgram Program,
    PlanningResult Result,
    GeometryPostProcessStats? PostProcessing = null);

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
