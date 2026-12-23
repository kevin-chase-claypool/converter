using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using ConverterV2.Domain.Primitives;
using ConverterV2.Host.Services;
using ConverterV2.Host.ViewModels;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;
using ConverterV2.Preview.Rendering;
using ConverterV2.Workflow;

namespace ConverterV2.Tests;

public sealed class CmykWorkspaceViewModelTests
{
    [Fact]
    public void Preview_and_cancel_commands_control_cmyk_preview_state()
    {
        var cmyk = new CmykWorkspaceViewModel();
        var requested = new List<CmykPreviewRequestedEventArgs>();
        var cancelled = 0;
        cmyk.PreviewRequested +=
            (_, args) => requested.Add(args);
        cmyk.CancelPreviewRequested +=
            (_, _) => cancelled++;

        Assert.False(cmyk.PreviewCommand.CanExecute(null));
        Assert.False(cmyk.CancelPreviewCommand.CanExecute(null));

        cmyk.SetImage(@"C:\art\portrait.png");
        Assert.True(cmyk.IsPreviewing);
        Assert.Single(requested);
        Assert.True(requested[0].RegenerateGeometry);
        Assert.True(cmyk.PreviewCommand.CanExecute(null));
        Assert.True(cmyk.CancelPreviewCommand.CanExecute(null));

        cmyk.CancelPreviewCommand.Execute(null);
        Assert.False(cmyk.IsPreviewing);
        Assert.Equal("Preview cancelled.", cmyk.PreviewStatus);
        Assert.Equal(1, cancelled);
        Assert.False(cmyk.CancelPreviewCommand.CanExecute(null));

        cmyk.PreviewCommand.Execute(null);
        Assert.True(cmyk.IsPreviewing);
        Assert.Equal(2, requested.Count);
        Assert.True(requested[1].RegenerateGeometry);

        cmyk.SetPreviewReady("Ready");
        Assert.False(cmyk.IsPreviewing);
        Assert.True(cmyk.HasScreenedPreview);
        Assert.Equal("Ready", cmyk.PreviewStatus);
    }

    [Fact]
    public void Stipple_is_not_offered_in_the_cmyk_workspace()
    {
        var cmyk = new CmykWorkspaceViewModel();

        Assert.DoesNotContain(
            cmyk.ScreenChoices,
            choice =>
                choice.Style ==
                CmykFixedAngleScreenStyle.Stipple);
        Assert.Contains(
            cmyk.ScreenChoices,
            choice =>
                choice.Style ==
                CmykFixedAngleScreenStyle.Tsp);
    }

    [Fact]
    public void Cmyk_feature_opens_inside_the_prepare_stage()
    {
        var viewModel = CreateMainViewModel();

        viewModel.OpenCmykCommand.Execute(null);

        Assert.Equal(
            WorkflowStage.Prepare,
            viewModel.SelectedStage);
        Assert.True(viewModel.IsCmykStage);
        Assert.True(viewModel.IsPrepareStage);
        Assert.False(viewModel.IsSingleArtworkStage);
        Assert.False(viewModel.IsPreviewStage);
        Assert.False(viewModel.IsDeviceStage);
        Assert.Equal(
            PreparationToolKind.Cmyk,
            viewModel.SelectedPreparationTool.Kind);
        Assert.Equal(
            "WORKFLOW / Prepare / CMYK",
            viewModel.WorkflowBreadcrumb);
    }

    [Fact]
    public void Preview_only_action_enters_preview_stage_for_cmyk()
    {
        var viewModel = CreateMainViewModel();
        viewModel.OpenCmykCommand.Execute(null);
        var requested = new List<CmykPreviewRequestedEventArgs>();
        viewModel.Cmyk.PreviewRequested +=
            (_, args) => requested.Add(args);
        viewModel.Cmyk.SetImage(@"C:\art\portrait.png");
        viewModel.Cmyk.SetPreviewReady("Preview ready");
        requested.Clear();

        Assert.True(viewModel.PreviewActionCommand.CanExecute(null));
        viewModel.PreviewActionCommand.Execute(null);

        Assert.Equal(
            WorkflowStage.Preview,
            viewModel.SelectedStage);
        Assert.True(viewModel.IsPreviewStage);
        Assert.False(viewModel.IsPrepareStage);
        Assert.False(viewModel.IsCmykStage);
        Assert.True(viewModel.IsCmykPreviewSurface);
        Assert.False(viewModel.IsSingleArtworkPreviewStage);
        Assert.Single(requested);
        Assert.True(requested[0].RegenerateGeometry);
    }

    [Fact]
    public void All_screens_force_fixed_parked_angles()
    {
        var cmyk = new CmykWorkspaceViewModel();
        Assert.Single(cmyk.MotionChoices);
        Assert.Equal(
            CmykFixedAngleScreenStyle.WavesColor,
            cmyk.SelectedScreenChoice.Style);
        Assert.Equal(
            "Wave - equidistant color match",
            cmyk.SelectedScreenChoice.Label);
        Assert.Equal(
            CmykWorkspaceMotionMode.FixedAngle,
            cmyk.SelectedMotionChoice.Mode);
        Assert.False(cmyk.IsMotionModeEnabled);
        Assert.True(cmyk.CanSelectRowLocked);
        Assert.True(cmyk.RowLockedCompensation);

        foreach (var style in new[]
                 {
                     CmykFixedAngleScreenStyle.Rectilinear,
                     CmykFixedAngleScreenStyle.Crosshatch,
                     CmykFixedAngleScreenStyle.WavesFixed,
                     CmykFixedAngleScreenStyle.WavesColor
                 })
        {
            cmyk.SelectedScreenChoice =
                cmyk.ScreenChoices.Single(
                    choice => choice.Style == style);
            var wave =
                style is
                    CmykFixedAngleScreenStyle.WavesFixed or
                    CmykFixedAngleScreenStyle.WavesColor;
            Assert.False(cmyk.IsMotionModeEnabled);
            Assert.Equal(
                wave,
                cmyk.CanSelectRowLocked);
            Assert.Equal(
                wave,
                cmyk.RowLockedCompensation);
            Assert.Equal(
                CmykWorkspaceMotionMode.FixedAngle,
                cmyk.SelectedMotionChoice.Mode);
            cmyk.RowLockedCompensation =
                !wave;
            Assert.False(cmyk.RowLockedCompensation);
            cmyk.RowLockedCompensation = wave;
            Assert.Equal(
                wave,
                cmyk.RowLockedCompensation);
        }

        cmyk.SelectedMotionChoice =
            new CmykMotionChoice(
                CmykWorkspaceMotionMode.SharedRotatingA,
                "Shared rotating A");
        Assert.Equal(
            CmykWorkspaceMotionMode.FixedAngle,
            cmyk.SelectedMotionChoice.Mode);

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
            waveRequest.Settings.MotionMode);
        Assert.True(
            waveRequest.Settings.RowLockedCompensation);
    }

    [Fact]
    public void Legacy_shared_a_presets_normalize_to_fixed_parked_angles()
    {
        var source = new CmykWorkspaceViewModel();
        source.SelectedScreenChoice =
            source.ScreenChoices.Single(
                choice =>
                    choice.Style ==
                    CmykFixedAngleScreenStyle.Rectilinear);
        source.SetImage(@"C:\art\portrait.png");
        Assert.True(
            source.TryCreatePresetSettings(
                out var settings,
                out var error),
            error);
        Assert.NotNull(settings);
        settings = settings with
        {
            MotionMode =
                CmykWorkspaceMotionMode.SharedRotatingA,
            RowLockedCompensation = true
        };

        var target = new CmykWorkspaceViewModel();
        target.SetImage(@"C:\art\portrait.png");
        Assert.True(
            target.TryApplyPreset(
                new CmykWorkspacePreset(
                    "Legacy shared A",
                    settings),
                out error),
            error);
        Assert.Equal(
            CmykWorkspaceMotionMode.FixedAngle,
            target.SelectedMotionChoice.Mode);
        Assert.False(target.IsMotionModeEnabled);
        Assert.False(target.CanSelectRowLocked);
        Assert.False(target.RowLockedCompensation);
        Assert.True(
            target.TryCreatePresetSettings(
                out var normalized,
                out error),
            error);
        Assert.NotNull(normalized);
        Assert.Equal(
            CmykWorkspaceMotionMode.FixedAngle,
            normalized.MotionMode);
        Assert.False(normalized.RowLockedCompensation);
    }

    [Fact]
    public void Cmyk_defaults_use_tombow_pen_and_subtractive_preview()
    {
        var cmyk = new CmykWorkspaceViewModel();
        cmyk.SetImage(@"C:\art\portrait.png");
        var previewEvents =
            new List<CmykPreviewRequestedEventArgs>();
        cmyk.PreviewRequested += (_, args) =>
            previewEvents.Add(args);

        Assert.Equal("0.95", cmyk.PenWidthText);
        Assert.Equal("4.0", cmyk.ScreenSpacingText);
        Assert.Equal(
            CmykFixedAngleScreenStyle.WavesColor,
            cmyk.SelectedScreenChoice.Style);
        Assert.Equal(
            CmykWorkspaceMotionMode.FixedAngle,
            cmyk.SelectedMotionChoice.Mode);
        Assert.False(cmyk.IsMotionModeEnabled);
        Assert.True(cmyk.InkSimulationEnabled);
        Assert.False(cmyk.ShowPenMotion);

        cmyk.ShowPenMotion = true;
        cmyk.InkSimulationEnabled = false;

        Assert.Equal(2, previewEvents.Count);
        Assert.All(
            previewEvents,
            update => Assert.False(update.RegenerateGeometry));
    }

    [Fact]
    public void Registration_fiducials_checkbox_starts_off_and_can_be_enabled()
    {
        var cmyk = new CmykWorkspaceViewModel();
        Assert.False(cmyk.RegistrationMarksEnabled);
        cmyk.SetImage(@"C:\art\portrait.png");

        Assert.True(
            cmyk.TryCreateRequest(
                @"C:\out\no-fiducials.gcode",
                out var defaultRequest,
                out var error),
            error);
        Assert.NotNull(defaultRequest);
        Assert.False(
            defaultRequest.Settings.RegistrationMarksEnabled);

        cmyk.RegistrationMarksEnabled = true;

        Assert.True(
            cmyk.TryCreateRequest(
                @"C:\out\with-fiducials.gcode",
                out var enabledRequest,
                out error),
            error);
        Assert.NotNull(enabledRequest);
        Assert.True(
            enabledRequest.Settings.RegistrationMarksEnabled);
    }

    [Fact]
    public void Measured_ink_profile_applies_to_workspace_and_can_reset()
    {
        var profile = CmykInkProfileService.Load(
            Path.Combine(
                FixturePaths.Directory,
                "cmyk-ink-profile.json"));
        var cmyk = new CmykWorkspaceViewModel();
        cmyk.SetImage(@"C:\art\portrait.png");
        cmyk.SetResult(
            new CmykWorkspaceExportResult(
                @"C:\out\old-set.json",
                [@"C:\out\old.gcode"],
                CmykWorkspaceMotionMode.SharedRotatingA,
                CmykFixedAngleScreenStyle.Rectilinear,
                "old",
                1,
                2,
                1));
        var previewEvents =
            new List<CmykPreviewRequestedEventArgs>();
        cmyk.PreviewRequested += (_, args) =>
            previewEvents.Add(args);
        var loadRequested = false;
        cmyk.LoadInkProfileRequested +=
            (_, _) => loadRequested = true;

        cmyk.LoadInkProfileCommand.Execute(null);
        Assert.True(loadRequested);
        Assert.False(
            cmyk.ClearInkProfileCommand.CanExecute(null));
        Assert.True(
            cmyk.TryApplyInkProfile(
                profile,
                out var error),
            error);

        Assert.Equal(profile, cmyk.InkProfile);
        Assert.Contains(
            "cmyk-ink-profile.json",
            cmyk.InkProfileStatus,
            StringComparison.Ordinal);
        Assert.Contains(
            "(C/M/Y/K)",
            cmyk.InkProfileStatus,
            StringComparison.Ordinal);
        Assert.False(cmyk.HasResult);
        Assert.Single(previewEvents);
        Assert.True(previewEvents[0].RegenerateGeometry);
        Assert.True(
            cmyk.TryCreatePresetSettings(
                out var settings,
                out error),
            error);
        Assert.NotNull(settings);
        Assert.Equal(
            profile,
            settings.Image.Separation.InkProfile);
        Assert.True(
            cmyk.ClearInkProfileCommand.CanExecute(null));

        cmyk.ClearInkProfileCommand.Execute(null);

        Assert.Null(cmyk.InkProfile);
        Assert.Equal(
            "Nominal process inks",
            cmyk.InkProfileStatus);
        Assert.Equal(2, previewEvents.Count);
        Assert.True(previewEvents[1].RegenerateGeometry);
        Assert.False(
            cmyk.ClearInkProfileCommand.CanExecute(null));

        cmyk.SetGenerating("Working");
        Assert.False(
            cmyk.LoadInkProfileCommand.CanExecute(null));
        Assert.False(
            cmyk.ClearInkProfileCommand.CanExecute(null));
        cmyk.SetFailure("Stopped");
        Assert.True(
            cmyk.LoadInkProfileCommand.CanExecute(null));
    }

    [Fact]
    public void Non_cmyk_production_profile_defaults_and_pen_override_are_typed()
    {
        var viewModel = CreateMainViewModel();
        var profile = PlannerSettingsProfiles.CreateProductionDefault(
            Path.Combine(
                RepositoryPaths.Root,
                PlannerSettingsProfiles.DefaultCompensationProfile));
        viewModel.SetSettingsProfile(profile);

        Assert.Equal("0.15", viewModel.PenWidthText);
        Assert.Contains(
            "1000/3000 mm/min",
            viewModel.SettingsProfileSummary,
            StringComparison.Ordinal);

        var defaultFingerprint =
            viewModel.SettingsFingerprint;
        viewModel.PenWidthText = "0.35";

        Assert.NotEqual(
            defaultFingerprint,
            viewModel.SettingsFingerprint);
        Assert.True(
            viewModel.TryCreatePlanningProfile(
                out var updated,
                out var error),
            error);
        Assert.NotNull(updated);
        Assert.Equal(
            0.35,
            updated.Settings.Pen.DiameterMm);
        Assert.Equal(
            1000.0,
            updated.Settings.Motion.FeedRateMmPerMinute);
        Assert.Equal(
            3000.0,
            updated.Settings.Motion.TravelRateMmPerMinute);
        Assert.Equal(
            1000.0,
            updated.Settings.Theta.TangentialSpeedMmPerMinute);

        viewModel.PenWidthText = "0";
        Assert.False(
            viewModel.TryCreatePlanningProfile(
                out _,
                out error));
        Assert.Contains(
            "Pen width",
            error,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Request_validation_uses_typed_native_controls()
    {
        var cmyk = new CmykWorkspaceViewModel();
        cmyk.SelectedScreenChoice =
            cmyk.ScreenChoices.Single(
                choice =>
                    choice.Style ==
                    CmykFixedAngleScreenStyle.Rectilinear);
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
        var settings = request.Settings;
        Assert.Equal(200.0, settings.PageWidthMm);
        Assert.Equal(220.0, settings.PageHeightMm);
        Assert.Equal(3.5, settings.ScreenSpacingMm);
        Assert.Equal(0.8, settings.PenDiameterMm);
        Assert.Equal(900, settings.ResolutionPixels);
        Assert.Equal(42, settings.Seed);
        Assert.False(settings.RowLockedCompensation);
        Assert.Equal(
            CmykWorkspaceMotionMode.FixedAngle,
            settings.MotionMode);
        Assert.Equal(4, settings.CrosshatchLevels);
        Assert.Equal(1.0, settings.DotScale);
        Assert.True(settings.SolidDots);
        Assert.Equal(1, settings.Overdraw);
        Assert.Equal(5000, settings.MaximumMarks);
        Assert.Equal(0.05, settings.PathToleranceMm);
        Assert.Equal(60_000, settings.FieldMaximumCells);
        Assert.Equal(0.18, settings.WaveFrequencyVariation);
        Assert.Equal(2.0, settings.WavePeriodPitches);
        Assert.Equal(0.35, settings.WavePeriodVariation);
        Assert.Equal(1.0, settings.WaveDepthIntensity);
        Assert.Equal(1.0, settings.FidelityDensityGain);
        Assert.True(settings.Image.AutoLevels);
        Assert.Equal(1.0, settings.Image.LevelClipPercent);
        Assert.Equal(1.0, settings.Image.Saturation);
        Assert.Equal(1.0, settings.Image.Contrast);
        Assert.Equal(100.0, settings.Image.BrightnessPercent);
        Assert.Equal(0.98, settings.Image.WhitePaperThreshold);
        Assert.Equal(1.0, settings.Image.Separation.Gcr);
        Assert.Equal(1.0, settings.Image.Separation.Gamma);
        Assert.Equal(1.0, settings.Image.Separation.CyanWeight);
        Assert.Equal(1.0, settings.Image.Separation.MagentaWeight);
        Assert.Equal(1.0, settings.Image.Separation.YellowWeight);
        Assert.Equal(0.8, settings.Image.Separation.BlackWeight);
        Assert.Equal(3.2, settings.Image.Separation.InkLimit);
        Assert.Equal(8, settings.Image.Separation.Iterations);
        Assert.Null(settings.Image.Separation.InkProfile);
        Assert.Equal(0.0, settings.Registration.Cyan.Xmm);
        Assert.Equal(0.0, settings.Registration.Cyan.Ymm);
        Assert.Equal(0.0, settings.Registration.Magenta.Xmm);
        Assert.Equal(0.0, settings.Registration.Magenta.Ymm);
        Assert.Equal(0.0, settings.Registration.Yellow.Xmm);
        Assert.Equal(0.0, settings.Registration.Yellow.Ymm);
        Assert.Equal(0.0, settings.Registration.Black.Xmm);
        Assert.Equal(0.0, settings.Registration.Black.Ymm);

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

        cmyk.ScreenSpacingText = "3.0";
        cmyk.WavePeriodPitchesText = "20";
        Assert.False(
            cmyk.TryCreateRequest(
                @"C:\out\portrait-cmyk.gcode",
                out _,
                out error));
        Assert.Contains(
            "Wave period",
            error,
            StringComparison.Ordinal);

        cmyk.WavePeriodPitchesText = "2.0";
        cmyk.WhitePaperThresholdText = "0.49";
        Assert.False(
            cmyk.TryCreateRequest(
                @"C:\out\portrait-cmyk.gcode",
                out _,
                out error));
        Assert.Contains(
            "White threshold",
            error,
            StringComparison.Ordinal);

        cmyk.WhitePaperThresholdText = "0.975";
        Assert.True(
            cmyk.TryCreateRequest(
                @"C:\out\portrait-cmyk.gcode",
                out request,
                out error),
            error);
        Assert.NotNull(request);
        Assert.Equal(
            0.975,
            request.Settings.Image.WhitePaperThreshold);

        cmyk.GammaText = "0.1";
        Assert.False(
            cmyk.TryCreateRequest(
                @"C:\out\portrait-cmyk.gcode",
                out _,
                out error));
        Assert.Contains(
            "gamma",
            error,
            StringComparison.OrdinalIgnoreCase);

        cmyk.GammaText = "1.0";
        cmyk.AutoLevels = false;
        cmyk.LevelClipPercentText = "not a number";
        Assert.True(
            cmyk.TryCreateRequest(
                @"C:\out\portrait-cmyk.gcode",
                out request,
                out error),
            error);
        Assert.NotNull(request);
        Assert.False(request.Settings.Image.AutoLevels);
        Assert.Equal(
            1.0,
            request.Settings.Image.LevelClipPercent);

        cmyk.BlackOffsetYText = "21";
        Assert.False(
            cmyk.TryCreateRequest(
                @"C:\out\portrait-cmyk.gcode",
                out _,
                out error));
        Assert.Contains(
            "Black pen offset",
            error,
            StringComparison.Ordinal);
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

    [Fact]
    public void Sharpening_and_k_only_controls_map_to_native_options()
    {
        var cmyk = new CmykWorkspaceViewModel();
        Assert.False(cmyk.Sharpen);
        Assert.False(cmyk.KOnlyShadows);
        Assert.Equal("70", cmyk.SharpenAmountPercentText);
        Assert.Equal("1.5", cmyk.SharpenRadiusText);
        Assert.Equal("70", cmyk.KOnlyShadowThresholdPercentText);
        Assert.Equal("12", cmyk.KOnlyColorTolerancePercentText);
        cmyk.SetImage(@"C:\art\portrait.png");
        cmyk.Sharpen = true;
        cmyk.SharpenAmountPercentText = "85";
        cmyk.SharpenRadiusText = "1.2";
        cmyk.KOnlyShadows = true;
        cmyk.KOnlyShadowThresholdPercentText = "68";
        cmyk.KOnlyColorTolerancePercentText = "15";

        Assert.True(
            cmyk.TryCreateRequest(
                @"C:\out\portrait-cmyk.gcode",
                out var request,
                out var error),
            error);
        Assert.NotNull(request);
        var image = request.Settings.Image;
        Assert.True(image.Sharpen);
        Assert.Equal(85.0, image.SharpenAmountPercent);
        Assert.Equal(1.2, image.SharpenRadiusMm);
        Assert.True(image.KOnlyShadows);
        Assert.Equal(
            68.0,
            image.KOnlyShadowThresholdPercent);
        Assert.Equal(
            15.0,
            image.KOnlyColorTolerancePercent);

        var options =
            CmykWorkspaceExportService.CreateImageOptions(
                request.Settings,
                64);
        Assert.Equal(85.0, options.SharpenAmountPercent);
        Assert.Equal(1.2, options.SharpenRadiusMm);
        Assert.True(options.KOnlyShadows);
        Assert.Equal(
            68.0,
            options.KOnlyShadowThresholdPercent);
        Assert.Equal(
            15.0,
            options.KOnlyColorTolerancePercent);
        Assert.Equal(
            request.Settings.PenDiameterMm / 2.0,
            options.KOnlyRadiusMm);

        cmyk.SharpenAmountPercentText = "5";
        Assert.False(
            cmyk.TryCreateRequest(
                @"C:\out\portrait-cmyk.gcode",
                out _,
                out error));
        Assert.Contains(
            "Sharpen amount",
            error,
            StringComparison.Ordinal);
        cmyk.SharpenAmountPercentText = "85";
        cmyk.SharpenRadiusText = "0.1";
        Assert.False(
            cmyk.TryCreateRequest(
                @"C:\out\portrait-cmyk.gcode",
                out _,
                out error));
        Assert.Contains(
            "Sharpen radius",
            error,
            StringComparison.Ordinal);
        cmyk.SharpenRadiusText = "1.2";
        cmyk.KOnlyShadowThresholdPercentText = "96";
        Assert.False(
            cmyk.TryCreateRequest(
                @"C:\out\portrait-cmyk.gcode",
                out _,
                out error));
        Assert.Contains(
            "K-only shadow start",
            error,
            StringComparison.Ordinal);
        cmyk.KOnlyShadowThresholdPercentText = "68";
        cmyk.KOnlyColorTolerancePercentText = "1";
        Assert.False(
            cmyk.TryCreateRequest(
                @"C:\out\portrait-cmyk.gcode",
                out _,
                out error));
        Assert.Contains(
            "K-only color tolerance",
            error,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Export_progress_and_cancel_state_are_command_gated()
    {
        var cmyk = new CmykWorkspaceViewModel();
        cmyk.SetImage(@"C:\art\portrait.png");
        var cancelRaised = 0;
        cmyk.CancelExportRequested +=
            (_, _) => cancelRaised++;

        Assert.False(
            cmyk.CancelExportCommand.CanExecute(null));
        Assert.Equal("Cancel export", cmyk.CancelExportLabel);

        cmyk.SetGenerating("Working");
        Assert.True(cmyk.IsBusy);
        Assert.True(
            cmyk.CancelExportCommand.CanExecute(null));
        Assert.Equal("Starting CMYK export...", cmyk.StatusText);

        cmyk.SetExportProgress(
            new CmykWorkspaceExportProgress(
                "Screening Cyan ink",
                0.3));
        Assert.Equal(0.3, cmyk.ExportProgress);
        Assert.Equal(
            "Screening Cyan ink",
            cmyk.StatusText);

        cmyk.CancelExportCommand.Execute(null);
        Assert.Equal(1, cancelRaised);
        Assert.True(cmyk.IsCancellingExport);
        Assert.False(
            cmyk.CancelExportCommand.CanExecute(null));
        Assert.Equal("Cancelling...", cmyk.CancelExportLabel);
        Assert.Equal(
            "Cancelling CMYK export...",
            cmyk.StatusText);

        cmyk.SetExportProgress(
            new CmykWorkspaceExportProgress(
                "Screening Magenta ink",
                0.4));
        Assert.Equal(0.4, cmyk.ExportProgress);
        Assert.Equal(
            "Cancelling CMYK export...",
            cmyk.StatusText);

        cmyk.SetCancelled(
            "No CMYK programs were published.");
        Assert.False(cmyk.IsBusy);
        Assert.False(cmyk.IsCancellingExport);
        Assert.False(cmyk.HasResult);
        Assert.Equal(0.0, cmyk.ExportProgress);
        Assert.Equal(
            "CMYK generation cancelled.",
            cmyk.StatusText);
        Assert.Equal(
            "No CMYK programs were published.",
            cmyk.ResultSummary);
        Assert.True(cmyk.GenerateCommand.CanExecute(null));
        Assert.False(
            cmyk.CancelExportCommand.CanExecute(null));
    }

    [Fact]
    public void Advanced_controls_map_to_native_settings_and_preview_modes()
    {
        var cmyk = new CmykWorkspaceViewModel();
        var previewEvents =
            new List<CmykPreviewRequestedEventArgs>();
        cmyk.PreviewRequested += (_, args) =>
            previewEvents.Add(args);

        cmyk.SetImage(@"C:\art\portrait.png");
        Assert.True(
            previewEvents.Last().RegenerateGeometry);

        cmyk.SelectedScreenChoice =
            cmyk.ScreenChoices.Single(
                choice =>
                    choice.Style ==
                    CmykFixedAngleScreenStyle.Halftone);
        Assert.True(cmyk.IsDotStyleSelected);
        Assert.True(cmyk.IsHalftoneSelected);
        Assert.True(cmyk.IsOverdrawStyleSelected);
        Assert.True(cmyk.HasAdvancedScreenControls);
        Assert.False(cmyk.IsWaveStyleSelected);
        Assert.False(cmyk.IsFidelityWaveSelected);
        cmyk.CrosshatchLevelsText = "6";
        cmyk.DotScaleText = "1.25";
        cmyk.SolidDots = false;
        cmyk.OverdrawText = "3";
        cmyk.MaximumMarksText = "1234";
        cmyk.PathToleranceText = "0.08";
        cmyk.FieldMaximumCellsText = "12345";
        cmyk.WaveFrequencyVariationPercentText = "20";
        cmyk.WavePeriodPitchesText = "3.5";
        cmyk.WavePeriodVariationPercentText = "75";
        cmyk.WaveDepthIntensityPercentText = "150";
        cmyk.FidelityDensityGainPercentText = "125";
        cmyk.AutoLevels = false;
        cmyk.LevelClipPercentText = "2.5";
        cmyk.SaturationPercentText = "125";
        cmyk.ContrastPercentText = "140";
        cmyk.BrightnessPercentText = "115";
        cmyk.WhitePaperThresholdText = "0.975";
        cmyk.GcrPercentText = "75";
        cmyk.GammaText = "1.35";
        cmyk.CyanWeightPercentText = "110";
        cmyk.MagentaWeightPercentText = "90";
        cmyk.YellowWeightPercentText = "95";
        cmyk.BlackWeightPercentText = "70";
        cmyk.InkLimitText = "2.8";
        cmyk.IterationsText = "6";
        cmyk.CyanOffsetXText = "2.25";
        cmyk.CyanOffsetYText = "-1.5";
        cmyk.MagentaOffsetXText = "-0.75";
        cmyk.MagentaOffsetYText = "0.5";
        cmyk.YellowOffsetXText = "0.1";
        cmyk.YellowOffsetYText = "0.2";
        cmyk.BlackOffsetXText = "-1.25";
        cmyk.BlackOffsetYText = "1.75";

        Assert.True(
            cmyk.TryCreateSettings(
                out var settings,
                out var error),
            error);
        Assert.NotNull(settings);
        Assert.Equal(6, settings.CrosshatchLevels);
        Assert.Equal(1.25, settings.DotScale);
        Assert.False(settings.SolidDots);
        Assert.Equal(3, settings.Overdraw);
        Assert.Equal(1234, settings.MaximumMarks);
        Assert.Equal(0.08, settings.PathToleranceMm);
        Assert.Equal(12345, settings.FieldMaximumCells);
        Assert.Equal(0.20, settings.WaveFrequencyVariation);
        Assert.Equal(3.5, settings.WavePeriodPitches);
        Assert.Equal(0.75, settings.WavePeriodVariation);
        Assert.Equal(1.5, settings.WaveDepthIntensity);
        Assert.Equal(1.25, settings.FidelityDensityGain);
        Assert.False(settings.Image.AutoLevels);
        Assert.Equal(2.5, settings.Image.LevelClipPercent);
        Assert.Equal(1.25, settings.Image.Saturation);
        Assert.Equal(1.40, settings.Image.Contrast);
        Assert.Equal(115.0, settings.Image.BrightnessPercent);
        Assert.Equal(0.975, settings.Image.WhitePaperThreshold);
        Assert.Equal(0.75, settings.Image.Separation.Gcr);
        Assert.Equal(1.35, settings.Image.Separation.Gamma);
        Assert.Equal(1.10, settings.Image.Separation.CyanWeight);
        Assert.Equal(0.90, settings.Image.Separation.MagentaWeight);
        Assert.Equal(0.95, settings.Image.Separation.YellowWeight);
        Assert.Equal(0.70, settings.Image.Separation.BlackWeight);
        Assert.Equal(2.8, settings.Image.Separation.InkLimit);
        Assert.Equal(6, settings.Image.Separation.Iterations);
        Assert.Equal(2.25, settings.Registration.Cyan.Xmm);
        Assert.Equal(-1.5, settings.Registration.Cyan.Ymm);
        Assert.Equal(-0.75, settings.Registration.Magenta.Xmm);
        Assert.Equal(0.5, settings.Registration.Magenta.Ymm);
        Assert.Equal(0.1, settings.Registration.Yellow.Xmm);
        Assert.Equal(0.2, settings.Registration.Yellow.Ymm);
        Assert.Equal(-1.25, settings.Registration.Black.Xmm);
        Assert.Equal(1.75, settings.Registration.Black.Ymm);

        cmyk.SelectedScreenChoice =
            cmyk.ScreenChoices.Single(
                choice =>
                    choice.Style ==
                    CmykFixedAngleScreenStyle.WavesFidelity);
        Assert.True(cmyk.IsWaveStyleSelected);
        Assert.True(cmyk.IsFidelityWaveSelected);
        Assert.True(cmyk.HasAdvancedScreenControls);
        cmyk.SelectedScreenChoice =
            cmyk.ScreenChoices.Single(
                choice =>
                    choice.Style ==
                    CmykFixedAngleScreenStyle.Rectilinear);
        Assert.False(cmyk.IsWaveStyleSelected);
        Assert.False(cmyk.IsFidelityWaveSelected);
        Assert.False(cmyk.HasAdvancedScreenControls);

        previewEvents.Clear();
        cmyk.ShowCyan = false;
        Assert.False(
            previewEvents.Single().RegenerateGeometry);

        cmyk.SetPreviewReady("Preview ready");
        Assert.True(cmyk.ShowScreenedGpuPreview);
        Assert.False(cmyk.ShowImagePreview);
        cmyk.ShowSourceImage = true;
        Assert.True(cmyk.ShowImagePreview);
        Assert.False(cmyk.ShowScreenedGpuPreview);
        Assert.False(cmyk.IsPreviewing);
        Assert.Equal("Preview ready", cmyk.PreviewStatus);
        cmyk.ShowSourceImage = false;
        Assert.False(cmyk.ShowImagePreview);
        Assert.True(cmyk.ShowScreenedGpuPreview);
        Assert.False(cmyk.IsPreviewing);
        Assert.Equal("Preview ready", cmyk.PreviewStatus);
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
            var progress =
                new RecordingProgress<
                    CmykWorkspaceExportProgress>();
            var result = new CmykWorkspaceExportService().Export(
                CreateRequest(
                    directory,
                    CmykWorkspaceMotionMode.SharedRotatingA,
                    CmykFixedAngleScreenStyle.Rectilinear),
                PlannerSettingsProfiles.CreateDefault(""),
                TestContext.Current.CancellationToken,
                progress);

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
            AssertExportProgress(
                progress.Updates,
                sharedRotatingA: true);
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
            var progress =
                new RecordingProgress<
                    CmykWorkspaceExportProgress>();
            var request = CreateRequest(
                directory,
                CmykWorkspaceMotionMode.FixedAngle,
                CmykFixedAngleScreenStyle.WavesFixed);
            request = request with
            {
                Settings = request.Settings with
                {
                    RowLockedCompensation = true
                }
            };
            var result = new CmykWorkspaceExportService().Export(
                request,
                PlannerSettingsProfiles.CreateDefault(
                    Path.Combine(
                        FixturePaths.Directory,
                        "compensation-fixture.json")),
                TestContext.Current.CancellationToken,
                progress);

            Assert.Equal(4, result.ProgramCount);
            Assert.Equal(
                "fixed-bed-angle-per-layer",
                result.AScheduleIdentity);
            var gcode = File.ReadAllText(result.ProgramPaths[0]);
            Assert.Contains(
                "A schedule fixed-bed-angle-per-layer",
                gcode,
                StringComparison.Ordinal);
            Assert.Contains(
                "row-locked projection max",
                gcode,
                StringComparison.Ordinal);
            Assert.Equal(
                CmykFixedAngleScreenStyle.WavesFixed,
                result.ScreenStyle);
            AssertExportProgress(
                progress.Updates,
                sharedRotatingA: false);
            Assert.DoesNotContain(
                progress.Updates,
                update => update.Stage ==
                    "Scheduling shared A trajectory");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Wave_export_without_fiducials_publishes_with_registration_unverified()
    {
        var directory = CreateOutputDirectory();
        try
        {
            var request = CreateRequest(
                directory,
                CmykWorkspaceMotionMode.FixedAngle,
                CmykFixedAngleScreenStyle.WavesColor);
            request = request with
            {
                Settings = request.Settings with
                {
                    RowLockedCompensation = true,
                    RegistrationMarksEnabled = false
                }
            };
            var result = new CmykWorkspaceExportService().Export(
                request,
                PlannerSettingsProfiles.CreateDefault(
                    Path.Combine(
                        FixturePaths.Directory,
                        "compensation-fixture.json")),
                TestContext.Current.CancellationToken);

            Assert.Equal(4, result.ProgramCount);
            Assert.All(
                result.ProgramPaths,
                path => Assert.DoesNotContain(
                    "(registration mark id=",
                    File.ReadAllText(path),
                    StringComparison.Ordinal));
            var manifest = File.ReadAllText(result.ManifestPath);
            Assert.Contains(
                "\"evaluated\": false",
                manifest,
                StringComparison.Ordinal);
            Assert.Contains(
                "\"status\": \"not_evaluated\"",
                manifest,
                StringComparison.Ordinal);
            Assert.Contains(
                "physical registration unverified",
                manifest,
                StringComparison.Ordinal);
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

    [Fact]
    public void Cancellation_during_publication_staging_preserves_existing_files()
    {
        var directory = CreateOutputDirectory();
        try
        {
            var existingFiles =
                new Dictionary<string, string>
                {
                    [Path.Combine(
                        directory,
                        "leaf-cmyk-cyan.gcode")] =
                        "(existing cyan program)",
                    [Path.Combine(
                        directory,
                        "leaf-cmyk-magenta.gcode")] =
                        "(existing magenta program)",
                    [Path.Combine(
                        directory,
                        "leaf-cmyk-yellow.gcode")] =
                        "(existing yellow program)",
                    [Path.Combine(
                        directory,
                        "leaf-cmyk-black.gcode")] =
                        "(existing black program)",
                    [Path.Combine(
                        directory,
                        "leaf-cmyk-set.json")] =
                        "{\"existing\":true}"
                };
            foreach (var pair in existingFiles)
            {
                File.WriteAllText(pair.Key, pair.Value);
            }

            using var cancellation =
                new CancellationTokenSource();
            var progress =
                new RecordingProgress<
                    CmykWorkspaceExportProgress>(
                    update =>
                    {
                        if (update.Stage ==
                            "Publishing Magenta program")
                        {
                            cancellation.Cancel();
                        }
                    });

            Assert.ThrowsAny<OperationCanceledException>(
                () => new CmykWorkspaceExportService().Export(
                    CreateRequest(
                        directory,
                        CmykWorkspaceMotionMode.SharedRotatingA,
                        CmykFixedAngleScreenStyle.Rectilinear),
                    PlannerSettingsProfiles.CreateDefault(""),
                    cancellation.Token,
                    progress));

            Assert.Contains(
                progress.Updates,
                update => update.Stage ==
                    "Publishing Magenta program");
            Assert.Equal(
                existingFiles.Keys.OrderBy(
                    path => path,
                    StringComparer.OrdinalIgnoreCase),
                Directory.EnumerateFileSystemEntries(directory)
                    .OrderBy(
                        path => path,
                        StringComparer.OrdinalIgnoreCase));
            Assert.All(
                existingFiles,
                pair => Assert.Equal(
                    pair.Value,
                    File.ReadAllText(pair.Key)));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Preview_builds_a_colored_scene_and_honors_ink_visibility()
    {
        var settings = CreateSettings(
            CmykWorkspaceMotionMode.SharedRotatingA,
            CmykFixedAngleScreenStyle.Rectilinear);
        var service = new CmykWorkspacePreviewService();
        var snapshot = service.Generate(
            new CmykWorkspacePreviewRequest(
                LeafImagePath,
                settings,
                ResolutionPixels: 64),
            TestContext.Current.CancellationToken);

        Assert.True(snapshot.SharedRotatingA);
        Assert.Equal(64, snapshot.PreviewResolutionPixels);
        Assert.Equal(4, snapshot.Marks.Count);
        Assert.All(
            snapshot.Marks.Values,
            marks => Assert.True(marks.Length > 0));

        var all = service.CreateScene(
            snapshot,
            showCyan: true,
            showMagenta: true,
            showYellow: true,
            showBlack: true,
            inkSimulation: false,
            showPenMotion: false);
        Assert.Equal(
            1 +
            snapshot.Marks.Values.Sum(marks => marks.Length),
            all.Paths.Count);
        Assert.Equal("PAGE", all.Paths[0].Name);
        Assert.Equal(80.0, all.Bounds.MaxX);
        Assert.Equal(80.0, all.Bounds.MaxY);
        Assert.Equal(40.0f, all.GuideCenter.X);
        Assert.Equal(40.0f, all.GuideCenter.Y);
        Assert.Equal(
            40.0 -
                PreviewMachineGeometry.BedBoundaryRadiusMm,
            all.ViewBounds.MinX,
            3);
        Assert.Equal(
            40.0 +
                PreviewMachineGeometry.BedBoundaryRadiusMm,
            all.ViewBounds.MaxX,
            3);

        var cyanOnly = service.CreateScene(
            snapshot,
            showCyan: true,
            showMagenta: false,
            showYellow: false,
            showBlack: false,
            inkSimulation: false,
            showPenMotion: false);
        Assert.Equal(
            1 + snapshot.Marks[CmykChannel.Cyan].Length,
            cyanOnly.Paths.Count);
        Assert.All(
            cyanOnly.Paths.Skip(1),
            path => Assert.StartsWith(
                "c-",
                path.Name,
                StringComparison.Ordinal));
    }

    [Fact]
    public void Preview_subtractive_ink_scene_uses_pen_width_and_optional_motion()
    {
        var settings = CreateSettings(
            CmykWorkspaceMotionMode.SharedRotatingA,
            CmykFixedAngleScreenStyle.Rectilinear) with
        {
            PenDiameterMm = 0.95
        };
        var service = new CmykWorkspacePreviewService();
        var snapshot = service.Generate(
            new CmykWorkspacePreviewRequest(
                LeafImagePath,
                settings,
                ResolutionPixels: 64),
            TestContext.Current.CancellationToken);

        Assert.Equal(0.95, snapshot.PenDiameterMm);
        var simulated = service.CreateScene(
            snapshot,
            showCyan: true,
            showMagenta: true,
            showYellow: true,
            showBlack: true,
            inkSimulation: true,
            showPenMotion: false);

        Assert.Equal("PAPER", simulated.Paths[0].Name);
        Assert.Equal(
            GpuPrimitive.Triangles,
            simulated.Paths[0].Primitive);
        Assert.Equal(720, simulated.Paths[0].Vertices.Length);
        var paperCenterX = snapshot.PageWidthMm / 2.0;
        var paperCenterY = snapshot.PageHeightMm / 2.0;
        Assert.All(
            simulated.Paths[0].Vertices,
            vertex =>
            {
                var dx = vertex.X - paperCenterX;
                var dy = vertex.Y - paperCenterY;
                var distance = Math.Sqrt(
                    (dx * dx) + (dy * dy));
                Assert.True(
                    distance <=
                    PlotterMachineGeometry.DrawAreaRadiusMm +
                    0.01);
            });
        Assert.Contains(
            simulated.Paths[0].Vertices,
            vertex =>
                Math.Abs(
                    Math.Sqrt(
                        Math.Pow(
                            vertex.X - paperCenterX,
                            2.0) +
                        Math.Pow(
                            vertex.Y - paperCenterY,
                            2.0)) -
                    PlotterMachineGeometry.DrawAreaRadiusMm) <
                0.01);
        var inks = simulated.Paths.Skip(1).ToArray();
        Assert.Equal(
            ["INK-C", "INK-M", "INK-Y", "INK-K"],
            inks.Select(path => path.Name));
        Assert.All(
            inks,
            path =>
            {
                Assert.Equal(
                    GpuPrimitive.Triangles,
                    path.Primitive);
                Assert.Equal(
                    GpuBlendMode.Multiply,
                    path.BlendMode);
                Assert.NotEmpty(path.Vertices);
            });
        Assert.Equal(
            174.0f / 255.0f,
            inks[0].Color.Y,
            5);
        Assert.Equal(
            239.0f / 255.0f,
            inks[0].Color.Z,
            5);
        Assert.Equal(
            35.0f / 255.0f,
            inks[3].Color.X,
            5);

        var withMotion = service.CreateScene(
            snapshot,
            showCyan: true,
            showMagenta: true,
            showYellow: true,
            showBlack: true,
            inkSimulation: true,
            showPenMotion: true);
        var motion = withMotion.Paths[^1];
        Assert.Equal("PEN-MOTION", motion.Name);
        Assert.Equal(
            GpuPrimitive.LineList,
            motion.Primitive);
        Assert.Equal(
            GpuBlendMode.Alpha,
            motion.BlendMode);
        Assert.Equal(
            snapshot.Marks.Values
                .SelectMany(marks => marks)
                .Sum(mark => Math.Max(
                    0,
                    mark.Length - 1)) * 2,
            motion.Vertices.Length);
        Assert.True(motion.Color.X > motion.Color.Y);
        Assert.True(motion.Color.X > motion.Color.Z);

        var cyanOnly = service.CreateScene(
            snapshot,
            showCyan: true,
            showMagenta: false,
            showYellow: false,
            showBlack: false,
            inkSimulation: true,
            showPenMotion: true);
        Assert.Equal(
            ["PAPER", "INK-C", "PEN-MOTION"],
            cyanOnly.Paths.Select(path => path.Name));
        Assert.Equal(
            snapshot.Marks[CmykChannel.Cyan]
                .Sum(mark => Math.Max(
                    0,
                    mark.Length - 1)) * 2,
            cyanOnly.Paths[^1].Vertices.Length);
    }

    [Fact]
    public void Preview_scene_preserves_y_up_page_coordinates()
    {
        var settings = CreateSettings(
            CmykWorkspaceMotionMode.SharedRotatingA,
            CmykFixedAngleScreenStyle.Rectilinear);
        var service = new CmykWorkspacePreviewService();
        var snapshot = service.Generate(
            new CmykWorkspacePreviewRequest(
                LeafImagePath,
                settings,
                ResolutionPixels: 64),
            TestContext.Current.CancellationToken);
        var marks = snapshot.Marks[CmykChannel.Cyan];
        var markIndex = Array.FindIndex(
            marks,
            mark => mark.Length >= 2);
        Assert.True(markIndex >= 0);
        var sourceMark = marks[markIndex];

        var scene = service.CreateScene(
            snapshot,
            showCyan: true,
            showMagenta: false,
            showYellow: false,
            showBlack: false,
            inkSimulation: false,
            showPenMotion: false);
        var cyanPath = scene.Paths.Single(
            path => path.Name == $"c-{markIndex}");
        Assert.Equal(sourceMark.Length, cyanPath.Vertices.Length);
        for (var index = 0;
             index < sourceMark.Length;
             index++)
        {
            Assert.Equal(
                (float)sourceMark[index].X,
                cyanPath.Vertices[index].X,
                4);
            Assert.Equal(
                (float)sourceMark[index].Y,
                cyanPath.Vertices[index].Y,
                4);
        }

        var withMotion = service.CreateScene(
            snapshot,
            showCyan: true,
            showMagenta: false,
            showYellow: false,
            showBlack: false,
            inkSimulation: true,
            showPenMotion: true);
        var motion = withMotion.Paths.Single(
            path => path.Name == "PEN-MOTION");
        Assert.Equal(
            (float)sourceMark[0].X,
            motion.Vertices[0].X,
            4);
        Assert.Equal(
            (float)sourceMark[0].Y,
            motion.Vertices[0].Y,
            4);
        Assert.Equal(
            (float)sourceMark[1].X,
            motion.Vertices[1].X,
            4);
        Assert.Equal(
            (float)sourceMark[1].Y,
            motion.Vertices[1].Y,
            4);
    }

    [Fact]
    public void Artwork_placement_scales_clips_and_validates()
    {
        var scaled = CmykArtworkPlacement.TransformMarks(
            [
                [
                    new Point2(30.0, 30.0),
                    new Point2(50.0, 40.0)
                ]
            ],
            pageWidthMm: 80.0,
            pageHeightMm: 80.0,
            PlannerFitMode.Manual,
            artworkScale: 1.5,
            offsetXmm: 0.0,
            offsetYmm: 0.0);

        var mark = Assert.Single(scaled);
        Assert.Equal(25.0, mark[0].X, 8);
        Assert.Equal(25.0, mark[0].Y, 8);
        Assert.Equal(55.0, mark[1].X, 8);
        Assert.Equal(40.0, mark[1].Y, 8);

        var clipped = CmykArtworkPlacement.TransformMarks(
            [
                [
                    new Point2(0.0, 120.0),
                    new Point2(240.0, 120.0)
                ]
            ],
            pageWidthMm: 240.0,
            pageHeightMm: 240.0,
            PlannerFitMode.Manual,
            artworkScale: 2.0,
            offsetXmm: 0.0,
            offsetYmm: 0.0);
        var clippedMark = Assert.Single(clipped);
        var drawableRadius =
            PlotterMachineGeometry.DrawAreaRadiusMm;
        Assert.Equal(
            120.0 - drawableRadius,
            clippedMark[0].X,
            8);
        Assert.Equal(
            120.0 + drawableRadius,
            clippedMark[1].X,
            8);

        var outside = CmykArtworkPlacement.TransformMarks(
            [
                [
                    new Point2(5.0, 5.0),
                    new Point2(20.0, 5.0)
                ]
            ],
            pageWidthMm: 80.0,
            pageHeightMm: 80.0,
            PlannerFitMode.Inside,
            artworkScale: 1.0,
            offsetXmm: 0.0,
            offsetYmm: 250.0);
        Assert.Empty(outside);

        var single = CmykArtworkPlacement.TransformMarks(
            [
                [new Point2(60.0, 60.0)],
                [new Point2(30.0, 30.0)]
            ],
            pageWidthMm: 240.0,
            pageHeightMm: 240.0,
            PlannerFitMode.Manual,
            artworkScale: 2.0,
            offsetXmm: 0.0,
            offsetYmm: 0.0);
        Assert.Single(single);
        Assert.Equal(0.0, single[0][0].X, 8);
        Assert.Equal(0.0, single[0][0].Y, 8);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => CmykArtworkPlacement.Validate(
                PlannerFitMode.Manual,
                artworkScale: 0.05,
                offsetXmm: 0.0,
                offsetYmm: 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CmykArtworkPlacement.Validate(
                PlannerFitMode.Inside,
                artworkScale: 1.0,
                offsetXmm: 1001.0,
                offsetYmm: 0.0));
    }

    [Fact]
    public void Preview_applies_manual_scale_and_placement_only_to_artwork()
    {
        var placed = CreateSettings(
            CmykWorkspaceMotionMode.SharedRotatingA,
            CmykFixedAngleScreenStyle.Rectilinear) with
        {
            ArtworkFitMode = PlannerFitMode.Manual,
            ArtworkScalePercent = 110.0,
            PlacementOffsetXmm = 2.0,
            PlacementOffsetYmm = -1.5
        };
        var service = new CmykWorkspacePreviewService();
        var token = TestContext.Current.CancellationToken;
        var after = service.Generate(
            new CmykWorkspacePreviewRequest(
                LeafImagePath,
                placed,
                ResolutionPixels: 64),
            token);
        const int registrationMarkCount = 8;
        var centreX = placed.PageWidthMm / 2.0;
        var centreY = placed.PageHeightMm / 2.0;
        var prepared =
            CmykImagePreparer.PrepareFile(
                LeafImagePath,
                CmykWorkspaceExportService.CreateImageOptions(
                    placed,
                    placed.ResolutionPixels),
                token);
        var options =
            NativeScreenOptions(placed);
        var cyanScreen =
            CmykFixedAngleGCodeGenerator.ScreenChannel(
                prepared,
                CmykChannel.Cyan,
                options,
                after.ScreenAnglesDegrees[CmykChannel.Cyan],
                placed.PenDiameterMm,
                token);
        var expected =
            CmykArtworkPlacement.TransformMarks(
                cyanScreen.Marks,
                placed.PageWidthMm,
                placed.PageHeightMm,
                placed.ArtworkFitMode,
                placed.ArtworkScalePercent / 100.0,
                placed.PlacementOffsetXmm,
                placed.PlacementOffsetYmm);
        var actual =
            after.Marks[CmykChannel.Cyan]
                .Take(
                    after.Marks[CmykChannel.Cyan].Length -
                    registrationMarkCount)
                .ToArray();
        Assert.Equal(expected.Length, actual.Length);
        for (var markIndex = 0;
             markIndex < expected.Length;
             markIndex++)
        {
            Assert.Equal(
                expected[markIndex].Length,
                actual[markIndex].Length);
            for (var pointIndex = 0;
                 pointIndex < expected[markIndex].Length;
                 pointIndex++)
            {
                Assert.Equal(
                    expected[markIndex][pointIndex].X,
                    actual[markIndex][pointIndex].X,
                    8);
                Assert.Equal(
                    expected[markIndex][pointIndex].Y,
                    actual[markIndex][pointIndex].Y,
                    8);
            }
        }
        var registration = CmykRegistrationGeometry.Crosses(
            placed.PageWidthMm,
            placed.PageHeightMm,
            placed.MarginMm);
        var actualRegistration =
            after.Marks[CmykChannel.Cyan][^registrationMarkCount..];
        Assert.Equal(
            registration
                .Select(cross => cross.Points)
                .ToArray(),
            actualRegistration);
    }

    [Fact]
    public void Manual_scale_keeps_cmyk_screen_pitch_in_paper_millimetres()
    {
        var baseline = CreateSettings(
            CmykWorkspaceMotionMode.FixedAngle,
            CmykFixedAngleScreenStyle.WavesColor) with
        {
            ArtworkFitMode = PlannerFitMode.Manual,
            ArtworkScalePercent = 100.0,
            ScreenSpacingMm = 6.0
        };
        var scaled = baseline with
        {
            ArtworkScalePercent = 200.0
        };
        var service = new CmykWorkspacePreviewService();
        var token = TestContext.Current.CancellationToken;

        var baselinePreview = service.Generate(
            new CmykWorkspacePreviewRequest(
                LeafImagePath,
                baseline,
                ResolutionPixels: 64),
            token);
        var scaledPreview = service.Generate(
            new CmykWorkspacePreviewRequest(
                LeafImagePath,
                scaled,
                ResolutionPixels: 64),
            token);

        var baselineRows =
            baselinePreview.Stats[CmykChannel.Cyan]
                .Rows;
        var scaledRows =
            scaledPreview.Stats[CmykChannel.Cyan]
                .Rows;
        Assert.InRange(
            scaledRows / (double)baselineRows,
            1.8,
            2.2);
    }

    [Fact]
    public void Manual_scale_overflows_source_bounds_then_clips_at_planning_envelope()
    {
        var profile = PlannerSettingsProfiles.CreateProductionDefault(
            Path.Combine(
                RepositoryPaths.Root,
                PlannerSettingsProfiles.DefaultCompensationProfile));
        var settings = CreateSettings(
            CmykWorkspaceMotionMode.FixedAngle,
            CmykFixedAngleScreenStyle.WavesColor) with
        {
            PageWidthMm = 252.0,
            PageHeightMm = 252.0,
            MarginMm = 6.0,
            ScreenSpacingMm = 6.0,
            PenDiameterMm = 0.95,
            ArtworkFitMode = PlannerFitMode.Manual,
            ArtworkScalePercent = 200.0
        };
        var clipRadius =
            PlotterMachineGeometry.DrawAreaRadiusMm -
            1.141625 -
            (settings.PenDiameterMm / 2.0);
        Assert.InRange(
            clipRadius,
            PlotterMachineGeometry.DrawAreaRadiusMm - 2.0,
            PlotterMachineGeometry.DrawAreaRadiusMm);
        var token = TestContext.Current.CancellationToken;
        var service = new CmykWorkspacePreviewService();
        var imagePath = CreateSolidTestImage(
            Color.FromArgb(40, 60, 90));
        var preview = service.Generate(
            new CmykWorkspacePreviewRequest(
                imagePath,
                settings,
                ResolutionPixels: 32,
                BaseProfile: profile),
            token);
        const int registrationMarkCount = 8;
        var centre = settings.PageWidthMm / 2.0;
        var artworkMarkCount = 0;
        foreach (var channel in CmykSetContract.Channels)
        {
            var artwork =
                preview.Marks[channel]
                    .Take(
                        preview.Marks[channel].Length -
                        registrationMarkCount)
                    .SelectMany(mark => mark)
                    .ToArray();
            Assert.True(
                preview.Marks[channel].Length >=
                registrationMarkCount);
            if (artwork.Length == 0)
            {
                continue;
            }
            artworkMarkCount += artwork.Length;
            Assert.All(
                artwork,
                point =>
                {
                    var dx = point.X - centre;
                    var dy = point.Y - centre;
                    Assert.True(
                        Math.Sqrt((dx * dx) + (dy * dy)) <=
                        clipRadius + 0.02);
                });
            Assert.Contains(
                artwork,
                point =>
                {
                    var dx = point.X - centre;
                    var dy = point.Y - centre;
                    return Math.Sqrt((dx * dx) + (dy * dy)) >
                        clipRadius - 0.5;
                });
            Assert.True(artwork.Min(point => point.X) < settings.MarginMm);
            Assert.True(
                artwork.Max(point => point.X) >
                settings.PageWidthMm - settings.MarginMm);
            Assert.True(artwork.Min(point => point.Y) < settings.MarginMm);
            Assert.True(
                artwork.Max(point => point.Y) >
                settings.PageHeightMm - settings.MarginMm);
        }
        Assert.True(artworkMarkCount > 0);

        var outputDirectory = CreateOutputDirectory();
        var exported = new CmykWorkspaceExportService().Export(
            new CmykWorkspaceExportRequest(
                imagePath,
                Path.Combine(outputDirectory, "scaled-cmyk.gcode"),
                settings),
            profile,
            token);
        Assert.Equal(4, exported.ProgramCount);
        Assert.All(
            exported.ProgramPaths,
            path => Assert.True(File.Exists(path)));
        var program = File.ReadAllText(exported.ProgramPaths[0]);
        Assert.Contains(
            "(reach guard 177.800 mm, compensation reserve 1.142 mm, pen radius 0.475 mm, planning radius 176.183 mm)",
            program);
        Assert.Contains(
            "coverage 184.150 mm",
            program);
    }

    [Fact]
    public void Placement_controls_validate_and_map_native_options()
    {
        var viewModel = new CmykWorkspaceViewModel();
        Assert.Equal(
            PlannerFitMode.Inside,
            viewModel.SelectedFitModeChoice.Mode);
        Assert.False(viewModel.IsArtworkScaleEnabled);
        viewModel.SelectedFitModeChoice =
            viewModel.FitModeChoices.Single(
                choice =>
                    choice.Mode == PlannerFitMode.Manual);
        viewModel.ArtworkScalePercentText = "137.5";
        viewModel.PlacementOffsetXText = "12.25";
        viewModel.PlacementOffsetYText = "-8.5";
        Assert.True(viewModel.IsArtworkScaleEnabled);

        Assert.True(
            viewModel.TryCreatePresetSettings(
                out var settings,
                out var error),
            error);
        Assert.NotNull(settings);
        Assert.Equal(PlannerFitMode.Manual, settings.ArtworkFitMode);
        Assert.Equal(137.5, settings.ArtworkScalePercent);
        Assert.Equal(12.25, settings.PlacementOffsetXmm);
        Assert.Equal(-8.5, settings.PlacementOffsetYmm);

        var imageOptions =
            CmykWorkspaceExportService.CreateImageOptions(
                settings,
                resolutionPixels: 64);
        Assert.Equal(PlannerFitMode.Manual, imageOptions.FitMode);
        Assert.Equal(
            1.375,
            imageOptions.ArtworkScale,
            8);
        Assert.Equal(
            settings.Image.SharpenRadiusMm,
            imageOptions.SharpenRadiusMm,
            8);
        Assert.Equal(
            settings.PenDiameterMm / 2.0,
            imageOptions.KOnlyRadiusMm,
            8);

        Assert.Equal(
            1.375,
            CmykArtworkPlacement.EffectiveScale(
                settings.ArtworkFitMode,
                settings.ArtworkScalePercent / 100.0),
            8);
        var fillOptions =
            CmykWorkspaceExportService.CreateImageOptions(
                settings with
                {
                    ArtworkFitMode = PlannerFitMode.Fill
                },
                resolutionPixels: 64);
        Assert.Equal(PlannerFitMode.Fill, fillOptions.FitMode);
        Assert.Equal(
            1.0,
            CmykArtworkPlacement.EffectiveScale(
                fillOptions.FitMode,
                fillOptions.ArtworkScale),
            8);

        viewModel.ArtworkScalePercentText = "5";
        Assert.False(
            viewModel.TryCreatePresetSettings(
                out _,
                out error));
        Assert.Contains(
            "scale",
            error,
            StringComparison.OrdinalIgnoreCase);
        viewModel.ArtworkScalePercentText = "100";
        viewModel.PlacementOffsetXText = "1001";
        Assert.False(
            viewModel.TryCreatePresetSettings(
                out _,
                out error));
        Assert.Contains(
            "offset",
            error,
            StringComparison.OrdinalIgnoreCase);

        viewModel.PlacementOffsetXText = "0";
        viewModel.ArtworkScalePercentText = "not-a-number";
        viewModel.SelectedFitModeChoice =
            viewModel.FitModeChoices.Single(
                choice =>
                    choice.Mode == PlannerFitMode.Inside);
        Assert.False(viewModel.IsArtworkScaleEnabled);
        Assert.True(
            viewModel.TryCreatePresetSettings(
                out var automaticSettings,
                out error),
            error);
        Assert.NotNull(automaticSettings);
        Assert.Equal(100.0, automaticSettings.ArtworkScalePercent);
    }

    [Fact]
    public void Measured_ink_profile_drives_separation_and_subtractive_colors()
    {
        var profile = CmykInkProfileService.Load(
            Path.Combine(
                FixturePaths.Directory,
                "cmyk-ink-profile.json"));
        var baseline = CreateSettings(
            CmykWorkspaceMotionMode.SharedRotatingA,
            CmykFixedAngleScreenStyle.Rectilinear) with
        {
            PenDiameterMm = 0.95
        };
        var settings = baseline with
        {
            Image = baseline.Image with
            {
                Separation =
                    baseline.Image.Separation with
                    {
                        InkProfile = profile
                    }
            }
        };

        var options =
            CmykWorkspaceExportService.CreateImageOptions(
                settings,
                64);
        var exportedTransmittances =
            options.Separation.Transmittances;
        Assert.NotNull(exportedTransmittances);
        Assert.Equal(
            profile.ToTransmittances()[
                CmykChannel.Cyan],
            exportedTransmittances[
                CmykChannel.Cyan]);

        var service = new CmykWorkspacePreviewService();
        var snapshot = service.Generate(
            new CmykWorkspacePreviewRequest(
                LeafImagePath,
                settings,
                ResolutionPixels: 64),
            TestContext.Current.CancellationToken);
        var previewTransmittances =
            snapshot.InkTransmittances;
        Assert.NotNull(previewTransmittances);
        Assert.Equal(
            profile.ToTransmittances()[
                CmykChannel.Magenta],
            previewTransmittances[
                CmykChannel.Magenta]);

        var scene = service.CreateScene(
            snapshot,
            showCyan: true,
            showMagenta: true,
            showYellow: true,
            showBlack: true,
            inkSimulation: true,
            showPenMotion: false);
        var cyan = scene.Paths.Single(
            path => path.Name == "INK-C");
        var cyanProfile = Assert.IsType<
            CmykWorkspaceInkTransmittance>(
            profile.Cyan);
        Assert.Equal(
            (float)cyanProfile.Red,
            cyan.Color.X,
            5);
        Assert.Equal(
            (float)cyanProfile.Green,
            cyan.Color.Y,
            5);
        Assert.Equal(
            (float)cyanProfile.Blue,
            cyan.Color.Z,
            5);

        var directory = CreateOutputDirectory();
        try
        {
            var result =
                new CmykWorkspaceExportService().Export(
                    new CmykWorkspaceExportRequest(
                        LeafImagePath,
                        Path.Combine(
                            directory,
                            "measured-cmyk.gcode"),
                        settings),
                    PlannerSettingsProfiles.CreateDefault(""),
                    TestContext.Current.CancellationToken);
            var manifest =
                File.ReadAllText(result.ManifestPath);
            Assert.Contains(
                "\"inkProfile\"",
                manifest,
                StringComparison.Ordinal);
            Assert.Contains(
                "\"name\": \"cmyk-ink-profile.json\"",
                manifest,
                StringComparison.Ordinal);
            Assert.Contains(
                "\"c\": [",
                manifest,
                StringComparison.Ordinal);
            Assert.Contains(
                "0.12",
                manifest,
                StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(
                directory,
                recursive: true);
        }
    }

    [Fact]
    public void Ink_ribbons_use_the_configured_physical_pen_width()
    {
        var vertices =
            InkStrokeGeometry.CreateTriangleRibbons(
                [
                    [
                        new Point2(0.0, 0.0),
                        new Point2(10.0, 0.0)
                    ]
                ],
                halfWidth: 0.475f);

        Assert.Equal(6, vertices.Length);
        Assert.Equal(
            -0.475f,
            vertices.Min(vertex => vertex.Y),
            5);
        Assert.Equal(
            0.475f,
            vertices.Max(vertex => vertex.Y),
            5);
    }

    [Fact]
    public void Preview_applies_per_ink_offsets_to_marks_and_registration()
    {
        var baseline = CreateSettings(
            CmykWorkspaceMotionMode.SharedRotatingA,
            CmykFixedAngleScreenStyle.Rectilinear);
        var shifted = baseline with
        {
            Registration = TestRegistrationSettings()
        };
        var service = new CmykWorkspacePreviewService();
        var token = TestContext.Current.CancellationToken;
        var unshifted = service.Generate(
            new CmykWorkspacePreviewRequest(
                LeafImagePath,
                baseline,
                ResolutionPixels: 64),
            token);
        var moved = service.Generate(
            new CmykWorkspacePreviewRequest(
                LeafImagePath,
                shifted,
                ResolutionPixels: 64),
            token);
        var offsets = new Dictionary<CmykChannel, (double X, double Y)>
        {
            [CmykChannel.Cyan] = (2.25, -1.5),
            [CmykChannel.Magenta] = (-0.75, 0.5),
            [CmykChannel.Yellow] = (0.1, 0.2),
            [CmykChannel.Black] = (-1.25, 1.75)
        };

        foreach (var channel in CmykSetContract.Channels)
        {
            var before = unshifted.Marks[channel];
            var after = moved.Marks[channel];
            Assert.Equal(before.Length, after.Length);
            var (dx, dy) = offsets[channel];
            for (var markIndex = 0;
                 markIndex < before.Length;
                 markIndex++)
            {
                Assert.Equal(
                    before[markIndex].Length,
                    after[markIndex].Length);
                for (var pointIndex = 0;
                     pointIndex < before[markIndex].Length;
                     pointIndex++)
                {
                    Assert.Equal(
                        before[markIndex][pointIndex].X + dx,
                        after[markIndex][pointIndex].X,
                        9);
                    Assert.Equal(
                        before[markIndex][pointIndex].Y + dy,
                        after[markIndex][pointIndex].Y,
                        9);
                }
            }
        }
    }

    [Fact]
    public void Preview_rejects_a_screen_below_its_spacing_floor()
    {
        var settings = CreateSettings(
            CmykWorkspaceMotionMode.SharedRotatingA,
            CmykFixedAngleScreenStyle.Rectilinear) with
        {
            ScreenSpacingMm = 0.5
        };

        var exception =
            Assert.Throws<NotSupportedException>(
                () => new CmykWorkspacePreviewService().Generate(
                    new CmykWorkspacePreviewRequest(
                        LeafImagePath,
                        settings),
                    TestContext.Current.CancellationToken));

        Assert.Contains(
            "Live vector preview",
            exception.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Color_match_preview_uses_its_calibrated_mark_budget()
    {
        var settings = CreateSettings(
            CmykWorkspaceMotionMode.FixedAngle,
            CmykFixedAngleScreenStyle.WavesColor);

        var snapshot =
            new CmykWorkspacePreviewService().Generate(
                new CmykWorkspacePreviewRequest(
                    LeafImagePath,
                    settings,
                    ResolutionPixels: 64),
                TestContext.Current.CancellationToken);

        Assert.Equal(
            CmykWorkspacePreviewService
                .MaximumColorMatchPreviewMarks,
            snapshot.PreviewMarkCap);
    }

    [Fact]
    public void Registration_fiducials_toggle_removes_only_the_four_corner_crosses()
    {
        var enabledSettings = CreateSettings(
            CmykWorkspaceMotionMode.FixedAngle,
            CmykFixedAngleScreenStyle.WavesColor);
        var service = new CmykWorkspacePreviewService();
        var request = new CmykWorkspacePreviewRequest(
            LeafImagePath,
            enabledSettings,
            ResolutionPixels: 64);
        var enabled = service.Generate(
            request,
            TestContext.Current.CancellationToken);
        var disabled = service.Generate(
            request with
            {
                Settings = enabledSettings with
                {
                    RegistrationMarksEnabled = false
                }
            },
            TestContext.Current.CancellationToken);

        var enabledMarks =
            enabled.Marks.Values.Sum(marks => marks.Length);
        var disabledMarks =
            disabled.Marks.Values.Sum(marks => marks.Length);
        Assert.Equal(32, enabledMarks - disabledMarks);
        Assert.All(
            disabled.Stats,
            pair => Assert.Equal(
                enabled.Stats[pair.Key].Marks,
                pair.Value.Marks));
    }

    [Fact]
    public void Fixed_wave_preview_matches_native_screen_geometry()
    {
        var settings = CreateSettings(
            CmykWorkspaceMotionMode.FixedAngle,
            CmykFixedAngleScreenStyle.WavesFidelity) with
        {
            Seed = 17,
            DotScale = 0.8,
            MaximumMarks = 4321,
            PathToleranceMm = 0.08,
            WaveFrequencyVariation = 0.25,
            WavePeriodPitches = 2.5,
            WavePeriodVariation = 0.5,
            WaveDepthIntensity = 0.8,
            FidelityDensityGain = 1.25,
            Image = TestImageSettings()
        };
        var token = TestContext.Current.CancellationToken;
        var snapshot = new CmykWorkspacePreviewService().Generate(
            new CmykWorkspacePreviewRequest(
                LeafImagePath,
                settings,
                ResolutionPixels: settings.ResolutionPixels),
            token);
        var expectedAngles = new Dictionary<CmykChannel, double>
        {
            [CmykChannel.Cyan] = 45.0,
            [CmykChannel.Magenta] = 67.5,
            [CmykChannel.Yellow] = 22.5,
            [CmykChannel.Black] = 0.0
        };
        Assert.False(snapshot.SharedRotatingA);
        Assert.Equal(
            CmykWorkspacePreviewService.MaximumPreviewMarks,
            snapshot.PreviewMarkCap);
        Assert.False(snapshot.MarkCapApplied);
        Assert.Equal(4, snapshot.ScreenAnglesDegrees.Count);
        foreach (var channel in CmykSetContract.Channels)
        {
            Assert.Equal(
                expectedAngles[channel],
                snapshot.ScreenAnglesDegrees[channel]);
        }

        var prepared = CmykImagePreparer.PrepareFile(
            LeafImagePath,
            NativeImageOptions(
                settings,
                snapshot.PreviewResolutionPixels),
            token);
        var nativeOptions = NativeScreenOptions(settings);
        var registration =
            CmykRegistrationGeometry.Crosses(
                settings.PageWidthMm,
                settings.PageHeightMm,
                settings.MarginMm);
        foreach (var channel in CmykSetContract.Channels)
        {
            var expected =
                CmykFixedAngleGCodeGenerator.ScreenChannel(
                    prepared,
                    channel,
                    nativeOptions,
                    expectedAngles[channel],
                    settings.PenDiameterMm,
                    token).Marks;
            var actual = snapshot.Marks[channel];
            Assert.Equal(
                expected.Count + registration.Count,
                actual.Length);
            for (var index = 0;
                 index < expected.Count;
                 index++)
            {
                Assert.Equal(expected[index].Length, actual[index].Length);
                for (var pointIndex = 0;
                     pointIndex < expected[index].Length;
                     pointIndex++)
                {
                    Assert.Equal(
                        expected[index][pointIndex].X,
                        actual[index][pointIndex].X,
                        9);
                    Assert.Equal(
                        expected[index][pointIndex].Y,
                        actual[index][pointIndex].Y,
                        9);
                }
            }
            for (var index = 0;
                 index < registration.Count;
                 index++)
            {
                Assert.Equal(
                    registration[index].Points,
                    actual[expected.Count + index]);
            }
        }
    }

    [Fact]
    public void Fixed_wave_export_uses_exposed_screen_controls()
    {
        var directory = CreateOutputDirectory();
        try
        {
            var settings = CreateSettings(
                CmykWorkspaceMotionMode.FixedAngle,
                CmykFixedAngleScreenStyle.WavesFidelity) with
            {
                Seed = 17,
                DotScale = 0.8,
                MaximumMarks = 4321,
                PathToleranceMm = 0.08,
                WaveFrequencyVariation = 0.25,
                WavePeriodPitches = 2.5,
                WavePeriodVariation = 0.5,
                WaveDepthIntensity = 0.8,
                FidelityDensityGain = 1.25,
                Image = TestImageSettings(),
                Registration = TestRegistrationSettings()
            };
            var token = TestContext.Current.CancellationToken;
            var result = new CmykWorkspaceExportService().Export(
                new CmykWorkspaceExportRequest(
                    LeafImagePath,
                    Path.Combine(directory, "wave-cmyk.gcode"),
                    settings),
                PlannerSettingsProfiles.CreateDefault(""),
                token);
            var prepared = CmykImagePreparer.PrepareFile(
                LeafImagePath,
                NativeImageOptions(
                    settings,
                    settings.ResolutionPixels),
                token);
            var nativeOptions = NativeScreenOptions(settings);
            var angles = new Dictionary<CmykChannel, double>
            {
                [CmykChannel.Cyan] = 45.0,
                [CmykChannel.Magenta] = 67.5,
                [CmykChannel.Yellow] = 22.5,
                [CmykChannel.Black] = 0.0
            };
            var expectedMarks = CmykSetContract.Channels.Sum(
                channel =>
                    CmykFixedAngleGCodeGenerator.ScreenChannel(
                        prepared,
                        channel,
                        nativeOptions,
                        angles[channel],
                        settings.PenDiameterMm,
                        token).Stats.Marks);

            Assert.Equal(expectedMarks, result.TotalMarks);
            Assert.Contains(
                "offset=2.25,-1.5 mm",
                string.Join(
                    "\n",
                    result.ProgramPaths.Select(
                        File.ReadAllText)),
                StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Shared_a_export_uses_exposed_screen_controls()
    {
        var directory = CreateOutputDirectory();
        try
        {
            var settings = CreateSettings(
                CmykWorkspaceMotionMode.SharedRotatingA,
                CmykFixedAngleScreenStyle.Crosshatch) with
            {
                Seed = 23,
                CrosshatchLevels = 5,
                MaximumMarks = 2345,
                Registration = TestRegistrationSettings()
            };
            var token = TestContext.Current.CancellationToken;
            var result = new CmykWorkspaceExportService().Export(
                new CmykWorkspaceExportRequest(
                    LeafImagePath,
                    Path.Combine(directory, "hatch-cmyk.gcode"),
                    settings),
                PlannerSettingsProfiles.CreateDefault(""),
                token);
            var prepared = CmykImagePreparer.PrepareFile(
                LeafImagePath,
                NativeImageOptions(
                    settings,
                    settings.ResolutionPixels),
                token);
            var nativeOptions = NativeScreenOptions(settings);
            var angles = CmykScreenAngles.ResolveShared(
                null,
                settings.ScreenStyle);
            var expectedMarks = CmykSetContract.Channels.Sum(
                channel =>
                    CmykFixedAngleGCodeGenerator.ScreenChannel(
                        prepared,
                        channel,
                        nativeOptions,
                        angles[channel],
                        settings.PenDiameterMm,
                        token).Stats.Marks);

            Assert.Equal(expectedMarks, result.TotalMarks);
            Assert.Contains(
                "offset=2.25,-1.5 mm",
                string.Join(
                    "\n",
                    result.ProgramPaths.Select(
                        File.ReadAllText)),
                StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Shared_a_export_applies_workspace_artwork_placement()
    {
        var directory = CreateOutputDirectory();
        try
        {
            var baseline = CreateSettings(
                CmykWorkspaceMotionMode.SharedRotatingA,
                CmykFixedAngleScreenStyle.Rectilinear);
            var placed = baseline with
            {
                ArtworkFitMode = PlannerFitMode.Manual,
                ArtworkScalePercent = 105.0,
                PlacementOffsetXmm = 1.0,
                PlacementOffsetYmm = -1.0
            };
            var token = TestContext.Current.CancellationToken;
            var service = new CmykWorkspaceExportService();
            var before = service.Export(
                new CmykWorkspaceExportRequest(
                    LeafImagePath,
                    Path.Combine(
                        directory,
                        "before.gcode"),
                    baseline),
                PlannerSettingsProfiles.CreateDefault(""),
                token);
            var after = service.Export(
                new CmykWorkspaceExportRequest(
                    LeafImagePath,
                    Path.Combine(
                        directory,
                        "after.gcode"),
                    placed),
                PlannerSettingsProfiles.CreateDefault(""),
                token);

            Assert.Equal(4, before.ProgramPaths.Count);
            Assert.Equal(4, after.ProgramPaths.Count);
            for (var index = 0;
                 index < before.ProgramPaths.Count;
                 index++)
            {
                Assert.NotEqual(
                    File.ReadAllText(before.ProgramPaths[index]),
                    File.ReadAllText(after.ProgramPaths[index]));
            }
            static string RegistrationLine(string path)
            {
                return File.ReadAllLines(path)
                    .First(
                        line => line.StartsWith(
                            "(registration mark id=CORNER-NW arm=horizontal",
                            StringComparison.Ordinal));
            }
            Assert.Equal(
                RegistrationLine(before.ProgramPaths[0]),
                RegistrationLine(after.ProgramPaths[0]));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Preview_cancellation_stops_before_screening()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var settings = CreateSettings(
            CmykWorkspaceMotionMode.SharedRotatingA,
            CmykFixedAngleScreenStyle.Rectilinear);

        Assert.ThrowsAny<OperationCanceledException>(
            () => new CmykWorkspacePreviewService().Generate(
                new CmykWorkspacePreviewRequest(
                    LeafImagePath,
                    settings),
                cancellation.Token));
    }

    [Fact]
    public void Preview_enforces_its_mark_cap_for_native_styles_without_one()
    {
        var settings = CreateSettings(
            CmykWorkspaceMotionMode.SharedRotatingA,
            CmykFixedAngleScreenStyle.Crosshatch) with
        {
            ScreenSpacingMm = 3.0,
            CrosshatchLevels = 8
        };
        var token = TestContext.Current.CancellationToken;
        var prepared = CmykImagePreparer.PrepareFile(
            LeafImagePath,
            NativeImageOptions(
                settings,
                settings.ResolutionPixels),
            token);
        var result = CmykScreenPreviewGenerator.Generate(
            prepared,
            NativeScreenOptions(settings) with
            {
                MaximumMarks = 1
            },
            settings.PenDiameterMm,
            true,
            token);

        Assert.True(result.MarkCapApplied);
        Assert.All(
            result.Stats.Values,
            stats => Assert.InRange(stats.Marks, 0, 1));
        Assert.All(
            result.Marks.Values,
            marks => Assert.InRange(
                marks.Length,
                8,
                9));
    }

    private static void AssertExportProgress(
        IReadOnlyList<CmykWorkspaceExportProgress> updates,
        bool sharedRotatingA)
    {
        Assert.NotEmpty(updates);
        Assert.Equal(
            "Validating CMYK export settings",
            updates[0].Stage);
        Assert.All(
            updates,
            update => Assert.InRange(
                update.Fraction,
                0.0,
                1.0));
        for (var index = 1;
             index < updates.Count;
             index++)
        {
            Assert.True(
                updates[index].Fraction >=
                    updates[index - 1].Fraction,
                $"Progress moved backward from '{updates[index - 1].Stage}' ({updates[index - 1].Fraction}) to '{updates[index].Stage}' ({updates[index].Fraction}).");
        }
        Assert.Equal(1.0, updates[^1].Fraction);
        Assert.Equal(
            "CMYK set published",
            updates[^1].Stage);

        var expectedStages =
            new List<string>
            {
                "Validating CMYK export settings",
                "Preparing tones and CMYK separation"
            };
        if (sharedRotatingA)
        {
            expectedStages.AddRange(
            [
                "Screening Cyan ink",
                "Screening Magenta ink",
                "Screening Yellow ink",
                "Screening Black ink"
            ]);
            expectedStages.Add(
                "Scheduling shared A trajectory");
            expectedStages.AddRange(
            [
                "Planning Cyan program",
                "Planning Magenta program",
                "Planning Yellow program",
                "Planning Black program"
            ]);
        }
        else
        {
            foreach (var ink in new[]
                     {
                         "Cyan",
                         "Magenta",
                         "Yellow",
                         "Black"
                     })
            {
                expectedStages.Add(
                    $"Screening {ink} ink");
                expectedStages.Add(
                    $"Planning {ink} program");
            }
        }
        expectedStages.AddRange(
        [
            "Auditing generated CMYK set",
            "CMYK programs generated",
            "Auditing CMYK set for publication",
            "Publishing Cyan program",
            "Publishing Magenta program",
            "Publishing Yellow program",
            "Publishing Black program",
            "Publishing CMYK set manifest",
            "Committing CMYK set",
            "CMYK set published"
        ]);

        var searchFrom = 0;
        foreach (var expected in expectedStages)
        {
            var index = -1;
            for (var candidate = searchFrom;
                 candidate < updates.Count;
                 candidate++)
            {
                if (updates[candidate].Stage == expected)
                {
                    index = candidate;
                    break;
                }
            }
            Assert.True(
                index >= searchFrom,
                $"Expected progress stage '{expected}' in order after index {searchFrom - 1}.");
            searchFrom = index + 1;
        }
    }

    private sealed class RecordingProgress<T> : IProgress<T>
    {
        private readonly Action<T>? _onReport;
        private readonly List<T> _updates = [];

        public RecordingProgress(
            Action<T>? onReport = null)
        {
            _onReport = onReport;
        }

        public IReadOnlyList<T> Updates => _updates;

        public void Report(T value)
        {
            _updates.Add(value);
            _onReport?.Invoke(value);
        }
    }

    private static CmykWorkspaceExportRequest CreateRequest(
        string directory,
        CmykWorkspaceMotionMode motionMode,
        CmykFixedAngleScreenStyle screenStyle)
    {
        return new CmykWorkspaceExportRequest(
            LeafImagePath,
            Path.Combine(directory, "leaf-cmyk.gcode"),
            CreateSettings(motionMode, screenStyle));
    }

    private static CmykWorkspaceSettings CreateSettings(
        CmykWorkspaceMotionMode motionMode,
        CmykFixedAngleScreenStyle screenStyle)
    {
        return new CmykWorkspaceSettings(
            motionMode,
            screenStyle,
            PageWidthMm: 80.0,
            PageHeightMm: 80.0,
            MarginMm: 6.0,
            ScreenSpacingMm: 6.0,
            PenDiameterMm: 0.8,
            ResolutionPixels: 64,
            Seed: 0,
            RowLockedCompensation: false,
            CrosshatchLevels: 4,
            DotScale: 1.0,
            SolidDots: true,
            Overdraw: 1,
            MaximumMarks: 5000,
            PathToleranceMm: 0.05,
            FieldMaximumCells: 60_000,
            WaveFrequencyVariation: 0.18,
            WavePeriodPitches: 2.0,
            WavePeriodVariation: 0.35,
            WaveDepthIntensity: 1.0,
            FidelityDensityGain: 1.0);
    }

    private static CmykFixedAngleGCodeOptions NativeScreenOptions(
        CmykWorkspaceSettings settings)
    {
        var scale =
            CmykArtworkPlacement.EffectiveScale(
                settings.ArtworkFitMode,
                settings.ArtworkScalePercent / 100.0);
        return new CmykFixedAngleGCodeOptions
        {
            PageWidthMm = settings.PageWidthMm,
            PageHeightMm = settings.PageHeightMm,
            MarginMm = settings.MarginMm,
            ArtworkFitMode = settings.ArtworkFitMode,
            ArtworkScale = settings.ArtworkScalePercent / 100.0,
            PlacementOffsetXmm = settings.PlacementOffsetXmm,
            PlacementOffsetYmm = settings.PlacementOffsetYmm,
            ScreenSpacingMm =
                settings.ScreenSpacingMm / scale,
            ScreenStyle = settings.ScreenStyle,
            CrosshatchLevels = settings.CrosshatchLevels,
            DotScale = settings.DotScale,
            SolidDots = settings.SolidDots,
            Overdraw = settings.Overdraw,
            MaximumMarks = settings.MaximumMarks,
            Seed = settings.Seed,
            FieldMaximumCells = settings.FieldMaximumCells,
            PathToleranceMm = settings.PathToleranceMm,
            WaveFrequencyVariation =
                settings.WaveFrequencyVariation,
            WavePeriodPitches = settings.WavePeriodPitches,
            WavePeriodVariation =
                settings.WavePeriodVariation,
            WaveDepthIntensity = settings.WaveDepthIntensity,
            FidelityDensityGain =
                settings.FidelityDensityGain,
            RespectPaperMask = true
        };
    }

    private static CmykWorkspaceImageSettings TestImageSettings()
    {
        return new CmykWorkspaceImageSettings
        {
            AutoLevels = true,
            LevelClipPercent = 2.0,
            Saturation = 1.15,
            Contrast = 1.35,
            BrightnessPercent = 112.0,
            Separation = new CmykWorkspaceSeparationSettings
            {
                Gcr = 0.65,
                Gamma = 1.25,
                CyanWeight = 1.05,
                MagentaWeight = 0.95,
                YellowWeight = 0.90,
                BlackWeight = 0.75,
                InkLimit = 2.9,
                Iterations = 6
            }
        };
    }

    private static CmykWorkspaceRegistrationSettings
        TestRegistrationSettings()
    {
        return new CmykWorkspaceRegistrationSettings
        {
            Cyan = new CmykWorkspacePenOffset(2.25, -1.5),
            Magenta = new CmykWorkspacePenOffset(-0.75, 0.5),
            Yellow = new CmykWorkspacePenOffset(0.1, 0.2),
            Black = new CmykWorkspacePenOffset(-1.25, 1.75)
        };
    }

    private static CmykImagePreparationOptions NativeImageOptions(
        CmykWorkspaceSettings settings,
        int resolutionPixels)
    {
        var image = settings.Image;
        var separation = image.Separation;
        return new CmykImagePreparationOptions
        {
            PageWidthMm = settings.PageWidthMm,
            PageHeightMm = settings.PageHeightMm,
            MarginMm = settings.MarginMm,
            ResolutionPixels = resolutionPixels,
            AutoLevels = image.AutoLevels,
            LevelClipPercent = image.LevelClipPercent,
            Saturation = image.Saturation,
            Contrast = image.Contrast,
            BrightnessPercent = image.BrightnessPercent,
            WhitePaperThreshold = image.WhitePaperThreshold,
            Separation = new CmykSeparationOptions
            {
                Gcr = separation.Gcr,
                Gamma = separation.Gamma,
                Weights = new Dictionary<CmykChannel, double>
                {
                    [CmykChannel.Cyan] =
                        separation.CyanWeight,
                    [CmykChannel.Magenta] =
                        separation.MagentaWeight,
                    [CmykChannel.Yellow] =
                        separation.YellowWeight,
                    [CmykChannel.Black] =
                        separation.BlackWeight
                },
                InkLimit = separation.InkLimit,
                Iterations = separation.Iterations
            }
        };
    }

    private static string LeafImagePath =>
        Path.Combine(
            RepositoryPaths.Root,
            "motifs",
            "nature-drawn",
            "001-leaf-1.png");

    private static string CreateSolidTestImage(Color color)
    {
        var path = Path.Combine(
            CreateOutputDirectory(),
            "solid-cmyk-test.png");
        using var bitmap = new Bitmap(
            32,
            32,
            PixelFormat.Format24bppRgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(color);
        bitmap.Save(path, ImageFormat.Png);
        return path;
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
