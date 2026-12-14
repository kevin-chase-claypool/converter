using System.Diagnostics;
using System.IO;
using System.Text.Json;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class SharedThetaScheduleTests
{
    [Theory]
    [InlineData(
        PlannerBedMotionMode.Optimized,
        PlannerThetaResolver.Rtheta,
        "rtheta")]
    [InlineData(
        PlannerBedMotionMode.Optimized,
        PlannerThetaResolver.Dp,
        "dp")]
    [InlineData(
        PlannerBedMotionMode.Optimized,
        PlannerThetaResolver.Greedy,
        "greedy")]
    [InlineData(
        PlannerBedMotionMode.Tangent,
        PlannerThetaResolver.Rtheta,
        "rtheta")]
    [InlineData(
        PlannerBedMotionMode.Fixed,
        PlannerThetaResolver.Rtheta,
        "rtheta")]
    public async Task Shared_theta_schedule_matches_python(
        PlannerBedMotionMode mode,
        PlannerThetaResolver resolver,
        string pythonResolver)
    {
        var profile = CreateProfile(resolver, mode);
        var layers = CreateLayers();
        var native = CmykSharedThetaScheduleBuilder.Build(
            layers,
            profile,
            [40.0, 25.0],
            TestContext.Current.CancellationToken);

        const string script = """
            import json
            import sys
            from types import SimpleNamespace
            from converter_core.kinematics import plan_contour_thetas
            from converter_core.wave_rows import build_shared_theta_schedule

            payload = json.load(sys.stdin)
            settings = SimpleNamespace(**payload["settings"])
            layers = [
                [
                    [(float(point[0]), float(point[1])) for point in path]
                    for path in layer
                ]
                for layer in payload["layers"]
            ]
            schedule = build_shared_theta_schedule(
                layers,
                settings,
                tuple(payload["frameCenter"]),
                plan_contour_thetas,
            )
            print(json.dumps(schedule, sort_keys=True))
            """;
        var python = await RunPythonAsync(
            script,
            JsonSerializer.Serialize(
                new
                {
                    layers = layers.Select(
                        layer => layer.Select(
                            path => path.Select(
                                point => new[]
                                {
                                    point.X,
                                    point.Y
                                }))),
                    frameCenter = new[] { 40.0, 25.0 },
                    settings = new
                    {
                        theta_drive_ratio = 12.03324,
                        theta_offset = 0.0,
                        theta_mode = mode switch
                        {
                            PlannerBedMotionMode.Fixed => "fixed",
                            PlannerBedMotionMode.Tangent => "tangent",
                            _ => "optimized"
                        },
                        theta_resolver = pythonResolver,
                        theta_weight = 1.0,
                        theta_max_step_deg = 15.0,
                        theta_reversal_park_mm = 2.5,
                        theta_center_hold_diameter_mm = 0.0,
                        round_bias = 0.05,
                        smoothness_factor = 1.0,
                        theta_smooth_window = 2,
                        monotonic_theta = true
                    }
                }),
            TestContext.Current.CancellationToken);
        using var oracle = JsonDocument.Parse(python);
        var expected = oracle.RootElement;
        var expectedPositions = expected
            .GetProperty("positions")
            .EnumerateArray()
            .Select(value => value.GetDouble())
            .ToArray();
        var expectedThetas = expected
            .GetProperty("thetas")
            .EnumerateArray()
            .Select(value => value.GetDouble())
            .ToArray();

        Assert.Equal(
            expected.GetProperty("fingerprint").GetString(),
            native.Fingerprint);
        Assert.Equal(expectedPositions.Length, native.Positions.Length);
        Assert.Equal(expectedThetas.Length, native.Thetas.Length);
        for (var index = 0;
             index < expectedPositions.Length;
             index++)
        {
            Assert.Equal(
                expectedPositions[index],
                native.Positions[index],
                7);
            Assert.Equal(
                expectedThetas[index],
                native.Thetas[index],
                7);
        }
        Assert.Equal(
            expected.GetProperty("peak_deg").GetDouble(),
            native.PeakDegrees,
            7);
        Assert.Equal(
            expected.GetProperty("travel_deg").GetDouble(),
            native.TravelDegrees,
            7);
        Assert.Equal(
            expected.GetProperty("max_step_deg").GetDouble(),
            native.MaximumStepDegrees,
            7);
    }

    [Fact]
    public void Fixed_schedule_matches_the_python_fingerprint()
    {
        var schedule =
            CmykSharedThetaScheduleBuilder.Fixed(22.5);

        Assert.Equal("shared-a-91bef23aa514", schedule.Identity);
        Assert.Equal([-1.0, 1.0], schedule.Positions);
        Assert.Equal([22.5, 22.5], schedule.Thetas);
        Assert.Equal(22.5, schedule.Sample(5.0, -3.0));
    }

    private static PlannerSettingsProfile CreateProfile(
        PlannerThetaResolver resolver,
        PlannerBedMotionMode mode =
            PlannerBedMotionMode.Optimized)
    {
        var profile = PlannerSettingsProfiles.CreateDefault("");
        return profile with
        {
            ProfileId = "shared-theta-schedule",
            Settings = profile.Settings with
            {
                Artwork = profile.Settings.Artwork with
                {
                    FitMode = PlannerFitMode.Manual,
                    FrameCenterMm = [40.0, 25.0]
                },
                Theta = profile.Settings.Theta with
                {
                    Mode = mode,
                    Resolver = resolver,
                    OffsetDegrees = 0.0,
                    CenterHoldDiameterMm = 0.0,
                    MaximumStepDegrees = 15.0,
                    ReversalParkMm = 2.5,
                    Wrap = false
                }
            }
        };
    }

    private static Point2[][][] CreateLayers()
    {
        var layers = new List<Point2[][]>();
        for (var channel = 0; channel < 4; channel++)
        {
            var start = 3.0 + channel;
            var end = 77.0 - channel;
            var points = new List<Point2>();
            for (var index = 0;
                 index <= 28;
                 index++)
            {
                var x =
                    start +
                    ((end - start) * index / 28.0);
                var y =
                    26.0 +
                    (channel * 4.0) +
                    (5.0 *
                     Math.Sin(
                         ((x - start) / 12.0) +
                         (channel * 0.45)));
                points.Add(new Point2(x, y));
            }
            layers.Add(
            [
                points.ToArray(),
                [
                    new Point2(start + 10.0, 20.0),
                    new Point2(start + 28.0, 28.0)
                ]
            ]);
        }
        return layers.ToArray();
    }

    private static async Task<string> RunPythonAsync(
        string script,
        string payload,
        CancellationToken cancellationToken)
    {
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
        await process.StandardInput.WriteAsync(payload);
        process.StandardInput.Close();
        var output =
            process.StandardOutput.ReadToEndAsync(cancellationToken);
        var error =
            process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        var standardOutput = await output;
        var standardError = await error;
        Assert.True(
            process.ExitCode == 0,
            standardError + Environment.NewLine + standardOutput);
        return standardOutput;
    }
}
