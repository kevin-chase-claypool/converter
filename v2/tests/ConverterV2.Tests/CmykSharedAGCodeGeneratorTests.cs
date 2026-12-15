using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed partial class CmykSharedAGCodeGeneratorTests
{
    [Fact]
    public void Generator_writes_an_audited_rotating_shared_a_set()
    {
        var set = CmykSharedAGCodeGenerator.Generate(
            Prepared(),
            CreateProfile(),
            CreateOptions(),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(4, set.Programs.Count);
        Assert.True(
            set.Audit.Passed,
            string.Join(Environment.NewLine, set.Audit.Errors));
        Assert.StartsWith(
            "shared-a-",
            set.Schedule.Identity,
            StringComparison.Ordinal);
        Assert.True(
            set.Schedule.PeakDegrees > 0.0,
            $"expected a moving shared trajectory, got {set.Schedule}");
        Assert.Equal(
            set.Schedule.Identity,
            set.Audit.Identity.AScheduleIdentity);
        Assert.Contains(
            "shared_a_trajectory_pointwise",
            set.Audit.Scope);
        Assert.All(
            set.Programs,
            pair =>
            {
                var identity =
                    GCodeProgramIdentityReader.Read(pair.Value);
                Assert.True(identity.HasG54);
                Assert.Equal(
                    set.Schedule.Identity,
                    identity.AScheduleIdentity);
                Assert.Contains(
                    "(registration mark id=CORNER-NW arm=horizontal",
                    pair.Value,
                    StringComparison.Ordinal);
                Assert.Contains(
                    "shared A trajectory",
                    pair.Value,
                    StringComparison.Ordinal);
                Assert.DoesNotContain(
                    "A schedule fixed-bed-angle",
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

                var drawAValues = DrawAValues()
                    .Matches(pair.Value)
                    .Select(match => double.Parse(
                        match.Groups["a"].Value,
                        System.Globalization.CultureInfo.InvariantCulture))
                    .Distinct()
                    .ToArray();
                Assert.True(
                    drawAValues.Length > 1,
                    $"{pair.Key} did not emit a rotating A path");
            });
        Assert.All(
            set.Audit.Registration.Inks.Values,
            ink => Assert.Equal(4, ink.MarkCount));
    }

    [Fact]
    public void Ordinary_shared_a_screens_use_classic_cmyk_angles()
    {
        var set = CmykSharedAGCodeGenerator.Generate(
            Prepared(),
            CreateProfile(),
            CreateOptions(),
            TestContext.Current.CancellationToken);

        Assert.Equal(15.0, set.ScreenAnglesDegrees[CmykChannel.Cyan]);
        Assert.Equal(
            75.0,
            set.ScreenAnglesDegrees[CmykChannel.Magenta]);
        Assert.Equal(
            0.0,
            set.ScreenAnglesDegrees[CmykChannel.Yellow]);
        Assert.Equal(
            45.0,
            set.ScreenAnglesDegrees[CmykChannel.Black]);
    }

    [Fact]
    public void Shared_a_generator_applies_artwork_placement()
    {
        var baseline = CmykSharedAGCodeGenerator.Generate(
            Prepared(),
            CreateProfile(),
            CreateOptions(),
            TestContext.Current.CancellationToken);
        var moved = CmykSharedAGCodeGenerator.Generate(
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
    public async Task Generated_set_publishes_through_the_native_transaction()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-cmyk-shared-a-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var profile = CreateProfile();
            var options = CreateOptions();
            var set = CmykSharedAGCodeGenerator.Generate(
                Prepared(),
                profile,
                options,
                TestContext.Current.CancellationToken);
            var result = await new CmykSetPublisher().PublishAsync(
                new CmykSetPublicationRequest(
                    Path.Combine(directory, "art-cmyk.gcode"),
                    set.Programs,
                    profile with
                    {
                        Settings = profile.Settings with
                        {
                            Theta = profile.Settings.Theta with
                            {
                                Wrap = false
                            }
                        }
                    },
                    new CmykSetAuditOptions
                    {
                        ExpectedFrameCenterMm = set.FrameCenterMm,
                        ExpectedReachRadiusMm = 180.0,
                        ExpectedPenOffsetsMm = set.PenOffsetsMm
                    },
                    SourcePath: "synthetic-source.png",
                    SharedThetaTrajectory: set.Schedule,
                    SharedATrajectoryEvidence:
                        set.TrajectoryEvidence),
                TestContext.Current.CancellationToken);

            Assert.True(result.Audit.Passed);
            Assert.Equal(4, result.Programs.Count);
            Assert.True(File.Exists(result.ManifestPath));
            var manifest = await File.ReadAllTextAsync(
                result.ManifestPath,
                TestContext.Current.CancellationToken);
            Assert.Contains(
                "\"aTrajectoryMode\": \"shared_paper_x_schedule\"",
                manifest,
                StringComparison.Ordinal);
            Assert.Contains(
                $"\"fingerprint\": \"{set.Schedule.Fingerprint}\"",
                manifest,
                StringComparison.Ordinal);

            var mismatched = set.Schedule with
            {
                Fingerprint = "000000000000"
            };
            await Assert.ThrowsAsync<InvalidDataException>(
                () => new CmykSetPublisher().PublishAsync(
                    new CmykSetPublicationRequest(
                        Path.Combine(
                            directory,
                            "mismatched-cmyk.gcode"),
                        set.Programs,
                        profile with
                        {
                            Settings = profile.Settings with
                            {
                                Theta = profile.Settings.Theta with
                                {
                                    Wrap = false
                                }
                            }
                        },
                        new CmykSetAuditOptions
                        {
                            ExpectedFrameCenterMm =
                                set.FrameCenterMm,
                            ExpectedReachRadiusMm = 180.0,
                            ExpectedPenOffsetsMm =
                                set.PenOffsetsMm
                        },
                        SharedThetaTrajectory: mismatched),
                    TestContext.Current.CancellationToken));
            Assert.False(
                File.Exists(
                    Path.Combine(
                        directory,
                        "mismatched-cmyk-set.json")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Generated_programs_pass_the_saved_gcode_motion_guard()
    {
        var set = CmykSharedAGCodeGenerator.Generate(
            Prepared(),
            CreateProfile(),
            CreateOptions(),
            TestContext.Current.CancellationToken);
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-cmyk-shared-guard-{Guid.NewGuid():N}");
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

    [Fact]
    public void Row_locked_compensation_and_registration_audit_are_applied()
    {
        var profile = CreateProfile(
            Path.Combine(
                FixturePaths.Directory,
                "compensation-fixture.json"),
            rowLocked: true);
        var set = CmykSharedAGCodeGenerator.Generate(
            Prepared(),
            profile,
            CreateOptions(),
            TestContext.Current.CancellationToken);

        Assert.True(
            set.Audit.Passed,
            string.Join(Environment.NewLine, set.Audit.Errors));
        Assert.All(
            set.Programs.Values,
            gcode =>
            {
                Assert.Contains(
                    "row-locked projection max",
                    gcode,
                    StringComparison.Ordinal);
                Assert.Contains(
                    "A schedule " + set.Schedule.Identity,
                    gcode,
                    StringComparison.Ordinal);
            });
    }

    [Fact]
    public void Raw_compensation_and_registration_audit_are_applied()
    {
        var profile = CreateProfile(
            Path.Combine(
                FixturePaths.Directory,
                "compensation-fixture.json"));
        var set = CmykSharedAGCodeGenerator.Generate(
            Prepared(),
            profile,
            CreateOptions(),
            TestContext.Current.CancellationToken);

        Assert.True(
            set.Audit.Passed,
            string.Join(Environment.NewLine, set.Audit.Errors));
        Assert.All(
            set.Programs.Values,
            gcode =>
            {
                Assert.Contains(
                    "(bed compensation ",
                    gcode,
                    StringComparison.Ordinal);
                Assert.DoesNotContain(
                    "row-locked projection",
                    gcode,
                    StringComparison.Ordinal);
            });
    }

    [Fact]
    public void Cancellation_stops_generation()
    {
        using var cancellation =
            new CancellationTokenSource();
        cancellation.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(
            () => CmykSharedAGCodeGenerator.Generate(
                Prepared(),
                CreateProfile(),
                CreateOptions(),
                cancellation.Token));
    }

    [Fact]
    public void Reach_guard_blocks_page_crosses_outside_the_machine()
    {
        var exception =
            Assert.Throws<InvalidDataException>(
                () => CmykSharedAGCodeGenerator.Generate(
                    Prepared(
                        pageSizeMm: 300.0,
                        marginMm: 8.0),
                    CreateProfile(),
                    CreateOptions() with
                    {
                        PageWidthMm = 300.0,
                        PageHeightMm = 300.0,
                        FrameCenterMm = [150.0, 150.0],
                        ScreenSpacingMm = 20.0
                    },
                    TestContext.Current.CancellationToken));

        Assert.Contains(
            "native shared-A CMYK envelope",
            exception.Message,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(CmykFixedAngleScreenStyle.WavesEven)]
    [InlineData(CmykFixedAngleScreenStyle.WavesFixed)]
    [InlineData(CmykFixedAngleScreenStyle.WavesFidelity)]
    [InlineData(CmykFixedAngleScreenStyle.WavesColor)]
    public void Production_wave_screens_use_one_shared_rotating_a_schedule(
        CmykFixedAngleScreenStyle style)
    {
        var set = CmykSharedAGCodeGenerator.Generate(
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
        Assert.StartsWith(
            "shared-a-",
            set.Schedule.Identity,
            StringComparison.Ordinal);
        Assert.Contains(
            "shared_a_trajectory_pointwise",
            set.Audit.Scope);
        Assert.All(
            set.Programs,
            pair =>
            {
                Assert.Equal(
                    set.Schedule.Identity,
                    GCodeProgramIdentityReader
                        .Read(pair.Value)
                        .AScheduleIdentity);
                Assert.Contains(
                    "shared A trajectory",
                    pair.Value,
                    StringComparison.Ordinal);
                Assert.DoesNotContain(
                    "A schedule fixed-bed-angle",
                    pair.Value,
                    StringComparison.Ordinal);
                Assert.DoesNotContain(
                    "(initial A tilt",
                    pair.Value,
                    StringComparison.Ordinal);
            });
        Assert.Equal(
            45.0,
            set.ScreenAnglesDegrees[CmykChannel.Cyan]);
        if (style == CmykFixedAngleScreenStyle.WavesColor)
        {
            Assert.Equal(
                22.5,
                set.ScreenAnglesDegrees[CmykChannel.Magenta]);
            Assert.Equal(
                67.5,
                set.ScreenAnglesDegrees[CmykChannel.Yellow]);
            Assert.Equal(
                90.0,
                set.ScreenAnglesDegrees[CmykChannel.Black]);
        }
    }

    [Fact]
    public void Pointwise_audit_rejects_an_emitted_draw_move_with_the_wrong_a_angle()
    {
        var profile = CreateProfile();
        var set = CmykSharedAGCodeGenerator.Generate(
            Prepared(),
            profile,
            CreateOptions(),
            TestContext.Current.CancellationToken);
        var altered = new Dictionary<CmykChannel, string>(
            set.Programs);
        altered[CmykChannel.Magenta] =
            AlterFirstDrawA(
                altered[CmykChannel.Magenta],
                1.0);
        var audit = CmykSetAuditor.Audit(
            altered,
            profile with
            {
                Settings = profile.Settings with
                {
                    Theta = profile.Settings.Theta with
                    {
                        Wrap = false
                    }
                }
            },
            new CmykSetAuditOptions
            {
                ExpectedFrameCenterMm = set.FrameCenterMm,
                ExpectedReachRadiusMm = 180.0,
                ExpectedPenOffsetsMm = set.PenOffsetsMm,
                ExpectedSharedATrajectoryEvidence =
                    set.TrajectoryEvidence
            },
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(audit.Passed);
        Assert.Contains(
            audit.Errors,
            error => error.Contains(
                "m emitted draw A sequence hash",
                StringComparison.Ordinal));
    }

    private static PlannerSettingsProfile CreateProfile(
        string compensationPath = "",
        bool rowLocked = false)
    {
        var profile = PlannerSettingsProfiles.CreateDefault(
            compensationPath);
        return profile with
        {
            ProfileId = "native-cmyk-shared-a",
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
                    Mode = PlannerBedMotionMode.Optimized,
                    Resolver = PlannerThetaResolver.Rtheta,
                    OffsetDegrees = 0.0,
                    CenterHoldDiameterMm = 0.0,
                    MaximumStepDegrees = 15.0,
                    ParkedARotatesXY = true,
                    Wrap = true
                },
                Compensation =
                    profile.Settings.Compensation with
                    {
                        RowLocked = rowLocked
                    }
            }
        };
    }

    private static CmykSharedAGCodeOptions CreateOptions()
    {
        return new CmykSharedAGCodeOptions
        {
            PageWidthMm = 100.0,
            PageHeightMm = 100.0,
            MarginMm = 8.0,
            ScreenSpacingMm = 5.0,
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
        double pageSizeMm = 100.0,
        double marginMm = 5.0)
    {
        const int size = 24;
        var tone = new float[size * size];
        var depth = new float[size * size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var index = (y * size) + x;
                tone[index] = (float)(
                    0.48 +
                    (0.34 *
                     Math.Sin((x * 0.27) + (y * 0.15))));
                depth[index] =
                    (float)(0.20 + (0.70 * x / (size - 1.0)));
            }
        }
        var channels =
            new Dictionary<CmykChannel, float[]>();
        foreach (var channel in CmykSetContract.Channels)
        {
            var copy = (float[])tone.Clone();
            var offset =
                (int)channel *
                0.12f;
            for (var index = 0;
                 index < copy.Length;
                 index++)
            {
                copy[index] = Math.Clamp(
                    copy[index] + offset,
                    0.0f,
                    1.0f);
            }
            channels[channel] = copy;
        }
        return new CmykPreparedImage(
            new CmykImageGeometry(
                marginMm,
                marginMm,
                pageSizeMm - (2.0 * marginMm),
                pageSizeMm - (2.0 * marginMm),
                size,
                size,
                (pageSizeMm - (2.0 * marginMm)) / size),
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
            depth,
            new byte[size * size]);
    }

    private static string AlterFirstDrawA(
        string gcode,
        double delta)
    {
        var lines = gcode.Split('\n');
        var penDown = false;
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            if (Regex.IsMatch(
                    line,
                    @"(?:^|\s)M3(?:\.\d+)?(?:\s|$)",
                    RegexOptions.IgnoreCase))
            {
                penDown = true;
                continue;
            }
            if (!penDown ||
                !Regex.IsMatch(
                    line,
                    @"^(?:G0|G1)(?:\s|$)",
                    RegexOptions.IgnoreCase) ||
                !AWord().IsMatch(line))
            {
                continue;
            }
            lines[index] = AWord().Replace(
                line,
                match => (
                        double.Parse(
                            match.Groups["value"].Value,
                            System.Globalization.CultureInfo.InvariantCulture) +
                        delta).ToString(
                        "0.#####",
                        System.Globalization.CultureInfo.InvariantCulture),
                1);
            return string.Join('\n', lines);
        }
        throw new InvalidOperationException(
            "Fixture G-code contained no pen-down move.");
    }

    [GeneratedRegex(
        @"^G1\s+X-?[\d.]+\s+Y-?[\d.]+\s+A(?<a>-?[\d.]+)",
        RegexOptions.Multiline)]
    private static partial Regex DrawAValues();

    [GeneratedRegex(
        @"A(?<value>-?[\d.]+)",
        RegexOptions.CultureInvariant)]
    private static partial Regex AWord();
}
