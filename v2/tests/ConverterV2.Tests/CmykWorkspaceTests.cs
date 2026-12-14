using System.IO;
using ConverterV2.Host.Services;
using ConverterV2.Host.ViewModels;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;
using ConverterV2.Workflow;

namespace ConverterV2.Tests;

public sealed class CmykWorkspaceViewModelTests
{
    [Fact]
    public void Cmyk_stage_opens_from_the_workflow_view_model()
    {
        var viewModel = CreateMainViewModel();

        viewModel.OpenCmykCommand.Execute(null);

        Assert.Equal(
            WorkflowStage.Cmyk,
            viewModel.SelectedStage);
        Assert.True(viewModel.IsCmykStage);
        Assert.False(viewModel.IsPrepareStage);
        Assert.False(viewModel.IsPreviewStage);
        Assert.False(viewModel.IsDeviceStage);
    }

    [Fact]
    public void Wave_screens_force_fixed_angles_and_restore_shared_a()
    {
        var cmyk = new CmykWorkspaceViewModel();
        var shared = cmyk.SelectedMotionChoice;

        cmyk.SelectedScreenChoice =
            cmyk.ScreenChoices.Single(
                choice =>
                    choice.Style ==
                    CmykFixedAngleScreenStyle.WavesFixed);

        Assert.False(cmyk.IsMotionModeEnabled);
        Assert.Equal(
            CmykWorkspaceMotionMode.FixedAngle,
            cmyk.SelectedMotionChoice.Mode);
        Assert.False(cmyk.CanSelectRowLocked);
        cmyk.RowLockedCompensation = true;
        Assert.False(cmyk.RowLockedCompensation);
        cmyk.SetImage(@"C:\art\portrait.png");
        Assert.True(
            cmyk.TryCreateRequest(
                @"C:\out\wave.gcode",
                out var waveRequest,
                out var error),
            error);
        Assert.NotNull(waveRequest);
        Assert.Equal(
            CmykWorkspaceMotionMode.FixedAngle,
            waveRequest.MotionMode);
        Assert.False(waveRequest.RowLockedCompensation);

        cmyk.SelectedScreenChoice =
            cmyk.ScreenChoices.Single(
                choice =>
                    choice.Style ==
                    CmykFixedAngleScreenStyle.Rectilinear);

        Assert.True(cmyk.IsMotionModeEnabled);
        Assert.Equal(
            CmykWorkspaceMotionMode.SharedRotatingA,
            cmyk.SelectedMotionChoice.Mode);
        Assert.True(cmyk.CanSelectRowLocked);
        Assert.Equal(
            shared,
            cmyk.SelectedMotionChoice);
    }

    [Fact]
    public void Request_validation_uses_typed_native_controls()
    {
        var cmyk = new CmykWorkspaceViewModel();
        cmyk.SetImage(@"C:\art\portrait.png");
        cmyk.PageWidthText = "200";
        cmyk.PageHeightText = "220";
        cmyk.MarginText = "8";
        cmyk.ScreenSpacingText = "3.5";
        cmyk.PenWidthText = "0.8";
        cmyk.ResolutionText = "900";
        cmyk.SeedText = "42";
        cmyk.RowLockedCompensation = true;

        var accepted = cmyk.TryCreateRequest(
            @"C:\out\portrait-cmyk.gcode",
            out var request,
            out var error);

        Assert.True(accepted, error);
        Assert.NotNull(request);
        Assert.Equal(200.0, request.PageWidthMm);
        Assert.Equal(220.0, request.PageHeightMm);
        Assert.Equal(3.5, request.ScreenSpacingMm);
        Assert.Equal(900, request.ResolutionPixels);
        Assert.Equal(42, request.Seed);
        Assert.True(request.RowLockedCompensation);
        Assert.Equal(
            CmykWorkspaceMotionMode.SharedRotatingA,
            request.MotionMode);

        cmyk.ResolutionText = "5000";
        Assert.False(
            cmyk.TryCreateRequest(
                @"C:\out\portrait-cmyk.gcode",
                out _,
                out error));
        Assert.Contains(
            "Resolution",
            error,
            StringComparison.Ordinal);

        cmyk.ResolutionText = "900";
        cmyk.ScreenSpacingText = "0.1";
        Assert.False(
            cmyk.TryCreateRequest(
                @"C:\out\portrait-cmyk.gcode",
                out _,
                out error));
        Assert.Contains(
            "spacing",
            error,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Commands_are_gated_by_image_busy_and_result_state()
    {
        var cmyk = new CmykWorkspaceViewModel();
        var generateRaised = false;
        cmyk.GenerateRequested +=
            (_, _) => generateRaised = true;

        Assert.True(cmyk.ChooseImageCommand.CanExecute(null));
        Assert.False(cmyk.GenerateCommand.CanExecute(null));
        Assert.False(
            cmyk.OpenOutputFolderCommand.CanExecute(null));

        cmyk.SetImage(@"C:\art\portrait.png");
        Assert.True(cmyk.GenerateCommand.CanExecute(null));
        cmyk.GenerateCommand.Execute(null);
        Assert.True(generateRaised);

        cmyk.SetGenerating("Working");
        Assert.False(cmyk.ChooseImageCommand.CanExecute(null));
        Assert.False(cmyk.GenerateCommand.CanExecute(null));

        cmyk.SetResult(
            new CmykWorkspaceExportResult(
                @"C:\out\art-set.json",
                [
                    @"C:\out\art-cyan.gcode",
                    @"C:\out\art-magenta.gcode",
                    @"C:\out\art-yellow.gcode",
                    @"C:\out\art-black.gcode"
                ],
                CmykWorkspaceMotionMode.SharedRotatingA,
                CmykFixedAngleScreenStyle.Rectilinear,
                "shared-a-123456789abc",
                1000,
                20_000,
                4));

        Assert.True(cmyk.HasResult);
        Assert.True(
            cmyk.OpenOutputFolderCommand.CanExecute(null));
        Assert.Equal(4, cmyk.GeneratedFiles.Count);
        Assert.Contains(
            "shared-a-123456789abc",
            cmyk.ResultSummary,
            StringComparison.Ordinal);
    }

    private static MainViewModel CreateMainViewModel()
    {
        return new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
    }
}

[Collection("SystemDrawingRaster")]
public sealed class CmykWorkspaceExportServiceTests
{
    [Fact]
    public void Shared_a_export_publishes_four_audited_programs()
    {
        var directory = CreateOutputDirectory();
        try
        {
            var result = new CmykWorkspaceExportService().Export(
                CreateRequest(
                    directory,
                    CmykWorkspaceMotionMode.SharedRotatingA,
                    CmykFixedAngleScreenStyle.Rectilinear),
                PlannerSettingsProfiles.CreateDefault(""),
                TestContext.Current.CancellationToken);

            Assert.Equal(4, result.ProgramCount);
            Assert.Equal(4, result.ProgramPaths.Count);
            Assert.StartsWith(
                "shared-a-",
                result.AScheduleIdentity,
                StringComparison.Ordinal);
            Assert.True(File.Exists(result.ManifestPath));
            Assert.All(
                result.ProgramPaths,
                path => Assert.True(File.Exists(path)));
            var gcode = File.ReadAllText(result.ProgramPaths[0]);
            Assert.Contains(
                "A schedule " + result.AScheduleIdentity,
                gcode,
                StringComparison.Ordinal);
            Assert.Contains(
                "shared A trajectory",
                gcode,
                StringComparison.Ordinal);
            Assert.Contains(
                "(registration mark id=CORNER-NW",
                gcode,
                StringComparison.Ordinal);
            var manifest = File.ReadAllText(result.ManifestPath);
            Assert.Contains(
                "\"aTrajectoryMode\": \"shared_paper_x_schedule\"",
                manifest,
                StringComparison.Ordinal);
            Assert.Contains(
                "\"sharedAExactTrajectory\"",
                manifest,
                StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Production_wave_uses_the_fixed_angle_publisher_path()
    {
        var directory = CreateOutputDirectory();
        try
        {
            var result = new CmykWorkspaceExportService().Export(
                CreateRequest(
                    directory,
                    CmykWorkspaceMotionMode.FixedAngle,
                    CmykFixedAngleScreenStyle.WavesFixed),
                PlannerSettingsProfiles.CreateDefault(""),
                TestContext.Current.CancellationToken);

            Assert.Equal(4, result.ProgramCount);
            Assert.Equal(
                "fixed-bed-angle-per-layer",
                result.AScheduleIdentity);
            var gcode = File.ReadAllText(result.ProgramPaths[0]);
            Assert.Contains(
                "A schedule fixed-bed-angle-per-layer",
                gcode,
                StringComparison.Ordinal);
            Assert.Equal(
                CmykFixedAngleScreenStyle.WavesFixed,
                result.ScreenStyle);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Cancellation_prevents_publication()
    {
        using var cancellation =
            new CancellationTokenSource();
        cancellation.Cancel();
        var directory = CreateOutputDirectory();
        try
        {
            Assert.ThrowsAny<OperationCanceledException>(
                () => new CmykWorkspaceExportService().Export(
                    CreateRequest(
                        directory,
                        CmykWorkspaceMotionMode.SharedRotatingA,
                        CmykFixedAngleScreenStyle.Rectilinear),
                    PlannerSettingsProfiles.CreateDefault(""),
                    cancellation.Token));
            Assert.Empty(
                Directory.EnumerateFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static CmykWorkspaceExportRequest CreateRequest(
        string directory,
        CmykWorkspaceMotionMode motionMode,
        CmykFixedAngleScreenStyle screenStyle)
    {
        return new CmykWorkspaceExportRequest(
            Path.Combine(
                RepositoryPaths.Root,
                "motifs",
                "nature-drawn",
                "001-leaf-1.png"),
            Path.Combine(directory, "leaf-cmyk.gcode"),
            motionMode,
            screenStyle,
            PageWidthMm: 80.0,
            PageHeightMm: 80.0,
            MarginMm: 6.0,
            ScreenSpacingMm: 6.0,
            PenDiameterMm: 0.8,
            ResolutionPixels: 64,
            Seed: 0,
            RowLockedCompensation: false);
    }

    private static string CreateOutputDirectory()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-cmyk-workspace-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }
}
