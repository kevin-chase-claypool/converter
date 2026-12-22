namespace ConverterV2.Planning;

public sealed record MotionPreviewPlan(
    MotionProgram Program,
    PlanningResult Result);

/// <summary>
/// Plans motion for review without creating a saved Planned job. The planner
/// still writes executable G-code because some backends require a file output;
/// that file is read back into the motion model and removed before returning.
/// </summary>
public sealed class MotionPreviewPlanner
{
    private readonly IPlannerBackend _backend;

    public MotionPreviewPlanner(IPlannerBackend backend)
    {
        _backend = backend ??
            throw new ArgumentNullException(nameof(backend));
    }

    public async Task<MotionPreviewPlan> PlanAsync(
        string inputPath,
        PlannerSettingsProfile settingsProfile,
        CancellationToken cancellationToken,
        TimeSpan? timeout = null,
        IProgress<PlanningProgress>? progress = null)
    {
        var plan = await TransientGcodePlanner.PlanTransientAsync(
            _backend,
            inputPath,
            settingsProfile,
            cancellationToken,
            "preview.gcode",
            "temporary preview G-code (removed)",
            "Motion preview failed",
            timeout,
            progress).ConfigureAwait(false);
        return new MotionPreviewPlan(
            plan.Program,
            plan.Result);
    }
}
