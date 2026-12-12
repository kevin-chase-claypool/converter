using ConverterV2.Workflow;

namespace ConverterV2.Tests;

public sealed class WorkflowTests
{
    [Fact]
    public void Upload_and_start_remain_disabled_without_a_motion_supervisor()
    {
        var gate = WorkflowGateEvaluator.Evaluate(
            hasPlannedJob: true,
            hasAuthenticatedMotionSupervisor: false);

        Assert.False(gate.UploadEnabled);
        Assert.False(gate.StartPrintEnabled);
        Assert.Contains(
            gate.Reasons,
            reason => reason.Contains("single sender/motion supervisor", StringComparison.Ordinal));
    }

    [Fact]
    public void Gate_enables_only_when_all_action_evidence_exists()
    {
        var gate = WorkflowGateEvaluator.Evaluate(
            hasPlannedJob: true,
            hasAuthenticatedMotionSupervisor: true,
            hasFreshSafeState: true,
            hasMatchingJobProfile: true);

        Assert.True(gate.UploadEnabled);
        Assert.True(gate.StartPrintEnabled);
        Assert.Empty(gate.Reasons);
    }

    [Fact]
    public void Gate_requires_safe_state_and_matching_profile_even_with_a_supervisor()
    {
        var incomplete = WorkflowGateEvaluator.Evaluate(
            hasPlannedJob: true,
            hasAuthenticatedMotionSupervisor: true,
            hasFreshSafeState: false,
            hasMatchingJobProfile: true);
        var complete = WorkflowGateEvaluator.Evaluate(
            hasPlannedJob: true,
            hasAuthenticatedMotionSupervisor: true,
            hasFreshSafeState: true,
            hasMatchingJobProfile: true);

        Assert.False(incomplete.StartPrintEnabled);
        Assert.Contains(incomplete.Reasons, reason => reason.Contains("Fresh Idle", StringComparison.Ordinal));
        Assert.True(complete.StartPrintEnabled);
    }

    [Fact]
    public void Migration_catalog_names_the_original_tool_and_planner_boundaries()
    {
        Assert.Contains(
            FeatureMigrationCatalog.Features,
            feature => feature.Feature.Contains("20 Python generator tools", StringComparison.Ordinal));
        Assert.Contains(
            FeatureMigrationCatalog.Features,
            feature => feature.Feature.Contains("Legacy planner bridge", StringComparison.Ordinal));
        Assert.Contains(
            FeatureMigrationCatalog.Features,
            feature => feature.Feature.Contains("start print", StringComparison.OrdinalIgnoreCase));
    }
}
