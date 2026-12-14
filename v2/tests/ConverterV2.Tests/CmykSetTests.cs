using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class CmykSetTests
{
    private static readonly (string Id, double X, double Y)[] MarkCenters =
    [
        ("CORNER-NW", -15.0, 10.0),
        ("CORNER-NE", 15.0, 10.0),
        ("CORNER-SW", -15.0, -10.0),
        ("CORNER-SE", 15.0, -10.0)
    ];

    [Fact]
    public void Registered_four_ink_set_passes_identity_and_registration()
    {
        var profile = CreateProfile();
        var programs = CreateRegisteredPrograms(profile);
        var options = new CmykSetAuditOptions
        {
            ExpectedPenOffsetsMm = PenOffsets()
        };

        var audit = CmykSetAuditor.Audit(
            programs,
            profile,
            options,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(audit.Passed, string.Join(Environment.NewLine, audit.Errors));
        Assert.True(audit.Identity.Passed);
        Assert.True(audit.Registration.Passed);
        Assert.Equal(4, audit.Registration.MarkIds.Count);
        Assert.All(
            audit.Registration.Inks.Values,
            ink =>
            {
                Assert.True(ink.Passed, string.Join(Environment.NewLine, ink.Errors));
                Assert.Equal(4, ink.MatchedMarkCount);
                Assert.True(ink.MaximumResidualMm < 1e-6);
            });
    }

    [Fact]
    public void Set_identity_rejects_a_different_shared_frame_or_schedule()
    {
        var profile = CreateProfile();
        var programs = CreateRegisteredPrograms(profile).ToDictionary();
        programs[CmykChannel.Magenta] = programs[CmykChannel.Magenta]
            .Replace(
                "A schedule fixed-bed-angle-per-layer",
                "A schedule shared-a-other",
                StringComparison.Ordinal)
            .Replace(
                "(frame center 10.000,20.000 mm",
                "(frame center 10.500,20.000 mm",
                StringComparison.Ordinal);

        var audit = CmykSetAuditor.Audit(
            programs,
            profile,
            new CmykSetAuditOptions
            {
                ExpectedFrameCenterMm = [10.0, 20.0],
                ExpectedPenOffsetsMm = PenOffsets()
            },
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(audit.Passed);
        Assert.Contains(
            audit.Errors,
            error => error.Contains("A schedule", StringComparison.Ordinal));
        Assert.Contains(
            audit.Errors,
            error => error.Contains("frame center", StringComparison.Ordinal));
    }

    [Fact]
    public void Registration_audit_rejects_a_whole_ink_translation()
    {
        var profile = CreateProfile();
        var offsets = PenOffsets();
        var programs = CreateRegisteredPrograms(
            profile,
            channel =>
                channel == CmykChannel.Magenta
                    ? new PointError(0.20, 0.0)
                    : new PointError(0.0, 0.0));

        var audit = CmykSetAuditor.Audit(
            programs,
            profile,
            new CmykSetAuditOptions
            {
                ExpectedPenOffsetsMm = offsets
            },
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(audit.Passed);
        Assert.False(audit.Registration.Passed);
        Assert.Contains(
            audit.Errors,
            error => error.Contains(
                "translation",
                StringComparison.OrdinalIgnoreCase));
        Assert.True(
            audit.Registration.Inks[CmykChannel.Magenta]
                .MaximumResidualMm >
            0.10);
    }

    [Fact]
    public void Registration_audit_inverts_bed_compensation()
    {
        var profile = PlannerSettingsProfiles.CreateDefault(
            Path.Combine(
                FixturePaths.Directory,
                "compensation-fixture.json"));
        profile = profile with
        {
            Settings = profile.Settings with
            {
                Artwork = profile.Settings.Artwork with
                {
                    FitMode = PlannerFitMode.Manual,
                    FrameCenterMm = [10.0, 20.0]
                },
                Theta = profile.Settings.Theta with
                {
                    OffsetDegrees = 0.0
                }
            }
        };
        var compensation = BedCompensationProfile.LoadOptional(
            profile.Settings.Compensation.ProfilePath);
        Assert.NotNull(compensation);
        var programs = CreateRegisteredPrograms(
            profile,
            compensationMaps: _ => compensation,
            compensationFingerprint: compensation.Fingerprint,
            thetaDegrees: 30.0);

        var audit = CmykSetAuditor.Audit(
            programs,
            profile,
            new CmykSetAuditOptions
            {
                ExpectedProfileFingerprint = compensation.Fingerprint,
                ExpectedPenOffsetsMm = PenOffsets()
            },
            compensation,
            TestContext.Current.CancellationToken);

        Assert.True(audit.Passed, string.Join(Environment.NewLine, audit.Errors));
        Assert.Equal(
            compensation.Fingerprint,
            audit.Identity.ProfileFingerprint);
        Assert.All(
            audit.Registration.Inks.Values,
            ink => Assert.True(
                ink.MaximumResidualMm < 1e-4,
                string.Join(Environment.NewLine, ink.Errors)));
    }

    [Fact]
    public void Registration_audit_inverts_row_locked_compensation()
    {
        var profile = PlannerSettingsProfiles.CreateDefault(
            Path.Combine(
                FixturePaths.Directory,
                "compensation-fixture.json"));
        profile = profile with
        {
            Settings = profile.Settings with
            {
                Artwork = profile.Settings.Artwork with
                {
                    FitMode = PlannerFitMode.Manual,
                    FrameCenterMm = [10.0, 20.0]
                },
                Compensation = profile.Settings.Compensation with
                {
                    RowLocked = true
                }
            }
        };
        var fullProfile = BedCompensationProfile.LoadOptional(
            profile.Settings.Compensation.ProfilePath);
        Assert.NotNull(fullProfile);
        var rowAngles = CmykSetContract.Channels.ToDictionary(
            channel => channel,
            CmykSetContract.DefaultScreenAngleDegrees);
        var maps = rowAngles.ToDictionary(
            pair => pair.Key,
            pair => (IBedCompensationMap)
                RowLockedBedCompensation.FromProfile(
                    fullProfile,
                    pair.Value));
        var programs = CreateRegisteredPrograms(
            profile,
            compensationMaps: channel => maps[channel],
            compensationFingerprint: fullProfile.Fingerprint,
            rowAngles: channel => rowAngles[channel],
            thetaDegrees: 15.0);

        var audit = CmykSetAuditor.Audit(
            programs,
            profile,
            new CmykSetAuditOptions
            {
                ExpectedProfileFingerprint = fullProfile.Fingerprint,
                ExpectedPenOffsetsMm = PenOffsets(),
                ExpectedRowAnglesDeg = rowAngles
            },
            fullProfile,
            TestContext.Current.CancellationToken);

        Assert.True(audit.Passed, string.Join(Environment.NewLine, audit.Errors));
        Assert.All(
            audit.Identity.Programs,
            pair => Assert.Equal(
                rowAngles[pair.Key] % 180.0,
                pair.Value.RowAngleDegrees));
        Assert.All(
            audit.Registration.Inks.Values,
            ink => Assert.True(
                ink.MaximumResidualMm < 1e-3,
                string.Join(Environment.NewLine, ink.Errors)));
    }

    [Fact]
    public async Task Publisher_writes_a_complete_set_and_manifest()
    {
        var directory = NewTemporaryDirectory();
        try
        {
            var profile = CreateProfile();
            var basePath = Path.Combine(directory, "art-cmyk.gcode");
            var publisher = new CmykSetPublisher();

            var result = await publisher.PublishAsync(
                new CmykSetPublicationRequest(
                    basePath,
                    CreateRegisteredPrograms(profile),
                    profile,
                    new CmykSetAuditOptions
                    {
                        ExpectedPenOffsetsMm = PenOffsets()
                    },
                    SourcePath: "source.png"),
                TestContext.Current.CancellationToken);

            Assert.Equal(4, result.Programs.Count);
            Assert.True(File.Exists(result.ManifestPath));
            Assert.All(
                result.Programs,
                program =>
                {
                    Assert.True(File.Exists(program.Path));
                    Assert.Equal(
                        program.Bytes,
                        new FileInfo(program.Path).Length);
                });
            using var manifest = JsonDocument.Parse(
                await File.ReadAllTextAsync(
                    result.ManifestPath,
                    TestContext.Current.CancellationToken));
            Assert.Equal(
                "cmyk-print-set",
                manifest.RootElement.GetProperty("kind").GetString());
            Assert.True(
                manifest.RootElement.GetProperty("passed").GetBoolean());
            Assert.Equal(
                4,
                manifest.RootElement
                    .GetProperty("programs")
                    .EnumerateObject()
                    .Count());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Publisher_blocks_before_replacing_an_existing_set()
    {
        var directory = NewTemporaryDirectory();
        try
        {
            var profile = CreateProfile();
            var basePath = Path.Combine(directory, "art-cmyk.gcode");
            var cyanPath = Path.Combine(directory, "art-cmyk-cyan.gcode");
            await File.WriteAllTextAsync(
                cyanPath,
                "prior cyan",
                TestContext.Current.CancellationToken);
            var shifted = CreateRegisteredPrograms(
                profile,
                channel =>
                    channel == CmykChannel.Yellow
                        ? new PointError(0.25, 0.0)
                        : new PointError(0.0, 0.0));

            var exception = await Assert.ThrowsAsync<
                CmykPublicationBlockedException>(
                () => new CmykSetPublisher().PublishAsync(
                    new CmykSetPublicationRequest(
                        basePath,
                        shifted,
                        profile,
                        new CmykSetAuditOptions
                        {
                            ExpectedPenOffsetsMm = PenOffsets()
                        }),
                    TestContext.Current.CancellationToken));

            Assert.Contains(
                exception.Audit.Errors,
                error => error.Contains(
                    "translation",
                    StringComparison.OrdinalIgnoreCase));
            Assert.Equal(
                "prior cyan",
                await File.ReadAllTextAsync(
                    cyanPath,
                    TestContext.Current.CancellationToken));
            Assert.Empty(
                Directory.GetFiles(
                    directory,
                    "art-cmyk-magenta.gcode"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Publisher_restores_prior_files_when_commit_fails()
    {
        var directory = NewTemporaryDirectory();
        try
        {
            var profile = CreateProfile();
            var basePath = Path.Combine(directory, "art-cmyk.gcode");
            var oldText = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            foreach (var channel in CmykSetContract.Channels)
            {
                var path = Path.Combine(
                    directory,
                    $"art-cmyk-{CmykSetContract.Label(channel).ToLowerInvariant()}.gcode");
                oldText[path] = $"old {channel}";
                await File.WriteAllTextAsync(
                    path,
                    oldText[path],
                    TestContext.Current.CancellationToken);
            }
            var manifest = Path.Combine(
                directory,
                "art-cmyk-set.json");
            oldText[manifest] = "old manifest";
            await File.WriteAllTextAsync(
                manifest,
                oldText[manifest],
                TestContext.Current.CancellationToken);

            var publisher = new CmykSetPublisher(
                new FailThirdMoveFileSystem());
            await Assert.ThrowsAsync<IOException>(
                () => publisher.PublishAsync(
                    new CmykSetPublicationRequest(
                        basePath,
                        CreateRegisteredPrograms(profile),
                        profile,
                        new CmykSetAuditOptions
                        {
                            ExpectedPenOffsetsMm = PenOffsets()
                        }),
                    TestContext.Current.CancellationToken));

            foreach (var (path, expected) in oldText)
            {
                Assert.Equal(
                    expected,
                    await File.ReadAllTextAsync(
                        path,
                        TestContext.Current.CancellationToken));
            }
            Assert.Empty(
                Directory.GetDirectories(
                    directory,
                    ".*-cmyk-*",
                    SearchOption.TopDirectoryOnly));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Registration_audit_matches_the_python_oracle()
    {
        var profile = CreateProfile();
        var offsets = PenOffsets();
        var programs = CreateRegisteredPrograms(profile);
        var nativeAudit = CmykSetAuditor.Audit(
            programs,
            profile,
            new CmykSetAuditOptions
            {
                ExpectedPenOffsetsMm = offsets
            },
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(nativeAudit.Passed);

        const string script = """
            import dataclasses
            import json
            import sys
            from converter_core import audit_cmyk_gcode_set, default_settings

            payload = json.load(sys.stdin)
            offsets = payload["offsets"]
            settings = dataclasses.replace(
                default_settings(),
                frame_center_mm=(10.0, 20.0),
                machine_reach_radius_mm=180.0,
                pen_diameter_mm=0.2,
                theta_drive_ratio=12.03324,
                theta_mode="fixed",
                theta_offset=0.0,
                registration_pen_offsets_mm=offsets,
                bed_compensation_path="",
            )
            report = audit_cmyk_gcode_set(
                payload["programs"],
                settings,
                expected_pen_offsets_mm=offsets,
                expected_frame_center_mm=(10.0, 20.0),
                expected_reach_radius_mm=180.0,
            )
            print(json.dumps(report, sort_keys=True))
            """;
        var startInfo = new ProcessStartInfo
        {
            FileName = RepositoryPaths.Python313Executable,
            WorkingDirectory = RepositoryPaths.Root,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add(script);
        startInfo.Environment["PYTHONPATH"] =
            Path.Combine(
                RepositoryPaths.Root,
                "software");
        using var process = Process.Start(startInfo);
        Assert.NotNull(process);
        var payload = JsonSerializer.Serialize(
            new
            {
                programs = programs.ToDictionary(
                    pair => CmykSetContract.ShortName(pair.Key),
                    pair => pair.Value),
                offsets = offsets.ToDictionary(
                    pair => CmykSetContract.ShortName(pair.Key),
                    pair => pair.Value)
            });
        await process.StandardInput.WriteAsync(payload);
        process.StandardInput.Close();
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
            error + Environment.NewLine + output);

        using var python = JsonDocument.Parse(output);
        Assert.True(
            python.RootElement.GetProperty("passed").GetBoolean(),
            python.RootElement.GetProperty("errors").ToString());
        foreach (var channel in CmykSetContract.Channels)
        {
            var shortName = CmykSetContract.ShortName(channel);
            var expected = python.RootElement
                .GetProperty("registration")
                .GetProperty("inks")
                .GetProperty(shortName);
            Assert.Equal(
                nativeAudit.Registration.Inks[channel].MaximumResidualMm,
                expected.GetProperty("max_residual_mm").GetDouble(),
                6);
            Assert.Equal(
                nativeAudit.Registration.Inks[channel].RmsResidualMm,
                expected.GetProperty("rms_residual_mm").GetDouble(),
                6);
        }
    }

    private static Dictionary<CmykChannel, string>
        CreateRegisteredPrograms(
            PlannerSettingsProfile profile,
            Func<CmykChannel, PointError>? errors = null,
            Func<CmykChannel, IBedCompensationMap>? compensationMaps = null,
            string? compensationFingerprint = null,
            Func<CmykChannel, double>? rowAngles = null,
            double thetaDegrees = 0.0)
    {
        errors ??= _ => new PointError(0.0, 0.0);
        var offsets = PenOffsets();
        return CmykSetContract.Channels.ToDictionary(
            channel => channel,
            channel => CreateProgram(
                profile,
                channel,
                offsets[channel],
                errors(channel),
                compensationMaps?.Invoke(channel),
                compensationFingerprint,
                rowAngles?.Invoke(channel),
                thetaDegrees));
    }

    private static string CreateProgram(
        PlannerSettingsProfile profile,
        CmykChannel channel,
        double[] offset,
        PointError error,
        IBedCompensationMap? compensation,
        string? compensationFingerprint,
        double? rowAngle,
        double thetaDegrees)
    {
        var settings = profile.Settings;
        var lines = new List<string>
        {
            "(Generated by Converter V2 CMYK test)",
            FormattableString.Invariant(
                $"(theta ratio {settings.Theta.DriveRatio:0.#####} motor deg per bed deg, offset {settings.Theta.OffsetDegrees:0.000})"),
            FormattableString.Invariant(
                $"(reach guard {settings.Machine.ReachRadiusMm:0.000} mm, compensation reserve 0.000 mm, pen radius 0.100 mm, planning radius 179.900 mm)"),
            compensation is null
                ? string.Empty
                : rowAngle is null
                    ? FormattableString.Invariant(
                        $"(bed compensation {compensationFingerprint}, coverage {compensation.CoverageRadiusMm:0.000} mm, max {compensation.MaxCorrectionMm:0.000} mm, angular interpolation bed-frame)")
                    : FormattableString.Invariant(
                        $"(bed compensation {compensationFingerprint}, coverage {compensation.CoverageRadiusMm:0.000} mm, row-locked projection max {compensation.MaxCorrectionMm:0.000} mm from full max 0.000 mm at row angle {rowAngle.Value:0.000} deg, shared translation 0.000,0.000 mm on a 100.000 mm common disk, angular interpolation bed-frame)"),
            "(program scale 1.000000000, A schedule fixed-bed-angle-per-layer)",
            "(frame center 10.000,20.000 mm, bed motion XY only)",
            "G21",
            "G90",
            "G94",
            "G17",
            "G54",
            "G0 F3000",
            "M5"
        };
        foreach (var mark in MarkCenters)
        {
            var centerX = 10.0 + mark.X;
            var centerY = 20.0 + mark.Y;
            AddArm(
                lines,
                profile,
                mark.Id,
                "horizontal",
                new[]
                {
                    (centerX - 1.0, centerY),
                    (centerX + 1.0, centerY)
                },
                (centerX, centerY),
                offset,
                error,
                compensation,
                rowAngle,
                thetaDegrees);
            AddArm(
                lines,
                profile,
                mark.Id,
                "vertical",
                new[]
                {
                    (centerX, centerY - 1.0),
                    (centerX, centerY + 1.0)
                },
                (centerX, centerY),
                offset,
                error,
                compensation,
                rowAngle,
                thetaDegrees);
        }
        lines.Add("M2");
        return string.Join('\n', lines.Where(line => line.Length > 0)) + "\n";
    }

    private static void AddArm(
        ICollection<string> lines,
        PlannerSettingsProfile profile,
        string markId,
        string arm,
        IReadOnlyList<(double X, double Y)> endpoints,
        (double X, double Y) expectedCenter,
        double[] offset,
        PointError error,
        IBedCompensationMap? compensation,
        double? rowAngle,
        double thetaDegrees)
    {
        _ = rowAngle;
        lines.Add(
            FormattableString.Invariant(
                $"(registration mark id={markId} arm={arm} center={expectedCenter.X:0.###},{expectedCenter.Y:0.###} offset={offset[0]:0.###},{offset[1]:0.###} mm)"));
        var first = MachinePoint(
            profile,
            endpoints[0].X + offset[0] + error.X,
            endpoints[0].Y + offset[1] + error.Y,
            compensation,
            thetaDegrees);
        var last = MachinePoint(
            profile,
            endpoints[1].X + offset[0] + error.X,
            endpoints[1].Y + offset[1] + error.Y,
            compensation,
            thetaDegrees);
        lines.Add(
            FormattableString.Invariant(
                $"G1 X{first.X:0.####} Y{first.Y:0.####} A{first.A:0.####} F3000 (travel)"));
        lines.Add("M3");
        lines.Add(
            FormattableString.Invariant(
                $"G1 X{first.X:0.####} Y{first.Y:0.####} A{first.A:0.####} F700 (draw)"));
        lines.Add(
            FormattableString.Invariant(
                $"G1 X{last.X:0.####} Y{last.Y:0.####} A{last.A:0.####} F700 (draw)"));
        lines.Add("M5");
    }

    private static (double X, double Y, double A) MachinePoint(
        PlannerSettingsProfile profile,
        double x,
        double y,
        IBedCompensationMap? compensation,
        double thetaDegrees)
    {
        var settings = profile.Settings;
        if (compensation is null)
        {
            if (!settings.Theta.ParkedARotatesXY)
            {
                return (
                    x,
                    y,
                    thetaDegrees * settings.Theta.DriveRatio);
            }
            var radians = thetaDegrees * Math.PI / 180.0;
            var cosine = Math.Cos(radians);
            var sine = Math.Sin(radians);
            return (
                (x * cosine) - (y * sine),
                (x * sine) + (y * cosine),
                thetaDegrees * settings.Theta.DriveRatio);
        }
        var machine = compensation.Map(
            new ConverterV2.Domain.Primitives.Point2(x, y),
            thetaDegrees,
            settings.Theta.ParkedARotatesXY,
            settings.Theta.DriveRatio);
        return (
            machine.X,
            machine.Y,
            machine.ADegrees);
    }

    private static PlannerSettingsProfile CreateProfile()
    {
        var profile = PlannerSettingsProfiles.CreateDefault();
        return profile with
        {
            ProfileId = "cmyk-native-set",
            Settings = profile.Settings with
            {
                Artwork = profile.Settings.Artwork with
                {
                    FitMode = PlannerFitMode.Manual,
                    FrameCenterMm = [10.0, 20.0]
                },
                Theta = profile.Settings.Theta with
                {
                    Mode = PlannerBedMotionMode.Fixed,
                    OffsetDegrees = 0.0
                }
            }
        };
    }

    private static Dictionary<CmykChannel, double[]> PenOffsets()
    {
        return new Dictionary<CmykChannel, double[]>
        {
            [CmykChannel.Cyan] = [0.0, 0.0],
            [CmykChannel.Magenta] = [0.30, -0.20],
            [CmykChannel.Yellow] = [-0.15, 0.25],
            [CmykChannel.Black] = [0.10, 0.05]
        };
    }

    private static string NewTemporaryDirectory()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-cmyk-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private readonly record struct PointError(
        double X,
        double Y);

    private sealed class FailThirdMoveFileSystem :
        ICmykPublicationFileSystem
    {
        private int _moves;

        public bool FileExists(string path)
        {
            return File.Exists(path);
        }

        public bool DirectoryExists(string path)
        {
            return Directory.Exists(path);
        }

        public void CreateDirectory(string path)
        {
            Directory.CreateDirectory(path);
        }

        public Task WriteAllTextAsync(
            string path,
            string content,
            CancellationToken cancellationToken)
        {
            return File.WriteAllTextAsync(
                path,
                content,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                cancellationToken);
        }

        public void FlushToDisk(string path)
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.Read,
                bufferSize: 1,
                FileOptions.WriteThrough);
            stream.Flush(flushToDisk: true);
        }

        public void MoveFile(string source, string destination)
        {
            _moves++;
            if (_moves == 3)
            {
                throw new IOException("injected third-move failure");
            }
            File.Move(source, destination);
        }

        public void DeleteFile(string path)
        {
            File.Delete(path);
        }

        public void DeleteDirectory(string path)
        {
            Directory.Delete(path, recursive: true);
        }
    }
}
