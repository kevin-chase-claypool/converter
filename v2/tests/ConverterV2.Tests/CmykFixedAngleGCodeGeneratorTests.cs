using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class CmykFixedAngleGCodeGeneratorTests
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

                var tilt =
                    set.BedAnglesDegrees[pair.Key] *
                    profile.Settings.Theta.DriveRatio;
                var g1Lines = pair.Value
                    .Split('\n')
                    .Where(line =>
                        line.StartsWith(
                            "G1 ",
                            StringComparison.Ordinal))
                    .ToArray();
                var linesWithA = g1Lines
                    .Where(line =>
                        Regex.IsMatch(
                            line,
                            @"\sA-?[\d.]+"))
                    .ToArray();
                Assert.StartsWith(
                    "G1 X0 Y0 A0 ",
                    linesWithA[0],
                    StringComparison.Ordinal);
                if (Math.Abs(tilt) <= 1e-9)
                {
                    Assert.Single(linesWithA);
                }
                else
                {
                    Assert.Equal(2, linesWithA.Length);
                    Assert.StartsWith(
                        FormattableString.Invariant(
                            $"G1 X0 Y0 A{tilt:0.#####} "),
                        linesWithA[1],
                        StringComparison.Ordinal);
                }
                Assert.All(
                    g1Lines.Skip(linesWithA.Length),
                    line => Assert.DoesNotContain(
                        " A",
                        line,
                        StringComparison.Ordinal));
            });
        Assert.Single(
            set.Programs.Values
                .Select(program =>
                    program.Split('\n').Single(line =>
                        line.StartsWith(
                            "G1 X0 Y0 A0 ",
                            StringComparison.Ordinal)))
                .Distinct());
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
    public void Waves_color_programs_overlay_upright_in_the_paper_frame()
    {
        var options = CreateOptions() with
        {
            ScreenStyle = CmykFixedAngleScreenStyle.WavesColor,
            ScreenSpacingMm = 4.0,
            RespectPaperMask = false,
            PenOffsetsMm = CmykSetContract.Channels.ToDictionary(
                channel => channel,
                _ => new[] { 0.0, 0.0 })
        };

        var set = CmykFixedAngleGCodeGenerator.Generate(
            TopLeftPrepared(),
            CreateProfile(),
            options,
            TestContext.Current.CancellationToken);

        Assert.True(
            set.Audit.Passed,
            string.Join(Environment.NewLine, set.Audit.Errors));
        var registration =
            CmykRegistrationGeometry.Crosses(
                options.PageWidthMm,
                options.PageHeightMm,
                options.MarginMm);
        Assert.All(
            registration.Where(
                cross => cross.MarkId is
                    "CORNER-NW" or
                    "CORNER-NE"),
            cross => Assert.True(
                cross.CenterMm[1] >
                (options.PageHeightMm / 2.0)));
        Assert.All(
            registration.Where(
                cross => cross.MarkId is
                    "CORNER-SW" or
                    "CORNER-SE"),
            cross => Assert.True(
                cross.CenterMm[1] <
                (options.PageHeightMm / 2.0)));
        var centers = new Dictionary<CmykChannel, Point2>();
        foreach (var channel in CmykSetContract.Channels)
        {
            var points = DrawPointsInPaperFrame(
                set.Programs[channel],
                set.BedAnglesDegrees[channel],
                set.FrameCenterMm);
            Assert.NotEmpty(points);
            var center = new Point2(
                points.Average(point => point.X),
                points.Average(point => point.Y));
            centers[channel] = center;

            Assert.InRange(center.X, 15.0, 40.0);
            Assert.InRange(center.Y, 60.0, 85.0);
        }

        var reference = centers[CmykChannel.Black];
        Assert.All(
            centers.Values,
            center =>
            {
                Assert.InRange(
                    Math.Abs(center.X - reference.X),
                    0.0,
                    3.0);
                Assert.InRange(
                    Math.Abs(center.Y - reference.Y),
                    0.0,
                    3.0);
            });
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

    [Fact]
    public void Fixed_color_wave_uses_per_angle_row_locked_compensation()
    {
        var profile = CreateProfile(
            Path.Combine(
                FixturePaths.Directory,
                "compensation-fixture.json"),
            rowLocked: true);
        var set = CmykFixedAngleGCodeGenerator.Generate(
            Prepared(),
            profile,
            CreateOptions() with
            {
                ScreenStyle =
                    CmykFixedAngleScreenStyle.WavesColor
            },
            TestContext.Current.CancellationToken);

        Assert.True(
            set.Audit.Passed,
            string.Join(Environment.NewLine, set.Audit.Errors));
        Assert.True(set.RowLockedCompensation);
        var expectedRowAngles = new Dictionary<CmykChannel, double>
        {
            [CmykChannel.Cyan] = 45.0,
            [CmykChannel.Magenta] = 22.5,
            [CmykChannel.Yellow] = 67.5,
            [CmykChannel.Black] = 90.0
        };
        foreach (var channel in CmykSetContract.Channels)
        {
            var gcode = set.Programs[channel];
            Assert.Contains(
                "row-locked projection max",
                gcode,
                StringComparison.Ordinal);
            Assert.Contains(
                FormattableString.Invariant(
                    $"at row angle {expectedRowAngles[channel]:0.000} deg"),
                gcode,
                StringComparison.Ordinal);
            Assert.Contains(
                "shared translation 0.000,0.000 mm",
                gcode,
                StringComparison.Ordinal);
            Assert.Equal(
                expectedRowAngles[channel],
                set.ScreenAnglesDegrees[channel]);
        }
        Assert.Equal(
            [45.0, 67.5, 22.5, 0.0],
            CmykSetContract.Channels
                .Select(channel => set.BedAnglesDegrees[channel])
                .ToArray());
    }

    [Fact]
    public void Fixed_wave_can_omit_registration_fiducials_and_marks_audit_unverified()
    {
        var profile = CreateProfile(
            Path.Combine(
                FixturePaths.Directory,
                "compensation-fixture.json"),
            rowLocked: true);
        var set = CmykFixedAngleGCodeGenerator.Generate(
            Prepared(),
            profile,
            CreateOptions() with
            {
                ScreenStyle =
                    CmykFixedAngleScreenStyle.WavesColor,
                IncludeRegistrationMarks = false
            },
            TestContext.Current.CancellationToken);

        Assert.True(
            set.Audit.Passed,
            string.Join(Environment.NewLine, set.Audit.Errors));
        Assert.False(set.RegistrationMarksIncluded);
        Assert.False(set.Audit.Registration.Evaluated);
        Assert.Equal(
            "registration fiducials disabled; physical registration unverified",
            set.Audit.Registration.PhysicalOverlay);
        Assert.Contains(
            "physical_registration_unverified",
            set.Audit.Scope);
        Assert.DoesNotContain(
            "registration_marks",
            set.Audit.Scope);
        Assert.All(
            set.Programs.Values,
            gcode =>
            {
                Assert.DoesNotContain(
                    "(registration mark id=",
                    gcode,
                    StringComparison.Ordinal);
                Assert.Contains(
                    "A schedule fixed-bed-angle-per-layer",
                    gcode,
                    StringComparison.Ordinal);
            });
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
    public void Color_match_wave_uses_machine_y_rows_and_initial_parked_tilts()
    {
        var profile = CreateProfile();
        var set = CmykFixedAngleGCodeGenerator.Generate(
            Prepared(),
            profile,
            CreateOptions() with
            {
                ScreenStyle =
                    CmykFixedAngleScreenStyle.WavesColor
            },
            TestContext.Current.CancellationToken);
        var expectedScreen = new Dictionary<CmykChannel, double>
        {
            [CmykChannel.Cyan] = 45.0,
            [CmykChannel.Magenta] = 22.5,
            [CmykChannel.Yellow] = 67.5,
            [CmykChannel.Black] = 90.0
        };
        var expectedBed = new Dictionary<CmykChannel, double>
        {
            [CmykChannel.Cyan] = 45.0,
            [CmykChannel.Magenta] = 67.5,
            [CmykChannel.Yellow] = 22.5,
            [CmykChannel.Black] = 0.0
        };

        Assert.True(
            set.Audit.Passed,
            string.Join(Environment.NewLine, set.Audit.Errors));
        foreach (var channel in CmykSetContract.Channels)
        {
            Assert.Equal(
                expectedScreen[channel],
                set.ScreenAnglesDegrees[channel]);
            Assert.Equal(
                expectedBed[channel],
                set.BedAnglesDegrees[channel]);
            Assert.Equal(
                90.0,
                (set.ScreenAnglesDegrees[channel] +
                 set.BedAnglesDegrees[channel]) %
                180.0);
            var program = set.Programs[channel];
            Assert.Contains(
                "G1 X0 Y0 A0 ",
                program,
                StringComparison.Ordinal);
            var motorAngle =
                expectedBed[channel] *
                profile.Settings.Theta.DriveRatio;
            if (Math.Abs(motorAngle) > 1e-9)
            {
                Assert.Contains(
                    FormattableString.Invariant(
                        $"G1 X0 Y0 A{motorAngle:0.#####} "),
                    program,
                    StringComparison.Ordinal);
            }
            var afterOrigin = program
                .Split('\n')
                .Where(line => line.StartsWith(
                    "G1 ",
                    StringComparison.Ordinal))
                .SkipWhile(line => !line.StartsWith(
                    "G1 X0 Y0 A0 ",
                    StringComparison.Ordinal))
                .Skip(Math.Abs(motorAngle) > 1e-9 ? 2 : 1);
            Assert.All(
                afterOrigin,
                line => Assert.DoesNotContain(
                    " A",
                    line,
                    StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Color_match_wave_rows_span_machine_y_not_machine_x(
        bool rowLocked)
    {
        var set = CmykFixedAngleGCodeGenerator.Generate(
            Prepared(),
            CreateProfile(
                rowLocked
                    ? Path.Combine(
                        FixturePaths.Directory,
                        "compensation-fixture.json")
                    : "",
                rowLocked),
            CreateOptions() with
            {
                ScreenStyle =
                    CmykFixedAngleScreenStyle.WavesColor
            },
            TestContext.Current.CancellationToken);
        var coordinate = new Regex(
            @"^G1\s+X(?<x>-?[\d.]+)\s+Y(?<y>-?[\d.]+)",
            RegexOptions.Multiline);

        foreach (var (channel, program) in set.Programs)
        {
            var longest = program
                .Split("(contour ", StringSplitOptions.None)
                .Skip(1)
                .Select(section =>
                {
                    var penStart = section.IndexOf(
                        "M3",
                        StringComparison.Ordinal);
                    var penEnd = section.IndexOf(
                        "M5",
                        penStart + 2,
                        StringComparison.Ordinal);
                    if (penStart < 0 || penEnd < 0)
                    {
                        return (X: 0.0, Y: 0.0);
                    }
                    var points = coordinate
                        .Matches(
                            section.Substring(
                                penStart,
                                penEnd - penStart))
                        .Select(match => (
                            X: double.Parse(
                                match.Groups["x"].Value,
                                CultureInfo.InvariantCulture),
                            Y: double.Parse(
                                match.Groups["y"].Value,
                                CultureInfo.InvariantCulture)))
                        .ToArray();
                    if (points.Length < 2)
                    {
                        return (X: 0.0, Y: 0.0);
                    }
                    return (
                        X: points.Max(point => point.X) -
                           points.Min(point => point.X),
                        Y: points.Max(point => point.Y) -
                           points.Min(point => point.Y));
                })
                .OrderByDescending(span => span.Y)
                .First();

            Assert.True(
                longest.Y > longest.X * 5.0,
                $"{channel} longest row spans X={longest.X:0.###}, Y={longest.Y:0.###} mm.");
        }
    }

    [Fact]
    public void Color_match_wave_gcode_alternates_rows_with_local_pen_up_travel()
    {
        var set = CmykFixedAngleGCodeGenerator.Generate(
            Prepared(),
            CreateProfile(),
            CreateOptions() with
            {
                ScreenStyle =
                    CmykFixedAngleScreenStyle.WavesColor
            },
            TestContext.Current.CancellationToken);
        var coordinate = new Regex(
            @"^G1\s+X(?<x>-?[\d.]+)\s+Y(?<y>-?[\d.]+)",
            RegexOptions.Multiline);

        foreach (var (channel, program) in set.Programs)
        {
            var contours = program
                .Split("(contour ", StringSplitOptions.None)
                .Skip(1)
                .Select(section =>
                {
                    var penStart = section.IndexOf(
                        "M3",
                        StringComparison.Ordinal);
                    var penEnd = section.IndexOf(
                        "M5",
                        penStart + 2,
                        StringComparison.Ordinal);
                    if (penStart < 0 || penEnd < 0)
                    {
                        return ((Point2 Start, Point2 End)?)null;
                    }

                    var points = coordinate
                        .Matches(
                            section.Substring(
                                penStart,
                                penEnd - penStart))
                        .Select(match => new Point2(
                            double.Parse(
                                match.Groups["x"].Value,
                                CultureInfo.InvariantCulture),
                            double.Parse(
                                match.Groups["y"].Value,
                                CultureInfo.InvariantCulture)))
                        .ToArray();
                    return points.Length >= 2
                        ? (points[0], points[^1])
                        : null;
                })
                .Where(contour => contour is not null)
                .Select(contour => contour!.Value)
                .ToArray();

            Assert.True(
                contours.Length >= 4,
                $"{channel} produced only {contours.Length} wave contours.");
            var maximumSpan = contours
                .Max(contour =>
                    contour.Start.DistanceTo(contour.End));
            Assert.True(
                maximumSpan > 50.0,
                $"{channel} wave rows spanned only {maximumSpan:0.###} mm.");
            for (var index = 1;
                 index < contours.Length;
                 index++)
            {
                var previous = contours[index - 1];
                var current = contours[index];
                var previousVector =
                    previous.End - previous.Start;
                var currentVector =
                    current.End - current.Start;
                var directionDot =
                    (previousVector.X * currentVector.X) +
                    (previousVector.Y * currentVector.Y);
                Assert.True(
                    directionDot < 0.0,
                    $"{channel} contours {index - 1}/{index} did not alternate direction.");

                var travel = previous.End.DistanceTo(current.Start);
                Assert.True(
                    travel < maximumSpan * 0.15,
                    $"{channel} row travel {travel:0.###} mm was not local to the {maximumSpan:0.###} mm maximum row span.");
            }
        }
    }

    [Theory]
    [InlineData(CmykFixedAngleScreenStyle.Rectilinear)]
    [InlineData(CmykFixedAngleScreenStyle.Lines)]
    [InlineData(CmykFixedAngleScreenStyle.Crosshatch)]
    [InlineData(CmykFixedAngleScreenStyle.Halftone)]
    [InlineData(CmykFixedAngleScreenStyle.Gyroid)]
    [InlineData(CmykFixedAngleScreenStyle.Contours)]
    [InlineData(CmykFixedAngleScreenStyle.Tsp)]
    [InlineData(CmykFixedAngleScreenStyle.WavesEven)]
    [InlineData(CmykFixedAngleScreenStyle.WavesFixed)]
    [InlineData(CmykFixedAngleScreenStyle.WavesFidelity)]
    [InlineData(CmykFixedAngleScreenStyle.WavesColor)]
    public void Every_production_screen_uses_cumulative_parked_angles(
        CmykFixedAngleScreenStyle style)
    {
        var profile = CreateProfile();
        var set = CmykFixedAngleGCodeGenerator.Generate(
            Prepared(),
            profile,
            CreateOptions() with
            {
                ScreenStyle = style
            },
            TestContext.Current.CancellationToken);
        var expected = new Dictionary<CmykChannel, double>
        {
            [CmykChannel.Cyan] = 45.0,
            [CmykChannel.Magenta] = 67.5,
            [CmykChannel.Yellow] = 22.5,
            [CmykChannel.Black] = 0.0
        };

        Assert.True(
            set.Audit.Passed,
            string.Join(Environment.NewLine, set.Audit.Errors));
        foreach (var channel in CmykSetContract.Channels)
        {
            Assert.Equal(
                expected[channel],
                set.BedAnglesDegrees[channel]);
            var linesWithA = set.Programs[channel]
                .Split('\n')
                .Where(line =>
                    line.StartsWith(
                        "G1 ",
                        StringComparison.Ordinal) &&
                    Regex.IsMatch(
                        line,
                        @"\sA-?[\d.]+"))
                .ToArray();
            Assert.StartsWith(
                "G1 X0 Y0 A0 ",
                linesWithA[0],
                StringComparison.Ordinal);
            var motorAngle =
                expected[channel] *
                profile.Settings.Theta.DriveRatio;
            if (Math.Abs(motorAngle) <= 1e-9)
            {
                Assert.Single(linesWithA);
            }
            else
            {
                Assert.Equal(2, linesWithA.Length);
                Assert.StartsWith(
                    FormattableString.Invariant(
                        $"G1 X0 Y0 A{motorAngle:0.#####} "),
                    linesWithA[1],
                    StringComparison.Ordinal);
            }
        }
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
        Assert.Equal(45.0, set.BedAnglesDegrees[CmykChannel.Cyan]);
        Assert.Equal(67.5, set.BedAnglesDegrees[CmykChannel.Magenta]);
        Assert.Equal(22.5, set.BedAnglesDegrees[CmykChannel.Yellow]);
        Assert.Equal(0.0, set.BedAnglesDegrees[CmykChannel.Black]);
        Assert.All(
            set.ScreenStats.Values,
            stats => Assert.Equal("waves_zero", stats.Pattern));
    }

    private static PlannerSettingsProfile CreateProfile(
        string compensationPath = "",
        bool rowLocked = false)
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
                },
                Compensation =
                    profile.Settings.Compensation with
                    {
                        RowLocked = rowLocked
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

    private static CmykPreparedImage TopLeftPrepared()
    {
        const int size = 32;
        var tone = new float[size * size];
        for (var row = 0; row < 16; row++)
        {
            for (var column = 0; column < 16; column++)
            {
                tone[(row * size) + column] = 0.85f;
            }
        }
        var depth = (float[])tone.Clone();
        var channels =
            CmykSetContract.Channels.ToDictionary(
                channel => channel,
                _ => (float[])tone.Clone());
        return new CmykPreparedImage(
            new CmykImageGeometry(
                5.0,
                5.0,
                90.0,
                90.0,
                size,
                size,
                90.0 / size),
            new CmykRgbImage(
                size,
                size,
                Enumerable.Repeat(1.0f, size * size * 3).ToArray()),
            new CmykToneSet(size, size, channels),
            depth,
            new byte[size * size]);
    }

    private static Point2[] DrawPointsInPaperFrame(
        string program,
        double bedAngleDegrees,
        double[] frameCenterMm)
    {
        var radians = bedAngleDegrees * Math.PI / 180.0;
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        var points = new List<Point2>();
        foreach (var line in program.Split('\n'))
        {
            if (line.StartsWith("(registration mark", StringComparison.Ordinal))
            {
                break;
            }
            if (!line.Contains("(draw)", StringComparison.Ordinal))
            {
                continue;
            }
            var match = Regex.Match(
                line,
                @"\bX(-?\d+(?:\.\d+)?)\s+Y(-?\d+(?:\.\d+)?)");
            Assert.True(
                match.Success,
                $"Draw line does not contain fixed X/Y coordinates: {line}");
            var machineX = double.Parse(
                match.Groups[1].Value,
                CultureInfo.InvariantCulture);
            var machineY = double.Parse(
                match.Groups[2].Value,
                CultureInfo.InvariantCulture);
            points.Add(
                new Point2(
                    (machineX * cosine) +
                    (machineY * sine) +
                    frameCenterMm[0],
                    (-machineX * sine) +
                    (machineY * cosine) +
                    frameCenterMm[1]));
        }
        return points.ToArray();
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

}
