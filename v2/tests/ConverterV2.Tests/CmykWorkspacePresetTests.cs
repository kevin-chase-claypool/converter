using System.IO;
using System.Text.RegularExpressions;
using ConverterV2.Host.Services;
using ConverterV2.Host.ViewModels;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class CmykWorkspacePresetTests
{
    [Fact]
    public void Preset_round_trips_the_full_typed_workspace_settings()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var path = Path.Combine(
                directory,
                "leaf-production.cmyk-preset.json");
            var settings = CreateSettings();
            var preset = new CmykWorkspacePreset(
                "Leaf production",
                settings);

            CmykWorkspacePresetService.Save(preset, path);
            var loaded =
                CmykWorkspacePresetService.Load(path);
            var json = File.ReadAllText(path);

            Assert.Equal(
                CmykWorkspacePresetService.CurrentSchemaVersion,
                loaded.SchemaVersion);
            Assert.Equal(preset.Name, loaded.Name);
            Assert.Equal(settings, loaded.Settings);
            Assert.Equal(settings.Image, loaded.Settings.Image);
            Assert.Equal(
                settings.Registration,
                loaded.Settings.Registration);
            Assert.Equal(
                PlannerFitMode.Manual,
                loaded.Settings.ArtworkFitMode);
            Assert.Equal(
                137.5,
                loaded.Settings.ArtworkScalePercent);
            Assert.Equal(
                12.25,
                loaded.Settings.PlacementOffsetXmm);
            Assert.Equal(
                -8.5,
                loaded.Settings.PlacementOffsetYmm);
            Assert.Contains(
                "\"schemaVersion\": 1",
                json,
                StringComparison.Ordinal);
            Assert.Contains(
                "\"screenStyle\": \"waves_fidelity\"",
                json,
                StringComparison.Ordinal);
            Assert.Contains(
                "\"motionMode\": \"fixed_angle\"",
                json,
                StringComparison.Ordinal);
            Assert.Contains(
                "\"artworkFitMode\": \"manual\"",
                json,
                StringComparison.Ordinal);
            Assert.Contains(
                "\"whitePaperThreshold\": 0.975",
                json,
                StringComparison.Ordinal);
            Assert.Equal(
                "leaf-production",
                CmykWorkspacePresetService.NameFromPath(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Preset_validation_rejects_bad_versions_styles_and_values()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var path = Path.Combine(
                directory,
                "bad.cmyk-preset.json");
            var settings = CreateSettings();
            var unsupportedVersion =
                new CmykWorkspacePreset(
                    "Future",
                    settings,
                    SchemaVersion: 2);
            var versionError =
                Assert.Throws<InvalidDataException>(
                    () => CmykWorkspacePresetService.Save(
                        unsupportedVersion,
                        path));
            Assert.Contains(
                "schema",
                versionError.Message,
                StringComparison.OrdinalIgnoreCase);

            var legacyStyle =
                new CmykWorkspacePreset(
                    "Legacy",
                    settings with
                    {
                        ScreenStyle =
                            CmykFixedAngleScreenStyle.WavesZero
                    });
            Assert.Throws<InvalidDataException>(
                () => CmykWorkspacePresetService.Save(
                    legacyStyle,
                    path));

            var badOffset =
                new CmykWorkspacePreset(
                    "Bad offset",
                    settings with
                    {
                        Registration =
                            settings.Registration with
                            {
                                Black =
                                    new CmykWorkspacePenOffset(
                                        21.0,
                                        0.0)
                            }
                    });
            Assert.Throws<ArgumentOutOfRangeException>(
                () => CmykWorkspacePresetService.Save(
                    badOffset,
                    path));
            var badWhiteThreshold =
                new CmykWorkspacePreset(
                    "Bad white threshold",
                    settings with
                    {
                        Image =
                            settings.Image with
                            {
                                WhitePaperThreshold = 0.49
                            }
                    });
            Assert.Throws<ArgumentOutOfRangeException>(
                () => CmykWorkspacePresetService.Save(
                    badWhiteThreshold,
                    path));

            CmykWorkspacePresetService.Save(
                new CmykWorkspacePreset("Valid", settings),
                path);
            var missingVersion = Regex.Replace(
                File.ReadAllText(path),
                @"\s*""schemaVersion""\s*:\s*1,?",
                string.Empty);
            File.WriteAllText(path, missingVersion);
            Assert.Throws<InvalidDataException>(
                () => CmykWorkspacePresetService.Load(path));

            File.WriteAllText(path, "{ \"name\": \"broken\"");
            var malformed =
                Assert.Throws<InvalidDataException>(
                    () => CmykWorkspacePresetService.Load(
                        path));
            Assert.Contains(
                "not valid JSON",
                malformed.Message,
                StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Preset_can_be_captured_without_an_image_and_applied_once()
    {
        var source = new CmykWorkspaceViewModel();
        source.SelectedScreenChoice =
            source.ScreenChoices.Single(
                choice =>
                    choice.Style ==
                    CmykFixedAngleScreenStyle.WavesFidelity);
        source.PageWidthText = "180";
        source.PageHeightText = "220";
        source.SelectedFitModeChoice =
            source.FitModeChoices.Single(
                choice =>
                    choice.Mode == PlannerFitMode.Manual);
        source.ArtworkScalePercentText = "137.5";
        source.PlacementOffsetXText = "12.25";
        source.PlacementOffsetYText = "-8.5";
        source.ScreenSpacingText = "2.4";
        source.DotScaleText = "0.9";
        source.AutoLevels = false;
        source.LevelClipPercentText = "2.25";
        source.SaturationPercentText = "120";
        source.WhitePaperThresholdText = "0.975";
        source.Sharpen = true;
        source.SharpenAmountPercentText = "85";
        source.SharpenRadiusText = "1.2";
        source.KOnlyShadows = true;
        source.KOnlyShadowThresholdPercentText = "68";
        source.KOnlyColorTolerancePercentText = "15";
        source.GcrPercentText = "70";
        source.GammaText = "1.3";
        source.BlackWeightPercentText = "70";
        source.InkLimitText = "2.85";
        source.IterationsText = "5";
        source.CyanOffsetXText = "2.25";
        source.CyanOffsetYText = "-1.5";
        source.BlackOffsetXText = "-1.25";
        source.BlackOffsetYText = "1.75";
        Assert.False(source.HasImage);

        Assert.True(
            source.TryCreatePresetSettings(
                out var settings,
                out var error),
            error);
        Assert.NotNull(settings);

        var target = new CmykWorkspaceViewModel();
        target.SetImage(@"C:\art\portrait.png");
        target.SetResult(
            new CmykWorkspaceExportResult(
                @"C:\out\old-set.json",
                [@"C:\out\old.gcode"],
                CmykWorkspaceMotionMode.FixedAngle,
                CmykFixedAngleScreenStyle.Rectilinear,
                "old",
                1,
                2,
                1));
        var previewEvents =
            new List<CmykPreviewRequestedEventArgs>();
        target.PreviewRequested += (_, args) =>
            previewEvents.Add(args);

        Assert.True(
            target.TryApplyPreset(
                new CmykWorkspacePreset(
                    "Portrait",
                    settings),
                out error),
            error);
        Assert.Equal(
            CmykFixedAngleScreenStyle.WavesFidelity,
            target.SelectedScreenChoice.Style);
        Assert.Equal(
            CmykWorkspaceMotionMode.FixedAngle,
            target.SelectedMotionChoice.Mode);
        Assert.True(target.CanSelectRowLocked);
        Assert.True(target.RowLockedCompensation);
        Assert.Equal("180", target.PageWidthText);
        Assert.Equal("220", target.PageHeightText);
        Assert.Equal(
            PlannerFitMode.Manual,
            target.SelectedFitModeChoice.Mode);
        Assert.True(target.IsArtworkScaleEnabled);
        Assert.Equal("137.5", target.ArtworkScalePercentText);
        Assert.Equal("12.25", target.PlacementOffsetXText);
        Assert.Equal("-8.5", target.PlacementOffsetYText);
        Assert.Equal("2.4", target.ScreenSpacingText);
        Assert.Equal("0.9", target.DotScaleText);
        Assert.False(target.AutoLevels);
        Assert.Equal("2.25", target.LevelClipPercentText);
        Assert.Equal("120", target.SaturationPercentText);
        Assert.Equal("0.975", target.WhitePaperThresholdText);
        Assert.True(target.Sharpen);
        Assert.Equal("85", target.SharpenAmountPercentText);
        Assert.Equal("1.2", target.SharpenRadiusText);
        Assert.True(target.KOnlyShadows);
        Assert.Equal(
            "68",
            target.KOnlyShadowThresholdPercentText);
        Assert.Equal(
            "15",
            target.KOnlyColorTolerancePercentText);
        Assert.Equal("70", target.GcrPercentText);
        Assert.Equal("1.3", target.GammaText);
        Assert.Equal("70", target.BlackWeightPercentText);
        Assert.Equal("2.85", target.InkLimitText);
        Assert.Equal("5", target.IterationsText);
        Assert.Equal("2.25", target.CyanOffsetXText);
        Assert.Equal("-1.5", target.CyanOffsetYText);
        Assert.Equal("-1.25", target.BlackOffsetXText);
        Assert.Equal("1.75", target.BlackOffsetYText);
        Assert.Equal(@"C:\art\portrait.png", target.ImagePath);
        Assert.False(target.HasResult);
        Assert.Contains(
            "Loaded CMYK preset 'Portrait'",
            target.StatusText,
            StringComparison.Ordinal);
        Assert.Single(previewEvents);
        Assert.True(previewEvents[0].RegenerateGeometry);
    }

    [Fact]
    public void Existing_presets_default_artwork_placement_compatibly()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var path = Path.Combine(
                directory,
                "older.cmyk-preset.json");
            CmykWorkspacePresetService.Save(
                new CmykWorkspacePreset(
                    "Older",
                    CreateSettings()),
                path);
            var root =
                System.Text.Json.Nodes.JsonNode.Parse(
                    File.ReadAllText(path))!
                    .AsObject();
            var settings =
                root["settings"]!.AsObject();
            Assert.True(
                settings.Remove("artworkFitMode"));
            Assert.True(
                settings.Remove("artworkScalePercent"));
            Assert.True(
                settings.Remove("placementOffsetXmm"));
            Assert.True(
                settings.Remove("placementOffsetYmm"));
            var image =
                settings["image"]!.AsObject();
            Assert.True(
                image.Remove("whitePaperThreshold"));
            File.WriteAllText(
                path,
                root.ToJsonString());

            var loaded =
                CmykWorkspacePresetService.Load(path);

            Assert.Equal(
                PlannerFitMode.Inside,
                loaded.Settings.ArtworkFitMode);
            Assert.Equal(
                100.0,
                loaded.Settings.ArtworkScalePercent);
            Assert.Equal(
                0.0,
                loaded.Settings.PlacementOffsetXmm);
            Assert.Equal(
                0.0,
                loaded.Settings.PlacementOffsetYmm);
            Assert.Equal(
                0.98,
                loaded.Settings.Image.WhitePaperThreshold);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Preset_commands_are_gated_while_export_is_busy()
    {
        var cmyk = new CmykWorkspaceViewModel();
        Assert.True(cmyk.SavePresetCommand.CanExecute(null));
        Assert.True(cmyk.LoadPresetCommand.CanExecute(null));

        cmyk.SetGenerating("Working");

        Assert.False(cmyk.SavePresetCommand.CanExecute(null));
        Assert.False(cmyk.LoadPresetCommand.CanExecute(null));
        cmyk.SetFailure("Stopped");
        Assert.True(cmyk.SavePresetCommand.CanExecute(null));
        Assert.True(cmyk.LoadPresetCommand.CanExecute(null));
    }

    [Fact]
    public void Color_match_wave_round_trips_in_a_workspace_preset()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var path = Path.Combine(
                directory,
                "color-match.cmyk-preset.json");
            var settings = CreateSettings() with
            {
                MotionMode =
                    CmykWorkspaceMotionMode.FixedAngle,
                ScreenStyle =
                    CmykFixedAngleScreenStyle.WavesColor,
                RowLockedCompensation = false,
                RegistrationMarksEnabled = false
            };
            CmykWorkspacePresetService.Save(
                new CmykWorkspacePreset(
                    "Color match",
                    settings),
                path);

            var loaded =
                CmykWorkspacePresetService.Load(path);

            Assert.Equal(
                CmykFixedAngleScreenStyle.WavesColor,
                loaded.Settings.ScreenStyle);
            Assert.Equal(settings, loaded.Settings);
            Assert.False(loaded.Settings.RegistrationMarksEnabled);
            Assert.Contains(
                "\"waves_color\"",
                File.ReadAllText(path),
                StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Stipple_is_rejected_by_workspace_presets_and_exports()
    {
        var settings = CreateSettings() with
        {
            MotionMode =
                CmykWorkspaceMotionMode.FixedAngle,
            ScreenStyle =
                CmykFixedAngleScreenStyle.Stipple,
            RowLockedCompensation = false
        };

        Assert.False(
            CmykWorkspacePresetService.SupportsWorkspaceStyle(
                CmykFixedAngleScreenStyle.Stipple));
        Assert.Throws<ArgumentException>(
            () => new CmykWorkspacePreviewService().Generate(
                new CmykWorkspacePreviewRequest(
                    "missing.png",
                    settings),
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Preset_round_trips_a_measured_ink_profile()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var profile = CmykInkProfileService.Load(
                Path.Combine(
                    FixturePaths.Directory,
                    "cmyk-ink-profile.json"));
            var baseline = CreateSettings();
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
            var path = Path.Combine(
                directory,
                "measured-ink.cmyk-preset.json");
            CmykWorkspacePresetService.Save(
                new CmykWorkspacePreset(
                    "Measured ink",
                    settings),
                path);

            var loaded =
                CmykWorkspacePresetService.Load(path);
            var json = File.ReadAllText(path);

            Assert.Equal(
                profile,
                loaded.Settings.Image.Separation.InkProfile);
            Assert.Contains(
                "\"inkProfile\"",
                json,
                StringComparison.Ordinal);
            Assert.Contains(
                "\"name\": \"cmyk-ink-profile.json\"",
                json,
                StringComparison.Ordinal);

            var target =
                new CmykWorkspaceViewModel();
            Assert.True(
                target.TryApplyPreset(
                    loaded,
                    out var error),
                error);
            Assert.Equal(profile, target.InkProfile);
            Assert.Contains(
                "cmyk-ink-profile.json",
                target.InkProfileStatus,
                StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static CmykWorkspaceSettings CreateSettings()
    {
        return new CmykWorkspaceSettings(
            CmykWorkspaceMotionMode.FixedAngle,
            CmykFixedAngleScreenStyle.WavesFidelity,
            PageWidthMm: 180.0,
            PageHeightMm: 220.0,
            MarginMm: 7.5,
            ScreenSpacingMm: 2.4,
            PenDiameterMm: 0.65,
            ResolutionPixels: 321,
            Seed: 42,
            RowLockedCompensation: false,
            CrosshatchLevels: 6,
            DotScale: 0.9,
            SolidDots: false,
            Overdraw: 2,
            MaximumMarks: 1234,
            PathToleranceMm: 0.075,
            FieldMaximumCells: 12_345,
            WaveFrequencyVariation: 0.22,
            WavePeriodPitches: 2.7,
            WavePeriodVariation: 0.62,
            WaveDepthIntensity: 1.3,
            FidelityDensityGain: 1.15)
        {
            ArtworkFitMode = PlannerFitMode.Manual,
            ArtworkScalePercent = 137.5,
            PlacementOffsetXmm = 12.25,
            PlacementOffsetYmm = -8.5,
            Image = new CmykWorkspaceImageSettings
            {
                AutoLevels = false,
                LevelClipPercent = 2.25,
                Saturation = 1.2,
                Contrast = 1.35,
                BrightnessPercent = 112.0,
                WhitePaperThreshold = 0.975,
                Sharpen = true,
                SharpenAmountPercent = 85.0,
                SharpenRadiusMm = 1.2,
                KOnlyShadows = true,
                KOnlyShadowThresholdPercent = 68.0,
                KOnlyColorTolerancePercent = 15.0,
                Separation =
                    new CmykWorkspaceSeparationSettings
                    {
                        Gcr = 0.7,
                        Gamma = 1.3,
                        CyanWeight = 1.1,
                        MagentaWeight = 0.9,
                        YellowWeight = 0.85,
                        BlackWeight = 0.7,
                        InkLimit = 2.85,
                        Iterations = 5
                    }
            },
            Registration =
                new CmykWorkspaceRegistrationSettings
                {
                    Cyan =
                        new CmykWorkspacePenOffset(2.25, -1.5),
                    Magenta =
                        new CmykWorkspacePenOffset(-0.75, 0.5),
                    Yellow =
                        new CmykWorkspacePenOffset(0.1, 0.2),
                    Black =
                        new CmykWorkspacePenOffset(-1.25, 1.75)
                }
        };
    }

    private static string CreateTemporaryDirectory()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-cmyk-preset-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }
}
