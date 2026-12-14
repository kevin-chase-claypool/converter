using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed partial class CmykFixedAngleGCodeGeneratorTests
{
    [Fact]
    public void Generator_writes_an_audited_four_program_fixed_angle_set()
    {
        var profile = CreateProfile();
        var options = CreateOptions();

        var set = CmykFixedAngleGCodeGenerator.Generate(
            Prepared(),
            profile,
            options,
            TestContext.Current.CancellationToken);

        Assert.Equal(4, set.Programs.Count);
        Assert.True(
            set.Audit.Passed,
            string.Join(Environment.NewLine, set.Audit.Errors));
        Assert.Equal([50.0, 50.0], set.FrameCenterMm);
        Assert.All(
            set.Programs,
            pair =>
            {
                var identity =
                    GCodeProgramIdentityReader.Read(pair.Value);
                Assert.True(identity.HasG54);
                Assert.Equal(
                    new[] { 50.0, 50.0 },
                    identity.FrameCenterMm);
                Assert.Equal(
                    180.0,
                    identity.MachineReachRadiusMm);
                Assert.Equal(
                    179.9,
                    identity.PlanningRadiusMm);
                Assert.Equal(
                    "fixed-bed-angle-per-layer",
                    identity.AScheduleIdentity);
                Assert.Contains(
                    "(registration mark id=CORNER-NW arm=horizontal",
                    pair.Value,
                    StringComparison.Ordinal);
                Assert.Contains("M3", pair.Value, StringComparison.Ordinal);
                Assert.Contains("M5", pair.Value, StringComparison.Ordinal);
                Assert.Contains(
                    "G53 G1",
                    pair.Value,
                    StringComparison.Ordinal);
                Assert.DoesNotContain(
                    "P111",
                    pair.Value,
                    StringComparison.Ordinal);
                Assert.DoesNotContain(
                    "P100",
                    pair.Value,
                    StringComparison.Ordinal);

                var aValues = DrawAValues()
                    .Matches(pair.Value)
                    .Select(
                        match => double.Parse(
                            match.Groups["a"].Value,
                            CultureInfo.InvariantCulture))
                    .Distinct()
                    .ToArray();
                Assert.Single(aValues);
                Assert.Equal(
                    set.BedAnglesDegrees[pair.Key] *
                    profile.Settings.Theta.DriveRatio,
                    aValues[0],
                    4);
            });
        Assert.All(
            set.Audit.Registration.Inks.Values,
            ink => Assert.Equal(4, ink.MarkCount));
    }

    [Fact]
    public void Fixed_angle_generator_applies_artwork_placement()
    {
        var baseline = CmykFixedAngleGCodeGenerator.Generate(
            Prepared(),
            CreateProfile(),
            CreateOptions(),
            TestContext.Current.CancellationToken);
        var moved = CmykFixedAngleGCodeGenerator.Generate(
            Prepared(),
            CreateProfile(),
            CreateOptions() with
            {
                ArtworkFitMode = PlannerFitMode.Manual,
                ArtworkScale = 1.05,
                PlacementOffsetXmm = 1.0,
                PlacementOffsetYmm = -1.0
            },
            TestContext.Current.CancellationToken);

        Assert.True(
            moved.Audit.Passed,
            string.Join(
                Environment.NewLine,
                moved.Audit.Errors));
        Assert.NotEqual(
            baseline.Programs[CmykChannel.Cyan],
            moved.Programs[CmykChannel.Cyan]);
        static string RegistrationLine(string program)
        {
            return program
                .Split('\n')
                .First(
                    line => line.StartsWith(
                        "(registration mark id=CORNER-NW arm=horizontal",
                        StringComparison.Ordinal));
        }
        Assert.Equal(
            RegistrationLine(
                baseline.Programs[CmykChannel.Cyan]),
            RegistrationLine(
                moved.Programs[CmykChannel.Cyan]));
    }

    [Fact]
    public void Manual_downscale_enforces_wave_clearance_after_scaling()
    {
        var exception =
            Assert.Throws<ArgumentOutOfRangeException>(
                () => CmykFixedAngleGCodeGenerator.Generate(
                    Prepared(),
                    CreateProfile(),
                    CreateOptions() with
                    {
                        ScreenStyle =
                            CmykFixedAngleScreenStyle.WavesEven,
                        ScreenSpacingMm = 0.7,
                        ArtworkFitMode = PlannerFitMode.Manual,
                        ArtworkScale = 0.5
                    },
                    TestContext.Current.CancellationToken));

        Assert.Contains(
            "pitch",
            exception.Message,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Generated_set_publishes_through_the_native_transaction()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-cmyk-gcode-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var profile = CreateProfile();
            var options = CreateOptions();
            var set = CmykFixedAngleGCodeGenerator.Generate(
                Prepared(),
                profile,
                options,
                TestContext.Current.CancellationToken);
            var result = await new CmykSetPublisher().PublishAsync(
                new CmykSetPublicationRequest(
                    Path.Combine(directory, "art-cmyk.gcode"),
                    set.Programs,
                    profile,
                    new CmykSetAuditOptions
                    {
                        ExpectedFrameCenterMm = set.FrameCenterMm,
                        ExpectedReachRadiusMm = 180.0,
                        ExpectedPenOffsetsMm = set.PenOffsetsMm
                    },
                    SourcePath: "synthetic-source.png"),
                TestContext.Current.CancellationToken);

            Assert.True(result.Audit.Passed);
            Assert.Equal(4, result.Programs.Count);
            Assert.True(File.Exists(result.ManifestPath));
            Assert.All(
                result.Programs,
                program => Assert.True(File.Exists(program.Path)));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Generator_inverts_raw_bed_compensation_in_the_shared_audit()
    {
        var profile = CreateProfile(
            Path.Combine(
                FixturePaths.Directory,
                "compensation-fixture.json"));
        var set = CmykFixedAngleGCodeGenerator.Generate(
            Prepared(),
            profile,
            CreateOptions(),
            TestContext.Current.CancellationToken);

        Assert.True(
            set.Audit.Passed,
            string.Join(Environment.NewLine, set.Audit.Errors));
        Assert.All(
            set.Programs.Values,
            gcode => Assert.Contains(
                "(bed compensation ",
                gcode,
                StringComparison.Ordinal));
        Assert.All(
            set.Audit.Registration.Inks.Values,
            ink => Assert.True(
                ink.MaximumResidualMm < 2e-4,
                string.Join(Environment.NewLine, ink.Errors)));
    }

    [Fact]
    public void Reach_guard_blocks_page_crosses_outside_the_machine()
    {
        var profile = CreateProfile();
        var options = CreateOptions() with
        {
            PageWidthMm = 400.0,
            PageHeightMm = 400.0,
            FrameCenterMm = [200.0, 200.0]
        };

        var exception = Assert.Throws<InvalidDataException>(
            () => CmykFixedAngleGCodeGenerator.Generate(
                Prepared(
                    pageWidth: 400.0,
                    pageHeight: 400.0),
                profile,
                options,
                TestContext.Current.CancellationToken));

        Assert.Contains(
            "native CMYK envelope",
            exception.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Cancellation_stops_generation()
    {
        using var cancellation =
            new CancellationTokenSource();
        cancellation.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(
            () => CmykFixedAngleGCodeGenerator.Generate(
                Prepared(),
                CreateProfile(),
                CreateOptions(),
                cancellation.Token));
    }

    [Fact]
    public async Task Generated_programs_pass_the_saved_gcode_motion_guard()
    {
        await AssertProgramsPassMotionGuardAsync(
            CmykFixedAngleGCodeGenerator.Generate(
                Prepared(),
                CreateProfile(),
                CreateOptions(),
                TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(CmykFixedAngleScreenStyle.WavesFixed)]
    [InlineData(CmykFixedAngleScreenStyle.WavesColor)]
    public async Task Generated_wave_programs_pass_the_saved_gcode_motion_guard(
        CmykFixedAngleScreenStyle style)
    {
        await AssertProgramsPassMotionGuardAsync(
            CmykFixedAngleGCodeGenerator.Generate(
                Prepared(),
                CreateProfile(),
                CreateOptions() with
                {
                    ScreenStyle = style
                },
                TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(CmykFixedAngleScreenStyle.Lines, "lines")]
    [InlineData(
        CmykFixedAngleScreenStyle.Crosshatch,
        "crosshatch")]
    [InlineData(CmykFixedAngleScreenStyle.Halftone, "halftone")]
    [InlineData(CmykFixedAngleScreenStyle.Gyroid, "gyroid")]
    [InlineData(CmykFixedAngleScreenStyle.Contours, "contours")]
    [InlineData(CmykFixedAngleScreenStyle.Stipple, "stipple")]
    [InlineData(CmykFixedAngleScreenStyle.Tsp, "tsp")]
    [InlineData(
        CmykFixedAngleScreenStyle.WavesEven,
        "waves_even")]
    [InlineData(
        CmykFixedAngleScreenStyle.WavesFixed,
        "waves_fixed")]
    [InlineData(
        CmykFixedAngleScreenStyle.WavesFidelity,
        "waves_fidelity")]
    [InlineData(
        CmykFixedAngleScreenStyle.WavesColor,
        "waves_color")]
    [InlineData(
        CmykFixedAngleScreenStyle.Waves,
        "waves")]
    [InlineData(
        CmykFixedAngleScreenStyle.WavesZero,
        "waves_zero")]
    public void Generator_routes_additional_line_styles(
        CmykFixedAngleScreenStyle style,
        string pattern)
    {
        var options = CreateOptions() with
        {
            ScreenStyle = style,
            CrosshatchLevels = 4,
            Seed = 7,
            AllowVariableWaveSpacing =
                style is
                    CmykFixedAngleScreenStyle.Waves or
                    CmykFixedAngleScreenStyle.WavesZero
        };

        var set = CmykFixedAngleGCodeGenerator.Generate(
            Prepared(),
            CreateProfile(),
            options,
            TestContext.Current.CancellationToken);

        Assert.True(
            set.Audit.Passed,
            string.Join(Environment.NewLine, set.Audit.Errors));
        Assert.All(
            set.ScreenStats.Values,
            stats => Assert.Equal(pattern, stats.Pattern));
        if (style is
            CmykFixedAngleScreenStyle.Stipple or
            CmykFixedAngleScreenStyle.Tsp)
        {
            Assert.True(
                set.ScreenStats.Values
                    .Select(stats => stats.RowRuns)
                    .Distinct()
                    .Count() > 1);
        }
        Assert.All(
            set.Programs.Values,
            gcode => Assert.Contains(
                "CORNER-SE arm=vertical",
                gcode,
                StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(
        CmykFixedAngleScreenStyle.WavesFidelity,
        "waves_fidelity")]
    [InlineData(
        CmykFixedAngleScreenStyle.WavesColor,
        "waves_color")]
    public void Wave_generator_uses_the_production_angle_map(
        CmykFixedAngleScreenStyle style,
        string pattern)
    {
        var set = CmykFixedAngleGCodeGenerator.Generate(
            Prepared(),
            CreateProfile(),
            CreateOptions() with
            {
                ScreenStyle = style
            },
            TestContext.Current.CancellationToken);

        Assert.True(
            set.Audit.Passed,
            string.Join(Environment.NewLine, set.Audit.Errors));
        Assert.Equal(45.0, set.ScreenAnglesDegrees[CmykChannel.Cyan]);
        Assert.Equal(
            67.5,
            set.ScreenAnglesDegrees[CmykChannel.Magenta]);
        Assert.Equal(
            22.5,
            set.ScreenAnglesDegrees[CmykChannel.Yellow]);
        Assert.Equal(0.0, set.ScreenAnglesDegrees[CmykChannel.Black]);
        Assert.All(
            CmykSetContract.Channels,
            channel => Assert.Equal(
                set.ScreenAnglesDegrees[channel],
                set.BedAnglesDegrees[channel]));
        Assert.All(
            set.ScreenStats.Values,
            stats => Assert.Equal(pattern, stats.Pattern));
    }

    [Fact]
    public void Legacy_wave_diagnostics_keep_the_ordinary_angle_map()
    {
        var set = CmykFixedAngleGCodeGenerator.Generate(
            Prepared(),
            CreateProfile(),
            CreateOptions() with
            {
                ScreenStyle =
                    CmykFixedAngleScreenStyle.WavesZero,
                AllowVariableWaveSpacing = true
            },
            TestContext.Current.CancellationToken);

        Assert.True(
            set.Audit.Passed,
            string.Join(Environment.NewLine, set.Audit.Errors));
        Assert.Equal(22.5, set.ScreenAnglesDegrees[CmykChannel.Cyan]);
        Assert.Equal(
            67.5,
            set.ScreenAnglesDegrees[CmykChannel.Magenta]);
        Assert.Equal(
            0.0,
            set.ScreenAnglesDegrees[CmykChannel.Yellow]);
        Assert.Equal(45.0, set.ScreenAnglesDegrees[CmykChannel.Black]);
        Assert.All(
            set.ScreenStats.Values,
            stats => Assert.Equal("waves_zero", stats.Pattern));
    }

    private static PlannerSettingsProfile CreateProfile(
        string compensationPath = "")
    {
        var profile = PlannerSettingsProfiles.CreateDefault(
            compensationPath);
        return profile with
        {
            ProfileId = "native-cmyk-fixed-angle",
            Settings = profile.Settings with
            {
                Artwork = profile.Settings.Artwork with
                {
                    FitMode = PlannerFitMode.Manual,
                    FrameCenterMm = [50.0, 50.0]
                },
                Pen = profile.Settings.Pen with
                {
                    ToolheadStatusHandshake = false
                },
                Theta = profile.Settings.Theta with
                {
                    Mode = PlannerBedMotionMode.Fixed,
                    OffsetDegrees = 0.0,
                    ParkedARotatesXY = true
                }
            }
        };
    }

    private static CmykFixedAngleGCodeOptions CreateOptions()
    {
        return new CmykFixedAngleGCodeOptions
        {
            PageWidthMm = 100.0,
            PageHeightMm = 100.0,
            MarginMm = 8.0,
            ScreenSpacingMm = 4.0,
            FrameCenterMm = [50.0, 50.0],
            PenOffsetsMm = new Dictionary<CmykChannel, double[]>
            {
                [CmykChannel.Cyan] = [0.0, 0.0],
                [CmykChannel.Magenta] = [0.30, -0.20],
                [CmykChannel.Yellow] = [-0.15, 0.25],
                [CmykChannel.Black] = [0.10, 0.05]
            }
        };
    }

    private static CmykPreparedImage Prepared(
        double pageWidth = 100.0,
        double pageHeight = 100.0)
    {
        const int size = 32;
        var tone = Enumerable.Repeat(
                0.55f,
                size * size)
            .ToArray();
        var channels =
            CmykSetContract.Channels.ToDictionary(
                channel => channel,
                _ => (float[])tone.Clone());
        return new CmykPreparedImage(
            new CmykImageGeometry(
                5.0,
                5.0,
                pageWidth - 10.0,
                pageHeight - 10.0,
                size,
                size,
                (pageWidth - 10.0) / size),
            new CmykRgbImage(
                size,
                size,
                Enumerable.Repeat(
                        1.0f,
                        size * size * 3)
                    .ToArray()),
            new CmykToneSet(
                size,
                size,
                channels),
            Enumerable.Repeat(
                    0.55f,
                    size * size)
                .ToArray(),
            new byte[size * size]);
    }

    private static async Task AssertProgramsPassMotionGuardAsync(
        CmykFixedAngleProgramSet set)
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-cmyk-guard-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            foreach (var (channel, gcode) in set.Programs)
            {
                var path = Path.Combine(
                    directory,
                    $"{CmykSetContract.ShortName(channel)}.gcode");
                await File.WriteAllTextAsync(
                    path,
                    gcode,
                    TestContext.Current.CancellationToken);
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
                startInfo.ArgumentList.Add(path);
                startInfo.ArgumentList.Add("--strict");
                using var process = Process.Start(startInfo);
                Assert.NotNull(process);
                var cancellationToken =
                    TestContext.Current.CancellationToken;
                var output =
                    process.StandardOutput.ReadToEndAsync(
                        cancellationToken);
                var error =
                    process.StandardError.ReadToEndAsync(
                        cancellationToken);
                await process.WaitForExitAsync(cancellationToken);
                var standardOutput = await output;
                var standardError = await error;
                Assert.True(
                    process.ExitCode == 0,
                    $"{channel}: {standardError}{Environment.NewLine}{standardOutput}");
                Assert.Contains(
                    "PASS: within the bed-step cap",
                    standardOutput,
                    StringComparison.Ordinal);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [GeneratedRegex(
        @"^G1\s+X-?[\d.]+\s+Y-?[\d.]+\s+A(?<a>-?[\d.]+)",
        RegexOptions.Multiline)]
    private static partial Regex DrawAValues();
}
