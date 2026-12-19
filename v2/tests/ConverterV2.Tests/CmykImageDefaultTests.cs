using System.IO;
using ConverterV2.Host.Services;
using ConverterV2.Host.ViewModels;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class CmykImageDefaultTests
{
    [Fact]
    public void Image_defaults_round_trip_through_the_adjacent_sidecar()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var sourcePath = Path.Combine(directory, "portrait.png");
            var copiedPath = Path.Combine(directory, "renamed.png");
            var otherPath = Path.Combine(directory, "other.png");
            File.WriteAllBytes(sourcePath, [1, 2, 3]);
            File.WriteAllBytes(copiedPath, [1, 2, 3]);
            File.WriteAllBytes(otherPath, [1, 2, 3]);
            var settings = CreateSettings();
            var preset = new CmykWorkspacePreset(
                "Portrait",
                settings);

            CmykImageDefaultService.SaveForImage(
                preset,
                sourcePath);
            var matched =
                CmykImageDefaultService.FindForImage(sourcePath);
            var copied =
                CmykImageDefaultService.FindForImage(copiedPath);
            var other =
                CmykImageDefaultService.FindForImage(otherPath);

            Assert.Equal(
                sourcePath +
                CmykWorkspacePresetService.FileExtension,
                CmykImageDefaultService.SidecarPath(sourcePath));
            Assert.True(
                File.Exists(
                    CmykImageDefaultService.SidecarPath(sourcePath)));
            Assert.NotNull(matched);
            Assert.Equal(settings, matched.Settings);
            Assert.Null(copied);
            Assert.Null(other);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void SetImage_applies_defaults_before_one_preview_request()
    {
        var viewModel = new CmykWorkspaceViewModel();
        var previewEvents =
            new List<CmykPreviewRequestedEventArgs>();
        viewModel.PreviewRequested += (_, args) =>
            previewEvents.Add(args);
        var preset = new CmykWorkspacePreset(
            GoldenSunsetName,
            CreateSettings());

        viewModel.SetImage(
            @"C:\art\Golden Sunset Winter Family Selfie.png",
            preset);

        Assert.Equal(
            CmykFixedAngleScreenStyle.WavesColor,
            viewModel.SelectedScreenChoice.Style);
        Assert.Equal("2.6", viewModel.ScreenSpacingText);
        Assert.Equal("1.8", viewModel.DotScaleText);
        Assert.Equal("100", viewModel.WavePeriodVariationPercentText);
        Assert.Equal("195", viewModel.ArtworkScalePercentText);
        Assert.Equal(
            PlannerFitMode.Manual,
            viewModel.SelectedFitModeChoice.Mode);
        Assert.True(viewModel.RowLockedCompensation);
        Assert.False(viewModel.RegistrationMarksEnabled);
        Assert.Contains(
            $"Applied saved defaults '{GoldenSunsetName}'",
            viewModel.StatusText,
            StringComparison.Ordinal);
        var preview = Assert.Single(previewEvents);
        Assert.True(preview.RegenerateGeometry);
    }

    [Fact]
    public void Image_default_save_requires_an_image_and_idle_workspace()
    {
        var viewModel = new CmykWorkspaceViewModel();
        var requests = 0;
        viewModel.SaveImageDefaultsRequested += (_, _) => requests++;

        Assert.False(
            viewModel.SaveImageDefaultsCommand.CanExecute(null));

        viewModel.SetImage(@"C:\art\portrait.png");
        Assert.True(
            viewModel.SaveImageDefaultsCommand.CanExecute(null));
        viewModel.SaveImageDefaultsCommand.Execute(null);
        Assert.Equal(1, requests);

        viewModel.SetGenerating("Working");
        Assert.False(
            viewModel.SaveImageDefaultsCommand.CanExecute(null));
        viewModel.SetFailure("Stopped");
        Assert.True(
            viewModel.SaveImageDefaultsCommand.CanExecute(null));
    }

    [Fact]
    public void Image_default_diagnostic_does_not_block_the_selected_image()
    {
        var viewModel = new CmykWorkspaceViewModel();
        var previewEvents =
            new List<CmykPreviewRequestedEventArgs>();
        viewModel.PreviewRequested += (_, args) =>
            previewEvents.Add(args);
        const string diagnostic =
            "Saved defaults for this image could not be loaded: malformed sidecar";

        viewModel.SetImage(
            @"C:\art\portrait.png",
            imageDefaults: null,
            imageDefaultsDiagnostic: diagnostic);

        Assert.True(viewModel.HasImage);
        Assert.Equal(diagnostic, viewModel.StatusText);
        Assert.False(viewModel.HasScreenedPreview);
        var preview = Assert.Single(previewEvents);
        Assert.True(preview.RegenerateGeometry);
    }

    private const string GoldenSunsetName =
        "Golden Sunset Winter Family Selfie";

    private static CmykWorkspaceSettings CreateSettings()
    {
        return new CmykWorkspaceSettings(
            CmykWorkspaceMotionMode.FixedAngle,
            CmykFixedAngleScreenStyle.WavesColor,
            PageWidthMm: 200.0,
            PageHeightMm: 200.0,
            MarginMm: 6.0,
            ScreenSpacingMm: 2.6,
            PenDiameterMm: 0.95,
            ResolutionPixels: 700,
            Seed: 0,
            RowLockedCompensation: true,
            CrosshatchLevels: 4,
            DotScale: 1.8,
            SolidDots: true,
            Overdraw: 1,
            MaximumMarks: 5000,
            PathToleranceMm: 0.05,
            FieldMaximumCells: 60_000,
            WaveFrequencyVariation: 0.18,
            WavePeriodPitches: 2.0,
            WavePeriodVariation: 1.0,
            WaveDepthIntensity: 1.0,
            FidelityDensityGain: 1.0)
        {
            ArtworkFitMode = PlannerFitMode.Manual,
            ArtworkScalePercent = 195.0,
            PlacementOffsetXmm = 0.0,
            PlacementOffsetYmm = 0.0,
            Image = new CmykWorkspaceImageSettings
            {
                AutoLevels = true,
                LevelClipPercent = 1.0,
                Saturation = 1.0,
                Contrast = 2.0,
                BrightnessPercent = 150.0,
                WhitePaperThreshold = 0.89,
                Sharpen = true,
                SharpenAmountPercent = 100.0,
                SharpenRadiusMm = 2.5,
                KOnlyShadows = false,
                KOnlyShadowThresholdPercent = 70.0,
                KOnlyColorTolerancePercent = 12.0,
                Separation =
                    new CmykWorkspaceSeparationSettings
                    {
                        Gcr = 1.0,
                        Gamma = 1.1,
                        CyanWeight = 1.0,
                        MagentaWeight = 1.0,
                        YellowWeight = 1.0,
                        BlackWeight = 1.0,
                        InkLimit = 3.2,
                        Iterations = 8
                    }
            },
            Registration =
                new CmykWorkspaceRegistrationSettings
                {
                    Cyan = new CmykWorkspacePenOffset(0.0, 0.0),
                    Magenta = new CmykWorkspacePenOffset(0.0, 0.0),
                    Yellow = new CmykWorkspacePenOffset(0.0, 0.0),
                    Black = new CmykWorkspacePenOffset(0.0, 0.0)
                },
            RegistrationMarksEnabled = false
        };
    }

    private static string CreateTemporaryDirectory()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-cmyk-image-default-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }
}
