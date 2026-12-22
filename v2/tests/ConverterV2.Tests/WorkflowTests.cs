using ConverterV2.Host.ViewModels;
using ConverterV2.Planning;
using ConverterV2.Workflow;

namespace ConverterV2.Tests;

public sealed class WorkflowTests
{
    [Fact]
    public void Motion_preview_is_separate_from_saved_plan_state()
    {
        var viewModel = CreateViewModel();
        var requested = 0;
        var cancelled = 0;
        viewModel.PreviewPlanRequested +=
            (_, _) => requested++;
        viewModel.CancelPreviewPlanRequested +=
            (_, _) => cancelled++;

        Assert.False(
            viewModel.PreviewPlanCommand.CanExecute(null));
        Assert.False(
            viewModel.CancelPreviewPlanCommand.CanExecute(null));

        viewModel.HasSource = true;
        Assert.True(
            viewModel.PreviewPlanCommand.CanExecute(null));

        viewModel.PreviewPlanCommand.Execute(null);
        Assert.True(viewModel.IsPreviewPlanning);
        Assert.False(viewModel.HasPlannedJob);
        Assert.Equal(1, requested);
        Assert.False(
            viewModel.PreviewPlanCommand.CanExecute(null));
        Assert.True(
            viewModel.CancelPreviewPlanCommand.CanExecute(null));

        viewModel.CancelPreviewPlanCommand.Execute(null);
        Assert.False(viewModel.IsPreviewPlanning);
        Assert.Equal(1, cancelled);
        Assert.Equal(
            "Motion preview cancelled.",
            viewModel.PlanStatus);

        viewModel.PreviewPlanCommand.Execute(null);
        viewModel.SetMotionPreviewReady(
            new PlanningResult(
                "test planner",
                "artwork.svg",
                string.Empty,
                Succeeded: true,
                ExitCode: 0,
                LineCount: 20,
                FileSizeBytes: 400,
                Elapsed: TimeSpan.FromSeconds(1),
                StandardOutput: "preview generated",
                StandardError: string.Empty));
        Assert.False(viewModel.IsPreviewPlanning);
        Assert.Equal(
            "Preview ready",
            viewModel.PlanStatus);
        Assert.Equal(WorkflowStage.Preview, viewModel.SelectedStage);
        Assert.False(viewModel.HasPlannedJob);
        Assert.Equal(string.Empty, viewModel.GcodePath);
        Assert.True(
            viewModel.PreviewPlanCommand.CanExecute(null));
    }

    [Fact]
    public void Preview_summary_rows_expose_metrics_and_cache_state()
    {
        var viewModel = CreateViewModel();
        viewModel.SetMotionPreviewReady(
            new PlanningResult(
                "Converter V2 native fast nominal preview",
                "artwork.svg",
                string.Empty,
                Succeeded: true,
                ExitCode: 0,
                LineCount: 0,
                FileSizeBytes: 0,
                Elapsed: TimeSpan.Zero,
                StandardOutput:
                    "Cached Fast nominal preview; no G-code file was generated; " +
                    "bed and pen-width compensation are omitted. Native rTheta artwork: " +
                    "4070 contours, 109878 points, 380814.8 mm draw, 15167.3 mm travel; " +
                    "18824 simplified points, 349 joined, 11029 routed, 1758 reversed; " +
                    "0 hatch segments, 0.0 mm hatch.",
                StandardError: string.Empty),
            m3CommandCount: 4070,
            m5CommandCount: 4071);
        Assert.Equal(
            ["M3 commands", "M5 commands", "Result"],
            viewModel.PlanSummaryRows
                .Take(3)
                .Select(row => row.Label));

        var rows = viewModel.PlanSummaryRows.ToDictionary(
            row => row.Label,
            row => row.Value);

        Assert.Equal(
            "Preview only — no G-code file saved",
            rows["Result"]);
        Assert.Equal("4,070", rows["M3 commands"]);
        Assert.Equal("4,071", rows["M5 commands"]);
        Assert.Equal(
            "Converter V2 native fast nominal preview",
            rows["Backend"]);
        Assert.Equal("0.00 s (cached)", rows["Elapsed"]);
        Assert.Equal("Reused in-memory result", rows["Cache"]);
        Assert.Equal("rTheta artwork", rows["Motion"]);
        Assert.Equal("4,070", rows["Contours"]);
        Assert.Equal("109,878", rows["Points"]);
        Assert.Equal("380,814.8 mm", rows["Draw length"]);
        Assert.Equal("15,167.3 mm", rows["Travel length"]);
        Assert.Equal("18,824 points", rows["Simplified"]);
        Assert.Equal("349", rows["Joined"]);
        Assert.Equal("11,029", rows["Routed"]);
        Assert.Equal("1,758", rows["Reversed"]);
        Assert.Equal("0", rows["Hatch segments"]);
        Assert.Equal("0.0 mm", rows["Hatch length"]);
    }

    [Fact]
    public void Saved_plan_summary_rows_include_gcode_and_motion_metadata()
    {
        var viewModel = CreateViewModel();
        viewModel.SetPlanResult(
            new PlanningResult(
                "Converter V2 native outline planner",
                "artwork.svg",
                "job.gcode",
                Succeeded: true,
                ExitCode: 0,
                LineCount: 1200,
                FileSizeBytes: 4096,
                Elapsed: TimeSpan.FromSeconds(1.25),
                StandardOutput:
                    "Native fixed-bed artwork: 12 contours, 80 points, " +
                    "125.0 mm draw, 20.0 mm travel; 3 simplified points, " +
                    "1 joined, 0 routed, 2 reversed; 4 hatch segments, " +
                    "9.5 mm hatch.",
                StandardError: string.Empty),
            m3CommandCount: 1200,
            m5CommandCount: 1201);

        var rows = viewModel.PlanSummaryRows.ToDictionary(
            row => row.Label,
            row => row.Value);

        Assert.Equal("G-code planned", rows["Result"]);
        Assert.Equal("1,200", rows["M3 commands"]);
        Assert.Equal("1,201", rows["M5 commands"]);
        Assert.Equal("1.2 s", rows["Elapsed"]);
        Assert.Equal("1,200", rows["G-code lines"]);
        Assert.Equal("4.0 KB", rows["File size"]);
        Assert.Equal("job.gcode", rows["File"]);
        Assert.Equal("fixed-bed artwork", rows["Motion"]);
        Assert.Equal("12", rows["Contours"]);
        Assert.Equal("4", rows["Hatch segments"]);
    }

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
            feature => feature.Feature.Contains("Native shape fills through synthetic terrain", StringComparison.Ordinal));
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

    [Fact]
    public void Cmyk_is_a_prepare_feature_not_a_top_level_workflow_stage()
    {
        Assert.Equal(
            ["Prepare", "Preview", "Device"],
            Enum.GetNames<WorkflowStage>());
        var viewModel = CreateViewModel();

        viewModel.OpenCmykCommand.Execute(null);

        Assert.Equal(WorkflowStage.Prepare, viewModel.SelectedStage);
        Assert.True(viewModel.IsPrepareStage);
        Assert.True(viewModel.IsCmykStage);
        Assert.False(viewModel.IsSingleArtworkStage);
        Assert.Equal(
            PreparationToolKind.Cmyk,
            viewModel.SelectedPreparationTool.Kind);

        viewModel.PreviewCommand.Execute(null);
        Assert.Equal(WorkflowStage.Preview, viewModel.SelectedStage);
        Assert.False(viewModel.IsCmykStage);
        viewModel.PrepareCommand.Execute(null);
        Assert.Equal(WorkflowStage.Prepare, viewModel.SelectedStage);
        Assert.True(viewModel.IsCmykStage);

        viewModel.SelectedPreparationTool =
            PreparationToolCatalog.SingleArtwork;
        Assert.False(viewModel.IsCmykStage);
        Assert.True(viewModel.IsSingleArtworkStage);
        viewModel.SelectedPreparationTool =
            PreparationToolCatalog.Tools.Single(
                tool =>
                    tool.Id == "picture2plotter");
        Assert.Equal(
            PreparationToolCatalog.SingleArtwork,
            viewModel.SelectedPreparationTool);
    }

    [Fact]
    public void Preparation_catalog_places_cmyk_with_picture2plotter_and_future_tools()
    {
        var tools = PreparationToolCatalog.Tools;

        Assert.Contains(
            tools,
            tool =>
                tool.Title == "Convert" &&
                tool.IsAvailable);
        Assert.Contains(
            tools,
            tool =>
                tool.Title == "CMYK" &&
                tool.IsAvailable);
        Assert.Contains(
            tools,
            tool =>
                tool.Title == "Picture2Plotter" &&
                !tool.IsAvailable &&
                tool.Status == "External workflow");
        Assert.Contains(
            tools,
            tool =>
                tool.Title == "Plotterfun" &&
                !tool.IsAvailable);
        Assert.Equal(
            ["Convert", "CMYK"],
            tools
                .Where(tool => tool.IsAvailable)
                .Select(tool => tool.Title));
    }

    [Fact]
    public void Header_slice_export_and_preview_actions_dispatch_to_the_active_feature()
    {
        var viewModel = CreateViewModel();
        var previewRequests = 0;
        var sliceRequests = 0;
        var exportRequests = 0;
        var cmykPreviewRequests = 0;
        var cmykGenerateRequests = 0;
        viewModel.PreviewPlanRequested +=
            (_, _) => previewRequests++;
        viewModel.SlicePlateRequested +=
            (_, _) => sliceRequests++;
        viewModel.ExportGcodeRequested +=
            (_, _) => exportRequests++;
        viewModel.Cmyk.PreviewRequested +=
            (_, _) => cmykPreviewRequests++;
        viewModel.Cmyk.GenerateRequested +=
            (_, _) => cmykGenerateRequests++;

        Assert.False(viewModel.PreviewActionCommand.CanExecute(null));
        Assert.False(viewModel.SlicePlateActionCommand.CanExecute(null));
        Assert.False(viewModel.ExportGcodeCommand.CanExecute(null));

        viewModel.HasSource = true;

        Assert.True(viewModel.PreviewActionCommand.CanExecute(null));
        Assert.True(viewModel.SlicePlateActionCommand.CanExecute(null));
        Assert.True(viewModel.ExportGcodeCommand.CanExecute(null));
        viewModel.SlicePlateActionCommand.Execute(null);
        Assert.Equal(1, sliceRequests);
        viewModel.ExportGcodeCommand.Execute(null);
        Assert.Equal(1, exportRequests);
        viewModel.PreviewActionCommand.Execute(null);
        Assert.Equal(1, previewRequests);
        Assert.False(viewModel.SlicePlateActionCommand.CanExecute(null));
        viewModel.CancelPreviewPlanCommand.Execute(null);

        viewModel.SelectedPreparationTool =
            PreparationToolCatalog.Cmyk;

        Assert.False(viewModel.PreviewActionCommand.CanExecute(null));
        Assert.False(viewModel.SlicePlateActionCommand.CanExecute(null));
        Assert.False(viewModel.ExportGcodeCommand.CanExecute(null));
        viewModel.Cmyk.SetImage("sample.png");
        Assert.True(viewModel.PreviewActionCommand.CanExecute(null));
        Assert.True(viewModel.SlicePlateActionCommand.CanExecute(null));
        Assert.False(viewModel.ExportGcodeCommand.CanExecute(null));
        viewModel.PreviewActionCommand.Execute(null);
        viewModel.SlicePlateActionCommand.Execute(null);
        Assert.Equal(2, cmykPreviewRequests);
        Assert.Equal(1, cmykGenerateRequests);

        viewModel.Cmyk.SetGenerating("exporting");
        Assert.False(viewModel.PreviewActionCommand.CanExecute(null));
        Assert.False(viewModel.SlicePlateActionCommand.CanExecute(null));
    }

    [Fact]
    public void Available_preparation_tools_hide_planned_work_but_migration_tracking_remains()
    {
        var viewModel = CreateViewModel();

        Assert.Equal(
            ["Convert", "CMYK"],
            viewModel.AvailablePreparationTools
                .Select(tool => tool.Title));
        Assert.Contains(
            viewModel.PreparationTools,
            tool => !tool.IsAvailable);
        Assert.NotEmpty(viewModel.MigrationFeatures);
        Assert.Same(
            FeatureMigrationCatalog.Features,
            viewModel.MigrationFeatures);
    }

    private static MainViewModel CreateViewModel()
    {
        return new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
    }
}
