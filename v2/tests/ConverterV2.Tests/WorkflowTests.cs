using ConverterV2.Workflow;

namespace ConverterV2.Tests;

public sealed class WorkflowTests
{
    [Fact]
    public void Upload_and_start_remain_disabled_without_a_motion_supervisor()
    {
        var gate = WorkflowGateEvaluator.Evaluate(
            hasPlannedJob: true,
            hasAuthenticatedSender: false);

        Assert.False(gate.UploadEnabled);
        Assert.False(gate.StartPrintEnabled);
        Assert.Contains(
            gate.Reasons,
            reason => reason.Contains("authenticated Pi sender", StringComparison.Ordinal));
    }

    [Fact]
    public void Gate_enables_only_when_all_action_evidence_exists()
    {
        var gate = WorkflowGateEvaluator.Evaluate(
            hasPlannedJob: true,
            hasAuthenticatedSender: true,
            hasFreshSafeState: true,
            hasMatchingJobProfile: true,
            hasHardwareAuthority: true);

        Assert.True(gate.UploadEnabled);
        Assert.True(gate.StartPrintEnabled);
        Assert.Empty(gate.Reasons);
    }

    [Fact]
    public void Gate_allows_non_motion_upload_before_safe_state_but_locks_start()
    {
        var gate = WorkflowGateEvaluator.Evaluate(
            hasPlannedJob: true,
            hasAuthenticatedSender: true,
            hasFreshSafeState: false,
            hasMatchingJobProfile: true,
            hasHardwareAuthority: true);

        Assert.True(gate.UploadEnabled);
        Assert.False(gate.StartPrintEnabled);
        Assert.Empty(gate.UploadReasons);
        Assert.Contains(
            gate.StartPrintReasons,
            reason => reason.Contains("Fresh Idle", StringComparison.Ordinal));
    }

    [Fact]
    public void Gate_requires_hardware_authority_for_start()
    {
        var gate = WorkflowGateEvaluator.Evaluate(
            hasPlannedJob: true,
            hasAuthenticatedSender: true,
            hasFreshSafeState: true,
            hasMatchingJobProfile: true,
            hasHardwareAuthority: false);

        Assert.True(gate.UploadEnabled);
        Assert.False(gate.StartPrintEnabled);
        Assert.Contains(
            gate.StartPrintReasons,
            reason => reason.Contains("hardware control", StringComparison.Ordinal));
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
            feature => feature.Feature.Contains("Scope and Python parity corpus", StringComparison.Ordinal));
        Assert.Contains(
            FeatureMigrationCatalog.Features,
            feature => feature.Feature.Contains("Typed settings and profile round-trip", StringComparison.Ordinal));
        Assert.Contains(
            FeatureMigrationCatalog.Features,
            feature => feature.Feature.Contains("Native fixed and rotating planner", StringComparison.Ordinal));
        Assert.Contains(
            FeatureMigrationCatalog.Features,
            feature => feature.Feature.Contains("Native geometry post-processing", StringComparison.Ordinal));
        Assert.Contains(
            FeatureMigrationCatalog.Features,
            feature =>
                feature.Feature.Contains("Native rTheta, DP, and greedy resolvers", StringComparison.Ordinal) &&
                feature.Status == "Available");
        Assert.Contains(
            FeatureMigrationCatalog.Features,
            feature => feature.Feature.Contains("Native line, Wave, lattice, concentric, and gyroid fill", StringComparison.Ordinal));
        Assert.Contains(
            FeatureMigrationCatalog.Features,
            feature =>
                feature.Feature.Contains("Bed compensation and motion guards", StringComparison.Ordinal) &&
                feature.Status == "Partially available");
        Assert.Contains(
            FeatureMigrationCatalog.Features,
            feature => feature.Feature.Contains("Generated G-code review and playback", StringComparison.Ordinal) &&
                       feature.Status == "Available");
        Assert.Contains(
            FeatureMigrationCatalog.Features,
            feature => feature.Feature.Contains("start print", StringComparison.OrdinalIgnoreCase));
    }
}
