using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;
using ConverterV2.Svg;

namespace ConverterV2.Tests;

[Collection("SystemDrawingRaster")]
public sealed partial class NativePlannerBackendTests
{
    [Fact]
    public async Task Preview_returns_motion_in_memory_without_creating_gcode()
    {
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-native-preview-{Guid.NewGuid():N}.gcode");
        var backend = new NativePlannerBackend();

        var artifact = await backend.PlanPreviewAsync(
            new PlanningRequest(
                FixturePaths.Svg("sample.svg"),
                outputPath,
                SettingsProfile: CreateNativeSliceProfile()),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(artifact.Result.Succeeded);
        Assert.Equal(string.Empty, artifact.Result.OutputPath);
        Assert.Equal(0, artifact.Result.LineCount);
        Assert.Equal(0, artifact.Result.FileSizeBytes);
        Assert.False(File.Exists(outputPath));
        Assert.Equal(3, artifact.Program.ContourCount);
        Assert.Contains(
            artifact.Program.Events,
            motion => motion.Kind == MotionEventKind.Draw);
    }

    [Fact]
    public async Task Preview_clips_overflow_that_the_saved_planner_rejects()
    {
        var profile = CreateNativeSliceProfile(scale: 6.0);
        var backend = new NativePlannerBackend();
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-native-preview-clipped-{Guid.NewGuid():N}.gcode");

        var preview = await backend.PlanPreviewAsync(
            new PlanningRequest(
                FixturePaths.Svg("sample.svg"),
                outputPath,
                SettingsProfile: profile),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(preview.Result.Succeeded);
        Assert.False(File.Exists(outputPath));
        Assert.NotEmpty(preview.Program.Events);
        await Assert.ThrowsAsync<InvalidDataException>(
            () => backend.PlanNativeAsync(
                new PlanningRequest(
                    FixturePaths.Svg("sample.svg"),
                    outputPath,
                    SettingsProfile: profile),
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.False(File.Exists(outputPath));
    }

    [Fact]
    public async Task Cached_svg_scene_is_invalidated_when_the_source_file_changes()
    {
        var inputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-scene-cache-{Guid.NewGuid():N}.svg");
        try
        {
            var sample = await File.ReadAllTextAsync(
                FixturePaths.Svg("sample.svg"),
                TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(
                inputPath,
                sample,
                TestContext.Current.CancellationToken);
            var backend = new NativePlannerBackend();
            backend.CacheSvgScene(
                inputPath,
                SvgSceneReader.ReadFile(inputPath));
            var profile = CreateNativeSliceProfile();
            var before = await backend.PlanPreviewAsync(
                new PlanningRequest(
                    inputPath,
                    string.Empty,
                    SettingsProfile: profile),
                cancellationToken:
                    TestContext.Current.CancellationToken);

            await File.WriteAllTextAsync(
                inputPath,
                """
                <svg xmlns="http://www.w3.org/2000/svg"
                     width="10mm"
                     height="10mm"
                     viewBox="0 0 10 10">
                  <path d="M 0 0 L 9 9" fill="none" stroke="black" />
                </svg>
                """,
                TestContext.Current.CancellationToken);
            File.SetLastWriteTimeUtc(
                inputPath,
                DateTime.UtcNow.AddSeconds(5));
            var after = await backend.PlanPreviewAsync(
                new PlanningRequest(
                    inputPath,
                    string.Empty,
                    SettingsProfile: profile),
                cancellationToken:
                    TestContext.Current.CancellationToken);

            Assert.True(before.Program.ContourCount > 1);
            Assert.Equal(1, after.Program.ContourCount);
        }
        finally
        {
            if (File.Exists(inputPath))
            {
                File.Delete(inputPath);
            }
        }
    }

    [Fact]
    public async Task Fixed_bed_outline_slice_emits_the_machine_contract_and_motion_events()
    {
        var profile = CreateNativeSliceProfile();
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-native-{Guid.NewGuid():N}.gcode");
        var progress = new RecordingProgress();

        try
        {
            var backend = new NativePlannerBackend();
            var artifact = await backend.PlanNativeAsync(
                new PlanningRequest(
                    FixturePaths.Svg("sample.svg"),
                    outputPath,
                    SettingsProfile: profile),
                progress,
                TestContext.Current.CancellationToken);

            Assert.True(artifact.Result.Succeeded);
            Assert.Equal(backend.Name, artifact.Result.Backend);
            Assert.Equal(3, artifact.Program.ContourCount);
            Assert.Equal(
                PlannerRegistrationPlanKind.CenterOnly,
                artifact.Program.RegistrationPlan.Kind);
            Assert.Contains(
                artifact.Program.Events,
                motion => motion.Kind == MotionEventKind.Draw);
            Assert.All(
                artifact.Program.Events,
                motion => Assert.Equal(0.0, motion.End.ADegrees, 6));
            Assert.True(progress.Updates.Count >= 5);

            var gcode = await File.ReadAllTextAsync(
                outputPath,
                TestContext.Current.CancellationToken);
            foreach (var required in new[]
                     {
                         "G21",
                         "G90",
                         "G94",
                         "G17",
                         "G54",
                         "M5",
                         "M3",
                         "G65 P115 Q0 A1 W2",
                         "G65 P115 Q1 B12 A1 W2",
                         "G53 G1",
                         "M2"
                     })
            {
                Assert.Contains(required, gcode, StringComparison.Ordinal);
            }
            Assert.DoesNotContain("P111", gcode, StringComparison.Ordinal);
            Assert.DoesNotContain("P100", gcode, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task Native_outline_geometry_stays_within_the_python_reference_envelope()
    {
        using var baseline = JsonDocument.Parse(
            await File.ReadAllTextAsync(
                Path.Combine(FixturePaths.Directory, "python-parity-baseline.json"),
                TestContext.Current.CancellationToken));
        var expected = baseline.RootElement
            .GetProperty("plannerScenarios")
            .EnumerateArray()
            .Single(
                scenario =>
                    scenario.GetProperty("id").GetString() ==
                    "native-outline-sample-fixed");
        var expectedMaxRadius = expected
            .GetProperty("gcode")
            .GetProperty("metrics")
            .GetProperty("max_xy_radius_mm")
            .GetDouble();
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-native-radius-{Guid.NewGuid():N}.gcode");

        try
        {
            var backend = new NativePlannerBackend();
            await backend.PlanAsync(
                new PlanningRequest(
                    FixturePaths.Svg("sample.svg"),
                    outputPath,
                    SettingsProfile: CreateNativeSliceProfile()),
                TestContext.Current.CancellationToken);

            var maxRadius = File.ReadLines(outputPath)
                .Where(line => !line.Contains("(park home)", StringComparison.Ordinal))
                .Select(line => XyMove().Match(line))
                .Where(match => match.Success)
                .Select(
                    match => Math.Sqrt(
                        Math.Pow(ParseNumber(match.Groups["x"].Value), 2.0) +
                        Math.Pow(ParseNumber(match.Groups["y"].Value), 2.0)))
                .Max();

            Assert.Equal(expectedMaxRadius, maxRadius, 0.10);
        }
        finally
        {
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task Unsupported_production_profile_falls_back_to_python()
    {
        var fallback = new RecordingPlannerBackend();
        var hybrid = new HybridPlannerBackend(
            new NativePlannerBackend(),
            fallback);
        var profile = PlannerSettingsProfiles.CreateProductionDefault(
            Path.Combine(
                RepositoryPaths.Root,
                PlannerSettingsProfiles.DefaultCompensationProfile));
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-fallback-{Guid.NewGuid():N}.gcode");

        var result = await hybrid.PlanAsync(
            new PlanningRequest(
                FixturePaths.Svg("sample.svg"),
                outputPath,
                SettingsProfile: profile),
            TestContext.Current.CancellationToken);

        Assert.Equal(1, fallback.CallCount);
        Assert.Equal("test fallback", result.Backend);
        Assert.Contains(
            "Native capability fallback",
            result.StandardOutput,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Hybrid_backend_uses_native_when_the_profile_is_supported()
    {
        var fallback = new RecordingPlannerBackend();
        var native = new NativePlannerBackend();
        var hybrid = new HybridPlannerBackend(native, fallback);
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-native-hybrid-{Guid.NewGuid():N}.gcode");

        try
        {
            var result = await hybrid.PlanAsync(
                new PlanningRequest(
                    FixturePaths.Svg("sample.svg"),
                    outputPath,
                    SettingsProfile: CreateNativeSliceProfile()),
                TestContext.Current.CancellationToken);

            Assert.Equal(native.Name, result.Backend);
            Assert.Equal(0, fallback.CallCount);
            Assert.True(File.Exists(outputPath));
        }
        finally
        {
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task Hybrid_backend_does_not_fallback_for_invalid_settings()
    {
        var fallback = new RecordingPlannerBackend();
        var hybrid = new HybridPlannerBackend(
            new NativePlannerBackend(),
            fallback);
        var profile = CreateNativeSliceProfile();
        profile = profile with
        {
            Settings = profile.Settings with
            {
                Artwork = profile.Settings.Artwork with
                {
                    Scale = double.NaN
                }
            }
        };

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => hybrid.PlanAsync(
                new PlanningRequest(
                    FixturePaths.Svg("sample.svg"),
                    Path.Combine(
                        Path.GetTempPath(),
                        $"converter-v2-invalid-{Guid.NewGuid():N}.gcode"),
                    SettingsProfile: profile),
                TestContext.Current.CancellationToken));

        Assert.Equal(0, fallback.CallCount);
    }

    [Fact]
    public async Task Native_planner_applies_joined_and_routed_geometry_statistics()
    {
        var cases = new[]
        {
            new
            {
                Name = "join",
                Svg = """
                    <svg xmlns="http://www.w3.org/2000/svg" width="40" height="40">
                      <line x1="5" y1="10" x2="15" y2="10" stroke="black"/>
                      <line x1="15.01" y1="10" x2="25" y2="10" stroke="black"/>
                    </svg>
                    """,
                Profile = CreateNativeSliceProfile(
                    join: true,
                    route: false,
                    joinTolerance: 0.02),
                Verify = (Action<GeometryPostProcessStats>)(stats =>
                    Assert.Equal(1, stats.JoinedContours))
            },
            new
            {
                Name = "route",
                Svg = """
                    <svg xmlns="http://www.w3.org/2000/svg" width="40" height="40">
                      <line x1="5" y1="20" x2="35" y2="20" stroke="black"/>
                      <line x1="20" y1="5" x2="20" y2="35" stroke="black"/>
                    </svg>
                    """,
                Profile = CreateNativeSliceProfile(
                    join: false,
                    route: true,
                    joinTolerance: 0.001),
                Verify = (Action<GeometryPostProcessStats>)(stats =>
                    Assert.Equal(1, stats.RoutedContours))
            }
        };

        foreach (var item in cases)
        {
            var directory = Path.Combine(
                Path.GetTempPath(),
                $"converter-v2-geometry-{item.Name}-{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory);
            var inputPath = Path.Combine(directory, "input.svg");
            var outputPath = Path.Combine(directory, "output.gcode");
            try
            {
                await File.WriteAllTextAsync(
                    inputPath,
                    item.Svg,
                    TestContext.Current.CancellationToken);
                var artifact = await new NativePlannerBackend().PlanNativeAsync(
                    new PlanningRequest(
                        inputPath,
                        outputPath,
                        SettingsProfile: item.Profile),
                    cancellationToken: TestContext.Current.CancellationToken);

                Assert.NotNull(artifact.PostProcessing);
                item.Verify(artifact.PostProcessing);
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Native_planner_generates_crosshatch_fill_for_closed_shapes()
    {
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-fill-{Guid.NewGuid():N}.gcode");
        try
        {
            var artifact = await new NativePlannerBackend().PlanNativeAsync(
                new PlanningRequest(
                    FixturePaths.Svg("fill-hatch.svg"),
                    outputPath,
                    SettingsProfile: CreateNativeSliceProfile(
                        fillSpacing: 2.0,
                        fillPattern: PlannerFillPattern.Crosshatch,
                        fillSource: PlannerFillSource.Shapes)),
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotNull(artifact.PostProcessing);
            Assert.True(artifact.PostProcessing.Fill.HatchSegments > 0);
            Assert.True(artifact.PostProcessing.Fill.HatchLengthMm > 0.0);
            Assert.True(artifact.Program.DrawLengthMm > 0.0);
        }
        finally
        {
            File.Delete(outputPath);
        }
    }

    [Theory]
    [InlineData(PlannerFillPattern.DiagonalCrosshatch)]
    [InlineData(PlannerFillPattern.Cubic)]
    public async Task Native_planner_routes_multi_angle_line_fills(
        PlannerFillPattern pattern)
    {
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-{pattern}-{Guid.NewGuid():N}.gcode");
        try
        {
            var artifact = await new NativePlannerBackend().PlanNativeAsync(
                new PlanningRequest(
                    FixturePaths.Svg("fill-hatch.svg"),
                    outputPath,
                    SettingsProfile: CreateNativeSliceProfile(
                        fillSpacing: 2.0,
                        fillPattern: pattern,
                        fillSource: PlannerFillSource.Shapes)),
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotNull(artifact.PostProcessing);
            Assert.True(artifact.PostProcessing.Fill.HatchSegments > 0);
            Assert.Equal(
                pattern.ToString().ToLowerInvariant(),
                artifact.PostProcessing.Fill.Pattern);
        }
        finally
        {
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task Native_planner_routes_lattice_fill_families()
    {
        var backend = new NativePlannerBackend();
        foreach (var pattern in new[]
                 {
                     PlannerFillPattern.Dots,
                     PlannerFillPattern.Circles,
                     PlannerFillPattern.Diamonds,
                     PlannerFillPattern.Hexagonal,
                     PlannerFillPattern.Triangular
                 })
        {
            var outputPath = Path.Combine(
                Path.GetTempPath(),
                $"converter-v2-{pattern}-{Guid.NewGuid():N}.gcode");
            try
            {
                var profile = CreateNativeSliceProfile(
                    fillSpacing: 2.0,
                    fillPattern: pattern,
                    fillSource: PlannerFillSource.Shapes);
                var capability = backend.GetCapability(profile);
                Assert.True(capability.IsSupported, capability.Reason);

                var artifact = await backend.PlanNativeAsync(
                    new PlanningRequest(
                        FixturePaths.Svg("fill-hatch.svg"),
                        outputPath,
                        SettingsProfile: profile),
                    cancellationToken: TestContext.Current.CancellationToken);

                Assert.NotNull(artifact.PostProcessing);
                Assert.True(
                    artifact.PostProcessing.Fill.HatchSegments > 0);
                Assert.Equal(
                    pattern.ToString().ToLowerInvariant(),
                    artifact.PostProcessing.Fill.Pattern);
            }
            finally
            {
                File.Delete(outputPath);
            }
        }
    }

    [Fact]
    public async Task Native_planner_routes_concentric_and_gyroid_fill()
    {
        var backend = new NativePlannerBackend();
        foreach (var pattern in new[]
                 {
                     PlannerFillPattern.Concentric,
                     PlannerFillPattern.Gyroid
                 })
        {
            var outputPath = Path.Combine(
                Path.GetTempPath(),
                $"converter-v2-{pattern}-{Guid.NewGuid():N}.gcode");
            try
            {
                var profile = CreateNativeSliceProfile(
                    fillSpacing: 2.0,
                    fillPattern: pattern,
                    fillSource: PlannerFillSource.Shapes);
                var capability = backend.GetCapability(profile);
                Assert.True(capability.IsSupported, capability.Reason);

                var artifact = await backend.PlanNativeAsync(
                    new PlanningRequest(
                        FixturePaths.Svg("fill-hatch.svg"),
                        outputPath,
                        SettingsProfile: profile),
                    cancellationToken: TestContext.Current.CancellationToken);

                Assert.NotNull(artifact.PostProcessing);
                Assert.True(
                    artifact.PostProcessing.Fill.HatchSegments > 0);
                Assert.Equal(
                    pattern.ToString().ToLowerInvariant(),
                    artifact.PostProcessing.Fill.Pattern);
            }
            finally
            {
                File.Delete(outputPath);
            }
        }
    }

    [Fact]
    public async Task Native_planner_routes_terrain_fill()
    {
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-terrain-{Guid.NewGuid():N}.gcode");
        try
        {
            var profile = CreateNativeSliceProfile(
                fillSpacing: 2.0,
                fillPattern: PlannerFillPattern.Terrain,
                fillSource: PlannerFillSource.Shapes,
                terrainSize: 16.0);
            var capability = new NativePlannerBackend().GetCapability(profile);
            Assert.True(capability.IsSupported, capability.Reason);

            var artifact = await new NativePlannerBackend().PlanNativeAsync(
                new PlanningRequest(
                    FixturePaths.Svg("fill-hatch.svg"),
                    outputPath,
                    SettingsProfile: profile),
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotNull(artifact.PostProcessing);
            Assert.Equal("terrain", artifact.PostProcessing.Fill.Pattern);
            Assert.True(artifact.PostProcessing.Fill.HatchSegments > 0);
            Assert.Contains(
                artifact.Program.Diagnostics,
                diagnostic => diagnostic.Code == "TERRAIN_FILL");
        }
        finally
        {
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task Native_planner_renders_tone_sine_gradient()
    {
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-tone-sine-{Guid.NewGuid():N}.gcode");
        try
        {
            var profile = CreateNativeSliceProfile(
                fillSpacing: 4.0,
                fillPattern: PlannerFillPattern.SineGradient,
                fillSource: PlannerFillSource.Tone,
                waveSize: 4.0);
            profile = profile with
            {
                Settings = profile.Settings with
                {
                    Geometry = profile.Settings.Geometry with
                    {
                        SineRowsConnected = true
                    },
                    Fill = profile.Settings.Fill with
                    {
                        GradientWaveAmplitudePercent = 50.0,
                        GradientWaveDensityPercent = 100.0,
                        RasterPixelsPerUnit = 2.0
                    }
                }
            };
            var backend = new NativePlannerBackend();
            var capability = backend.GetCapability(profile);

            Assert.True(capability.IsSupported, capability.Reason);
            var artifact = await backend.PlanNativeAsync(
                new PlanningRequest(
                    FixturePaths.Svg("tone-sine-gradient.svg"),
                    outputPath,
                    SettingsProfile: profile),
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotNull(artifact.PostProcessing);
            Assert.Equal(
                "sine_gradient",
                artifact.PostProcessing.Fill.Pattern);
            Assert.True(artifact.PostProcessing.Fill.HatchSegments > 0);
            Assert.True(artifact.PostProcessing.Fill.HatchLengthMm > 0.0);
            Assert.Contains(
                artifact.Program.Diagnostics,
                diagnostic => diagnostic.Code == "TONE_SINE_GRADIENT");
            Assert.True(File.Exists(outputPath));
        }
        finally
        {
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task Native_planner_accepts_a_raster_tone_source()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-raster-tone-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var inputPath = Path.Combine(directory, "gradient.png");
        var outputPath = Path.Combine(directory, "gradient.gcode");
        try
        {
            using (var bitmap = new Bitmap(
                       80,
                       40,
                       PixelFormat.Format32bppArgb))
            using (var graphics = Graphics.FromImage(bitmap))
            using (var brush = new LinearGradientBrush(
                       new Rectangle(0, 0, 80, 40),
                       Color.Black,
                       Color.White,
                       LinearGradientMode.Horizontal))
            {
                graphics.FillRectangle(brush, 0, 0, 80, 40);
                bitmap.Save(inputPath, ImageFormat.Png);
            }
            var profile = CreateNativeSliceProfile(
                fillSpacing: 4.0,
                fillPattern: PlannerFillPattern.SineGradient,
                fillSource: PlannerFillSource.Tone,
                waveSize: 4.0);

            var artifact = await new NativePlannerBackend().PlanNativeAsync(
                new PlanningRequest(
                    inputPath,
                    outputPath,
                    SettingsProfile: profile),
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotNull(artifact.PostProcessing);
            Assert.Equal(
                "sine_gradient",
                artifact.PostProcessing.Fill.Pattern);
            Assert.True(artifact.Program.DrawLengthMm > 0.0);
            Assert.True(File.Exists(outputPath));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Native_planner_generates_uniform_wave_fill_with_row_lock()
    {
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-wave-{Guid.NewGuid():N}.gcode");
        try
        {
            var artifact = await new NativePlannerBackend().PlanNativeAsync(
                new PlanningRequest(
                    FixturePaths.Svg("fill-hatch.svg"),
                    outputPath,
                    SettingsProfile: CreateNativeSliceProfile(
                        thetaMode: PlannerBedMotionMode.Fixed,
                        fillSpacing: 0.0,
                        waveSize: 2.0,
                        fillPattern: PlannerFillPattern.Waves,
                        fillSource: PlannerFillSource.Shapes,
                        compensationPath: Path.Combine(
                            FixturePaths.Directory,
                            "compensation-fixture.json"),
                        rowLocked: true,
                        rowLockScreenAngleDegrees: 45.0)),
                    cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotNull(artifact.PostProcessing);
            Assert.Equal(
                "waves",
                artifact.PostProcessing.Fill.Pattern);
            Assert.True(artifact.PostProcessing.Fill.HatchSegments > 0);
            Assert.True(artifact.PostProcessing.Fill.HatchLengthMm > 0.0);
            Assert.Contains(
                artifact.Program.Diagnostics,
                diagnostic => diagnostic.Code == "WAVE_FILL");
            Assert.True(artifact.Program.BedCompensation?.RowLocked);
        }
        finally
        {
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task Native_planner_capability_routes_optimized_and_tangent_motion()
    {
        var backend = new NativePlannerBackend();
        foreach (var mode in new[]
                 {
                     PlannerBedMotionMode.Optimized,
                     PlannerBedMotionMode.Tangent
                 })
        {
            var outputPath = Path.Combine(
                Path.GetTempPath(),
                $"converter-v2-theta-{mode}-{Guid.NewGuid():N}.gcode");
            try
            {
                var profile = CreateNativeSliceProfile(
                    thetaMode: mode,
                    centerHoldDiameterMm: 0.0,
                    maximumStepDegrees: 180.0,
                    thetaWrap: false);
                var capability = backend.GetCapability(profile);
                Assert.True(capability.IsSupported, capability.Reason);

                var artifact = await backend.PlanNativeAsync(
                    new PlanningRequest(
                        FixturePaths.Svg("sample.svg"),
                        outputPath,
                        SettingsProfile: profile),
                    cancellationToken: TestContext.Current.CancellationToken);

                Assert.Contains(
                    artifact.Program.Events,
                    motion =>
                        motion.Kind == MotionEventKind.Draw &&
                        Math.Abs(motion.End.ADegrees) > 1e-6);
                Assert.Contains(
                    artifact.Program.Diagnostics,
                    diagnostic => diagnostic.Code == "RTHETA_MOTION");
                var gcode = await File.ReadAllTextAsync(
                    outputPath,
                    TestContext.Current.CancellationToken);
                var expectedLabel = mode == PlannerBedMotionMode.Tangent
                    ? "bed motion tangent"
                    : "bed motion x_theta/y_theta";
                Assert.Contains(expectedLabel, gcode, StringComparison.Ordinal);
            }
            finally
            {
                File.Delete(outputPath);
            }
        }

        var dpProfile = CreateNativeSliceProfile(
            thetaMode: PlannerBedMotionMode.Optimized,
            thetaResolver: PlannerThetaResolver.Dp);
        Assert.True(backend.GetCapability(dpProfile).IsSupported);
        var greedyProfile = CreateNativeSliceProfile(
            thetaMode: PlannerBedMotionMode.Optimized,
            thetaResolver: PlannerThetaResolver.Greedy);
        Assert.True(backend.GetCapability(greedyProfile).IsSupported);

        var rowLockedProfile = CreateNativeSliceProfile();
        rowLockedProfile = rowLockedProfile with
        {
            Settings = rowLockedProfile.Settings with
            {
                Compensation =
                    rowLockedProfile.Settings.Compensation with
                    {
                        RowLocked = true
                    }
            }
        };
        Assert.False(backend.GetCapability(rowLockedProfile).IsSupported);
        var supportedRowLockedProfile = CreateNativeSliceProfile(
            compensationPath: Path.Combine(
                FixturePaths.Directory,
                "compensation-fixture.json"),
            rowLocked: true,
            rowLockScreenAngleDegrees: 45.0);
        Assert.True(
            backend.GetCapability(supportedRowLockedProfile).IsSupported);
    }

    [Fact]
    public async Task Native_planner_routes_dp_and_greedy_resolvers()
    {
        var backend = new NativePlannerBackend();
        foreach (var resolver in new[]
                 {
                     PlannerThetaResolver.Dp,
                     PlannerThetaResolver.Greedy
                 })
        {
            var outputPath = Path.Combine(
                Path.GetTempPath(),
                $"converter-v2-{resolver}-{Guid.NewGuid():N}.gcode");
            try
            {
                var profile = CreateNativeSliceProfile(
                    thetaMode: PlannerBedMotionMode.Optimized,
                    thetaResolver: resolver,
                    centerHoldDiameterMm: 0.0,
                    maximumStepDegrees: 15.0,
                    thetaWrap: false);
                Assert.Equal(
                    15.0,
                    profile.Settings.Theta.MaximumStepDegrees);
                var capability = backend.GetCapability(profile);
                Assert.True(capability.IsSupported, capability.Reason);

                var artifact = await backend.PlanNativeAsync(
                    new PlanningRequest(
                        FixturePaths.Svg("sample.svg"),
                        outputPath,
                        SettingsProfile: profile),
                    cancellationToken: TestContext.Current.CancellationToken);

                Assert.Contains(
                    artifact.Program.Events,
                    motion =>
                        motion.Kind == MotionEventKind.Draw &&
                        Math.Abs(motion.End.ADegrees) > 1e-6);
                Assert.Contains(
                    artifact.Program.Events,
                    motion =>
                        motion.Kind == MotionEventKind.Draw &&
                        motion.Comment is "x_theta" or "y_theta");
                await AssertPassesMotionGuardAsync(
                    outputPath,
                    resolver.ToString());
            }
            finally
            {
                File.Delete(outputPath);
            }
        }
    }

    [Fact]
    public async Task Native_planner_applies_bed_compensation_to_fixed_and_rotating_motion()
    {
        var backend = new NativePlannerBackend();
        using var baseline = JsonDocument.Parse(
            await File.ReadAllTextAsync(
                Path.Combine(
                    FixturePaths.Directory,
                    "python-parity-baseline.json"),
                TestContext.Current.CancellationToken));
        var compensationPath = Path.Combine(
            FixturePaths.Directory,
            "compensation-fixture.json");
        foreach (var mode in new[]
                 {
                     PlannerBedMotionMode.Fixed,
                     PlannerBedMotionMode.Optimized
                 })
        {
            var outputPath = Path.Combine(
                Path.GetTempPath(),
                $"converter-v2-compensated-{mode}-{Guid.NewGuid():N}.gcode");
            try
            {
                var profile = CreateNativeSliceProfile(
                    thetaMode: mode,
                    centerHoldDiameterMm: 0.0,
                    maximumStepDegrees: 15.0,
                    thetaWrap: false,
                    compensationPath: compensationPath);
                var capability = backend.GetCapability(profile);
                Assert.True(capability.IsSupported, capability.Reason);

                var artifact = await backend.PlanNativeAsync(
                    new PlanningRequest(
                        FixturePaths.Svg("sample.svg"),
                        outputPath,
                        SettingsProfile: profile),
                    cancellationToken: TestContext.Current.CancellationToken);

                Assert.NotNull(artifact.Program.BedCompensation);
                Assert.Equal(
                    "4356859929ab",
                    artifact.Program.BedCompensation.Fingerprint);
                Assert.Contains(
                    artifact.Program.Diagnostics,
                    diagnostic => diagnostic.Code == "BED_COMPENSATION");
                var draw = artifact.Program.Events.First(
                    motion => motion.Kind == MotionEventKind.Draw);
                var nominal = Rotate(
                    draw.BedPoint,
                    draw.BedAngleDegrees);
                Assert.True(
                    Math.Abs(draw.End.X - nominal.X) > 1e-4 ||
                    Math.Abs(draw.End.Y - nominal.Y) > 1e-4);

                var gcode = await File.ReadAllTextAsync(
                    outputPath,
                    TestContext.Current.CancellationToken);
                Assert.Contains(
                    "bed compensation 4356859929ab",
                    gcode,
                    StringComparison.Ordinal);
                Assert.Contains(
                    "angular interpolation bed-frame",
                    gcode,
                    StringComparison.Ordinal);

                var scenarioId = mode == PlannerBedMotionMode.Fixed
                    ? "native-compensated-fixed-sample"
                    : "native-compensated-rtheta-sample";
                var expectedMaxRadius = baseline.RootElement
                    .GetProperty("plannerScenarios")
                    .EnumerateArray()
                    .Single(
                        scenario =>
                            scenario.GetProperty("id").GetString() ==
                            scenarioId)
                    .GetProperty("gcode")
                    .GetProperty("metrics")
                    .GetProperty("max_xy_radius_mm")
                    .GetDouble();
                var maxRadius = File.ReadLines(outputPath)
                    .Where(
                        line => !line.Contains(
                            "(park home)",
                            StringComparison.Ordinal))
                    .Select(line => XyMove().Match(line))
                    .Where(match => match.Success)
                    .Select(
                        match => Math.Sqrt(
                            Math.Pow(
                                ParseNumber(match.Groups["x"].Value),
                                2.0) +
                            Math.Pow(
                                ParseNumber(match.Groups["y"].Value),
                                2.0)))
                    .Max();
                Assert.Equal(expectedMaxRadius, maxRadius, 0.25);
            }
            finally
            {
                File.Delete(outputPath);
            }
        }
    }

    [Fact]
    public async Task Native_planner_applies_row_locked_wave_compensation()
    {
        using var baseline = JsonDocument.Parse(
            await File.ReadAllTextAsync(
                Path.Combine(
                    FixturePaths.Directory,
                    "python-parity-baseline.json"),
                TestContext.Current.CancellationToken));
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-row-lock-{Guid.NewGuid():N}.gcode");
        try
        {
            var profile = CreateNativeSliceProfile(
                thetaMode: PlannerBedMotionMode.Fixed,
                compensationPath: Path.Combine(
                    FixturePaths.Directory,
                    "compensation-fixture.json"),
                rowLocked: true,
                rowLockScreenAngleDegrees: 45.0);
            var artifact = await new NativePlannerBackend().PlanNativeAsync(
                new PlanningRequest(
                    FixturePaths.Svg("sample.svg"),
                    outputPath,
                    SettingsProfile: profile),
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotNull(artifact.Program.BedCompensation);
            Assert.True(artifact.Program.BedCompensation.RowLocked);
            Assert.Equal(
                "1e890401e81b",
                artifact.Program.BedCompensation.Fingerprint);
            Assert.Equal(
                "4356859929ab",
                artifact.Program.BedCompensation.FullProfileFingerprint);
            var gcode = await File.ReadAllTextAsync(
                outputPath,
                TestContext.Current.CancellationToken);
            Assert.Contains(
                "row-locked projection max",
                gcode,
                StringComparison.Ordinal);
            Assert.Contains(
                "at row angle 45.000 deg",
                gcode,
                StringComparison.Ordinal);
            Assert.Contains(
                "shared translation 0.000,0.000 mm",
                gcode,
                StringComparison.Ordinal);

            var expectedMaxRadius = baseline.RootElement
                .GetProperty("plannerScenarios")
                .EnumerateArray()
                .Single(
                    scenario =>
                        scenario.GetProperty("id").GetString() ==
                        "native-row-locked-fixed-sample")
                .GetProperty("gcode")
                .GetProperty("metrics")
                .GetProperty("max_xy_radius_mm")
                .GetDouble();
            var maxRadius = File.ReadLines(outputPath)
                .Where(
                    line => !line.Contains(
                        "(park home)",
                        StringComparison.Ordinal))
                .Select(line => XyMove().Match(line))
                .Where(match => match.Success)
                .Select(
                    match => Math.Sqrt(
                        Math.Pow(
                            ParseNumber(match.Groups["x"].Value),
                            2.0) +
                        Math.Pow(
                            ParseNumber(match.Groups["y"].Value),
                            2.0)))
                .Max();
            Assert.Equal(expectedMaxRadius, maxRadius, 0.25);
        }
        finally
        {
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task Native_rotating_motion_passes_the_saved_gcode_motion_guard()
    {
        var backend = new NativePlannerBackend();
        foreach (var mode in new[]
                 {
                     PlannerBedMotionMode.Optimized,
                     PlannerBedMotionMode.Tangent
                 })
        {
            var outputPath = Path.Combine(
                Path.GetTempPath(),
                $"converter-v2-theta-guard-{mode}-{Guid.NewGuid():N}.gcode");
            try
            {
                await backend.PlanAsync(
                    new PlanningRequest(
                        FixturePaths.Svg("sample.svg"),
                        outputPath,
                        SettingsProfile: CreateNativeSliceProfile(
                            thetaMode: mode,
                            centerHoldDiameterMm: 0.0,
                            maximumStepDegrees: 15.0,
                            thetaWrap: false)),
                    TestContext.Current.CancellationToken);
                await AssertPassesMotionGuardAsync(
                    outputPath,
                    mode.ToString());
            }
            finally
            {
                File.Delete(outputPath);
            }
        }
    }

    [Fact]
    public async Task Native_default_bed_compensation_passes_the_saved_gcode_motion_guard()
    {
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-compensation-guard-{Guid.NewGuid():N}.gcode");
        try
        {
            await new NativePlannerBackend().PlanAsync(
                new PlanningRequest(
                    FixturePaths.Svg("sample.svg"),
                    outputPath,
                    SettingsProfile: CreateNativeSliceProfile(
                        thetaMode: PlannerBedMotionMode.Optimized,
                        centerHoldDiameterMm: 0.0,
                        maximumStepDegrees: 15.0,
                        thetaWrap: false,
                        compensationPath: Path.Combine(
                            RepositoryPaths.Root,
                            PlannerSettingsProfiles.DefaultCompensationProfile))),
                TestContext.Current.CancellationToken);

            await AssertPassesMotionGuardAsync(
                outputPath,
                "default compensation");
        }
        finally
        {
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task Cancellation_prevents_native_output()
    {
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-native-cancel-{Guid.NewGuid():N}.gcode");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new NativePlannerBackend().PlanAsync(
                new PlanningRequest(
                    FixturePaths.Svg("sample.svg"),
                    outputPath,
                    SettingsProfile: CreateNativeSliceProfile()),
                cancellation.Token));

        Assert.False(File.Exists(outputPath));
    }

    [Fact]
    public async Task Reach_guard_rejects_out_of_envelope_native_output()
    {
        var profile = CreateNativeSliceProfile();
        profile = profile with
        {
            Settings = profile.Settings with
            {
                Artwork = profile.Settings.Artwork with
                {
                    Scale = 10.0
                }
            }
        };
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-native-reach-{Guid.NewGuid():N}.gcode");

        var exception = await Assert.ThrowsAsync<InvalidDataException>(
            () => new NativePlannerBackend().PlanAsync(
                new PlanningRequest(
                    FixturePaths.Svg("sample.svg"),
                    outputPath,
                    SettingsProfile: profile),
                TestContext.Current.CancellationToken));

        Assert.Contains("native planning envelope", exception.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(outputPath));
    }

    private static PlannerSettingsProfile CreateNativeSliceProfile(
        bool join = false,
        bool route = false,
        double joinTolerance = 0.02,
        double fillSpacing = 0.0,
        PlannerFillPattern fillPattern = PlannerFillPattern.Crosshatch,
        PlannerFillSource fillSource = PlannerFillSource.Shapes,
        double waveSize = 0.0,
        double terrainSize = 0.0,
        PlannerBedMotionMode thetaMode = PlannerBedMotionMode.Fixed,
        PlannerThetaResolver thetaResolver = PlannerThetaResolver.Rtheta,
        double centerHoldDiameterMm = 60.0,
        double maximumStepDegrees = 15.0,
        bool thetaWrap = true,
        string compensationPath = "",
        bool rowLocked = false,
        double rowLockScreenAngleDegrees = 0.0,
        double scale = 1.0)
    {
        var profile = PlannerSettingsProfiles.CreateDefault();
        return profile with
        {
            ProfileId = "native-outline",
            DisplayName = "Native fixed-bed outline",
            Settings = profile.Settings with
            {
                Artwork = profile.Settings.Artwork with
                {
                    FitMode = PlannerFitMode.Manual,
                    Scale = scale,
                    ToleranceMm = 0.25,
                    FlipY = true
                },
                Geometry = profile.Settings.Geometry with
                {
                    CompensatePenWidth = false,
                    JoinTouchingContours = join,
                    RouteIntersectingContours = route,
                    PathJoinToleranceMm = joinTolerance
                },
                Fill = profile.Settings.Fill with
                {
                    SpacingMm = fillSpacing,
                    Pattern = fillPattern,
                    Source = fillSource,
                    WaveSizeMm = waveSize,
                    TerrainSizeMm = terrainSize
                },
                Compensation = profile.Settings.Compensation with
                {
                    ProfilePath = compensationPath,
                    RowLocked = rowLocked,
                    RowLockScreenAngleDegrees =
                        rowLockScreenAngleDegrees
                },
                Theta = profile.Settings.Theta with
                {
                    Mode = thetaMode,
                    Resolver = thetaResolver,
                    OffsetDegrees = 0.0,
                    CenterHoldDiameterMm = centerHoldDiameterMm,
                    MaximumStepDegrees = maximumStepDegrees,
                    Wrap = thetaWrap
                }
            }
        };
    }

    private static Point2 Rotate(Point2 point, double degrees)
    {
        var radians = degrees * Math.PI / 180.0;
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        return new Point2(
            (point.X * cosine) - (point.Y * sine),
            (point.X * sine) + (point.Y * cosine));
    }

    private static async Task AssertPassesMotionGuardAsync(
        string outputPath,
        string label)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = RepositoryPaths.Python313Executable,
            WorkingDirectory = RepositoryPaths.Root,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add(
            Path.Combine(
                RepositoryPaths.Root,
                "tools",
                "check_gcode_motion.py"));
        startInfo.ArgumentList.Add(outputPath);
        startInfo.ArgumentList.Add("--strict");
        using var process = Process.Start(startInfo);
        Assert.NotNull(process);
        var cancellationToken =
            TestContext.Current.CancellationToken;
        var standardOutput =
            process.StandardOutput.ReadToEndAsync(cancellationToken);
        var standardError =
            process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        var output = await standardOutput;
        var error = await standardError;

        Assert.True(
            process.ExitCode == 0,
            $"Motion guard exited {process.ExitCode} for {label}." +
            Environment.NewLine +
            output +
            error +
            Environment.NewLine +
            string.Join(
                Environment.NewLine,
                File.ReadLines(outputPath).Take(30)));
        Assert.Contains(
            "PASS: within the bed-step cap",
            output,
            StringComparison.Ordinal);
    }

    private static double ParseNumber(string value)
    {
        return double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"G1 X(?<x>-?\d+(?:\.\d+)?) Y(?<y>-?\d+(?:\.\d+)?)")]
    private static partial Regex XyMove();

    private sealed class RecordingProgress : IProgress<PlanningProgress>
    {
        public ConcurrentQueue<PlanningProgress> Updates { get; } = new();

        public void Report(PlanningProgress value)
        {
            Updates.Enqueue(value);
        }
    }

    private sealed class RecordingPlannerBackend : IPlannerBackend
    {
        public int CallCount { get; private set; }

        public string Name => "test fallback";

        public Task<PlanningResult> PlanAsync(
            PlanningRequest request,
            CancellationToken cancellationToken,
            IProgress<PlanningProgress>? progress = null)
        {
            CallCount++;
            return Task.FromResult(
                new PlanningResult(
                    Name,
                    request.InputPath,
                    request.OutputPath,
                    Succeeded: true,
                    ExitCode: 0,
                    LineCount: 1,
                    FileSizeBytes: 1,
                    Elapsed: TimeSpan.Zero,
                    StandardOutput: "fallback",
                    StandardError: string.Empty));
        }
    }
}
